using D3B.Bot.Localization;

namespace D3B.Bot.Activities;

/// <summary>A step of a sequence its run gave up, to go on with the next (D768).</summary>
/// <param name="Said">What the run says of it: the step, and after how many failures.</param>
/// <param name="Times">How many times it failed of the same cause.</param>
/// <param name="Cause">The last failure.</param>
public sealed record ActivityGivenUp(GameText Said, int Times, Exception Cause);
