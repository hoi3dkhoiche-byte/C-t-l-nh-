using System.Text.Json;

namespace ClientAPP;

public sealed class AppSettings
{
    private static readonly Lazy<AppSettings> _instance = new(() => Load());
    public static AppSettings Instance => _instance.Value;

    private static readonly string SettingsPath = Path.Combine(AppContext.BaseDirectory, "settings.json");

    public bool AnimationsEnabled { get; set; } = true;
    public bool SfxEnabled { get; set; } = true;
    public int BgmVolume { get; set; } = 60;

    public event Action? OnSettingsChanged;

    private sealed class SettingsDto
    {
        public bool AnimationsEnabled { get; set; } = true;
        public bool SfxEnabled { get; set; } = true;
        public int BgmVolume { get; set; } = 60;
    }

    private static AppSettings Load()
    {
        var settings = new AppSettings();
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                var dto = JsonSerializer.Deserialize<SettingsDto>(json);
                if (dto != null)
                {
                    settings.AnimationsEnabled = dto.AnimationsEnabled;
                    settings.SfxEnabled = dto.SfxEnabled;
                    settings.BgmVolume = Math.Clamp(dto.BgmVolume, 0, 100);
                }
            }
        }
        catch
        {
            // Fallback to defaults if settings file is unreadable
        }
        return settings;
    }

    public void Save()
    {
        try
        {
            var dto = new SettingsDto
            {
                AnimationsEnabled = AnimationsEnabled,
                SfxEnabled = SfxEnabled,
                BgmVolume = Math.Clamp(BgmVolume, 0, 100)
            };
            string json = JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Ignore write errors on read-only directories
        }
        OnSettingsChanged?.Invoke();
    }
}

