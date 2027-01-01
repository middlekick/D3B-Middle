using D3B.App.ViewModels.Assets;
using D3B.App.ViewModels.Studio;
using D3B.App.ViewModels.World;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Studio.Assets;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels;

/// <content>What the search box finds: the commands, the characters', the maps.</content>
internal sealed partial class MainViewModel
{
    private IEnumerable<SearchItem> SearchItems()
    {
        foreach (var asset in _host.Services?.GetService<AssetLibrary>()?.Assets ?? [])
        {
            var folder = asset.IsGiven ? _localizer["GivenAssets"] : Path.GetDirectoryName(asset.Path) is { Length: > 0 } directory ? directory.Replace(Path.DirectorySeparatorChar, '/') : _localizer["ProjectRoot"];

            yield return new SearchItem(SearchScope.Assets, "asset:" + asset.Id, asset.Title?.In(_localizer.Culture) ?? asset.Name, $"{_localizer["AssetKind" + asset.Kind]} · {folder}", AssetKinds.IconOf(asset.Kind), "", "", () => OpenAsset(asset.Id)) { Color = new Avalonia.Media.SolidColorBrush(AssetKinds.ColorOf(asset.Kind)) };
        }

        foreach (var bot in Characters.Online)
            yield return new SearchItem(SearchScope.Characters, "character:" + bot.Bot.Key, bot.Name, bot.Level, null, bot.Initials, "", () => ChooseAndOpen(bot.Bot.Key)) { Picture = bot.Head, Color = bot.PortraitColor };

        foreach (var line in Characters.Offline)
            yield return new SearchItem(SearchScope.Characters, "character:" + line.Key, line.Name, _localizer["Disconnected"], null, line.Initials, "", () => ChooseAndOpen(line.Key)) { Picture = line.Head, Color = line.PortraitColor };

        foreach (var held in GameFound())
            yield return held;

        foreach (var map in MapsFound())
            yield return map;

        foreach (var command in Commands())
            yield return command;

        foreach (var (key, section) in SettingsFound())
            yield return new SearchItem(SearchScope.Settings, "setting:" + key, _localizer[key], _localizer["Section" + section], "General.Settings", "", "", () => ShowSettings(section));
    }

    private IEnumerable<SearchItem> Commands()
    {
        SearchItem Command(string key, string keys, Action run)
        {
            return new SearchItem(SearchScope.Commands, "command:" + key, _localizer[key], "", null, "", keys, run);
        }

        yield return Command("CommandOpenPalette", _localizer["KeysCtrlShiftP"], ShowCommandPalette);
        yield return Command("CommandShowCharacters", "", () => Layout.Reveal(SideView.Characters));
        yield return Command("CommandGoToAssets", _localizer["KeysCtrlSpace"], GoToAssets);
        yield return Command("CommandShowWorld", "", () => Layout.Reveal(SideView.World));
        yield return Command("CommandShowHome", "", ShowHome);
        yield return Command("CommandShowProblems", "", () => Bottom.Show(BottomTab.Problems));
        yield return Command("CommandShowTrace", "", () => Bottom.Show(BottomTab.Trace));

        // The protocol is an advanced tool: offered only with them, as its tab (D513).
        if (Layout.AdvancedTools)
            yield return Command("CommandShowProtocol", "", () => Bottom.Show(BottomTab.Protocol));

        yield return Command("CommandNewProfile", "Ctrl N", NewProfile);
        yield return Command("CommandSaveAll", "Ctrl S", SaveAll);
        yield return Command("CommandUndo", "Ctrl Z", Undo);
        yield return Command("CommandRedo", "Ctrl Y", Redo);
        yield return Command("CommandToggleJournal", "Ctrl J", ToggleBottom);
        yield return Command("CommandShowSequencer", "", ShowSequencer);
        yield return Command("CommandShowStatistics", "", ShowStatistics);
        yield return Command("CommandShowWealth", "", ShowWealth);
        yield return Command("CommandShowQuests", "", ShowQuests);
        yield return Command("CommandShowArchmonsters", "", ShowArchmonsters);
        yield return Command("CommandShowDofus", "", ShowDofus);
        yield return Command("CommandShowBreeding", "", ShowBreeding);
        yield return Command("CommandShowPrices", "", ShowPrices);
        yield return Command("CommandShowProfiles", "", ShowProfiles);
        yield return Command("CommandShowTeams", "", ShowTeams);
        yield return Command("CommandShowPlanning", "", ShowPlanning);
        yield return Command("CommandShowJobs", "", ShowJobs);
        yield return Command("CommandShowSmithmagic", "", ShowSmithmagic);
        yield return Command("GoBack", "Alt ←", () => Editor.GoBackCommand.Execute(null));
        yield return Command("GoForward", "Alt →", () => Editor.GoForwardCommand.Execute(null));
        yield return Command("FullPage", "F11", Layout.ToggleFullPage);
        yield return Command("CommandToggleSide", "Ctrl B", () => Layout.Toggle(StudioPanel.Side));
        yield return Command("CommandToggleDetails", "Ctrl Alt B", () => Layout.Toggle(StudioPanel.Details));
        yield return Command("CommandToggleAdvancedTools", "", Layout.ToggleAdvancedTools);
        yield return Command("CommandDefaultLayout", "", Layout.Reset);
        yield return Command("CommandPlay", "F5", RunBlock.PlayOrPause);
        yield return Command("CommandPlayAll", "", RunBlock.PlayAll);
        yield return Command("CommandPauseAll", "", RunBlock.PauseAll);
        yield return Command("CommandStopAll", "", RunBlock.StopAll);
        yield return Command("CommandPause", "F6", RunBlock.Pause);
        yield return Command("CommandStop", _localizer["KeysShiftF5"], RunBlock.Stop);
        yield return Command("CommandSettings", "Ctrl ,", ShowSettings);
        yield return Command("CommandCloseTabs", "", Editor.CloseAll);
        yield return Command("CommandProjectFolder", "", OpenProjectFolder);
        yield return Command("CommandCheckUpdate", "", () => Updates.CheckCommand.Execute(null));

        foreach (var command in CharacterCommands())
            yield return command;
    }

    // What a character's tab and the right click do, by its name: play, pause and stop what its state allows; forget an
    // offline one's account, after a question (D540).
    private IEnumerable<SearchItem> CharacterCommands()
    {
        // Each shows the character's portrait, as its own result does.
        SearchItem Command(string key, CharacterKey character, (string Name, string Initials, Avalonia.Media.IImage? Head, Avalonia.Media.IBrush? Color) face, Action run)
        {
            return new SearchItem(SearchScope.Commands, $"command:{key}:{CharacterKeys.Text(character)}", _localizer.Format(key, face.Name), "", null, face.Initials, "", run) { Picture = face.Head, Color = face.Color };
        }

        foreach (var bot in Characters.Online)
        {
            var key = bot.Bot.Key;
            var face = (bot.Name, bot.Initials, bot.Head, (Avalonia.Media.IBrush?)bot.PortraitColor);
            var (state, canPlay, _) = RunBlockViewModel.Read(bot, _localizer);

            if (canPlay)
                yield return Command("CommandPlayCharacter", key, face, () => Drive(key, RunBlock.Play));

            if (state is RunState.Playing or RunState.PlayedByHand)
                yield return Command("CommandPauseCharacter", key, face, () => Drive(key, RunBlock.Pause));

            if (state is RunState.Playing or RunState.Paused or RunState.PlayedByHand)
                yield return Command("CommandStopCharacter", key, face, () => Drive(key, RunBlock.Stop));
        }

        foreach (var line in Characters.Offline)
            yield return Command("CommandForgetCharacter", line.Key, (line.Name, line.Initials, line.Head, line.PortraitColor), () => _characterAccounts.AskForget(line.Key));
    }

    // What the game holds, by its name in the language spoken: built once, and again as a price is learned (D820).
    private List<SearchItem> GameFound()
    {
        if (_host.Services is not { } services || services.GetService<GameTables>() is not { } tables || services.GetService<GameTexts>() is not { } texts)
            return [];

        var prices = services.GetService<PriceBook>();
        var said = (_localizer.Culture, prices?.Version);

        if (said != _heldSaid)
        {
            _heldSaid = said;
            _held = [.. GameItems(tables, texts, services.GetService<GameWorld>(), prices)];
        }

        return _held;
    }

    private IEnumerable<SearchItem> GameItems(GameTables tables, GameTexts texts, GameWorld? world, PriceBook? prices)
    {
        string? Name(int nameId)
        {
            return texts.TryGet(_localizer.GameLanguage, nameId, out var name) && name.Length > 0 ? name : null;
        }

        string Level(int level)
        {
            return _localizer.Format("QuestsLevel", level);
        }

        // An item without a price would open an empty list.
        foreach (var id in prices?.Prices.Keys ?? [])
        {
            if (tables.Items.TryGetItem(id, out var item) && Name(item.NameId) is { } name)
                yield return new SearchItem(SearchScope.Items, $"item:{id}", name, Level(item.Level), "Game.Prices", "", "", () => SeekPrice(name, false));
        }

        foreach (var quest in tables.Quests.Quests.ToArray())
        {
            if (Name(quest.NameId) is { } name)
                yield return new SearchItem(SearchScope.Quests, $"quest:{quest.Id}", name, Level(quest.Level), "Game.Quest", "", "", () => SeekQuest(name));
        }

        // Those the map knows a zone of; the others live in a dungeon or nowhere.
        var placed = world is null ? [] : world.Atlas.SubAreas.ToArray().SelectMany(subArea => world.Atlas.MonstersOf(subArea).ToArray()).ToHashSet();

        foreach (var id in placed)
        {
            if (tables.Monsters.TryGetMonster(id, out var monster) && Name(monster.NameId) is { } name)
                yield return new SearchItem(SearchScope.Monsters, $"monster:{id}", name, tables.Monsters.GradesOf(monster) is [var grade, ..] ? Level(grade.Level) : "", "Game.Fight", "", "", () => SeekMonster(id, name));
        }

        foreach (var dungeon in tables.Dungeons.Dungeons.ToArray())
        {
            if (Name(dungeon.NameId) is { } name)
                yield return new SearchItem(SearchScope.Dungeons, $"dungeon:{dungeon.Id}", name, Level(dungeon.OptimalLevel), "Game.Dungeon", "", "", () => SeekPrice(name, true));
        }

        foreach (var itemId in tables.Dofus.Sources.ToArray().Select(source => source.ItemId).Distinct())
        {
            if (tables.Items.TryGetItem(itemId, out var item) && Name(item.NameId) is { } name)
                yield return new SearchItem(SearchScope.Dofus, $"dofus:{itemId}", name, Level(item.Level), "Game.Dofus", "", "", () => SeekDofus(itemId));
        }
    }

    private void SeekPrice(string name, bool isPlace)
    {
        ShowPrices();
        Prices.Seek(name, isPlace);
    }

    private void SeekQuest(string name)
    {
        ShowQuests();
        Quests.Seek(name);
    }

    private void SeekMonster(int monsterId, string name)
    {
        ShowWorld();
        World.Seek(monsterId, name);
    }

    private void SeekDofus(int itemId)
    {
        ShowDofus();
        Dofus.Open(itemId);
    }

    private IEnumerable<SearchItem> MapsFound()
    {
        // The map shows in the tab of the character chosen, else of the first online, else of the first D3B knows (D334).
        if ((RunBlock.ChosenKey ?? Characters.Online.FirstOrDefault()?.Bot.Key ?? Characters.Offline.FirstOrDefault()?.Key) is not { } key)
            return [];

        var services = _host.Services;

        if (_maps.Count == 0 || !_localizer.Culture.Equals(_mapsCulture))
        {
            _mapsCulture = _localizer.Culture;
            _maps = [.. MapItems(services?.GetService<GameWorld>(), services?.GetService<GameTexts>())];
        }

        return _maps.Select(map => map with { Run = () => PreviewMap(map.Key, key) });
    }

    private IEnumerable<SearchItem> MapItems(GameWorld? world, GameTexts? texts)
    {
        if (world is null)
            yield break;

        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < world.Atlas.Positions.Length; i++)
        {
            var position = world.Atlas.Positions.Span[i];
            var area = world.Atlas.TryGetSubArea(position.SubAreaId, out var subArea) && texts is not null && texts.TryGet(_localizer.GameLanguage, subArea.NameId, out var name) ? name : _localizer.Format("SubArea", position.SubAreaId);
            var coordinates = _localizer.Format("Coordinates", position.X, position.Y);

            // Maps of one place and coordinates, as floors, are one result: the first.
            if (seen.Add(coordinates + area))
                yield return new SearchItem(SearchScope.Maps, "map:" + position.MapId, $"{coordinates} · {area}", "", "Toolwindows.Web", "", "", () => { });
        }
    }
}
