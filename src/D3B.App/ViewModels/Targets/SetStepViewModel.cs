using System.Windows.Input;
using Avalonia.Media;

namespace D3B.App.ViewModels.Targets;

/// <summary>A result of a set, as it stands (D829).</summary>
/// <param name="Name">What it is.</param>
/// <param name="Icon">Its picture, for an item.</param>
/// <param name="State">Where it stands.</param>
/// <param name="Standing">What the character has of it.</param>
/// <param name="Way">How it is brought, and for how much; empty once it is there.</param>
/// <param name="Open">Opens its own sheet, where everything about it may be chosen.</param>
internal sealed record SetStepViewModel(string Name, IImage? Icon, SetStepState State, string Standing, string Way, ICommand Open)
{
    /// <summary>Gets what the character has of it, then how the rest is brought.</summary>
    public string Line => Way.Length > 0 ? $"{Standing} · {Way}" : Standing;

    /// <summary>Gets whether the character has it.</summary>
    public bool IsDone => State is SetStepState.Done;

    /// <summary>Gets whether the bot may bring it.</summary>
    public bool IsReady => State is SetStepState.Ready;

    /// <summary>Gets whether the owner has something to do for it.</summary>
    public bool IsLacking => State is SetStepState.TooDear or SetStepState.ByHand;
}
