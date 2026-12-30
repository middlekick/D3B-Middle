using Avalonia.Media;
using Avalonia.Media.Immutable;
using D3B.Bot.Archmonsters;
using D3B.Bot.Auctions;
using D3B.Bot.Crafting;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Groups;
using D3B.Bot.Harvesting;
using D3B.Bot.Quests;
using D3B.Bot.Settings;
using D3B.Bot.Transfers;
using D3B.Bot.TreasureHunts;
using D3B.Bot.Zaaps;

namespace D3B.App.Controls;

/// <summary>The icon and colour of an activity or of a section of its settings, the same wherever it shows (D695).</summary>
/// <remarks>One look per activity and per <see cref="SettingTopic"/>: My profiles, the home page and the editor's header and sections all ask it.</remarks>
internal static class Looks
{
    private static readonly IBrush _blue = new ImmutableSolidColorBrush(StudioColors.Behavior);
    private static readonly IBrush _teal = new ImmutableSolidColorBrush(StudioColors.Route);
    private static readonly IBrush _green = new ImmutableSolidColorBrush(StudioColors.Zone);
    private static readonly IBrush _red = new ImmutableSolidColorBrush(StudioColors.Error);
    private static readonly IBrush _pink = new ImmutableSolidColorBrush(Color.Parse("#F778BA"));
    private static readonly IBrush _gold = new ImmutableSolidColorBrush(StudioColors.Warning);
    private static readonly IBrush _purple = new ImmutableSolidColorBrush(StudioColors.Profile);
    private static readonly IBrush _violet = new ImmutableSolidColorBrush(Color.Parse("#A371F7"));
    private static readonly IBrush _coral = new ImmutableSolidColorBrush(Color.Parse("#F48771"));
    private static readonly IBrush _grey = new ImmutableSolidColorBrush(Color.Parse("#8B949E"));

    /// <summary>Gets the look of a folder of profiles.</summary>
    public static Look Folder { get; } = new("Nodes.Folder", _grey);

    /// <summary>Gets the look of an activity.</summary>
    /// <param name="activityId">The activity's id, or <see langword="null"/>.</param>
    /// <returns>Its icon and colour.</returns>
    public static Look OfActivity(string? activityId)
    {
        return activityId switch
        {
            HarvestingModule.ActivityId => new("Game.Harvest", _green),
            FightingModule.ActivityId => new("Game.Fight", _red),
            DungeonsModule.ActivityId => new("Game.Dungeon", _gold),
            QuestsModule.ActivityId => new("Game.Quest", _blue),
            OcreModule.ActivityId => new("Game.Capture", _purple),
            HuntsModule.ActivityId => new("Game.Hunt", _teal),
            AuctionsModule.ActivityId => new("Game.Sell", _coral),
            AuctionsModule.BuyActivityId => new("Game.Buy", _green),
            CraftingModule.ActivityId => new("Game.Craft", _gold),
            AuctionsModule.ScanActivityId => new("Game.Prices", _violet),
            TransfersModule.ActivityId => new("Game.Transfer", _grey),
            ZaapsModule.ActivityId => new("Game.Zaap", _violet),
            GroupsModule.ActivityId => new("Game.Follow", _grey),
            _ => new("Nodes.Template", _purple),
        };
    }

    /// <summary>Gets the look of a topic a section of settings is about.</summary>
    /// <param name="topic">The topic.</param>
    /// <returns>Its icon and colour.</returns>
    public static Look OfTopic(SettingTopic topic)
    {
        return topic switch
        {
            SettingTopic.Goal => new("Game.Goal", _blue),
            SettingTopic.Place => new("Game.Place", _teal),
            SettingTopic.Bank => new("Game.Bank", _green),
            SettingTopic.Care => new("Game.Care", _pink),
            SettingTopic.Fight => new("Game.Fight", _red),
            SettingTopic.Capture => new("Game.Capture", _purple),
            SettingTopic.Failure => new("Game.Failure", _coral),
            SettingTopic.Quantity => new("Game.Quantity", _blue),
            SettingTopic.Price => new("Game.Prices", _violet),
            SettingTopic.Options => new("Game.Options", _grey),
            _ => new("General.Settings", _grey),
        };
    }
}
