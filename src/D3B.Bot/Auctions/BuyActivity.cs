using D3B.Bot.Activities;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Data;

namespace D3B.Bot.Auctions;

/// <summary>Buys the items its profile lists in the auction houses, at the lowest prices, within its limits (D702).</summary>
/// <remarks>With purchases off, as they are unless the profile says otherwise, it goes and says what it would buy, at which prices.</remarks>
public sealed class BuyActivity : BotActivity
{
    private readonly BuySettings _settings;
    private readonly AuctionBuyer _buyer;
    private readonly BusyWait _busy = new();
    private volatile ActivityReport? _report;

    /// <inheritdoc/>
    public override ActivityReport? Report => _report;

    /// <inheritdoc/>
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <summary>Initializes a new instance of the <see cref="BuyActivity"/> class.</summary>
    /// <param name="settings">What to buy, and at which prices.</param>
    /// <param name="tables">The pack's tables.</param>
    public BuyActivity(BuySettings settings, GameTables tables)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(tables);

        _settings = settings;
        _buyer = new AuctionBuyer(settings, tables);
    }

    private static ActivityException Failure(string message, string key)
    {
        return new ActivityException(message, GameText.Of(SellTexts.Text(key))) { IsFinal = true };
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        _busy.Reset();

        return base.OnInterrupted(reason);
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (await _busy.WaitAsync(context, Failure, cancellationToken).ConfigureAwait(false))
            return true;

        await _buyer.SettleAsync(context, cancellationToken).ConfigureAwait(false);
        Publish("BuyGoing");

        var goesOn = await _buyer.VisitAsync(context, [.. _settings.Items.Select(item => item with { Amount = item.Amount - _buyer.BoughtOf(item.ItemId) })], _settings.UseZaaps, cancellationToken).ConfigureAwait(false);

        Publish(goesOn ? "BuyGoing" : _buyer.IsDry ? "BuyOverDry" : "BuyOver");

        return goesOn;
    }

    private void Publish(string doing)
    {
        _report = new ActivityReport
        {
            Doing = GameText.Of(SellTexts.Text(doing), GameTextValue.Number(_buyer.Spent), GameTextValue.Number(_settings.Budget)),
            Counts = [.. _buyer.Counts],
            Warnings = [.. _buyer.Warnings],
        };
    }
}
