using System.Text.RegularExpressions;
using D3B.App.Localization;
using D3B.Data;
using D3B.Data.Texts;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>Names what smithmagic shows, in the app's language.</summary>
internal sealed partial class SmithmagicNames
{
    private readonly Localizer _localizer;
    private readonly GameTables _tables;
    private readonly GameTexts? _texts;

    /// <summary>Initializes a new instance of the <see cref="SmithmagicNames"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="tables">The client's tables.</param>
    /// <param name="texts">The client's texts, if they are read.</param>
    public SmithmagicNames(Localizer localizer, GameTables tables, GameTexts? texts)
    {
        _localizer = localizer;
        _tables = tables;
        _texts = texts;
    }

    [GeneratedRegex(@"\{\{.*?\}\}|#\d")]
    private static partial Regex Values();

    /// <summary>Names an effect.</summary>
    /// <remarks>
    /// As the client says it, "#1{{~1~2 à }}#2 dommages Neutre", without its values: a characteristic's own name is "Neutre" for
    /// the damage and the resistance alike.
    /// </remarks>
    /// <param name="id">The effect's id.</param>
    /// <returns>Its name.</returns>
    public string Effect(int id)
    {
        if (!_tables.Effects.TryGetEffect(id, out var effect))
            return $"#{id}";

        if (_texts is null || !_texts.TryGet(_localizer.GameLanguage, effect.DescriptionId, out var description))
            return _tables.Characteristics.TryGetCharacteristic(effect.Characteristic, out var characteristic) ? Text(characteristic.NameId, characteristic.Id) : $"#{id}";

        var name = Values().Replace(description, "").Trim(' ', '-', '+');

        return name.Length is 0 ? $"#{id}" : char.ToUpper(name[0], _localizer.Culture) + name[1..];
    }

    /// <summary>Names an item.</summary>
    /// <param name="id">The item's id.</param>
    /// <returns>Its name.</returns>
    public string Item(int id)
    {
        return _tables.Items.TryGetItem(id, out var item) ? Text(item.NameId, id) : $"#{id}";
    }

    /// <summary>Reads a text of the client.</summary>
    /// <param name="nameId">The text's id.</param>
    /// <param name="id">What to say when it is not known.</param>
    /// <returns>The text.</returns>
    public string Text(int nameId, int id)
    {
        return _texts is not null && _texts.TryGet(_localizer.GameLanguage, nameId, out var name) ? name : $"#{id}";
    }
}
