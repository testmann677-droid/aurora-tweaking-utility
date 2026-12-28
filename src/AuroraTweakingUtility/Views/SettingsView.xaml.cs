using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using AuroraTweakingUtility.Services;
using AuroraShared;

namespace AuroraTweakingUtility.Views;

/// <summary>Settings tab. Holds the language, click sound choice, sound on/off and volume.</summary>
public partial class SettingsView : UserControl
{
    private bool _loading;

    public SettingsView()
    {
        InitializeComponent();
        _loading = true;

        TitleText.Text = Loc.T("nav.settings", "Settings");
        SubtitleText.Text = Loc.T("settings.subtitle", "Choose the language for Aurora and how clicks sound.");
        LanguageLabel.Text = Loc.T("settings.language", "Language");
        SoundLabel.Text = Loc.T("settings.sounds", "Click sounds");
        SoundTitle.Text = Loc.T("settings.clickSounds", "Click sounds");
        SoundHint.Text = Loc.T("settings.clickSoundsHint", "Play a short sound when you press a button or a card.");
        SoundChoiceLabel.Text = Loc.T("settings.soundChoice", "Sound");
        VolumeLabel.Text = Loc.T("settings.soundVolume", "Volume");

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

        _loading = false;
    }

    private void OnTestSoundClick(object sender, RoutedEventArgs e) => ClickSoundService.PlayClick();
}
