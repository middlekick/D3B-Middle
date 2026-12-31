using Avalonia;
using Avalonia.Media;

namespace D3B.App.ViewModels.Breeding;

/// <summary>A mount on the way to the one wanted, further right the lower its generation (D724).</summary>
/// <param name="Name">Its name.</param>
/// <param name="Generation">Its generation, in words.</param>
/// <param name="How">How those lacking are obtained.</param>
/// <param name="Lacking">How many are.</param>
internal sealed record BreedingStepViewModel(string Name, string Generation, string How, string Lacking)
{
    /// <summary>Gets its picture.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets how many of it are owned, in words, nothing for none.</summary>
    public string Owned { get; init; } = "";

    /// <summary>Gets how far right it stands.</summary>
    public Thickness Indent { get; init; }

    /// <summary>Gets whether none is lacking.</summary>
    public bool IsDone { get; init; }

    /// <summary>Gets whether something says how it is obtained.</summary>
    public bool HasHow => How.Length > 0;
}
