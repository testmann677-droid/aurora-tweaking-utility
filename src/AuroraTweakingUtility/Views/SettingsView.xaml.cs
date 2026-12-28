using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using AuroraShared;

namespace AuroraTweakingUtility.Views;

/// <summary>Settings tab. For now it only holds the language.</summary>
public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        TitleText.Text = Loc.T("nav.settings", "Settings");
        SubtitleText.Text = Loc.T("settings.subtitle", "Choose the language for Aurora.");
        LanguageLabel.Text = Loc.T("settings.language", "Language");

        foreach (var (code, name) in Loc.Languages)
        {
            var option = new RadioButton
            {
                Content = name,
                GroupName = "LanguageChoice",
                Style = (Style)FindResource("TabButtonStyle"),
                Height = 36,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                FontSize = 13,
                IsChecked = code == Loc.Code,
            };
            AutomationProperties.SetName(option, "Language " + name);
            option.Checked += (_, _) => Loc.SetLanguage(code);
            LanguagePanel.Children.Add(option);
        }
    }
}
