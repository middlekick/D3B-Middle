using System.IO.Compression;
using System.Text.Json.Nodes;
using D3B.Studio.Assets;

namespace D3B.Studio.Tests.Assets;

/// <summary>An asset's versions, and several assets in one file (D821, D822).</summary>
public sealed class AssetSharingTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("d3b-sharing").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private async Task<AssetLibrary> LibraryAsync(string name)
    {
        var library = new AssetLibrary(new StudioSettings { Path = Path.Combine(_root, name) });

        await library.LoadAsync([], Token);

        return library;
    }

    private static ProfileAsset Profile(string id, string name, string uses, string said = "")
    {
        var values = new ProfileAsset { Id = id, Name = name, Behavior = uses }.Values.SetItem("note", JsonValue.Create(said));

        return new ProfileAsset { Id = id, Name = name, Behavior = uses, Values = values };
    }

    [Fact]
    public async Task EachSavingKeepsWhatWasBeforeAndGivesItBack()
    {
        using var library = await LibraryAsync("mine");

        await library.SaveAsync(Profile("p1", "Farm", "d3b.harvest", "one"), Token);
        Assert.Empty(library.VersionsOf("p1"));
        await library.SaveAsync(Profile("p1", "Farm", "d3b.harvest", "one"), Token);
        Assert.Empty(library.VersionsOf("p1"));
        await library.SaveAsync(Profile("p1", "Farm", "d3b.harvest", "two"), Token);
        await library.SaveAsync(Profile("p1", "Renamed", "d3b.harvest", "three"), Token);

        var versions = library.VersionsOf("p1");

        Assert.Equal(2, versions.Count);

        var back = Assert.IsType<ProfileAsset>(await library.RestoreAsync("p1", versions[^1], Token));

        Assert.Equal(("Renamed", "one"), (back.Name, back.Values["note"]!.GetValue<string>()));
        Assert.Equal(3, library.VersionsOf("p1").Count);

        // The versions are beside the project: it reads none of them as an asset.
        await library.ReloadAsync(Token);
        Assert.Single(library.Assets);
    }

    [Fact]
    public async Task AFileOfSeveralAssetsTellsNoCharacterAndComesInOnce()
    {
        using var mine = await LibraryAsync("mine");
        using var friend = await LibraryAsync("friend");
        var file = Path.Combine(_root, "all" + AssetLibrary.BundleExtension);

        await mine.SaveAsync(Profile("p1", "Farm Zorglub", "d3b.harvest", "Given to Zorglub at the bank"), Token);
        await mine.SaveAsync(Profile("p2", "Uses it", "p1", "p3"), Token);
        await mine.SaveAsync(Profile("p3", "Named by a value", "d3b.harvest"), Token);
        Assert.Equal(3, await mine.ExportAsync(["p2"], file, ["Zorglub"], Token));

        await using (var bundle = await ZipFile.OpenReadAsync(file, Token))
        {
            foreach (var entry in bundle.Entries)
            {
                using var reader = new StreamReader(await entry.OpenAsync(Token));

                Assert.DoesNotContain("Zorglub", entry.Name + await reader.ReadToEndAsync(Token), StringComparison.OrdinalIgnoreCase);
            }
        }

        Assert.Equal(3, (await friend.ImportBundleAsync(file, "From a friend", Token)).Count);
        Assert.Equal("p1", friend.Find<ProfileAsset>("p2")!.Behavior);
        Assert.Empty(await friend.ImportBundleAsync(file, "", Token));

        // Changed since, the same asset comes beside, and the one that uses it follows its copy.
        await friend.SaveAsync(Profile("p1", "Farm", "d3b.harvest", "my own"), Token);
        await friend.SaveAsync(Profile("p2", "Uses it", "p1", "mine too"), Token);

        var again = await friend.ImportBundleAsync(file, "", Token);

        Assert.Equal(5, friend.Assets.Count);
        Assert.Equal(again.Single(asset => asset.Name == "Farm 2").Id, Assert.IsType<ProfileAsset>(again.Single(asset => asset.Name == "Uses it 2")).Behavior);
        Assert.Equal("my own", friend.Find<ProfileAsset>("p1")!.Values["note"]!.GetValue<string>());

        await File.WriteAllTextAsync(file, "no archive", Token);
        await Assert.ThrowsAsync<AssetFormatException>(() => friend.ImportBundleAsync(file, "", Token));
    }
}
