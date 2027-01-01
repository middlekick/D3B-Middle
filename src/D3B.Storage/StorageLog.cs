using D3B.Storage.Backups;
using D3B.Studio.Behaviors;
using Microsoft.Extensions.Logging;

namespace D3B.Storage;

/// <summary>The storage's log messages.</summary>
internal static partial class StorageLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Opened the database {Path}: {Accounts} accounts, {Characters} characters, {Graphics} graphics learned, {Regrowths} resources' growing back, {Sightings} maps' resources, {Placements} fights' placements, {Npcs} NPCs, {Questions} NPC questions, {Outcomes} NPC outcomes, {Runs} runs, {Variables} variables, {Banks} banks")]
    public static partial void Opened(ILogger logger, string path, int accounts, int characters, int graphics, int regrowths, int sightings, int placements, int npcs, int questions, int outcomes, int runs, int variables, int banks);

    [LoggerMessage(Level = LogLevel.Information, Message = "Copied the database {Path} to {Copy} before it drops its profiles, presets and runs (D304)")]
    public static partial void CopiedBeforeStudio(ILogger logger, string path, string copy);

    [LoggerMessage(Level = LogLevel.Information, Message = "Backed the database, the project and the settings up to {Path}: {Bytes} bytes")]
    public static partial void BackedUp(ILogger logger, string path, long bytes);

    [LoggerMessage(Level = LogLevel.Error, Message = "The {Kind} backup could not be made or copied: {Failure}")]
    public static partial void NotBackedUp(ILogger logger, BackupKind kind, string failure);

    [LoggerMessage(Level = LogLevel.Error, Message = "What the relay saw of an account could not be recorded")]
    public static partial void RecordFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "What the bots learned of the maps' graphics could not be recorded")]
    public static partial void GraphicsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "How long the resources take to grow back could not be recorded")]
    public static partial void RegrowthsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "What the bots saw each map hold could not be recorded")]
    public static partial void SightingsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The fights' maps and placement cells could not be recorded")]
    public static partial void PlacementsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The NPCs the bots saw and what they learned of their dialogs could not be recorded")]
    public static partial void NpcsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The activities' runs could not be recorded for the statistics")]
    public static partial void RunsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The variables the characters keep could not be recorded")]
    public static partial void VariablesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "What the bots read of the accounts' banks could not be recorded")]
    public static partial void BanksFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "What the characters own could not be recorded")]
    public static partial void StocksFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The items' average prices could not be recorded")]
    public static partial void PricesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "An account's mounts could not be recorded")]
    public static partial void MountsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The rules on the stocks could not be kept")]
    public static partial void RulesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "What happened could not be kept")]
    public static partial void EventsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "An item crushed could not be recorded")]
    public static partial void CrushesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "A rune put on an item could not be recorded")]
    public static partial void RunesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "A craft could not be recorded")]
    public static partial void CraftsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "A fight's report could not be recorded")]
    public static partial void FightsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The tries at the dungeons could not be recorded")]
    public static partial void DungeonPassesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Where the archmonsters were seen could not be recorded")]
    public static partial void ArchmonstersFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Where the treasure hunts' clues were found could not be recorded")]
    public static partial void CluesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "What was learned of the quests could not be recorded")]
    public static partial void QuestsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: started profile {Profile} on its connection")]
    public static partial void StartedOnConnection(ILogger logger, long character, string profile);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: profile {Profile} did not start on its connection, {Failure} {Error}")]
    public static partial void NotStartedOnConnection(ILogger logger, long character, string profile, ProfileStartFailure? failure, string? error);
}
