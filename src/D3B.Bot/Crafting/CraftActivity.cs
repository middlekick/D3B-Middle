using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Bot.Stocks;
using D3B.Data.Jobs;
using D3B.Engine.World;
using D3B.Protocol.Game;

namespace D3B.Bot.Crafting;

/// <summary>Crafts the items its profile lists, once it got their ingredients: from the bags, the bank, the auction house, a harvest, fights, or crafts of their own (D704).</summary>
/// <remarks>
/// Each step plans again from what the bags hold, then does the plan's next thing. What fails is not tried again for the same
/// item: the plan goes round it, and an item with no way left is said, with the reason, and left for the next one.
/// </remarks>
public sealed class CraftActivity : BotActivity
{
    // The rooms looked into for one workshop, for a skill the host never saw offered.
    private const int MostRooms = 15;

    private const int MostRefused = 2;
    private const int MostLost = 2;

    // Over this share of its pods, a character gathers no more.
    private const int FullAt = 95;

    private readonly CraftSettings _settings;
    private readonly CraftMeans _means;
    private readonly AuctionBuyer _buyer;
    private readonly bool _obtains;
    private readonly StockAllowance _allowance;
    private readonly RecipeCatalog _recipes;
    private readonly BusyWait _busy = new();
    private readonly RecoveryLadder _bankings = new();
    private readonly SortedDictionary<int, int> _made = [];
    private readonly SortedDictionary<int, GameText> _left = [];
    private readonly SortedDictionary<(int ItemId, CraftSource Source), GameText> _failed = [];
    private readonly Dictionary<int, HashSet<long>> _without = [];
    private readonly Dictionary<int, int> _refused = [];
    private GameText _doing = GameText.Of(CraftTexts.Text("DoingStart"));
    private BotActivity? _gathering;
    private CraftNeed _sought;
    private int _target;
    private int _held;
    private int _lost;
    private DateTimeOffset _since;
    private bool _banked;

    // What the purchases were to cost as each round's plan was made, and the round's own: set against what was paid (D789).
    private long _foreseen;
    private long? _expected;
    private volatile ActivityReport? _report;

    /// <inheritdoc/>
    public override string Name => "Crafting";

    /// <inheritdoc/>
    public override ActivityReport? Report => _report;

    /// <inheritdoc/>
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <inheritdoc/>
    public override bool BanksByTeleport => _means.Banking.UseZaapsOf(false, _settings.UseZaaps);

    /// <inheritdoc/>
    public override bool FightsItsFights => true;

    /// <summary>Gets the maps to look for the workshop on before any other, such as the one a quest names.</summary>
    internal IReadOnlySet<long> Near { get; init; } = new HashSet<long>();

    /// <summary>Gets why the items left were, by item.</summary>
    public IReadOnlyDictionary<int, GameText> Left => _left;

    /// <summary>Gets everything that kept an item from being had, for whoever leads this activity.</summary>
    public IEnumerable<GameText> Warnings => [.. _left.Values, .. _failed.Values, .. _buyer.Warnings];

    /// <summary>Initializes a new instance of the <see cref="CraftActivity"/> class.</summary>
    /// <param name="settings">What to craft, and out of what.</param>
    /// <param name="means">What the host has to get an item with.</param>
    public CraftActivity(CraftSettings settings, CraftMeans means)
        : this(settings, means, null, false)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="CraftActivity"/> class, for an activity that needs items.</summary>
    /// <param name="settings">The items, how many of each, and out of what.</param>
    /// <param name="means">What the host has to get an item with.</param>
    /// <param name="buyer">The leading activity's buyer, whose budget goes on; <see langword="null"/> for one of its own.</param>
    /// <param name="obtains">Whether the items are to be held, had in any way, rather than crafted.</param>
    /// <param name="allowance">What the leading activity may use up (D750); <see langword="null"/> for what a craft may.</param>
    internal CraftActivity(CraftSettings settings, CraftMeans means, AuctionBuyer? buyer, bool obtains, StockAllowance? allowance = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(means);

        _settings = settings;
        _means = means;
        _buyer = buyer ?? new AuctionBuyer(settings, means.Tables);
        _obtains = obtains;
        _allowance = allowance ?? new StockAllowance(StockUse.Craft);
        _recipes = means.Tables.Recipes;
        _banked = !settings.UseBank;
    }

    private static ActivityException Failure(string message, string key)
    {
        return new ActivityException(message, GameText.Of(CraftTexts.Text(key))) { IsFinal = true };
    }

    private static Dictionary<int, int> Bags(CharacterState state)
    {
        return state.Inventory.Values.Where(stack => !stack.IsWorn).GroupBy(stack => stack.ItemId).ToDictionary(item => item.Key, item => item.Sum(stack => stack.Quantity));
    }

    /// <inheritdoc/>
    public override WorldPathRules JourneyRules(WorldPathRules rules, CharacterState state)
    {
        return _gathering?.JourneyRules(rules, state) ?? base.JourneyRules(rules, state);
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        _busy.Reset();

        return _gathering?.OnInterrupted(reason) ?? InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnFightOver(FightEnd? ending, InterruptionResponse response)
    {
        if (_gathering is null)
            return response;

        _gathering.OnFightOver(ending, response);
        _lost = ending is { Outcome: FightOutcome.Lost } ? _lost + 1 : 0;

        return InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override Task RecoverAsync(BotContext context, Interruption reason, CancellationToken cancellationToken)
    {
        return _gathering?.RecoverAsync(context, reason, cancellationToken) ?? base.RecoverAsync(context, reason, cancellationToken);
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (await _busy.WaitAsync(context, Failure, cancellationToken).ConfigureAwait(false))
            return true;

        if (_gathering is { } gathering)
        {
            await GatherAsync(context, gathering, cancellationToken).ConfigureAwait(false);

            return true;
        }

        var state = context.State;
        var bags = Usable(context, Bags(state));
        var item = _settings.Items.FirstOrDefault(item => !_left.ContainsKey(item.ItemId) && LeftOf(item, bags) > 0);

        if (item.ItemId is 0)
        {
            Publish(GameText.Of(CraftTexts.Text("DoingOver")));

            return false;
        }

        var planner = PlannerOf(context, item.ItemId);
        var plan = PlanOf(context, planner, item, bags);

        if (!_banked && plan is not { IsReady: true })
        {
            await VisitBankAsync(context, item, cancellationToken).ConfigureAwait(false);

            return true;
        }

        if (plan is null)
        {
            Leave(context, item.ItemId, planner.Missing);

            return true;
        }

        // What a harvest or a fight may never give is sought before anything is paid for.
        if (plan.Needs.FirstOrDefault(need => need.Source is not CraftSource.Buy) is { Amount: > 0 } need)
        {
            Begin(context, need, bags);

            return true;
        }

        if (!plan.IsReady)
        {
            _expected ??= plan.Cost;
            Publish(GameText.Of(CraftTexts.Text("DoingBuy"), GameTextValue.Item(item.ItemId), GameTextValue.Number(_buyer.Spent), GameTextValue.Number(_settings.Budget)));
            await _buyer.VisitAsync(context, [.. plan.Needs.Select(bought => new ItemAmount(bought.ItemId, bought.Amount))], _settings.UseZaaps, cancellationToken).ConfigureAwait(false);

            return true;
        }

        await MakeAsync(context, item, plan.Crafts[0], cancellationToken).ConfigureAwait(false);

        return true;
    }

    private int LeftOf(ItemAmount item, Dictionary<int, int> bags)
    {
        return item.Amount - (_obtains ? bags.GetValueOrDefault(item.ItemId) : _made.GetValueOrDefault(item.ItemId));
    }

    // What the owner protects is neither used nor got on the way: it could not be used once held (D750). The item asked for may be.
    private CraftPlanner PlannerOf(BotContext context, int asked)
    {
        var state = context.State;

        return new CraftPlanner(
            _recipes,
            _settings.Pace,
            (item, source) => !_failed.ContainsKey((item, source)) && ((item == asked && !_obtains) || !context.Guard.IsProtected(state, item)) && Offers(state, item, source),
            (item, amount) => context.Guard.IsProtected(state, item) ? null : PriceOf(context, item, amount));
    }

    private Dictionary<int, int> Usable(BotContext context, Dictionary<int, int> held)
    {
        return held.ToDictionary(item => item.Key, item => _allowance.Of(context, item.Key, item.Value));
    }

    // As many at once as the pods hold the ingredients of, one at least.
    private CraftPlan? PlanOf(BotContext context, CraftPlanner planner, ItemAmount item, Dictionary<int, int> stock)
    {
        var state = context.State;

        if (_obtains)
            return planner.Obtain(item.ItemId, item.Amount, stock);

        var count = LeftOf(item, stock);
        var lines = _recipes.LinesOf(item.ItemId).ToArray();
        var each = lines.Sum(line => (long)line.Quantity * WeightOf(line.IngredientId));

        if (each > 0 && state.MaxWeight > 0)
        {
            var bags = Usable(context, Bags(state));
            var room = (long)state.MaxWeight - state.Weight + lines.Sum(line => Math.Min(bags.GetValueOrDefault(line.IngredientId), (long)line.Quantity * count) * WeightOf(line.IngredientId));

            count = (int)Math.Clamp(room / each, 1, count);
        }

        return planner.Make(item.ItemId, count, stock);
    }

    private int WeightOf(int itemId)
    {
        return _means.Tables.Items.TryGetItem(itemId, out var item) ? item.Weight : 0;
    }

    private bool Offers(CharacterState state, int itemId, CraftSource source)
    {
        return source switch
        {
            CraftSource.Craft => (_settings.CraftIngredients || _settings.Items.Any(item => item.ItemId == itemId)) && LevelLacking(state, itemId) is null,
            CraftSource.Harvest => _settings.Harvest && _means.MayHarvest(state, itemId),
            CraftSource.Fight => _settings.Fight && _means.MayFight(itemId),
            _ => false,
        };
    }

    // The profession and the level a recipe asks for and the character has not: the item's own level (D684).
    private (int JobId, int Level)? LevelLacking(CharacterState state, int itemId)
    {
        if (_recipes.LinesOf(itemId) is not [var line, ..] || !_means.Tables.Items.TryGetItem(itemId, out var item) || line.JobId is Job.Base)
            return null;

        return state.Jobs.TryGetValue(line.JobId, out var job) && job.Level >= item.Level ? null : (line.JobId, item.Level);
    }

    private long? PriceOf(BotContext context, int itemId, int amount)
    {
        var state = context.State;

        if (_buyer.IsDry || !_buyer.MayBuy(itemId))
            return null;

        var limit = _settings.LimitOf(itemId, state.AveragePrices.GetValueOrDefault(itemId));
        var price = _means.Prices.For(state.ServerId).Prices.GetValueOrDefault(itemId, limit ?? 0) * amount;

        return limit is { } most && price <= most * amount && price <= Math.Min(_buyer.LeftOf(context), state.Kamas) ? price : null;
    }

    private async Task VisitBankAsync(BotContext context, ItemAmount item, CancellationToken cancellationToken)
    {
        _banked = true;
        Publish(GameText.Of(CraftTexts.Text("DoingBank"), GameTextValue.Item(item.ItemId)));

        var opened = await _bankings.TryAsync(
            context,
            "the bank",
            async token => await context.GoToBankerAsync(BanksByTeleport, token).ConfigureAwait(false) is var reached and not BankOutcome.Done
                ? reached
                : await context.OpenBankAsync(token).ConfigureAwait(false),
            outcome => outcome is BankOutcome.Done or BankOutcome.NoBank,
            cancellationToken).ConfigureAwait(false);

        // Without the bank, the ingredients come from elsewhere.
        if (opened is not BankOutcome.Done)
            return;

        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        if (_settings.BankProducts && !_obtains && context.State.Inventory.Values.Where(stack => !stack.IsWorn && _made.ContainsKey(stack.ItemId)).Select(stack => stack.Uid).ToList() is { Count: > 0 } products)
        {
            await context.DepositAsync(products, 0, cancellationToken).ConfigureAwait(false);
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        }

        var state = context.State;
        var bags = Bags(state);
        var stored = (state.Storage?.Stacks.Values ?? []).GroupBy(stack => stack.ItemId).ToDictionary(stacks => stacks.Key, stacks => stacks.ToList());
        var stock = Usable(context, bags.Keys.Union(stored.Keys).ToDictionary(id => id, id => bags.GetValueOrDefault(id) + (stored.TryGetValue(id, out var stacks) ? stacks.Sum(stack => stack.Quantity) : 0)));

        foreach (var (id, amount) in PlanOf(context, PlannerOf(context, item.ItemId), item, stock)?.Taken ?? new Dictionary<int, int>())
        {
            var lacking = amount - bags.GetValueOrDefault(id);

            foreach (var stack in stored.GetValueOrDefault(id, []))
            {
                if (lacking <= 0)
                    break;

                var quantity = Math.Min(lacking, stack.Quantity);

                if (await context.TakeFromStorageAsync(stack.Uid, quantity, cancellationToken).ConfigureAwait(false) is not StorageMoveOutcome.Moved)
                    break;

                lacking -= quantity;
                await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
            }
        }

        await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);
    }

    private void Begin(BotContext context, CraftNeed need, Dictionary<int, int> bags)
    {
        var gathering = need.Source is CraftSource.Harvest ? _means.HarvestOf(need.ItemId, _settings.UseZaaps) : _means.HuntOf(context, need.ItemId, need.Amount, _settings.UseZaaps);

        if (gathering is null)
        {
            Fail(context, need.ItemId, need.Source, "FailedNoHunt");

            return;
        }

        CraftLog.Gets(context.Log, context.State.Key.CharacterId, need.Amount, need.ItemId, need.Source);
        _sought = need;
        _held = bags.GetValueOrDefault(need.ItemId);
        _target = _held + need.Amount;
        _since = context.Time.GetUtcNow();
        _lost = 0;
        _gathering = gathering;
    }

    private async Task GatherAsync(BotContext context, BotActivity gathering, CancellationToken cancellationToken)
    {
        var state = context.State;
        var held = Bags(state).GetValueOrDefault(_sought.ItemId);

        if (held > _held)
            (_held, _since) = (held, context.Time.GetUtcNow());

        if (held >= _target)
        {
            _gathering = null;

            return;
        }

        Publish(GameText.Of(CraftTexts.Text($"Doing{_sought.Source}"), GameTextValue.Item(_sought.ItemId), GameTextValue.Number(_target - held)));

        var failure = _lost >= MostLost ? "FailedLost"
            : state.MaxWeight > 0 && state.Weight * 100L >= (long)FullAt * state.MaxWeight ? "FailedFull"
            : context.Time.GetUtcNow() - _since > TimeSpan.FromMinutes(_settings.GatherMinutes) ? "FailedNothing"
            : null;

        try
        {
            if (failure is null && !await gathering.StepAsync(context, cancellationToken).ConfigureAwait(false))
                failure = "FailedNothing";
        }
        catch (ActivityException)
        {
            failure = "FailedNothing";
        }

        if (failure is null)
            return;

        _gathering = null;
        Fail(context, _sought.ItemId, _sought.Source, failure);
    }

    // One thing a step: a journey to a room, or the craft in the workshop found there.
    private async Task MakeAsync(BotContext context, ItemAmount item, ItemAmount craft, CancellationToken cancellationToken)
    {
        var lines = _recipes.LinesOf(craft.ItemId).ToArray();
        var skill = lines[0].SkillId;

        if (!_without.TryGetValue(skill, out var without))
            _without[skill] = without = [];

        if (Workshops.Find(context.State, skill) is null)
        {
            Publish(GameText.Of(CraftTexts.Text("DoingGo"), GameTextValue.Item(craft.ItemId)));

            var maps = without.Count >= MostRooms ? new HashSet<long>() : Near.Any(map => !without.Contains(map)) ? Near.Except(without).ToHashSet() : _means.Workshops.MapsOf(skill, without);
            var reached = maps.Count is 0 ? BankOutcome.NoBank : await context.GoToElementAsync(maps, state => Workshops.Find(state, skill) is not null, _settings.UseZaaps, cancellationToken).ConfigureAwait(false);

            if (reached is BankOutcome.Done or BankOutcome.Busy)
                return;

            // A room without the workshop: the next one, the nearest from here.
            if (context.State.MapId is { } here && maps.Contains(here))
                without.Add(here);
            else if (reached is BankOutcome.NoBank || Refuse(craft.ItemId))
                Fail(context, craft.ItemId, CraftSource.Craft, "FailedNoWorkshop");

            return;
        }

        Publish(GameText.Of(CraftTexts.Text("DoingCraft"), GameTextValue.Item(craft.ItemId), GameTextValue.Number(craft.Amount)));

        var outcome = await context.OpenWorkshopAsync(skill, cancellationToken).ConfigureAwait(false);
        var made = 0;

        if (outcome is CraftOutcome.Done)
        {
            (outcome, made) = await context.CraftAsync(craft.ItemId, craft.Amount, lines.Length, cancellationToken).ConfigureAwait(false);

            // The client shows what was crafted before the leaving closes the workshop.
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
            await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);
        }

        if (outcome is CraftOutcome.Done)
        {
            CraftLog.Crafted(context.Log, context.State.Key.CharacterId, made, craft.ItemId);
            _refused.Remove(craft.ItemId);

            if (craft.ItemId == item.ItemId)
            {
                _made[craft.ItemId] = _made.GetValueOrDefault(craft.ItemId) + made;
                (_foreseen, _expected) = (_foreseen + (_expected ?? 0), null);

                // The next round's ingredients come from the bank again.
                _banked = !_settings.UseBank;
            }

            Publish(_doing);
        }
        else if (Refuse(craft.ItemId))
        {
            Fail(context, craft.ItemId, CraftSource.Craft, outcome is CraftOutcome.Failed ? "FailedCraft" : "FailedRefused");
        }
    }

    private bool Refuse(int itemId)
    {
        return (_refused[itemId] = _refused.GetValueOrDefault(itemId) + 1) >= MostRefused;
    }

    private void Fail(BotContext context, int itemId, CraftSource source, string key)
    {
        _failed[(itemId, source)] = GameText.Of(CraftTexts.Text(key), GameTextValue.Item(itemId));

        // No ingredient of the bank's makes a craft no workshop does.
        if (source is CraftSource.Craft && !_obtains && _settings.Items.Any(item => item.ItemId == itemId))
            _banked = true;

        CraftLog.Failed(context.Log, context.State.Key.CharacterId, itemId, source, key);
        Publish(_doing);
    }

    private void Leave(BotContext context, int itemId, int missing)
    {
        var state = context.State;

        // Of the item itself, what keeps its own recipe from being made; of an ingredient, that nothing gives it.
        _left[itemId] = (missing != itemId || _obtains) && context.Guard.IsProtected(state, missing) ? GameText.Of(CraftTexts.Text("LeftProtected"), GameTextValue.Item(missing))
            : missing != itemId ? GameText.Of(CraftTexts.Text("LeftMissing"), GameTextValue.Item(itemId), GameTextValue.Item(missing))
            : _obtains ? GameText.Of(CraftTexts.Text("LeftNothing"), GameTextValue.Item(itemId))
            : _recipes.LinesOf(itemId).Length is 0 ? GameText.Of(CraftTexts.Text("LeftNoRecipe"), GameTextValue.Item(itemId))
            : LevelLacking(state, itemId) is { } lacking ? GameText.Of(CraftTexts.Text("LeftLevel"), GameTextValue.Item(itemId), GameTextValue.Job(lacking.JobId), GameTextValue.Number(lacking.Level))
            : GameText.Of(CraftTexts.Text("LeftFailed"), GameTextValue.Item(itemId));
        CraftLog.Left(context.Log, state.Key.CharacterId, itemId, missing);
        Publish(_doing);
    }

    private IEnumerable<ActivityCount> Foreseen()
    {
        return _foreseen + (_expected ?? 0) is > 0 and var foreseen ? [new ActivityCount(GameText.Of(CraftTexts.Text("CountForeseen"), GameTextValue.Number(foreseen), GameTextValue.Number(_buyer.Spent)))] : [];
    }

    private void Publish(GameText doing)
    {
        _doing = doing;
        _report = new ActivityReport
        {
            Doing = doing,
            Counts = [.. _made.Select(made => new ActivityCount(GameText.Of(CraftTexts.Text("CountMade"), GameTextValue.Item(made.Key), GameTextValue.Number(made.Value)), made.Key)), .. Foreseen(), .. _buyer.IsDry ? [] : _buyer.Counts],
            Warnings = [.. Warnings],
        };
    }
}
