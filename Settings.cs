using System.Text.Json;

namespace Blackout;

/// <summary>User settings, stored in %LOCALAPPDATA%\Blackout\settings.json.</summary>
sealed class Settings
{
    public string Hotkey { get; set; } = "Ctrl+Alt+B";

    /// <summary>Also turn the monitor backlight down, so LCD panels don't glow grey.</summary>
    public bool DimBacklight { get; set; } = true;

    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Blackout");

    public static readonly string FilePath = Path.Combine(Folder, "settings.json");

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        // Keeps "Ctrl+Alt+B" readable instead of "Ctrl\u002BAlt\u002BB".
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Loads the settings, writing the defaults on first run.</summary>
    public static Settings Load(out string? error)
    {
        error = null;
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new();

            var defaults = new Settings();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(defaults, Json));
            return defaults;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            error = $"Could not read settings.json, using defaults. {e.Message}";
            return new();
        }
    }

    /// <summary>Parses text such as "Ctrl+Alt+B" or "Pause".</summary>
    public static bool TryParseHotkey(string? text, out uint modifiers, out Keys key)
    {
        modifiers = 0;
        key = Keys.None;
        foreach (string part in (text ?? "").Split('+', StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "alt": modifiers |= 1; break;
                case "ctrl" or "control": modifiers |= 2; break;
                case "shift": modifiers |= 4; break;
                case "win": modifiers |= 8; break;
                default:
                    if (key != Keys.None) return false;
                    // Digit keys are called D0-D9 in the Keys enum.
                    string name = part.Length == 1 && char.IsAsciiDigit(part[0]) ? "D" + part : part;
                    if (!Enum.TryParse(name, ignoreCase: true, out key) || !Enum.IsDefined(key)) return false;
                    break;
            }
        }
        return key != Keys.None;
    }
}
