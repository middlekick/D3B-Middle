using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.AppSettings;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Localization;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Accounts;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Statistics;

/// <summary>The defeats, and the dungeons' fights, each told with its facts apart from what may explain it (D804).</summary>
internal sealed partial class DefeatsViewModel : ObservableObject
{
    private const int MostShown = 50;

    // Two bots of one fight tell it within moments of each other.
    private static readonly TimeSpan _sameEnd = TimeSpan.FromMinutes(1);

    private readonly Localizer _localizer;
    private FightReports? _reports;
    private AccountBook? _accounts;
    private GameTables? _tables;
    private GameTexts? _texts;
    private GameTextFormatter? _says;
    private TimeProvider _time = TimeProvider.System;
    private CharacterKey? _character;
    private (DateTimeOffset From, DateTimeOffset To) _period;
    private (ImmutableDictionary<Guid, FightReport> Reports, CharacterKey? Character, DateTimeOffset From, DateTimeOffset To, bool IsDungeons, int Accounts, CultureInfo Culture)? _read;

    /// <summary>Gets the fights of the period, the last first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNone))]
    public partial IReadOnlyList<FightReportViewModel> Rows { get; private set; } = [];

    /// <summary>Gets a value indicating whether the dungeons' fights show, won or lost, in place of every defeat.</summary>
    [ObservableProperty]
    public partial bool IsDungeons { get; private set; }

    /// <summary>Gets how many fights there are, said when not all show.</summary>
    [ObservableProperty]
    public partial string More { get; private set; } = "";

    /// <summary>Gets a value indicating whether none is kept for the period.</summary>
    public bool HasNone => Rows.Count is 0;

    /// <summary>Initializes a new instance of the <see cref="DefeatsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public DefeatsViewModel(Localizer localizer)
    {
        _localizer = localizer;
    }

    /// <summary>Reads the fights of a character, or of all, over a period.</summary>
    /// <param name="character">The character, or null for all.</param>
    /// <param name="from">When the period begins.</param>
    /// <param name="to">When it ends.</param>
    public void Show(CharacterKey? character, DateTimeOffset from, DateTimeOffset to)
    {
        _character = character;
        _period = (from, to);
        Refresh(null);
    }

    /// <summary>Reads the fights again, when one came.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _reports is null)
        {
            _reports = services.GetService<FightReports>();
            _accounts = services.GetService<AccountBook>();
            _tables = services.GetService<GameTables>();
            _texts = services.GetService<GameTexts>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _says = new GameTextFormatter(_localizer, services.GetService<GameWorld>(), _texts, _tables);
        }

        if (_reports is null)
            return;

        var read = (_reports.All, _character, _period.From, _period.To, IsDungeons, _accounts?.Version ?? 0, _localizer.Culture);

        if (_read == read)
            return;

        _read = read;

        var fights = Once(_reports.All.Values
            .Where(report => (IsDungeons ? report.DungeonId is not null : report.IsLost) && (_character is null || report.Character == _character) && report.At >= _period.From && report.At < _period.To)
            .OrderByDescending(report => report.At));

        Rows = [.. fights.Take(MostShown).Select(Row)];
        More = fights.Count > MostShown ? _localizer.Format("DefeatsMore", MostShown, fights.Count) : "";
    }

    private static List<FightReport> Once(IEnumerable<FightReport> reports)
    {
        var kept = new List<FightReport>();

        foreach (var report in reports)
        {
            if (report.FightId is null || !kept.Exists(known => known.FightId == report.FightId && known.MapId == report.MapId && (known.At - report.At).Duration() < _sameEnd))
                kept.Add(report);
        }

        return kept;
    }

    private FightReportViewModel Row(FightReport report)
    {
        var won = report.DungeonId is null ? [] : Once(_reports!.All.Values.Where(other => other.DungeonId == report.DungeonId && other.Character == report.Character && other.MapId == report.MapId && !other.IsLost));
        var place = report.DungeonId is { } id && _tables is { } tables && tables.Dungeons.TryGetDungeon(id, out var dungeon)
            ? _says!.Name(new GameTextValue(GameTextKind.Named, dungeon.NameId))
            : report.MapId is { } map ? _says!.Name(new GameTextValue(GameTextKind.Map, map)) : _localizer["DefeatsNowhere"];

        return new FightReportViewModel(
            Joined(place, NameOf(report, report.Character.CharacterId)),
            Joined(
                TimeZoneInfo.ConvertTime(report.At, _time.LocalTimeZone).ToString("g", _localizer.Culture),
                _localizer.Format(report.IsLost ? "DefeatsLost" : "DefeatsWon", report.Rounds),
                report.Lasted is { } lasted ? $"{(int)lasted.TotalMinutes}:{lasted.Seconds:00}" : ""),
            [.. FactsOf(report, won)],
            [.. DefeatGuesses.Of(report, won).Select(guess => Guess(guess, report))],
            report.IsLost);
    }

    private IEnumerable<string> FactsOf(FightReport report, List<FightReport> won)
    {
        var whole = DefeatGuesses.WholeLife(report);

        if (!report.IsPlayed)
            yield return _localizer["DefeatsByHand"];

        if (report.LifeAtStart is { } began && whole > 0)
            yield return _localizer.Format("DefeatsBegan", Number(began), Number(whole));

        yield return DefeatGuesses.WorstRound(report) is { } worst
            ? _localizer.Format("DefeatsTaken", Number(report.Taken), Number(worst.Loss), worst.Round)
            : _localizer["DefeatsTakenNone"];

        if (DefeatGuesses.Strikers(report) is { Count: > 0 } strikers)
            yield return _localizer.Format("DefeatsStrikers", string.Join(", ", strikers.Take(3).Select(striker => $"{Striker(striker.Monster)} {Number(striker.Loss)}")));

        foreach (var ally in report.Allies.Where(ally => ally.DiedOn is not null).OrderBy(ally => ally.DiedOn))
        {
            yield return ally.KilledBy is { } killer
                ? _localizer.Format("DefeatsDeathBy", NameOf(report, ally.FighterId, ally.MonsterId), ally.DiedOn!, Monster(killer))
                : _localizer.Format("DefeatsDeath", NameOf(report, ally.FighterId, ally.MonsterId), ally.DiedOn!);
        }

        if (report.Foes.Where(foe => foe.IsAlive).ToList() is { Count: > 0 } standing)
            yield return _localizer.Format("DefeatsStanding", standing.Count, report.Foes.Length, string.Join(", ", standing.Select(foe => $"{Striker(foe.MonsterId)} {Number(foe.Life)}/{Number(foe.MaxLife)}")));
        else if (report.IsLost)
            yield return _localizer["DefeatsNoneStanding"];

        if (report.Waiting.Count > 0)
            yield return _localizer.Format("DefeatsWaiting", string.Join(", ", report.Waiting.Select(spell => $"{SpellChoices.NameOf(spell.Key, _tables, _texts, _localizer)} ({spell.Value})")));

        if (report.IsLost && won.Count > 0)
            yield return _localizer.Format("DefeatsUsually", won.Count, won.Average(fight => fight.Rounds).ToString("0.#", _localizer.Culture), Number((long)won.Average(fight => fight.Taken)));
    }

    private string Guess(DefeatGuess guess, FightReport report)
    {
        return guess switch
        {
            DefeatGuess.Burst => _localizer.Format("DefeatGuessBurst", DefeatGuesses.WorstRound(report)!.Value.Round),
            DefeatGuess.OneStriker => _localizer.Format("DefeatGuessOneStriker", Striker(DefeatGuesses.Strikers(report)[0].Monster)),
            _ => _localizer[$"DefeatGuess{guess}"],
        };
    }

    private string NameOf(FightReport report, long fighter, int? monster = null)
    {
        return monster is { } companion ? Monster(companion)
            : _accounts?.Characters.FirstOrDefault(character => character.Id == fighter)?.Name is { } name ? name
            : _localizer[fighter == report.Character.CharacterId ? "DefeatsCharacter" : "DefeatsAlly"];
    }

    private string Striker(int? monster)
    {
        return monster is { } id ? Monster(id) : _localizer["DefeatsOther"];
    }

    private string Monster(int id)
    {
        return _tables is { } tables && tables.Monsters.TryGetMonster(id, out var monster) ? _says!.Name(new GameTextValue(GameTextKind.Named, monster.NameId)) : _localizer["DefeatsOther"];
    }

    private string Number(long number)
    {
        return number.ToString("N0", _localizer.Culture);
    }

    private static string Joined(params IEnumerable<string> parts)
    {
        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    [RelayCommand]
    private void ShowDefeats()
    {
        IsDungeons = false;
        Refresh(null);
    }

    [RelayCommand]
    private void ShowDungeons()
    {
        IsDungeons = true;
        Refresh(null);
    }
}
