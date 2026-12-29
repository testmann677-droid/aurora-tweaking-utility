using System.IO;
using System.Windows.Media;

namespace AuroraTweakingUtility.Services;

/// <summary>
/// Click sounds for buttons and cards. The sounds come from the Prefire repo
/// (sounds/hover-1, hover-2 and hover-3). Settings persist in LocalAppData.
/// </summary>
public static class ClickSoundService
{
    public const int SoundCount = 3;
    private const int DefaultVolume = 55;

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AuroraTweakingUtility",
        "click-sounds.txt");

    private static readonly MediaPlayer?[] Players = new MediaPlayer?[SoundCount];
    private static bool _loaded;
    private static bool _enabled = true;
    private static int _soundIndex = 1;
    private static int _volumePercent = DefaultVolume;

    public static event Action? Changed;

    public static bool Enabled
    {
        get
        {
            EnsureLoaded();
            return _enabled;
        }
    }

    public static int SoundIndex
    {
        get
        {
            EnsureLoaded();
            return _soundIndex;
        }
    }

    public static int VolumePercent
    {
        get
        {
            EnsureLoaded();
            return _volumePercent;
        }
    }

    public static string SoundName(int index) => index switch
    {
        2 => "Click 2",
        3 => "Click 3",
        _ => "Click 1",
    };

    public static void SetEnabled(bool enabled)
    {
        EnsureLoaded();
        if (_enabled == enabled)
        {
            return;
        }
        _enabled = enabled;
        Save();
        Changed?.Invoke();
    }

    public static void SetSound(int index)
    {
        EnsureLoaded();
        index = Math.Clamp(index, 1, SoundCount);
        if (_soundIndex == index)
        {
            return;
        }
        _soundIndex = index;
        Save();
        Changed?.Invoke();
    }

    public static void SetVolume(int percent)
    {
        EnsureLoaded();
        percent = Math.Clamp(percent, 0, 100);
        if (_volumePercent == percent)
        {
            return;
        }
        _volumePercent = percent;
        Save();
        Changed?.Invoke();
    }

    /// <summary>
    /// Opens all three click sounds once on the UI thread so the first click does not wait for
    /// the WAV files to load. Safe to call more than once.
    /// </summary>
    public static void WarmUp()
    {
        EnsureLoaded();
        try
        {
            for (var index = 1; index <= SoundCount; index++)
            {
                Players[index - 1] ??= CreatePlayer(index);
            }
        }
        catch
        {
            // A missing or broken sound file must never stop the app.
        }
    }

    /// <summary>Plays the chosen click sound once. Must be called on the UI thread.</summary>
    public static void PlayClick()
    {
        EnsureLoaded();
        if (!_enabled)
        {
            return;
        }

        try
        {
            var index = Math.Clamp(_soundIndex, 1, SoundCount);
            var player = Players[index - 1] ??= CreatePlayer(index);
            player.Volume = Math.Clamp(_volumePercent / 100.0, 0.0, 1.0);
            player.Position = TimeSpan.Zero;
            player.Play();
        }
        catch
        {
            // A missing or broken sound file must never stop the app.
        }
    }

    private static MediaPlayer CreatePlayer(int index)
    {
        var player = new MediaPlayer();
        player.Open(new Uri($"pack://application:,,,/Assets/Sounds/click-{index}.wav", UriKind.Absolute));
        return player;
    }

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }
        _loaded = true;
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return;
            }
            foreach (var line in File.ReadAllLines(SettingsPath))
            {
                var parts = line.Split('=', 2);
                if (parts.Length != 2)
                {
                    continue;
                }
                var value = parts[1].Trim();
                switch (parts[0].Trim().ToLowerInvariant())
                {
                    case "enabled":
                        _enabled = !value.Equals("false", StringComparison.OrdinalIgnoreCase) && value != "0";
                        break;
                    case "sound":
                        if (int.TryParse(value, out var sound))
                        {
                            _soundIndex = Math.Clamp(sound, 1, SoundCount);
                        }
                        break;
                    case "volume":
                        if (int.TryParse(value, out var volume))
                        {
                            _volumePercent = Math.Clamp(volume, 0, 100);
                        }
                        break;
                }
            }
        }
        catch
        {
            // Use defaults when the settings file is broken.
        }
    }

    private static void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllLines(SettingsPath,
            [
                "enabled=" + (_enabled ? "true" : "false"),
                "sound=" + _soundIndex,
                "volume=" + _volumePercent,
            ]);
        }
        catch
        {
            // Best effort; the settings still hold for this session.
        }
    }
}
