using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using AuroraTweakingUtility.Services;
using AuroraShared;

namespace AuroraTweakingUtility.Views;

/// <summary>Settings tab. Holds the language, click sounds and the auto updater.</summary>
public partial class SettingsView : UserControl
{
    private bool _loading;
    private bool _checkingUpdates;
    private bool _downloadingUpdate;

    public SettingsView()
    {
        InitializeComponent();
        _loading = true;

        TitleText.Text = Loc.T("nav.settings", "Settings");
        SubtitleText.Text = Loc.Code == "en"
            ? "Language, click sounds and updates."
            : Loc.T("settings.subtitle", "Choose the language for Aurora and how clicks sound.");
        LanguageLabel.Text = Loc.T("settings.language", "Language");
        SoundLabel.Text = Loc.T("settings.sounds", "Click sounds");
        SoundTitle.Text = Loc.T("settings.clickSounds", "Click sounds");
        SoundHint.Text = Loc.T("settings.clickSoundsHint", "Play a short sound when you press a button or a card.");
        SoundChoiceLabel.Text = Loc.T("settings.soundChoice", "Sound");
        VolumeLabel.Text = Loc.T("settings.soundVolume", "Volume");
        UpdatesLabel.Text = Loc.T("settings.updates", "Updates");
        UpdateTitle.Text = Loc.T("settings.autoUpdater", "Auto updater");
        UpdateHint.Text = Loc.T("settings.autoUpdaterHint", "Check for a new version when Aurora starts.");

        foreach (var (code, name) in Loc.Languages)
        {
            var option = new RadioButton
            {
                Content = name,
                GroupName = "LanguageChoice",
                Style = (Style)FindResource("SettingsRowStyle"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsChecked = code == Loc.Code,
            };
            AutomationProperties.SetName(option, "Language " + name);
            option.Checked += (_, _) => Loc.SetLanguage(code);
            LanguagePanel.Children.Add(option);
        }

        SoundToggle.IsChecked = ClickSoundService.Enabled;
        VolumeSlider.Value = ClickSoundService.VolumePercent;
        VolumeValue.Text = $"{ClickSoundService.VolumePercent}%";

        for (var index = 1; index <= ClickSoundService.SoundCount; index++)
        {
            var sound = index;
            var name = ClickSoundService.SoundName(sound);
            var option = new RadioButton
            {
                Content = name,
                GroupName = "SoundChoice",
                Style = (Style)FindResource("SettingsRowStyle"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsChecked = ClickSoundService.SoundIndex == sound,
            };
            AutomationProperties.SetName(option, "Click sound " + name);
            option.Checked += (_, _) =>
            {
                if (_loading)
                {
                    return;
                }
                ClickSoundService.SetSound(sound);
                ClickSoundService.PlayClick();
            };
            SoundPanel.Children.Add(option);
        }

        SoundToggle.Checked += (_, _) =>
        {
            if (_loading)
            {
                return;
            }
            ClickSoundService.SetEnabled(true);
            ClickSoundService.PlayClick();
        };
        SoundToggle.Unchecked += (_, _) =>
        {
            if (_loading)
            {
                return;
            }
            ClickSoundService.SetEnabled(false);
        };
        VolumeSlider.ValueChanged += (_, e) =>
        {
            if (_loading)
            {
                return;
            }
            var volume = (int)Math.Round(e.NewValue);
            ClickSoundService.SetVolume(volume);
            VolumeValue.Text = $"{volume}%";
        };

        // Updates card: show the current tier and version at once, and any update already found.
        TierBadgeText.Text = AppEdition.Name;
        TierBadge.Background = (Brush)FindResource(AppEdition.TierSurfaceKey);
        TierBadge.BorderBrush = (Brush)FindResource(AppEdition.TierBorderKey);
        TierBadgeText.Foreground = (Brush)FindResource(AppEdition.TierBrushKey);
        VersionLine.Text = $"Version {AppEdition.Version}";
        AutoUpdateToggle.IsChecked = UpdateService.IsAutoUpdateEnabled();
        SyncUpdateState();
        UpdateService.Changed += OnUpdateServiceChanged;
        Unloaded += (_, _) => UpdateService.Changed -= OnUpdateServiceChanged;
        Loaded += (_, _) => SyncUpdateState();

        AutoUpdateToggle.Checked += (_, _) =>
        {
            if (_loading)
            {
                return;
            }
            UpdateService.SetAutoUpdateEnabled(true);
        };
        AutoUpdateToggle.Unchecked += (_, _) =>
        {
            if (_loading)
            {
                return;
            }
            UpdateService.SetAutoUpdateEnabled(false);
        };

        _loading = false;
    }

    private void OnTestSoundClick(object sender, RoutedEventArgs e) => ClickSoundService.PlayClick();

    private void OnUpdateServiceChanged()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(SyncUpdateState));
            return;
        }
        SyncUpdateState();
    }

    private void SyncUpdateState()
    {
        if (_checkingUpdates || _downloadingUpdate)
        {
            return;
        }
        if (UpdateService.AvailableUpdate is { } available)
        {
            UpdateStatus.Text = $"Version {available.Version} is available.";
            UpdateNowButton.IsEnabled = true;
        }
        else if (UpdateService.HasChecked)
        {
            UpdateStatus.Text = UpdateService.LastError is null
                ? "You are up to date."
                : UpdateService.LastError;
            UpdateNowButton.IsEnabled = false;
        }
        else
        {
            UpdateStatus.Text = $"You are on version {AppEdition.Version}.";
            UpdateNowButton.IsEnabled = false;
        }
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        if (_checkingUpdates || _downloadingUpdate)
        {
            return;
        }

        _checkingUpdates = true;
        CheckUpdatesButton.IsEnabled = false;
        UpdateNowButton.IsEnabled = false;
        UpdateStatus.Text = "Checking for updates…";

        try
        {
            var update = await UpdateService.CheckForUpdatesAsync().ConfigureAwait(true);
            if (update is not null)
            {
                UpdateStatus.Text = $"Version {update.Version} is available.";
                UpdateNowButton.IsEnabled = true;
            }
            else
            {
                UpdateStatus.Text = "You are up to date.";
            }
        }
        catch (Exception ex)
        {
            UpdateStatus.Text = ex is InvalidOperationException && !string.IsNullOrWhiteSpace(ex.Message)
                ? ex.Message
                : "Could not check for updates. Check your internet connection and try again.";
            UpdateNowButton.IsEnabled = UpdateService.AvailableUpdate is not null;
        }
        finally
        {
            _checkingUpdates = false;
            CheckUpdatesButton.IsEnabled = true;
        }
    }

    private async void OnUpdateNowClick(object sender, RoutedEventArgs e)
    {
        if (_checkingUpdates || _downloadingUpdate)
        {
            return;
        }

        var update = UpdateService.AvailableUpdate;
        if (update is null)
        {
            UpdateStatus.Text = "Check for updates first.";
            return;
        }

        _downloadingUpdate = true;
        CheckUpdatesButton.IsEnabled = false;
        UpdateNowButton.IsEnabled = false;
        UpdateStatus.Text = "Downloading update… 0%";

        var launched = false;
        try
        {
            var progress = new Progress<double>(percent =>
            {
                if (_downloadingUpdate && !launched)
                {
                    UpdateStatus.Text = $"Downloading update… {Math.Clamp(percent, 0, 100):0}%";
                }
            });
            var path = await UpdateService.DownloadUpdateAsync(update, progress).ConfigureAwait(true);
            UpdateStatus.Text = "Starting the updater…";
            UpdateService.LaunchInstaller(path);
            launched = true;
            await Task.Delay(350).ConfigureAwait(true);
            Application.Current?.MainWindow?.Close();
        }
        catch (Exception ex)
        {
            var message = string.IsNullOrWhiteSpace(ex.Message) ? "unknown error" : ex.Message;
            UpdateStatus.Text = "Update failed: " + message;
        }
        finally
        {
            _downloadingUpdate = false;
            CheckUpdatesButton.IsEnabled = true;
            UpdateNowButton.IsEnabled = !launched && UpdateService.AvailableUpdate is not null;
        }
    }
}
