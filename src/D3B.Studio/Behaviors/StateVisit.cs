using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;

namespace D3B.Studio.Behaviors;

/// <summary>A leaf of a behavior while it stays chosen: its actions gone through from the first at each step (D87, D297).</summary>
/// <remarks>
/// <para>
/// No position is kept: an action whose goal is reached is passed, so that a leaf entered again, after a fight, a new
/// connection or another state, passes what is already true. An action the state says nothing of is played once in the
/// visit, and again if an interruption cut it: what the visit remembers is what was played to its end, never where it was.
/// </para>
/// <para>
/// An activity's node keeps its activity for the visit, so that harvesting goes on with its tour as it did when it was the
/// bot's activity; it is done once a step says so. The visit is over once another leaf is chosen.
/// </para>
/// </remarks>
internal sealed class StateVisit : IDisposable
{
    // Another pass of an activity that ended sooner would end as soon: the list goes on instead (D792).
    private static readonly TimeSpan _shortestPass = TimeSpan.FromMinutes(1);

    // A dungeon under way is finished once the step's time is up, for so long at most.
    private static readonly TimeSpan _longestExit = TimeSpan.FromMinutes(60);

    private readonly HashSet<string> _done = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _passes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BotActivity> _activities = new(StringComparer.Ordinal);

    // The steps given up with none of the list played to its end since: one met again there means that nothing goes on (D768).
    private readonly HashSet<string> _givenUp = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StepMark> _marks = new(StringComparer.Ordinal);

    // What the fights and the clock were as an activity's step began, which its condition is read from (D793).
    private readonly Dictionary<string, BehaviorView> _from = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProfileStepValues> _chosen = new(StringComparer.Ordinal);
    private readonly Lock _counting = new();
    private readonly IServiceProvider _services;
    private readonly ImmutableArray<string> _list;
    private volatile BotActivity? _current;
    private volatile string? _at;
    private ActivityStatistics? _kept;
    private bool _begun;
    private string? _name;
    private DateTimeOffset _now;
    private DateTimeOffset _passBegan;

    /// <summary>Gets the leaf.</summary>
    public CompiledState State { get; }

    /// <summary>Gets whether the leaf's actions were played to their end.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>Gets how many times the leaf's actions were played to their end.</summary>
    public int Passes { get; private set; }

    /// <summary>Gets the activity the visit plays, the last step's or the one it starts, whose first step comes at the next (D458).</summary>
    public BotActivity? Current => _current;

    /// <summary>Gets what every activity the visit played brought, those it is done with too, from any thread (D697).</summary>
    public ActivityStatistics? Statistics
    {
        get
        {
            lock (_counting)
                return _activities.Values.Aggregate(_kept, (sum, activity) => ActivityStatistics.Sum(sum, activity.Statistics));
        }
    }

    /// <summary>Gets the step being played, until it returns, for the trace to say which one a cut or a failure ended.</summary>
    public PlayedStep? InFlight { get; private set; }

    /// <summary>Gets what the owner chose for the step being played, should it fail (D794).</summary>
    public StepFailure? OnFailure => _name is not null && _at is { } at ? _chosen.GetValueOrDefault(at)?.OnFailure : null;

    /// <summary>Gets when each step of the list began and ended; empty when the leaf is no list.</summary>
    public ImmutableArray<StepMark> Marks => [.. _list.Select(id => _marks.GetValueOrDefault(id) ?? new StepMark(null, null, StepEnd.None))];

    /// <summary>Gets the step the leaf is at and how many it has, when it is a plain list of steps that follow one another with no branch: the step last begun, counted from 0 (D419).</summary>
    public (int Step, int Total)? Place => _list.Length > 1 ? (_at is { } at ? Math.Max(0, _list.IndexOf(at)) : 0, _list.Length) : null;

    public StateVisit(CompiledState state, IServiceProvider services)
    {
        State = state;
        _services = services;
        _list = ListOf(state);
    }

    private static ImmutableArray<string> ListOf(CompiledState state)
    {
        var ids = ImmutableArray.CreateBuilder<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var step = state.Entry; step is not null; step = step.Next)
        {
            if (step is not (CompiledStep.Action or CompiledStep.Activity) || step.Otherwise is not null || !seen.Add(step.Id))
                return [];

            ids.Add(step.Id);
        }

        return ids.ToImmutable();
    }

    private static void Say(IBehaviorControl control, string key, params object[] values)
    {
        var culture = CultureInfo.CurrentUICulture;

        control.Note(string.Format(culture, BehaviorTexts.Resources.GetString(key, culture) ?? key, values));
    }

    /// <summary>Tells whether the leaf's actions are to be played again, once played to their end: the state's repeat, its condition read now (D421).</summary>
    /// <param name="evaluation">The bot as it is now.</param>
    /// <returns><see langword="true"/> when another pass is asked for.</returns>
    public bool CanPlayAgain(Evaluation evaluation)
    {
        return State.Repeat.Kind switch
        {
            RepeatKind.Forever => true,
            RepeatKind.Times => Passes < State.Repeat.Count,
            RepeatKind.Until => !State.Until!.Holds(evaluation),
            _ => false,
        };
    }

    /// <summary>Gives up the step of the list being played, for the one after it, or for the list played again (D768).</summary>
    /// <returns>The step's name; <see langword="null"/> when the state is no list, when nothing comes after the step, or when it was given up already with none played to its end since.</returns>
    public string? GiveUpStep()
    {
        if (_at is not { } at || _name is not { } name)
            return null;

        _marks[at] = _marks[at] with { Ended = _now, End = StepEnd.GivenUp };

        if (Place is not var (step, total) || (step == total - 1 && State.Repeat.Kind is RepeatKind.Once) || !_givenUp.Add(at))
            return null;

        _done.Add(at);
        _current = null;
        _name = null;

        return name;
    }

    /// <summary>Passes the steps before one, for a list taken up again (D795).</summary>
    /// <param name="step">The step to begin at, from 0.</param>
    /// <param name="marks">What was known of the steps.</param>
    public void Begin(int step, ImmutableArray<StepMark> marks)
    {
        for (var index = 0; index < Math.Min(step, _list.Length); index++)
        {
            _done.Add(_list[index]);
            _marks[_list[index]] = index < marks.Length && marks[index].Ended is not null ? marks[index] : new StepMark(null, null, StepEnd.Before);
        }
    }

    /// <summary>Starts the leaf's actions again, once played to their end, for a state that repeats.</summary>
    public void Restart()
    {
        foreach (var id in _done.Where(_activities.ContainsKey).ToList())
        {
            Leave(id);
        }

        _done.Clear();
        _passes.Clear();
        _marks.Clear();
        _from.Clear();
        _at = null;
        IsFinished = false;
    }

    /// <summary>Plays a step: goes through the actions from the first, passing those already true, and plays the first that is not.</summary>
    /// <param name="context">The step's behavior context.</param>
    /// <param name="evaluate">Reads the bot as it is now.</param>
    /// <param name="control">The run, for what actions ask of it.</param>
    /// <param name="halted">Tells whether an action played at once paused or stopped the run, which ends the step.</param>
    /// <param name="played">Told of each action or activity's step played, for the trace.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>A task that completes once an action is played, or the actions are at their end.</returns>
    public async Task StepAsync(BotContext context, Func<Evaluation> evaluate, IBehaviorControl control, Func<bool> halted, Action<PlayedStep> played, CancellationToken cancellationToken)
    {
        var step = State.Entry;

        InFlight = null;

        // A state that repeats until a condition holds plays nothing when it already holds, as the steps do.
        if (!_begun)
        {
            _begun = true;

            if (State is { Repeat.Kind: RepeatKind.Until, Until: { } until } && until.Holds(evaluate()))
            {
                IsFinished = true;

                return;
            }
        }

        while (step is not null)
        {
            var evaluation = evaluate();

            _now = evaluation.View.Now;

            switch (step)
            {
                case CompiledStep.Branch branch:
                    step = branch.Condition(evaluation) ? branch.Next : branch.Otherwise;

                    continue;

                case CompiledStep.SetVariable set:
                    if (_done.Add(set.Id))
                        evaluation.Variables.Set(set.Variable, set.Value(evaluation));

                    step = set.Next;

                    continue;

                case CompiledStep.Activity activity when _done.Contains(activity.Id):
                    step = activity.Next;

                    continue;

                case CompiledStep.Activity activity:
                    {
                        _activities.TryGetValue(activity.Id, out var running);

                        if (_from.TryAdd(activity.Id, evaluation.View))
                            _marks[activity.Id] = new StepMark(_now, null, StepEnd.None);

                        if (EndOf(activity, evaluation, running, control) is not StepEnd.None and var over)
                        {
                            Pass(activity.Id, over);
                            step = activity.Next;

                            continue;
                        }

                        if (running is null)
                        {
                            var settings = activity.Settings.Resolve(evaluation);

                            // Said before it is made: a profile that is gone fails as its step says (D794).
                            if (settings is ProfileStepValues chosen)
                                _chosen[activity.Id] = chosen;

                            _current = null;
                            _at = activity.Id;
                            _name = activity.Definition.Name.In(CultureInfo.CurrentUICulture);
                            _passBegan = _now;
                            running = activity.Definition.Create(_services, settings);

                            lock (_counting)
                                _activities[activity.Id] = running;
                        }

                        var starting = !ReferenceEquals(_current, running);

                        _current = running;
                        _at = activity.Id;
                        _name = running.Name;

                        // The owner's report from game (D458): the run reads an activity's pods, and its group's, before each step,
                        // through the activity the behavior speaks for; one that starts plays nothing yet, so that the run looks
                        // first, as the master's profile travelled to its zone before it saw its full mule.
                        if (starting)
                            return;

                        // A profile played as a step is said by its own name.
                        var said = _chosen.ContainsKey(activity.Id) && _name.Length > 0 ? LocalizedText.Invariant(_name) : activity.Definition.Name;

                        InFlight = new PlayedStep(said, null, false);

                        var goesOn = await running.StepAsync(context, cancellationToken).ConfigureAwait(false);

                        InFlight = null;
                        played(new PlayedStep(said, running.Report?.Doing, !goesOn));

                        if (!goesOn)
                        {
                            _now = evaluate().View.Now;
                            _givenUp.Clear();

                            if (PlaysAgain(activity, control))
                                Leave(activity.Id);
                            else
                                Pass(activity.Id, StepEnd.Done);
                        }

                        return;
                    }

                case CompiledStep.Action action:
                    {
                        var values = action.Values.Resolve(evaluation)!;
                        var reached = action.Node.IsReached(evaluation.View, values);
                        var repeats = action.Repeat.Kind != RepeatKind.Once;

                        if (reached is true || ((reached is null || repeats) && _done.Contains(action.Id)))
                        {
                            step = action.Next;

                            continue;
                        }

                        // The condition is read before each pass, the first included: a step already satisfied is passed.
                        if (action.Until is { } until && until.Holds(evaluation))
                        {
                            _done.Add(action.Id);
                            step = action.Next;

                            continue;
                        }

                        _current = null;
                        _name = null;
                        _at = action.Id;
                        _marks.TryAdd(action.Id, new StepMark(_now, null, StepEnd.None));
                        InFlight = new PlayedStep(action.Sentence, null, false);
                        var passes = _passes.GetValueOrDefault(action.Id) + 1;

                        await action.Node.RunAsync(new ActionContext(context, evaluation.View, control) { Pass = repeats ? passes : 0, Variables = evaluation.Variables }, values, cancellationToken).ConfigureAwait(false);
                        InFlight = null;

                        _passes[action.Id] = passes;

                        var again = action.Repeat.Kind switch
                        {
                            RepeatKind.Times => passes < action.Repeat.Count,
                            RepeatKind.Forever or RepeatKind.Until => true,
                            _ => false,
                        };

                        if (!again && (reached is null || repeats))
                            _done.Add(action.Id);

                        if (!again)
                            _marks[action.Id] = _marks[action.Id] with { Ended = evaluate().View.Now, End = StepEnd.Done };

                        played(new PlayedStep(action.Sentence, null, !again));

                        // A pass of a step that repeats ends the step, instant or not, so that a loop of notes gives the bot's loop its turn.
                        // An action played at once is no step of its own: the way goes on, unless it paused or stopped the run.
                        if (again || !action.IsInstant || halted())
                            return;

                        step = action.Next;

                        continue;
                    }

                default:
                    step = step.Next;

                    continue;
            }
        }

        Passes++;
        IsFinished = true;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var id in _activities.Keys.ToList())
            Leave(id);

        _current = null;
    }

    // Between two of its steps only, and never within a dungeon it can still finish: a step ends by its condition or its time (D793).
    private StepEnd EndOf(CompiledStep.Activity activity, Evaluation evaluation, BotActivity? running, IBehaviorControl control)
    {
        var from = _from[activity.Id];
        var spent = _now - from.Now;
        var longest = _chosen.GetValueOrDefault(activity.Id) is { } chosen ? TimeSpan.FromMinutes(chosen.Minutes) : (TimeSpan?)null;
        var isOver = activity.Until?.Holds(evaluation with { View = evaluation.View.Since(from) }) is true;

        if ((!isOver && !(spent >= longest)) || (running?.DungeonInside is not null && !(spent >= longest + _longestExit)))
            return StepEnd.None;

        if (isOver)
            return StepEnd.Done;

        Say(control, "ProfileTimeUp", running?.Name ?? activity.Definition.Name.In(CultureInfo.CurrentUICulture), (int)longest!.Value.TotalMinutes);

        return StepEnd.TimeUp;
    }

    private bool PlaysAgain(CompiledStep.Activity activity, IBehaviorControl control)
    {
        var passes = _passes[activity.Id] = _passes.GetValueOrDefault(activity.Id) + 1;

        if (activity.Repeat.Kind is RepeatKind.Times)
            return passes < activity.Repeat.Count;

        if (activity.Repeat.Kind is RepeatKind.Once)
            return false;

        if (_now - _passBegan >= _shortestPass)
            return true;

        Say(control, "ProfileTooShort", _activities[activity.Id].Name);

        return false;
    }

    private void Pass(string id, StepEnd end)
    {
        _done.Add(id);
        _marks[id] = _marks[id] with { Ended = _now, End = end };

        if (_activities.ContainsKey(id))
            Leave(id);
    }

    private void Leave(string id)
    {
        var activity = _activities[id];

        // Read before it is let go: what it brought outlives it.
        lock (_counting)
        {
            _kept = ActivityStatistics.Sum(_kept, activity.Statistics);
            _activities.Remove(id);
        }

        if (ReferenceEquals(_current, activity))
            _current = null;

        (activity as IDisposable)?.Dispose();
    }
}
