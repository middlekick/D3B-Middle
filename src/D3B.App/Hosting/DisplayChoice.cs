namespace D3B.App.Hosting;

/// <summary>How large and how close the app's texts are (D819).</summary>
/// <param name="Scale">The texts' size, 1 for the app's own.</param>
/// <param name="IsTight">Whether the rows are closer to each other.</param>
internal sealed record DisplayChoice(double Scale = 1, bool IsTight = false);
