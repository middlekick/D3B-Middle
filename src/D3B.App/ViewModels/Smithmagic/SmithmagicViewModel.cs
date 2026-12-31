using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Quests;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;
using D3B.Data;
using D3B.Data.Texts;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>The smithmagic tab: the lines of the equipments carried, their weight, and the runes to put, for good lines or to learn the job (D671).</summary>
internal sealed partial class SmithmagicViewModel : ObservableObject
{
    private const int Fair = 60;
    private const int Good = 80;
    private const int Perfect = 100;

    private readonly BotsViewModel _bots;

    // The lines left as they are, for the item shown.
    private readonly HashSet<int> _left = [];

    private GameTables? _tables;
    private SmithmagicNames? _names;
    private GameIcons? _icons;
    private PriceBook? _prices;
    private RuneBook? _runes;
    private CharacterKey? _chosen;
    private (CharacterKey Character, ImmutableSortedDictionary<int, InventoryItem> Inventory, ImmutableSortedDictionary<int, CharacterJob> Jobs, FrozenDictionary<int, long> Prices, CultureInfo Culture, bool IsTraining)? _shown;

    /// <summary>Gets the localizer.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the characters connected.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the character whose equipments show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets the equipments that take runes: the worst lines first, or the highest level the job knows to learn it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowsNothing))]
    public partial IReadOnlyList<SmithmagicItemViewModel> Items { get; private set; } = [];

    /// <summary>Gets the item whose lines show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelected))]
    public partial SmithmagicItemViewModel? Selected { get; private set; }

    /// <summary>Gets the item's lines.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SmithmagicLineViewModel> Lines { get; private set; } = [];

    /// <summary>Gets the runes to put, in order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SmithmagicStepViewModel> Steps { get; private set; } = [];

    /// <summary>Gets what the runes come to, or why there is none.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets what the item's lines weigh.</summary>
    [ObservableProperty]
    public partial string WeightText { get; private set; } = "";

    /// <summary>Gets or sets how far each line goes, from its least to its most, in percent.</summary>
    [ObservableProperty]
    public partial int Percent { get; set; } = Good;

    /// <summary>Gets whether the runes are for the job's experience, rather than for good lines.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBettering), nameof(IsLearning))]
    public partial bool IsTraining { get; private set; }

    /// <summary>Gets whether the tab says what to crush rather than what to put runes on (D690).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBettering), nameof(IsLearning), nameof(IsSmithing), nameof(ShowsNothing))]
    public partial bool IsCrushing { get; private set; }

    /// <summary>Gets the items worth crushing.</summary>
    public CrushViewModel Crush { get; }

    /// <summary>Gets whether the tab says which runes to put.</summary>
    public bool IsSmithing => !IsCrushing;

    /// <summary>Gets whether the tab says how to learn the job.</summary>
    public bool IsLearning => IsTraining && !IsCrushing;

    /// <summary>Gets whether the character carries nothing to put runes on.</summary>
    public bool ShowsNothing => IsEmpty && !IsCrushing;

    /// <summary>Gets whether a fair roll is aimed at.</summary>
    public bool IsFair => Percent is Fair;

    /// <summary>Gets whether a good roll is aimed at.</summary>
    public bool IsGood => Percent is Good;

    /// <summary>Gets whether the best roll is aimed at.</summary>
    public bool IsPerfect => Percent is Perfect;

    /// <summary>Gets whether the runes are for good lines.</summary>
    public bool IsBettering => !IsTraining && !IsCrushing;

    /// <summary>Gets whether a character is connected.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets whether an item shows.</summary>
    public bool HasSelected => Selected is not null;

    /// <summary>Gets whether no equipment carried takes runes.</summary>
    public bool IsEmpty => Items.Count is 0;

    /// <summary>Initializes a new instance of the <see cref="SmithmagicViewModel"/> class.</summary>
    /// <param name="localizer">The localizer.</param>
    /// <param name="bots">The bots, whose characters carry the equipments.</param>
    public SmithmagicViewModel(Localizer localizer, BotsViewModel bots)
    {
        Localizer = localizer;
        Crush = new CrushViewModel(localizer);
        _bots = bots;
    }

    /// <summary>Reads what changed since: the characters, what they carry, the prices.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _tables is null && services.GetService<GameTables>() is { } tables)
        {
            _tables = tables;
            _names = new SmithmagicNames(Localizer, tables, services.GetService<GameTexts>());
            _icons = GameIcons.Of(tables);
            _prices = services.GetService<PriceBook>();
            _runes = new RuneBook(tables);
        }

        ReadCharacters();

        Crush.Refresh(services, Character?.Bot);

        if (_tables is null || _runes is null)
            return;

        if (Character?.Bot is not { } bot)
        {
            _shown = null;
            Items = [];
            Show(null);
            return;
        }

        var state = bot.State;
        var shown = (bot.Key, state.Inventory, state.Jobs, (_prices?.For(state.ServerId) ?? PriceSheet.Empty).Prices, Localizer.Culture, IsTraining);

        if (_shown is { } before && before.Equals(shown))
            return;

        _shown = shown;
        ReadItems(_tables, _runes, state);
    }

    private void ReadCharacters()
    {
        var online = _bots.Items.Where(bot => bot.IsConnected).ToList();
        var character = online.FirstOrDefault(bot => bot.Bot.Key == _chosen) ?? online.FirstOrDefault(bot => bot.IsChosen) ?? online.FirstOrDefault();

        if (character == Character && online.SequenceEqual(Characters.Select(row => row.Bot)))
            return;

        Character = character;
        Characters.Clear();

        foreach (var bot in online)
            Characters.Add(new QuestCharacterViewModel(bot, bot == character, ShowCharacter));
    }

    private void ReadItems(GameTables tables, RuneBook runes, CharacterState state)
    {
        var rows = new List<(SmithmagicItemViewModel Row, double Quality, int Level, bool IsKnown)>();

        foreach (var stack in state.Inventory.Values)
        {
            if (!runes.Takes(stack) || !tables.Items.TryGetItem(stack.ItemId, out var item) || runes.JobOf(stack.ItemId) is not { } jobId || !tables.Jobs.TryGetJob(jobId, out var job))
                continue;

            var lines = runes.LinesOf(stack);

            if (lines.Count is 0)
                continue;

            var level = state.Jobs.GetValueOrDefault(jobId)?.Level ?? 0;
            var quality = RuneBook.QualityOf(lines);
            var detail = Localizer.Format("SmithmagicItemDetail", item.Level, _names!.Text(job.NameId, jobId), level);

            if (stack.IsWorn)
                detail += " · " + Localizer["SmithmagicWorn"];

            rows.Add((new SmithmagicItemViewModel(stack, _icons?.Item(stack.ItemId), _names.Item(stack.ItemId), detail, quality.ToString("P0", Localizer.Culture), 100 * quality, Show), quality, item.Level, item.Level <= level));
        }

        var uid = Selected?.Item.Uid;

        Items = IsTraining
            ? [.. rows.OrderByDescending(row => row.IsKnown).ThenByDescending(row => row.Level).Select(row => row.Row)]
            : [.. rows.OrderBy(row => row.Quality).Select(row => row.Row)];
        Show(Items.FirstOrDefault(row => row.Item.Uid == uid) ?? (Items.Count > 0 ? Items[0] : null));
    }

    private void Show(SmithmagicItemViewModel? row)
    {
        if (row?.Item.Uid != Selected?.Item.Uid)
            _left.Clear();

        foreach (var item in Items)
            item.IsSelected = item == row;

        Selected = row;

        if (row is null || _runes is null)
        {
            Lines = [];
            Steps = [];
            Summary = "";
            WeightText = "";
            return;
        }

        var culture = Localizer.Culture;
        var lines = _runes.LinesOf(row.Item);

        Lines =
        [
            .. lines.Select(line => new SmithmagicLineViewModel(
                line,
                _names!.Effect(line.EffectId),
                line.IsExotic ? Localizer["SmithmagicExotic"] : line.Min == line.Max ? line.Max.ToString("N0", culture) : Localizer.Format("SmithmagicRange", line.Min, line.Max),
                line.IsPenalty ? "" : line.Weight.ToString("0.#", culture),
                line.Goal(Percent),
                StateOf(line),
                !_left.Contains(line.EffectId),
                AimAt)),
        ];
        WeightText = Localizer.Format("SmithmagicWeight", lines.Sum(line => line.Weight).ToString("0.#", culture), lines.Where(line => !line.IsPenalty).Sum(line => line.Max * line.PointWeight).ToString("0.#", culture));
        Plan();
    }

    private void AimAt(SmithmagicLineViewModel line)
    {
        if (line.IsAimed)
            _left.Remove(line.Line.EffectId);
        else
            _left.Add(line.Line.EffectId);

        Plan();
    }

    private void Plan()
    {
        if (_runes is null || Selected is not { } row)
            return;

        var lines = _runes.LinesOf(row.Item);
        var prices = _prices?.Prices ?? FrozenDictionary<int, long>.Empty;

        if (IsTraining)
        {
            var rune = _runes.TrainingOf([.. lines.Where(line => !_left.Contains(line.EffectId))], prices);

            Steps = rune is { } best ? [Step(best, 1, prices, "")] : [];
            Summary = Localizer[rune is null ? "SmithmagicNoTraining" : "SmithmagicTraining"];
            return;
        }

        var plan = _runes.PlanOf(lines, Percent, _left);
        var known = plan.Where(step => prices.GetValueOrDefault(step.Rune.ItemId) > 0).ToList();

        Steps = [.. plan.Select((step, index) => Step(step.Rune, step.Count, prices, (index + 1).ToString(Localizer.Culture)))];
        Summary = plan.Count is 0
            ? Localizer["SmithmagicReached"]
            : Localizer.Format("SmithmagicPlan", plan.Sum(step => step.Count).ToString("N0", Localizer.Culture), known.Sum(step => step.Count * prices.GetValueOrDefault(step.Rune.ItemId)).ToString("N0", Localizer.Culture));
    }

    private SmithmagicStepViewModel Step(Rune rune, int count, FrozenDictionary<int, long> prices, string order)
    {
        var culture = Localizer.Culture;
        var price = prices.GetValueOrDefault(rune.ItemId);

        return new SmithmagicStepViewModel(
            _icons?.Item(rune.ItemId),
            $"{count.ToString("N0", culture)} × {_names!.Item(rune.ItemId)}",
            Localizer.Format("SmithmagicRune", rune.Points, _names!.Effect(rune.EffectId), rune.Weight.ToString("0.#", culture)),
            price > 0 ? Localizer.Format("PricesKamas", (price * count).ToString("N0", culture)) : "")
        {
            Order = order,
        };
    }

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Characters.Clear();
        Refresh(null);
    }

    // What a line needs, said rather than left to work out (D689).
    private string StateOf(JetLine line)
    {
        if (line.IsPenalty)
            return Localizer["SmithmagicStatePenalty"];

        if (line.IsExotic)
            return Localizer["SmithmagicExotic"];

        var missing = line.Goal(Percent) - line.Value;

        return line.Value >= line.Max ? Localizer["SmithmagicStateBest"]
            : missing <= 0 ? Localizer["SmithmagicStateReached"]
            : Localizer.Format("SmithmagicStateMissing", missing.ToString("N0", Localizer.Culture));
    }

    partial void OnPercentChanged(int value)
    {
        OnPropertyChanged(nameof(IsFair));
        OnPropertyChanged(nameof(IsGood));
        OnPropertyChanged(nameof(IsPerfect));
        Show(Selected);
    }

    [RelayCommand]
    private void Aim(int percent)
    {
        Percent = percent;
    }

    [RelayCommand]
    private void ShowCrushing()
    {
        IsCrushing = true;
        Crush.Refresh(null, Character?.Bot);
    }

    [RelayCommand]
    private void ShowTraining(bool training)
    {
        IsCrushing = false;
        IsTraining = training;
        Refresh(null);
    }
}
