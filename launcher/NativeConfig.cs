using System.Globalization;
using System.Text;
using System.Text.Json;
using Companion.Launcher.Core;

/// <summary>
/// The settings the launcher shares with the game: keys of config.ini beside the game. Only changed keys are written;
/// everything else in the file stays as it is. To add a row, add a line to <see cref="Fields"/>.
/// </summary>
public static class NativeConfig
{
    public const string FileName = "config.ini";

    private sealed record Field(string Section, string Key, OptionDefinition Option);

    private static readonly Field[] Fields =
    {
        new("Graphics", "Fullscreen", new("video.fullscreen", "Display", "Start in fullscreen", OptionKind.Boolean, OptionValue.From(false),
            "Alt+Enter switches while you play.")),
        new("Graphics", "WindowScale", new("video.scale", "Display", "Window size", OptionKind.Integer, OptionValue.From(3),
            "How many times the console's own picture size. Ctrl+Up and Ctrl+Down change it while you play.", 1, 8)),
        new("Graphics", "IntegerScaling", new("video.integer", "Display", "Whole-number scaling", OptionKind.Boolean, OptionValue.From(false),
            "Enlarges the picture by whole steps only, so every pixel is the same size. Leaves a larger border.")),
        new("Graphics", "VSync", new("video.vsync", "Display", "Vertical sync", OptionKind.Choice, OptionValue.From("1"),
            "Stops tearing. Adaptive lets a late frame tear rather than stutter, where the graphics driver supports it.",
            Choices: new[] { new ChoiceItem("1", "On"), new ChoiceItem("0", "Off"), new ChoiceItem("adaptive", "Adaptive") })),
        new("Sound", "EnableAudio", new("audio.enabled", "Sound", "Sound", OptionKind.Boolean, OptionValue.From(true), "Off plays the game silently.")),
        new("Sound", "Volume", new("audio.volume", "Sound", "Volume (%)", OptionKind.Integer, OptionValue.From(100),
            "Keypad + and - change it while you play.", 0, 100)),
    };

    public static IEnumerable<OptionDefinition> Options => Fields.Select(field => field.Option);

    /// <summary>The complete file the game itself would write on its first run (kPortDefaultConfig in src/port.c).</summary>
    public static byte[] StartingConfig()
    {
        using var stream = typeof(NativeConfig).Assembly.GetManifestResourceStream("config.default.ini") ?? throw new InvalidOperationException("The launcher is missing its default settings.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    public static (Dictionary<string, JsonElement> Values, string Revision) Read(string folder)
    {
        var (document, revision) = new NativeFileStore(Path.Combine(folder, FileName)).ReadIni();
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var field in Fields)
            values[field.Option.Id] = document?.Get(field.Section, field.Key) is { } text && Parse(field.Option, StripComment(text)) is { } value ? value : field.Option.DefaultValue.Clone();
        return (values, revision);
    }

    /// <summary>Writes the values that differ from <paramref name="before"/>.</summary>
    public static void Write(string folder, IReadOnlyDictionary<string, JsonElement> before, IReadOnlyDictionary<string, JsonElement> after)
    {
        var changed = Changed(before, after).ToList();
        if (changed.Count == 0) return;
        var store = new NativeFileStore(Path.Combine(folder, FileName));
        var (bytes, revision) = store.Read();
        var document = IniDocument.FromBytes(bytes ?? StartingConfig());
        foreach (var field in changed) document.Set(field.Section, field.Key, Text(after[field.Option.Id]));
        store.Write(document.ToBytes(), revision);
    }

    public static bool Differs(IReadOnlyDictionary<string, JsonElement> before, IReadOnlyDictionary<string, JsonElement> after) => Changed(before, after).Any();

    private static IEnumerable<Field> Changed(IReadOnlyDictionary<string, JsonElement> before, IReadOnlyDictionary<string, JsonElement> after) =>
        Fields.Where(field => after[field.Option.Id].GetRawText() != before[field.Option.Id].GetRawText());

    private static string Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => "1",
        JsonValueKind.False => "0",
        JsonValueKind.Number => value.GetInt32().ToString(CultureInfo.InvariantCulture),
        _ => value.GetString()!,
    };

    private static JsonElement? Parse(OptionDefinition option, string text)
    {
        var lower = text.ToLowerInvariant();
        switch (option.Kind)
        {
            case OptionKind.Boolean:
                return lower is "1" or "true" or "yes" or "on" ? OptionValue.From(true) : lower is "0" or "false" or "no" or "off" ? OptionValue.From(false) : null;
            case OptionKind.Integer:
                return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                    ? OptionValue.From(Math.Clamp(number, option.Minimum ?? int.MinValue, option.Maximum ?? int.MaxValue)) : null;
            default:
                lower = lower switch { "true" or "yes" or "on" => "1", "false" or "no" or "off" => "0", "2" => "adaptive", _ => lower };
                return option.Choices!.Any(choice => choice.Value == lower) ? OptionValue.From(lower) : null;
        }
    }

    private static string StripComment(string value) => (value.IndexOf('#') is var cut and >= 0 ? value[..cut] : value).Trim();
}
