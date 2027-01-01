using D3B.Studio.Targets;

namespace D3B.App.Hosting;

/// <summary>Several results asked for together, in their order: an equipment, a collection, what a great aim needs (D829).</summary>
/// <param name="Id">Its id.</param>
/// <param name="Character">The character's key, as written.</param>
/// <param name="Player">The character's name.</param>
/// <param name="Server">Its server.</param>
/// <param name="Name">What the owner calls it.</param>
/// <param name="Steps">The results.</param>
/// <param name="Budget">The most kamas a start may pay for all of them; 0 buys nothing.</param>
internal sealed record SetChoice(string Id, string Character, string Player, int Server, string Name, IReadOnlyList<Target> Steps, int Budget = 0);
