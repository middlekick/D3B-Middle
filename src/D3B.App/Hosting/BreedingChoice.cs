using D3B.Bot.Breeding;

namespace D3B.App.Hosting;

/// <summary>The mount wanted and what its plan counts on, as <c>app.json</c> keeps them: a breeding lasts for days (D724).</summary>
/// <param name="ItemId">The mount.</param>
/// <param name="Count">How many of it.</param>
/// <param name="Options">What the plan counts on.</param>
internal sealed record BreedingChoice(int ItemId, int Count, BreedingOptions Options);
