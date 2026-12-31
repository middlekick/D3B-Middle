using D3B.Data.Tests;
using D3B.Network.Captures;

namespace D3B.Network.Tests.Captures;

public sealed class KeptCapturesTests
{
    [Fact]
    public void TheLatestCapturesAreKeptFromTheRetentionEvenOneStillWritten()
    {
        using var directory = new TemporaryDirectory();
        var folder = directory.Combine("game");

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "old.d3bcap"), "old");
        File.SetLastWriteTimeUtc(Path.Combine(folder, "old.d3bcap"), DateTime.UtcNow.AddDays(-3));

        using var writing = new FileStream(Path.Combine(folder, "new.d3bcap"), FileMode.Create, FileAccess.Write, FileShare.Read);

        writing.Write("new"u8);
        writing.Flush();

        Assert.Equal(1, KeptCaptures.Keep(folder, DateTimeOffset.UtcNow.AddDays(-1)));
        writing.Dispose();

        // Everything is past keeping: what was kept stays.
        new CaptureRetention { MaxAge = TimeSpan.Zero }.Sweep(folder, TimeProvider.System);

        Assert.Empty(Directory.EnumerateFiles(folder));
        Assert.Equal("new", File.ReadAllText(Path.Combine(folder, KeptCaptures.FolderName, "new.d3bcap")));
    }
}
