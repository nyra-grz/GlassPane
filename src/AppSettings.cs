using System.Text.Json;

namespace GlassPane;

internal sealed class HotkeyConfig
{
    public uint Modifiers { get; set; }
    public int KeyCode { get; set; }

    public Keys Key => (Keys)KeyCode;

    public bool IsSet => KeyCode != 0 && Key != Keys.None;

    public string ToDisplayString(bool compact = false) =>
        NativeMethods.FormatHotkey(Modifiers, Key, compact);

    public HotkeyConfig Clone() => new()
    {
        Modifiers = Modifiers,
        KeyCode = KeyCode
    };

    public bool Matches(HotkeyConfig? other) =>
        other is not null && Modifiers == other.Modifiers && KeyCode == other.KeyCode;
}

internal sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlassPane");

    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    public static string ProfileDirectory => Path.Combine(DataDirectory, "WebView2Profile");

    public bool HasCompletedSetup { get; set; } = false;

    // Default toggle hotkey: Ctrl + Shift + H (user customizes it on first run or in settings)
    public HotkeyConfig ToggleHotkey { get; set; } = new()
    {
        Modifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT,
        KeyCode = (int)Keys.H
    };

    // Optional quit hotkey: Ctrl + Shift + Q
    public HotkeyConfig QuitHotkey { get; set; } = new()
    {
        Modifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT,
        KeyCode = (int)Keys.Q
    };

    public int OpacityPercent { get; set; } = 92;

    public string HomeUrl { get; set; } = "https://www.google.com";

    public string LastUrl { get; set; } = "https://www.google.com";

    public int WindowX { get; set; } = -1;
    public int WindowY { get; set; } = -1;
    public int WindowWidth { get; set; } = 1000;
    public int WindowHeight { get; set; } = 680;

    public static AppSettings Load()
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.Sanitize();
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults if file is corrupted or inaccessible
        }

        var fresh = new AppSettings();
        fresh.Sanitize();
        return fresh;
    }

    public void Sanitize()
    {
        OpacityPercent = Math.Clamp(OpacityPercent, 15, 100);
        WindowWidth = Math.Clamp(WindowWidth, 420, 3840);
        WindowHeight = Math.Clamp(WindowHeight, 300, 2160);

        if (string.IsNullOrWhiteSpace(HomeUrl))
            HomeUrl = "https://www.google.com";
        if (string.IsNullOrWhiteSpace(LastUrl))
            LastUrl = HomeUrl;

        ToggleHotkey ??= new HotkeyConfig
        {
            Modifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT,
            KeyCode = (int)Keys.H
        };

        if (!ToggleHotkey.IsSet)
        {
            ToggleHotkey.Modifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
            ToggleHotkey.KeyCode = (int)Keys.H;
        }

        QuitHotkey ??= new HotkeyConfig();
    }

    public void Save()
    {
        try
        {
            Sanitize();
            Directory.CreateDirectory(DataDirectory);
            var tempPath = SettingsPath + ".tmp";
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, SettingsPath, overwrite: true);
        }
        catch
        {
            // Non-fatal if disk write temporarily fails
        }
    }
}
