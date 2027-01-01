using System.Runtime.CompilerServices;
using D3B.Bot.Characters;
using D3B.Bot.Network;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;

namespace D3B.Bot.Crafting;

/// <summary>Notes every craft any session makes, whoever makes it: the item, how many, and what the profession learned (D786).</summary>
/// <remarks>Measured on the owner's five crafts: the request names the item, the server says the count, then the success, then the profession's experience, then the count back to 1.</remarks>
internal sealed class CraftLearner : IGameObserver
{
    private readonly CraftBook _book;
    private readonly TimeProvider _time;
    private readonly ConditionalWeakTable<GameSession, Workshop> _workshops = [];

    /// <summary>Initializes a new instance of the <see cref="CraftLearner"/> class.</summary>
    /// <param name="book">Where they are noted.</param>
    /// <param name="time">The bots' clock.</param>
    public CraftLearner(CraftBook book, TimeProvider time)
    {
        _book = book;
        _time = time;
    }

    public void OnSessionStarted(GameSession session)
    {
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frame);

        if (!frame.IsRead)
            return;

        var workshop = _workshops.GetOrCreateValue(session);

        if (direction is RelayDirection.FromClient)
        {
            Ask(workshop, frame);

            return;
        }

        CraftMade? made = null;

        // The client's requests come from another thread than the server's answers.
        lock (workshop)
        {
            switch (frame.Content)
            {
                case CharacterSelectionEvent { Success.Character: { } chosen }:
                    workshop.Character = new CharacterKey(session.Account?.Id ?? 0, chosen.Id);
                    break;
                case CraftResultEvent result:
                    workshop.IsDone = result.Result is CraftResult.Success && workshop.ItemId > 0;
                    break;
                case JobExperiencesEvent experiences:
                    foreach (var job in experiences.Jobs)
                    {
                        if (workshop.IsDone && workshop.Jobs.GetValueOrDefault(job.JobId) is { } before && job.Experience > before.Experience)
                            made = Made(session, workshop, job.JobId, before.Level, job.Experience - before.Experience);

                        workshop.Jobs[job.JobId] = job;
                    }

                    break;

                // No profession learned of it: the count goes back to 1 all the same.
                case CraftCountEvent count:
                    made = workshop.IsDone ? Made(session, workshop, 0, 0, 0) : null;
                    workshop.Count = Math.Max(1, count.Count);
                    break;
                case CraftStartedEvent:
                    (workshop.ItemId, workshop.Count, workshop.IsDone) = (0, 1, false);
                    break;
            }
        }

        if (made is not null)
            _book.Note(made);
    }

    public void OnSent(GameSession session, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frame);

        Ask(_workshops.GetOrCreateValue(session), frame);
    }

    private static void Ask(Workshop workshop, DecodedGameFrame frame)
    {
        if (frame.Content is not CraftRecipeRequest recipe)
            return;

        lock (workshop)
            workshop.ItemId = recipe.ItemId;
    }

    private CraftMade Made(GameSession session, Workshop workshop, int jobId, int level, long experience)
    {
        workshop.IsDone = false;

        return new CraftMade(workshop.Character, session.Account?.ServerId ?? 0, workshop.ItemId, workshop.Count, jobId, level, experience, _time.GetUtcNow());
    }

    // What a session's workshop is at, and how far its character's professions have gone.
    private sealed class Workshop
    {
        public Dictionary<int, JobExperience> Jobs { get; } = [];

        public CharacterKey Character { get; set; }

        public int ItemId { get; set; }

        public int Count { get; set; } = 1;

        public bool IsDone { get; set; }
    }
}
