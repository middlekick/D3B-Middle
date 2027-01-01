using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.ViewModels.Statistics;
using D3B.Bot.Crafting;
using D3B.Bot.Stocks;
using D3B.Data.Jobs;
using D3B.Studio.Assets;
using D3B.Studio.Targets;

namespace D3B.App.ViewModels.Targets;

/// <content>The form a result is asked with (D824).</content>
internal sealed partial class TargetsViewModel
{
    private const int MostMatches = 8;
    private const int MostAmount = 2_000_000_000;

    private int _itemId;
    private object? _formCulture;

    /// <summary>Gets whether a result is being asked for.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSheet), nameof(IsEmpty))]
    public partial bool IsMaking { get; private set; }

    /// <summary>Gets what a result may be.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsOptionViewModel> Kinds { get; private set; } = [];

    /// <summary>Gets or sets what the result is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsItemKind), nameof(IsJobKind), nameof(CanShare), nameof(MostWanted))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial StatisticsOptionViewModel? Kind { get; set; }

    /// <summary>Gets the character's professions.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsOptionViewModel> JobChoices { get; private set; } = [];

    /// <summary>Gets or sets the profession.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial StatisticsOptionViewModel? JobChoice { get; set; }

    /// <summary>Gets or sets what the item's name holds.</summary>
    [ObservableProperty]
    public partial string ItemQuery { get; set; } = "";

    /// <summary>Gets the items whose name holds it.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TargetMatchViewModel> Matches { get; private set; } = [];

    /// <summary>Gets or sets how many, or which level.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial decimal? Wanted { get; set; } = 500;

    /// <summary>Gets or sets whether the bot may neither sell nor use the amount asked for.</summary>
    [ObservableProperty]
    public partial bool IsKept { get; set; } = true;

    /// <summary>Gets the other characters of the server, connected, that may take a part.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanShare))]
    public partial IReadOnlyList<TargetSharerViewModel> Sharers { get; private set; } = [];

    /// <summary>Gets whether the result may be shared: a number of things, and another character to take a part.</summary>
    public bool CanShare => Sharers.Count > 0 && KindOf is TargetKind.Stock or TargetKind.Item or TargetKind.Kamas;

    /// <summary>Gets whether the result counts an item.</summary>
    public bool IsItemKind => KindOf is TargetKind.Stock or TargetKind.Item;

    /// <summary>Gets whether the result is a profession's level.</summary>
    public bool IsJobKind => KindOf is TargetKind.Job;

    /// <summary>Gets the most that may be asked for.</summary>
    public decimal MostWanted => KindOf is TargetKind.Level or TargetKind.Job ? JobLearning.HighestLevel : MostAmount;

    private TargetKind KindOf => Enum.TryParse<TargetKind>(Kind?.Key, out var kind) ? kind : TargetKind.Stock;

    partial void OnKindChanged(StatisticsOptionViewModel? value)
    {
        Wanted = KindOf switch
        {
            TargetKind.Kamas => 1_000_000,
            TargetKind.Level => Math.Min(JobLearning.HighestLevel, (State?.Level ?? 0) + 1),
            TargetKind.Job => JobLearning.HighestLevel,
            _ => 500,
        };
        IsKept = KindOf is TargetKind.Stock;
    }

    partial void OnItemQueryChanged(string value)
    {
        var query = value.Trim();

        if (_itemId is not 0 && _names?.ItemName(_itemId) == query)
            return;

        _itemId = 0;
        CreateCommand.NotifyCanExecuteChanged();

        if (query.Length < 2 || _tables is null || _names is null)
        {
            Matches = [];

            return;
        }

        var compare = Culture.CompareInfo;

        // The shortest names first: the item typed whole comes before those it is a part of.
        Matches =
        [
            .. _tables.Items.Items.ToArray().Select(item => (item.Id, Name: _names.ItemName(item.Id)))
                .Where(item => compare.IndexOf(item.Name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                .OrderBy(item => item.Name.Length).ThenBy(item => item.Name, StringComparer.Ordinal).DistinctBy(item => item.Name).Take(MostMatches)
                .Select(item => new TargetMatchViewModel(item.Name, _icons?.Item(item.Id), new RelayCommand(() => ChooseItem(item.Id, item.Name)))),
        ];
    }

    private void ChooseItem(int itemId, string name)
    {
        _itemId = itemId;
        ItemQuery = name;
        Matches = [];
        CreateCommand.NotifyCanExecuteChanged();
    }

    private void ReadMaking()
    {
        if (!Culture.Equals(_formCulture))
        {
            var kind = Kind?.Key ?? nameof(TargetKind.Stock);
            var (wanted, isKept) = (Wanted, IsKept);

            _formCulture = Culture;
            Kinds = [.. Enum.GetValues<TargetKind>().Select(each => new StatisticsOptionViewModel($"{each}", Localizer[$"TargetKind{each}"]))];
            Kind = Kinds.First(each => each.Key == kind);
            (Wanted, IsKept) = (wanted, isKept);
        }

        var worked = _tables!.Jobs.Skills.ToArray().Select(skill => skill.JobId).ToHashSet();
        var jobs = (State?.Jobs.Values ?? []).Where(job => job.JobId is not Job.Base && job.Level is > 0 and < JobLearning.HighestLevel && worked.Contains(job.JobId))
            .Select(job => new StatisticsOptionViewModel(job.JobId.ToString(CultureInfo.InvariantCulture), (_tables.Jobs.TryGetJob(job.JobId, out var named) ? _names!.Name(named.NameId, named.Id) : $"#{job.JobId}") + " · " + Localizer.Format("QuestsLevel", job.Level)))
            .OrderBy(job => job.Name, StringComparer.Create(Culture, true)).ToList();

        if (!jobs.SequenceEqual(JobChoices))
        {
            var chosen = JobChoice?.Key;

            JobChoices = jobs;
            JobChoice = jobs.Find(job => job.Key == chosen) ?? (jobs.Count > 0 ? jobs[0] : null);
        }

        CreateCommand.NotifyCanExecuteChanged();
    }

    // Another account's, for the characters of one have the same bank: it would count twice.
    private void ReadSharers()
    {
        var state = State;
        var others = state is null ? [] : _bots.Items.Where(bot => bot.IsConnected && bot.Bot.State.ServerId == state.ServerId && bot.Bot.Key.AccountId != state.Key.AccountId).ToList();

        if (!others.SequenceEqual(Sharers.Select(sharer => sharer.Bot)))
            Sharers = [.. others.Select(bot => Sharers.FirstOrDefault(sharer => sharer.Bot == bot) ?? new TargetSharerViewModel(bot))];
    }

    /// <summary>Names a result.</summary>
    /// <param name="target">The result.</param>
    /// <returns>Its name, as its session is called.</returns>
    public string Describe(Target target)
    {
        return Localizer.Format($"TargetName{target.Kind}", Number(target.Amount), target.IsItem || target.Kind is TargetKind.Job ? ThingOf(target) : "");
    }

    /// <summary>Shows a result of the character, asked for now if it was not yet.</summary>
    /// <param name="target">The result.</param>
    public void Open(Target target)
    {
        if (_character is not { } character || State is not { } state)
            return;

        var known = (_preferences?.Targets ?? []).FirstOrDefault(choice => choice.Character == character.Bot.Key.ToId() && choice.Group is null && choice.Target.Kind == target.Kind && choice.Target.ThingId == target.ThingId && choice.Target.Amount == target.Amount);

        if (known is null)
        {
            var asked = target with { Id = AssetLibrary.NewId() };

            known = new TargetChoice(character.Bot.Key.ToId(), character.Name, state.ServerId, Describe(asked), OffersFor(asked) is [var advised, ..] ? Set(asked, advised) : asked);
            _preferences?.RememberTargets([.. _preferences.Targets, known]);
        }

        (IsMaking, _chosen, _shown) = (false, known.Target.Id, null);
        Refresh(null, character);
    }

    /// <summary>Opens the form.</summary>
    [RelayCommand]
    private void Make()
    {
        IsMaking = true;

        foreach (var row in Rows)
            row.IsSelected = false;
    }

    /// <summary>Closes the form, nothing asked for.</summary>
    [RelayCommand]
    private void Cancel()
    {
        IsMaking = false;
        _shown = null;
        Refresh(null, _character);
    }

    private bool CanCreate()
    {
        return State is not null && Wanted is >= 1 && Wanted <= MostWanted && (!IsItemKind || _itemId is not 0) && (!IsJobKind || JobChoice is not null);
    }

    /// <summary>Asks for the result, set to the way advised.</summary>
    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        if (_character is not { } character || State is not { } state)
            return;

        var thing = IsItemKind ? _itemId : IsJobKind ? int.Parse(JobChoice!.Key!, CultureInfo.InvariantCulture) : 0;
        var wanted = (int)Wanted!.Value;
        var all = new[] { character }.Concat(CanShare ? Sharers.Where(sharer => sharer.IsIn).Select(sharer => sharer.Bot) : []).Take(wanted).ToList();
        var group = all.Count > 1 ? AssetLibrary.NewId() : null;
        var kind = KindOf;
        var made = new List<TargetChoice>();

        // Equal parts, the first ones taking what does not divide.
        foreach (var (index, bot) in all.Index())
        {
            var target = new Target(AssetLibrary.NewId(), kind, thing, (wanted / all.Count) + (index < wanted % all.Count ? 1 : 0));

            made.Add(new TargetChoice(bot.Bot.Key.ToId(), bot.Name, state.ServerId, Describe(target), target) { Group = group });
        }

        if (OffersFor(made[0].Target) is [var advised, ..])
            made[0] = made[0] with { Target = Set(made[0].Target, advised) };

        // One rule for the server, which counts every character's: a rule the owner made for the item stays as it is.
        if (IsItemKind && IsKept && _rules is not null && _guard?.Rules.Any(rule => rule.Kind is StockRuleKind.Keep && rule.ItemId == thing && rule.ServerId == state.ServerId) is false)
            made[0] = made[0] with { HasRule = await _rules.AddAsync(new StockRule(StockRuleKind.Keep, thing, 0, state.ServerId, 0, wanted, StockUse.Other, null, character.Bot.Time.GetUtcNow())) };

        _preferences?.RememberTargets([.. _preferences.Targets, .. made]);

        foreach (var sharer in Sharers)
            sharer.IsIn = false;

        (ItemQuery, IsMaking, _chosen, _shown) = ("", false, made[0].Target.Id, null);
        Refresh(null, character);
    }
}
