namespace D3B.App.ViewModels.Jobs;

/// <summary>An item to buy, one that lies idle, or a past craft: a line with its amount (D789, D790).</summary>
/// <param name="Name">The item, and how many.</param>
/// <param name="Detail">What is to know of it.</param>
/// <param name="Amount">Its kamas.</param>
/// <param name="Idea">What to do with it, empty when the page says it already.</param>
internal sealed record StuffRowViewModel(string Name, string Detail, string Amount, string Idea = "");
