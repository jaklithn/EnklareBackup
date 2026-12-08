namespace EnklareBackup.Core;

public record ExecutionError(PlannedAction Action, string Message);

public static class BackupExecutor
{
    public static IReadOnlyList<ExecutionError> Execute(BackupPlan plan, IProgress<PlannedAction>? progress = null, CancellationToken cancellationToken = default)
    {
        var errors = new List<ExecutionError>();

        foreach (var action in plan.Actions)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                Apply(action);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(new ExecutionError(action, ex.Message));
            }

            progress?.Report(action);
        }

        return errors;
    }

    private static void Apply(PlannedAction action)
    {
        switch (action.Kind)
        {
            case ActionKind.CreateDirectory:
                Directory.CreateDirectory(action.DestinationPath);
                break;
            case ActionKind.CopyFile:
                CopyFile(action);
                break;
            case ActionKind.DeleteFile:
                File.Delete(action.DestinationPath);
                break;
            case ActionKind.DeleteDirectory:
                if (Directory.Exists(action.DestinationPath))
                {
                    Directory.Delete(action.DestinationPath, true);
                }
                break;
        }
    }

    private static void CopyFile(PlannedAction action)
    {
        var directory = Path.GetDirectoryName(action.DestinationPath)!;
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, "." + Path.GetFileName(action.DestinationPath) + ".ebtmp");

        try
        {
            File.Copy(action.SourcePath!, temp, true);
            File.SetLastWriteTimeUtc(temp, File.GetLastWriteTimeUtc(action.SourcePath!));
            File.Move(temp, action.DestinationPath, true);
        }
        catch
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }

            throw;
        }
    }
}
