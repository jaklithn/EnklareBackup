using EnklareBackup.Core;

namespace EnklareBackup.Tests;

public class FolderSizeTests
{
    [Fact]
    public void Sums_file_sizes_recursively()
    {
        using var temp = new TempDir();
        temp.File("Docs/a.txt", "12345");
        temp.File("Docs/sub/b.txt", "123");

        var result = FolderSize.Calculate(Path.Combine(temp.Path, "Docs"), Array.Empty<string>());

        Assert.Equal(8, result.Bytes);
        Assert.Equal(2, result.Files);
    }

    [Fact]
    public void Excluded_names_are_not_counted()
    {
        using var temp = new TempDir();
        temp.File("Docs/a.txt", "12345");
        temp.File("Docs/node_modules/x.js", "1234567890");
        temp.File("Docs/.DS_Store", "zzzz");

        var result = FolderSize.Calculate(Path.Combine(temp.Path, "Docs"), new[] { "node_modules", ".DS_Store" });

        Assert.Equal(5, result.Bytes);
        Assert.Equal(1, result.Files);
    }

    [Fact]
    public void Symlinks_are_not_followed()
    {
        using var temp = new TempDir();
        temp.File("Docs/a.txt", "12345");
        temp.File("Other/big.txt", "1234567890");
        File.CreateSymbolicLink(Path.Combine(temp.Path, "Docs", "link"), Path.Combine(temp.Path, "Other"));

        var result = FolderSize.Calculate(Path.Combine(temp.Path, "Docs"), Array.Empty<string>());

        Assert.Equal(5, result.Bytes);
    }

    [Fact]
    public void Cancellation_throws()
    {
        using var temp = new TempDir();
        temp.File("Docs/a.txt");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => FolderSize.Calculate(Path.Combine(temp.Path, "Docs"), Array.Empty<string>(), cts.Token));
    }
}
