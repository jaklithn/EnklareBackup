namespace EnklareBackup.Core;

public enum CompareMode
{
    SizeAndDate,
    Hash
}

public class BackupSettings
{
    public string Destination { get; set; } = "";

    public List<string> Sources { get; set; } = new();

    public List<string> Excludes { get; set; } = new() { ".DS_Store", ".Trash", ".Spotlight-V100", ".fseventsd" };

    public CompareMode CompareMode { get; set; } = CompareMode.SizeAndDate;

    public int MaxDeletePercent { get; set; } = 20;
}
