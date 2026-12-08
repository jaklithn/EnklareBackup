using System.Security.Cryptography;
using System.Text;

namespace EnklareBackup.Core;

public static class BackupPlanner
{
    private static readonly TimeSpan DateTolerance = TimeSpan.FromSeconds(2);

    public static BackupPlan CreatePlan(BackupSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Destination) || !Directory.Exists(settings.Destination))
        {
            throw new BackupSafetyException($"Destination not found (is the disk mounted?): {settings.Destination}");
        }

        if (settings.Sources.Count == 0)
        {
            throw new BackupSafetyException("No source folders are configured.");
        }

        var excludes = new HashSet<string>(settings.Excludes, StringComparer.OrdinalIgnoreCase);
        var sourceNames = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var source in settings.Sources)
        {
            if (!Directory.Exists(source))
            {
                throw new BackupSafetyException($"Source folder not found: {source}");
            }

            var name = Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrEmpty(name))
            {
                throw new BackupSafetyException($"Source folder must have a name: {source}");
            }

            if (!sourceNames.TryAdd(Key(name), source))
            {
                throw new BackupSafetyException($"Two sources share the folder name '{name}': {sourceNames[Key(name)]} and {source}");
            }

            if (!ListEntries(source, excludes, skipLinks: true).Any())
            {
                throw new BackupSafetyException($"Source folder is empty: {source}");
            }
        }

        var builder = new Builder(settings, excludes);

        foreach (var source in settings.Sources)
        {
            var name = Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar));
            var destRoot = Path.Combine(settings.Destination, name);
            var existing = ListEntries(settings.Destination, excludes, skipLinks: false)
                .FirstOrDefault(e => Key(e.Name) == Key(name));
            if (existing != null)
            {
                destRoot = existing.FullName;
            }

            if (existing is FileInfo)
            {
                builder.DeleteEntry(existing, conflict: true);
                builder.Create(destRoot);
            }
            else if (existing == null)
            {
                builder.Create(destRoot);
            }

            builder.SyncDirectory(source, destRoot);
        }

        foreach (var entry in ListEntries(settings.Destination, excludes, skipLinks: false))
        {
            if (entry.Name == BackupLog.FileName)
            {
                continue;
            }

            if (!sourceNames.ContainsKey(Key(entry.Name)))
            {
                builder.DeleteEntry(entry, conflict: false);
            }
        }

        return builder.Finish();
    }

    private static string Key(string name)
    {
        return name.Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }

    private static List<FileSystemInfo> ListEntries(string directory, HashSet<string> excludes, bool skipLinks)
    {
        var result = new List<FileSystemInfo>();
        if (!Directory.Exists(directory))
        {
            return result;
        }

        foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos())
        {
            if (excludes.Contains(entry.Name))
            {
                continue;
            }

            if (skipLinks && entry.LinkTarget != null)
            {
                continue;
            }

            result.Add(entry);
        }

        return result;
    }

    private static int CountFiles(DirectoryInfo directory, HashSet<string> excludes)
    {
        var count = 0;
        foreach (var entry in ListEntries(directory.FullName, excludes, skipLinks: false))
        {
            if (entry is DirectoryInfo sub && sub.LinkTarget == null)
            {
                count += CountFiles(sub, excludes);
            }
            else
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsSame(FileInfo source, FileInfo destination, CompareMode mode)
    {
        if (source.Length != destination.Length)
        {
            return false;
        }

        if (mode == CompareMode.Hash)
        {
            return HashOf(source.FullName).AsSpan().SequenceEqual(HashOf(destination.FullName));
        }

        var difference = source.LastWriteTimeUtc - destination.LastWriteTimeUtc;
        return difference.Duration() <= DateTolerance;
    }

    private static byte[] HashOf(string path)
    {
        using var stream = File.OpenRead(path);
        return SHA256.HashData(stream);
    }

    private sealed class Builder(BackupSettings settings, HashSet<string> excludes)
    {
        private readonly List<PlannedAction> _conflictDeletes = new();
        private readonly List<PlannedAction> _creates = new();
        private readonly List<PlannedAction> _copies = new();
        private readonly List<PlannedAction> _orphanDeletes = new();
        private int _skipped;
        private int _filesToDelete;

        public void Create(string path)
        {
            _creates.Add(new PlannedAction(ActionKind.CreateDirectory, null, path, 0));
        }

        public void DeleteEntry(FileSystemInfo entry, bool conflict)
        {
            var list = conflict ? _conflictDeletes : _orphanDeletes;
            if (entry is DirectoryInfo directory && directory.LinkTarget == null)
            {
                _filesToDelete += CountFiles(directory, excludes);
                list.Add(new PlannedAction(ActionKind.DeleteDirectory, null, entry.FullName, 0));
            }
            else
            {
                _filesToDelete++;
                list.Add(new PlannedAction(ActionKind.DeleteFile, null, entry.FullName, 0));
            }
        }

        public void SyncDirectory(string sourceDir, string destDir)
        {
            var destEntries = ListEntries(destDir, excludes, skipLinks: false);
            var destByKey = new Dictionary<string, FileSystemInfo>(StringComparer.Ordinal);
            foreach (var entry in destEntries)
            {
                destByKey.TryAdd(Key(entry.Name), entry);
            }

            var matched = new HashSet<string>(StringComparer.Ordinal);

            foreach (var entry in ListEntries(sourceDir, excludes, skipLinks: true))
            {
                var key = Key(entry.Name);
                destByKey.TryGetValue(key, out var existing);
                if (existing != null)
                {
                    matched.Add(key);
                }

                if (entry is DirectoryInfo sourceSub)
                {
                    var target = existing?.FullName ?? Path.Combine(destDir, entry.Name);
                    var isRealDir = existing is DirectoryInfo && existing.LinkTarget == null;
                    if (existing != null && !isRealDir)
                    {
                        DeleteEntry(existing, conflict: true);
                    }

                    if (!isRealDir)
                    {
                        Create(target);
                    }

                    SyncDirectory(sourceSub.FullName, target);
                }
                else if (entry is FileInfo sourceFile)
                {
                    var target = existing?.FullName ?? Path.Combine(destDir, entry.Name);
                    if (existing is FileInfo destFile && destFile.LinkTarget == null)
                    {
                        if (IsSame(sourceFile, destFile, settings.CompareMode))
                        {
                            _skipped++;
                            continue;
                        }
                    }
                    else if (existing != null)
                    {
                        DeleteEntry(existing, conflict: true);
                    }

                    _copies.Add(new PlannedAction(ActionKind.CopyFile, sourceFile.FullName, target, sourceFile.Length));
                }
            }

            foreach (var entry in destEntries)
            {
                if (!matched.Contains(Key(entry.Name)))
                {
                    DeleteEntry(entry, conflict: false);
                }
            }
        }

        public BackupPlan Finish()
        {
            var total = CountFiles(new DirectoryInfo(settings.Destination), excludes);
            if (File.Exists(Path.Combine(settings.Destination, BackupLog.FileName)))
            {
                total--;
            }

            if (total > 0 && _filesToDelete * 100L > (long)settings.MaxDeletePercent * total)
            {
                throw new BackupSafetyException(
                    $"Refusing to delete {_filesToDelete} of {total} files in the destination (limit {settings.MaxDeletePercent}%).");
            }

            var plan = new BackupPlan { SkippedCount = _skipped, DestinationFileCount = total };
            plan.Actions.AddRange(_conflictDeletes);
            plan.Actions.AddRange(_creates);
            plan.Actions.AddRange(_copies);
            plan.Actions.AddRange(_orphanDeletes);
            return plan;
        }
    }
}
