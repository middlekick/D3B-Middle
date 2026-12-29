using D3B.Data.TreasureHunts;
using D3B.Scripts.Unity;

namespace D3B.Scripts.Extract;

/// <summary>Reads the clues a treasure hunt asks for, by name alone: the client does not say which maps show them (D658).</summary>
internal static class CluesExtractor
{
    private const string TableName = "pointsofinterest";

    public static IReadOnlyList<string> Inputs(ClientInstall client)
    {
        return [UnityDataTable.PathOf(client, TableName)];
    }

    public static ClueCatalog Read(ClientInstall client, IReadOnlySet<int> held)
    {
        var clues = UnityDataTable.ReadById(client, TableName)
            .Select(record => new Clue(record.Int32("id"), record.Int32("nameId")))
            .OrderBy(clue => clue.Id)
            .ToArray();

        if (clues.Length is 0)
            throw new InvalidDataException("The client's table of points of interest is empty.");

        if (Array.Find(clues, clue => !held.Contains(clue.NameId)) is { Id: > 0 } unnamed)
            throw new InvalidDataException($"Point of interest {unnamed.Id} names text {unnamed.NameId}, which a language lacks.");

        Console.WriteLine($"Clues: {clues.Length:N0}");

        return new ClueCatalog(clues);
    }
}
