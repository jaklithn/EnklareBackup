namespace EnklareBackup.Core;

public enum ActionKind
{
    CopyFile,
    CreateDirectory,
    DeleteFile,
    DeleteDirectory
}

public record PlannedAction(ActionKind Kind, string? SourcePath, string DestinationPath, long Size);

public class BackupPlan
{
    public List<PlannedAction> Actions { get; } = new();

    public int SkippedCount { get; set; }

    public int DestinationFileCount { get; set; }

    public IEnumerable<PlannedAction> Copies => Actions.Where(a => a.Kind == ActionKind.CopyFile);

    public IEnumerable<PlannedAction> Deletes => Actions.Where(a => a.Kind is ActionKind.DeleteFile or ActionKind.DeleteDirectory);
}

public class BackupSafetyException : Exception
{
    public BackupSafetyException(string message) : base(message)
    {
    }
}
