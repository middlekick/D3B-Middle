using D3B.Bot.Fights;

namespace D3B.App.ViewModels.Statistics;

/// <summary>Draws what may explain a defeat from what the server told of it (D804).</summary>
internal static class DefeatGuesses
{
    private const double Hurt = 0.8;
    private const double Half = 0.5;
    private const double Most = 0.6;
    private const double Little = 0.15;

    // Under this many fights won, how a dungeon usually goes is not known.
    private const int LeastWon = 3;

    /// <summary>Gives what the character lost in its worst round.</summary>
    /// <param name="report">The fight.</param>
    /// <returns>The round and the life lost, or null when it lost none.</returns>
    public static (int Round, int Loss)? WorstRound(FightReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        return Own(report).GroupBy(loss => loss.Round).Select(group => ((int Round, int Loss)?)(group.Key, group.Sum(loss => loss.Loss))).MaxBy(round => round!.Value.Loss);
    }

    /// <summary>Gives what each kind of monster took from the character, the most first.</summary>
    /// <param name="report">The fight.</param>
    /// <returns>The monsters and the life each took; null for a striker that is none.</returns>
    public static IReadOnlyList<(int? Monster, int Loss)> Strikers(FightReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        return [.. Own(report).GroupBy(loss => loss.MonsterId).Select(group => (group.Key, group.Sum(loss => loss.Loss))).OrderByDescending(striker => striker.Item2)];
    }

    /// <summary>Gives what may explain a defeat.</summary>
    /// <param name="report">The defeat.</param>
    /// <param name="won">The fights won in the same dungeon.</param>
    /// <returns>The suppositions its figures allow, none for a fight won.</returns>
    public static IReadOnlyList<DefeatGuess> Of(FightReport report, IReadOnlyCollection<FightReport> won)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(won);

        if (!report.IsLost)
            return [];

        var guesses = new List<DefeatGuess>();
        var life = WholeLife(report);
        var taken = report.Taken;
        var left = report.Foes.Sum(foe => (long)(foe.IsAlive ? foe.Life : 0));
        var whole = report.Foes.Sum(foe => (long)foe.MaxLife);

        if (report.LifeAtStart is { } began && life > 0 && began < life * Hurt)
            guesses.Add(DefeatGuess.BeganHurt);

        if (WorstRound(report) is { } worst && life > 0 && worst.Loss >= life * Half)
            guesses.Add(DefeatGuess.Burst);

        if (Strikers(report) is [{ Monster: not null } first, ..] && first.Loss >= taken * Most && report.Foes.Select(foe => foe.MonsterId).Distinct().Count() > 1)
            guesses.Add(DefeatGuess.OneStriker);

        if (whole > 0 && left >= whole * Most)
            guesses.Add(DefeatGuess.TooStrong);
        else if (whole > 0 && left <= whole * Little)
            guesses.Add(DefeatGuess.Close);

        if (won.Count >= LeastWon && report.Rounds > won.Average(fight => fight.Rounds) * 1.5)
            guesses.Add(DefeatGuess.Long);

        return guesses;
    }

    /// <summary>Gives the character's whole life, as it began the fight when the bot saw it.</summary>
    /// <param name="report">The fight.</param>
    /// <returns>The life, 0 when unknown.</returns>
    public static int WholeLife(FightReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        return report.MaxLifeAtStart ?? report.Allies.FirstOrDefault(ally => ally.FighterId == report.Character.CharacterId)?.MaxLife ?? 0;
    }

    private static IEnumerable<FightReportLoss> Own(FightReport report)
    {
        return report.Losses.Where(loss => loss.TargetId == report.Character.CharacterId);
    }
}
