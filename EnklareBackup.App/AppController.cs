using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using EnklareBackup.Core;
using Photino.NET;

namespace EnklareBackup.App;

public class AppController
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "EnklareBackup",
        "settings.json");

    private readonly PhotinoWindow _window;
    private readonly object _lock = new();
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _sizeCts;
    private BackupSettings _settings = new();

    public AppController(PhotinoWindow window)
    {
        _window = window;
    }

    public void Handle(string message)
    {
        using var doc = JsonDocument.Parse(message);
        var root = doc.RootElement;
        var command = root.GetProperty("cmd").GetString();

        switch (command)
        {
            case "load":
                _settings = SettingsStore.Load(SettingsPath);
                SendSettings();
                break;
            case "addSources":
                AddSources();
                break;
            case "removeSource":
                RemoveSource(root.GetProperty("index").GetInt32());
                break;
            case "chooseDestination":
                ChooseDestination();
                break;
            case "setOptions":
                SetOptions(root);
                break;
            case "preview":
                Start(execute: false);
                break;
            case "run":
                Start(execute: true);
                break;
            case "cancel":
                lock (_lock)
                {
                    _cts?.Cancel();
                }
                break;
        }
    }

    private void AddSources()
    {
        var folders = _window.ShowOpenFolder("Välj källmappar", null, true);
        if (folders == null)
        {
            return;
        }

        foreach (var folder in folders)
        {
            if (!_settings.Sources.Contains(folder))
            {
                _settings.Sources.Add(folder);
            }
        }

        SaveAndSend();
    }

    private void RemoveSource(int index)
    {
        if (index >= 0 && index < _settings.Sources.Count)
        {
            _settings.Sources.RemoveAt(index);
            SaveAndSend();
        }
    }

    private void ChooseDestination()
    {
        var folders = _window.ShowOpenFolder("Välj målmapp på den externa disken", "/Volumes", false);
        if (folders is { Length: > 0 })
        {
            _settings.Destination = folders[0];
            SaveAndSend();
        }
    }

    private void SetOptions(JsonElement root)
    {
        if (Enum.TryParse<CompareMode>(root.GetProperty("compareMode").GetString(), true, out var mode))
        {
            _settings.CompareMode = mode;
        }

        _settings.MaxDeletePercent = Math.Clamp(root.GetProperty("maxDeletePercent").GetInt32(), 0, 100);
        SaveAndSend();
    }

    private void Start(bool execute)
    {
        CancellationToken token;
        lock (_lock)
        {
            if (_cts != null)
            {
                return;
            }

            _cts = new CancellationTokenSource();
            token = _cts.Token;
        }

        _settings = SettingsStore.Load(SettingsPath);
        SendSettings();
        var settings = _settings;

        Task.Run(() =>
        {
            var started = DateTime.Now;
            var stopwatch = Stopwatch.StartNew();
            var stats = new RunStats();

            try
            {
                Send(new { type = "status", text = "Analyserar..." });
                var plan = BackupPlanner.CreatePlan(settings);

                if (!execute)
                {
                    SendPreview(plan);
                    return;
                }

                stats.Skipped = plan.SkippedCount;
                var errors = Run(plan, token, stats);
                var status = errors.Count > 0 ? RunStatus.CompletedWithErrors : RunStatus.Completed;
                WriteLog(settings, started, stopwatch, status, stats, errors, null);
            }
            catch (BackupSafetyException ex)
            {
                Send(new { type = "error", message = ex.Message });
                if (execute)
                {
                    WriteLog(settings, started, stopwatch, RunStatus.Failed, stats, Array.Empty<ExecutionError>(), ex.Message);
                }
            }
            catch (OperationCanceledException)
            {
                Send(new { type = "cancelled" });
                if (execute)
                {
                    WriteLog(settings, started, stopwatch, RunStatus.Cancelled, stats, Array.Empty<ExecutionError>(), null);
                }
            }
            catch (Exception ex)
            {
                Send(new { type = "error", message = ex.Message });
                if (execute)
                {
                    WriteLog(settings, started, stopwatch, RunStatus.Failed, stats, Array.Empty<ExecutionError>(), ex.Message);
                }
            }
            finally
            {
                lock (_lock)
                {
                    _cts?.Dispose();
                    _cts = null;
                }

                SendDestinationInfo();
                Send(new { type = "idle" });
            }
        });
    }

    private static void WriteLog(BackupSettings settings, DateTime started, Stopwatch stopwatch, RunStatus status, RunStats stats, IReadOnlyList<ExecutionError> errors, string? failure)
    {
        var summary = new BackupRunSummary(
            started,
            stopwatch.Elapsed,
            status,
            settings.Sources,
            stats.Copied,
            stats.Deleted,
            stats.Skipped,
            stats.Bytes,
            errors,
            failure);

        try
        {
            BackupLog.Append(settings.Destination, summary);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void SendPreview(BackupPlan plan)
    {
        const int maxLines = 5000;
        var copies = plan.Copies.ToList();
        var deletes = plan.Deletes.ToList();

        Send(new
        {
            type = "preview",
            copies = copies.Count,
            deletes = deletes.Count,
            skipped = plan.SkippedCount,
            bytes = copies.Sum(c => c.Size),
            copyPaths = copies.Take(maxLines).Select(a => a.DestinationPath),
            hiddenCopies = Math.Max(0, copies.Count - maxLines),
            deletePaths = deletes.Take(maxLines).Select(a => a.DestinationPath),
            hiddenDeletes = Math.Max(0, deletes.Count - maxLines)
        });
    }

    private IReadOnlyList<ExecutionError> Run(BackupPlan plan, CancellationToken token, RunStats stats)
    {
        var total = plan.Actions.Count;
        var done = 0;
        var started = DateTime.UtcNow;
        var lastSent = DateTime.MinValue;

        var progress = new SyncProgress<PlannedAction>(action =>
        {
            done++;
            if (action.Kind == ActionKind.CopyFile)
            {
                stats.Copied++;
                stats.Bytes += action.Size;
            }
            else if (action.Kind is ActionKind.DeleteFile or ActionKind.DeleteDirectory)
            {
                stats.Deleted++;
            }

            var now = DateTime.UtcNow;
            if (now - lastSent > TimeSpan.FromMilliseconds(100) || done == total)
            {
                lastSent = now;
                Send(new { type = "progress", done, total, current = action.DestinationPath });
            }
        });

        var errors = BackupExecutor.Execute(plan, progress, token);
        foreach (var error in errors)
        {
            if (error.Action.Kind == ActionKind.CopyFile)
            {
                stats.Copied--;
                stats.Bytes -= error.Action.Size;
            }
            else if (error.Action.Kind is ActionKind.DeleteFile or ActionKind.DeleteDirectory)
            {
                stats.Deleted--;
            }
        }

        Send(new
        {
            type = "done",
            copied = plan.Copies.Count(),
            deleted = plan.Deletes.Count(),
            skipped = plan.SkippedCount,
            bytes = plan.Copies.Sum(c => c.Size),
            seconds = (int)(DateTime.UtcNow - started).TotalSeconds,
            errors = errors.Select(e => new { path = e.Action.DestinationPath, message = e.Message })
        });

        return errors;
    }

    private sealed class RunStats
    {
        public int Copied;
        public int Deleted;
        public int Skipped;
        public long Bytes;
    }

    private void SaveAndSend()
    {
        SettingsStore.Save(SettingsPath, _settings);
        SendSettings();
    }

    private void SendSettings()
    {
        Send(new { type = "settings", settings = _settings, path = SettingsPath });
        SendDestinationInfo();
        StartSizeCalculation();
    }

    private void SendDestinationInfo()
    {
        var destination = _settings.Destination;
        string? lastRun = null;
        long? total = null;
        long? free = null;

        try
        {
            if (!string.IsNullOrEmpty(destination) && Directory.Exists(destination))
            {
                lastRun = BackupLog.ReadLastRun(destination)?.ToString("yyyy-MM-dd HH:mm:ss");
                var drive = new DriveInfo(destination);
                total = drive.TotalSize;
                free = drive.AvailableFreeSpace;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }

        Send(new { type = "destinationInfo", lastRun, totalBytes = total, freeBytes = free });
    }

    private void StartSizeCalculation()
    {
        CancellationToken token;
        lock (_lock)
        {
            _sizeCts?.Cancel();
            _sizeCts = new CancellationTokenSource();
            token = _sizeCts.Token;
        }

        var sources = _settings.Sources.ToList();
        var excludes = _settings.Excludes.ToList();

        Task.Run(() =>
        {
            foreach (var source in sources)
            {
                try
                {
                    if (!Directory.Exists(source))
                    {
                        Send(new { type = "sourceSize", path = source, missing = true });
                        continue;
                    }

                    var result = FolderSize.Calculate(source, excludes, token);
                    Send(new { type = "sourceSize", path = source, bytes = result.Bytes, files = result.Files });
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        });
    }

    private void Send(object payload)
    {
        _window.SendWebMessage(JsonSerializer.Serialize(payload, JsonOptions));
    }

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
