using System.Text.Json;
using System.Text.Json.Nodes;
using D3B.App.Localization;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Activities;
using D3B.Bot.Settings;
using D3B.Data.Texts;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Statistics;

/// <summary>Tells the settings two sessions did not share, in the words of their form (D783).</summary>
internal sealed class SettingDifferences
{
    // Over that, a list says how many more it holds.
    private const int MostNamed = 3;

    private readonly Localizer _localizer;
    private readonly ActivityCatalog? _activities;
    private readonly GameReferences? _references;
    private readonly GameNames _names;

    /// <summary>Initializes a new instance of the <see cref="SettingDifferences"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="services">The host's services, or <see langword="null"/> before it runs.</param>
    public SettingDifferences(Localizer localizer, IServiceProvider? services)
    {
        _localizer = localizer;
        _activities = services?.GetService<ActivityCatalog>();
        _references = services?.GetService<GameReferences>();
        _names = new GameNames(services?.GetService<GameTexts>(), localizer);
    }

    private static JsonObject? Read(string? json)
    {
        try
        {
            return json is null ? null : JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Compares two sessions' settings.</summary>
    /// <param name="left">The first's, as JSON.</param>
    /// <param name="right">The second's.</param>
    /// <returns>The settings that differ; null when one of them did not keep its own.</returns>
    public IReadOnlyList<ComparisonRowViewModel>? Of(string? left, string? right)
    {
        if (Read(left) is not { } first || Read(right) is not { } second)
            return null;

        var keys = first.Select(pair => pair.Key).Union(second.Select(pair => pair.Key)).Where(key => !JsonNode.DeepEquals(first[key], second[key])).ToList();

        return [.. keys.Select(key => (Key: key, Definition: DefinitionOf(key, first, second))).Select(setting => new ComparisonRowViewModel(setting.Definition?.Name.In(_localizer.Culture) ?? setting.Key, Said(setting.Definition, first[setting.Key]), Said(setting.Definition, second[setting.Key])))];
    }

    // The same key may be another activity's too: that of the form which shares the most of the sessions' keys.
    private SettingDefinition? DefinitionOf(string key, JsonObject first, JsonObject second)
    {
        return _activities?.All.Select(activity => (activity.Settings.All, Setting: activity.Settings.All.FirstOrDefault(setting => setting.Key == key)))
            .Where(form => form.Setting is not null)
            .MaxBy(form => form.All.Count(setting => first.ContainsKey(setting.Key) || second.ContainsKey(setting.Key))).Setting;
    }

    private string Said(SettingDefinition? definition, JsonNode? value)
    {
        switch (value)
        {
            case null:
                return "–";
            case JsonArray list:
                var named = list.Take(MostNamed).Select(one => Said(definition, one)).ToList();

                return list.Count is 0 ? "–" : string.Join(", ", named) + (list.Count > MostNamed ? $" +{list.Count - MostNamed}" : "");
            case JsonValue flag when flag.TryGetValue<bool>(out var isOn):
                return _localizer[isOn ? "TraceHolds" : "TraceDoesNotHold"];
            case JsonValue number when number.TryGetValue<int>(out var id):
                return definition is not null && _references?.Options(definition.Kind).FirstOrDefault(reference => reference.Id == id) is { Id: not 0 } reference ? _names.Name(definition.Kind, reference) : id.ToString("N0", _localizer.Culture);
            default:
                var text = value is JsonValue said && said.TryGetValue<string>(out var word) ? word : value.ToJsonString();

                return definition?.Options.FirstOrDefault(option => option.Value.ToString() == text)?.Text.In(_localizer.Culture) ?? text;
        }
    }
}
