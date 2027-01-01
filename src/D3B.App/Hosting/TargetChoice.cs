using D3B.Studio.Targets;

namespace D3B.App.Hosting;

/// <summary>A result the owner asked of a character (D824).</summary>
/// <param name="Character">The character's id, as <c>CharacterKey.ToId</c> gives it.</param>
/// <param name="Player">Its name, said while it is not connected.</param>
/// <param name="Server">Its server.</param>
/// <param name="Name">What the result, and so its sessions, are called.</param>
/// <param name="Target">The result, and how it is to be had.</param>
/// <param name="HasRule">Whether a rule of the stock was made with it, and goes with it.</param>
internal sealed record TargetChoice(string Character, string Player, int Server, string Name, Target Target, bool HasRule = false)
{
    /// <summary>Gets what was expected as it was first started that way.</summary>
    public TargetPlan? Plan { get; init; }

    /// <summary>Gets what the parts of one result shared between characters have in common (D827).</summary>
    public string? Group { get; init; }
}
