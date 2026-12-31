using System.Collections.Immutable;

namespace D3B.Bot.Ledgers;

/// <summary>What the bots left for their owner to agree to, and the answers given: one per host (D757).</summary>
/// <remarks>
/// A bot never waits for an answer: it goes on with the rest, and does the operation the next time it comes to it. Neither the
/// questions nor the answers outlive the host: the next sale asks again.
/// </remarks>
public sealed class UnusualBook
{
    /// <summary>How long an answer stands.</summary>
    public static readonly TimeSpan Life = TimeSpan.FromHours(24);

    // How much worse than the price agreed to a price may be, in percent.
    private const int Margin = 10;

    private readonly Lock _gate = new();
    private readonly TimeProvider _time;
    private readonly Dictionary<(bool, int, int, int), (UnusualOperation Operation, bool IsAgreed, DateTimeOffset At)> _answers = [];
    private ImmutableArray<UnusualOperation> _pending = [];

    /// <summary>Gets the operations no answer was given to, the latest last.</summary>
    public ImmutableArray<UnusualOperation> Pending
    {
        get
        {
            lock (_gate)
                return _pending;
        }
    }

    /// <summary>Initializes a new instance of the <see cref="UnusualBook"/> class.</summary>
    /// <param name="time">The clock the answers age by.</param>
    public UnusualBook(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>Tells whether the owner agreed to an operation, and asks when no answer stands.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>Whether it may be made.</returns>
    public bool Confirms(UnusualOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        lock (_gate)
        {
            if (_answers.TryGetValue(operation.Key, out var answer) && _time.GetUtcNow() - answer.At < Life)
            {
                if (!answer.IsAgreed)
                    return false;

                if (operation.IsSale ? operation.Price * 100 >= answer.Operation.Price * (100 - Margin) : operation.Price * 100 <= answer.Operation.Price * (100 + Margin))
                    return true;
            }

            _pending = [.. _pending.Where(other => other.Key != operation.Key), operation];

            return false;
        }
    }

    /// <summary>Answers an operation, for a day.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="isAgreed">Whether it may be made at that price.</param>
    public void Answer(UnusualOperation operation, bool isAgreed)
    {
        ArgumentNullException.ThrowIfNull(operation);

        lock (_gate)
        {
            _answers[operation.Key] = (operation, isAgreed, _time.GetUtcNow());
            _pending = _pending.RemoveAll(other => other.Key == operation.Key);
        }
    }
}
