using System.Globalization;
using D3B.Bot.Characters;
using Microsoft.Extensions.Configuration;

namespace D3B.Bot.Ledgers;

/// <summary>What the bots may spend, all together: the one gate every purchase goes through, whatever its profile allows (D751).</summary>
/// <remarks>
/// Kept as the host's configuration names it, and changed at once from the app. Nothing may be spent until the owner says how much.
/// Today's purchases are counted again from the ledger as the host starts, so that starting D3B again gives nothing back.
/// </remarks>
public sealed class SpendingGate
{
    /// <summary>The setting naming whether nothing is to be spent for now.</summary>
    public const string IsCutKey = "Spending:Cut";

    /// <summary>The setting naming the most kamas spent in a day.</summary>
    public const string PerDayKey = "Spending:PerDay";

    /// <summary>The setting naming the most kamas one character spends in a day.</summary>
    public const string PerCharacterKey = "Spending:PerCharacter";

    /// <summary>The setting naming the most kamas a session spends.</summary>
    public const string PerSessionKey = "Spending:PerSession";

    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly Dictionary<CharacterKey, long> _today = [];
    private DateOnly _day;
    private volatile bool _isCut;
    private long _perDay;
    private long _perCharacter;
    private long _perSession;

    /// <summary>Gets or sets whether nothing is to be spent for now, whatever the limits.</summary>
    public bool IsCut
    {
        get => _isCut;
        set => _isCut = value;
    }

    /// <summary>Gets or sets the most kamas spent in a day, on every server and by every character; 0 for none at all.</summary>
    public long PerDay
    {
        get => Interlocked.Read(ref _perDay);
        set => Interlocked.Exchange(ref _perDay, value);
    }

    /// <summary>Gets or sets the most kamas one character spends in a day; 0 for the day's limit alone.</summary>
    public long PerCharacter
    {
        get => Interlocked.Read(ref _perCharacter);
        set => Interlocked.Exchange(ref _perCharacter, value);
    }

    /// <summary>Gets or sets the most kamas a session spends; 0 for none at all.</summary>
    public long PerSession
    {
        get => Interlocked.Read(ref _perSession);
        set => Interlocked.Exchange(ref _perSession, value);
    }

    /// <summary>Gets what was spent today.</summary>
    public long Today
    {
        get
        {
            lock (_lock)
            {
                Turn();

                return _today.Values.Sum();
            }
        }
    }

    /// <summary>Gets the local midnight today's purchases are counted from.</summary>
    public DateTimeOffset Midnight
    {
        get
        {
            var today = _time.GetLocalNow().Date;

            return new DateTimeOffset(today, _time.LocalTimeZone.GetUtcOffset(today));
        }
    }

    /// <summary>Initializes a new instance of the <see cref="SpendingGate"/> class, which lets nothing be spent.</summary>
    /// <param name="time">The clock.</param>
    public SpendingGate(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>Makes a gate without limits: for the hosts and tests whose profiles' own budgets are enough.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The gate.</returns>
    public static SpendingGate Open(TimeProvider time)
    {
        return new SpendingGate(time) { PerDay = long.MaxValue, PerSession = long.MaxValue };
    }

    /// <summary>Reads the limits from a configuration.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="time">The clock.</param>
    /// <returns>The gate.</returns>
    /// <exception cref="InvalidOperationException">A value is not a number of kamas, or not a boolean.</exception>
    public static SpendingGate Read(IConfiguration configuration, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var isCut = false;

        if (configuration[IsCutKey] is { Length: > 0 } cut && !bool.TryParse(cut, out isCut))
            throw new InvalidOperationException($"{IsCutKey} is '{cut}', which is not true or false.");

        return new SpendingGate(time) { IsCut = isCut, PerDay = Kamas(PerDayKey), PerCharacter = Kamas(PerCharacterKey), PerSession = Kamas(PerSessionKey) };

        long Kamas(string key)
        {
            return configuration[key] is not { Length: > 0 } text ? 0
                : long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var kamas) ? kamas
                : throw new InvalidOperationException($"{key} is '{text}', which is not a number of kamas.");
        }
    }

    /// <summary>Gets the configuration this gate reads back from: a value left as the default is not set.</summary>
    /// <returns>Each setting, with no value for one left as the default.</returns>
    public IReadOnlyDictionary<string, string?> ToConfiguration()
    {
        return new Dictionary<string, string?>
        {
            [IsCutKey] = IsCut ? bool.TrueString : null,
            [PerDayKey] = Text(PerDay),
            [PerCharacterKey] = Text(PerCharacter),
            [PerSessionKey] = Text(PerSession),
        };

        static string? Text(long kamas)
        {
            return kamas is 0 ? null : kamas.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Counts kamas spent; a negative number takes them back.</summary>
    /// <param name="character">Who spent them.</param>
    /// <param name="kamas">How many.</param>
    public void Spend(CharacterKey character, long kamas)
    {
        lock (_lock)
        {
            Turn();
            _today[character] = Math.Max(0, _today.GetValueOrDefault(character) + kamas);
        }
    }

    /// <summary>Tells what a character spent today.</summary>
    /// <param name="character">The character.</param>
    /// <returns>How many kamas.</returns>
    public long TodayOf(CharacterKey character)
    {
        lock (_lock)
        {
            Turn();

            return _today.GetValueOrDefault(character);
        }
    }

    /// <summary>Tells what a character's session may still spend.</summary>
    /// <param name="character">The character.</param>
    /// <param name="session">What its session spent already.</param>
    /// <returns>How many kamas; 0 for none.</returns>
    public long LeftFor(CharacterKey character, long session)
    {
        if (IsCut)
            return 0;

        lock (_lock)
        {
            Turn();

            var left = Math.Min(PerDay - _today.Values.Sum(), PerSession - session);

            return Math.Max(0, PerCharacter is 0 ? left : Math.Min(left, PerCharacter - _today.GetValueOrDefault(character)));
        }
    }

    private void Turn()
    {
        var day = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

        if (day == _day)
            return;

        _day = day;
        _today.Clear();
    }
}
