namespace EnklareBackup.Core;

public record FolderSizeResult(long Bytes, int Files);

public static class FolderSize
{
    public static FolderSizeResult Calculate(string path, IEnumerable<string> excludes, CancellationToken cancellationToken = default)
    {
        var excluded = new HashSet<string>(excludes, StringComparer.OrdinalIgnoreCase);
        long bytes = 0;
        var files = 0;
        Walk(new DirectoryInfo(path), excluded, cancellationToken, ref bytes, ref files);
        return new FolderSizeResult(bytes, files);
    }

    private static void Walk(DirectoryInfo directory, HashSet<string> excluded, CancellationToken cancellationToken, ref long bytes, ref int files)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IEnumerable<FileSystemInfo> entries;
        try
        {
            entries = directory.EnumerateFileSystemInfos().ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var entry in entries)
        {
            if (excluded.Contains(entry.Name) || entry.LinkTarget != null)
            {
                continue;
            }

            if (entry is DirectoryInfo sub)
            {
                Walk(sub, excluded, cancellationToken, ref bytes, ref files);
            }
            else if (entry is FileInfo file)
            {
                bytes += file.Length;
                files++;
            }
        }
    }
}
