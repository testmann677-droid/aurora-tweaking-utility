using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Installer.Interop;
using AuroraTweakingUtility.Installer.Services;
using Microsoft.Win32;
using AppEditionInfo = AuroraTweakingUtility.Installer.Services.SetupEdition;

namespace AuroraTweakingUtility.Installer;

public partial class InstallerWindow : Window
{
    private bool _installing;
    private bool _isUpdate;
    private string _installDir = string.Empty;
    private string _installedDir = string.Empty;

    public InstallerWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DwmHelper.ApplyWindowAttributes(this);
        Loaded += OnLoaded;
    }

    private InstallInfo? _info;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _info = InstallService.Detect();
        _isUpdate = _info.IsUpdate;
        _installDir = _info.InstallDir;
        _installedDir = _info.InstallDir;
        FolderTextBox.Text = _info.InstallDir;

        AuroraShared.Loc.Load();
        BuildLanguageButtons();
        ApplyLanguage();
        ApplyTierVisuals();
        AnimateWindowIn();

        // Started by the in-app updater with --update: go straight to installing the update.
        if (IsUpdateLaunch() && _info.IsUpdate)
        {
            StartAutomaticUpdate();
            return;
        }

        AnimatePageIn(LanguagePage);
    }

    private static bool IsUpdateLaunch() =>
        Environment.GetCommandLineArgs().Any(arg => arg.Equals("--update", StringComparison.OrdinalIgnoreCase));

    private void ApplyTierVisuals()
    {
        var (tierColor, surfaceColor, borderColor) = AppEditionInfo.NameCurrent switch
        {
            "Basic" => ("#CFCFCF", "#242424", "#4A4A4A"),
            "Advanced" => ("#F2C94C", "#2A2412", "#6B5720"),
            _ => ("#C09CFF", "#251A3D", "#563A91"),
        };
        var textBrush = Freeze(tierColor);
        var surfaceBrush = Freeze(surfaceColor);
        var borderBrush = Freeze(borderColor);

        foreach (var (badge, label) in new[]
                 {
                     (LanguageTierBadge, LanguageTierText),
                     (CongratsTierBadge, CongratsTierText),
                     (WelcomeTierBadge, WelcomeTierText),
                 })
        {
            badge.Background = surfaceBrush;
            badge.BorderBrush = borderBrush;
            label.Foreground = textBrush;
            label.Text = AppEditionInfo.NameCurrent;
        }

        var versionText = $"Version {InstallService.Version}";
        LanguageVersionText.Text = versionText;
        WelcomeVersionText.Text = versionText;
    }

    private static Brush Freeze(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    private async void StartAutomaticUpdate()
    {
        var targetDir = _info?.InstallDir ?? _installDir;
        await RunInstallAsync(targetDir);
    }

    private void BuildLanguageButtons()
    {
        LanguagePanel.Children.Clear();
        foreach (var (code, name) in AuroraShared.Loc.Languages)
        {
            var button = new System.Windows.Controls.Button
            {
                Content = name,
                Style = (Style)FindResource("SubtleButton"),
                Width = 184,
                Height = 40,
                Margin = new Thickness(5),
                Tag = code,
                FontSize = 13,
            };
            System.Windows.Automation.AutomationProperties.SetName(button, "Setup language " + name);
            button.Click += OnLanguageClick;
            LanguagePanel.Children.Add(button);
        }
    }

    private void OnLanguageClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: string code })
        {
            AuroraShared.Loc.SetLanguage(code, save: true);
            ApplyLanguage();
            var info = _info ?? InstallService.Detect();
            var oldEdition = InstallService.DetectInstalledEdition(info.InstallDir);
            if (info.IsUpdate && AppEditionInfo.RankOf(oldEdition) >= 0 && AppEditionInfo.RankOf(oldEdition) < AppEditionInfo.RankCurrent)
            {
                CongratsTitle.Text = AuroraShared.Loc.F("setup.congrats", "Congratulations on acquiring Aurora Tweaks {0}", AppEditionInfo.NameCurrent);
                CongratsBody.Text = AuroraShared.Loc.T("setup.congratsBody", "Your copy updates in place. Your applied tweaks stay.");
                CongratsButton.Content = AuroraShared.Loc.T("setup.continue", "Continue");
                AnimatePageIn(CongratsPage);
                return;
            }
            ShowWelcome();
        }
    }

    private void OnCongratsContinue(object sender, RoutedEventArgs e) => ShowWelcome();

    private void ShowWelcome()
    {
        var info = _info ?? InstallService.Detect();
        ApplyTierVisuals();
        if (info.IsUpdate)
        {
            FolderTextBox.IsReadOnly = true;
            FolderTextBox.Foreground = (Brush)FindResource("TextSecondaryBrush");
            BrowseButton.IsEnabled = false;
            var sameVersion = string.Equals(info.ExistingVersion, InstallService.Version, StringComparison.OrdinalIgnoreCase);
            SubtitleText.Text = info.ExistingVersion is null
                ? "Update"
                : sameVersion
                    ? AuroraShared.Loc.T("setup.updateInPlace", "Ready to update in place")
                    : $"Update from version {info.ExistingVersion}";
            PrimaryLabel.Text = AuroraShared.Loc.T("setup.update", "Update");
            System.Windows.Automation.AutomationProperties.SetName(PrimaryButton, "Update");
        }
        else
        {
            SubtitleText.Text = AuroraShared.Loc.T("setup.welcomeSubtitle", "Tweaking Utility");
            PrimaryLabel.Text = AuroraShared.Loc.T("setup.install", "Install");
            System.Windows.Automation.AutomationProperties.SetName(PrimaryButton, "Install");
        }

        AnimatePageIn(WelcomePage);
        FadeSlideIn(WelcomeBrand, 60, 12, 300);
        FadeSlideIn(WelcomeFooter, 130, 12, 300);
    }

    private void ApplyLanguage()
    {
        TitleBarText.Text = $"Aurora Tweaks {AppEditionInfo.NameCurrent} Setup · v{InstallService.Version}";
        LangTitle.Text = AuroraShared.Loc.T("setup.chooseLanguage", "Choose your language");
        FolderLabel.Text = AuroraShared.Loc.T("setup.folder", "Installation folder");
        BrowseButton.Content = AuroraShared.Loc.T("setup.browse", "Browse");
        DoneCloseButton.Content = AuroraShared.Loc.T("common.close", "Close");
        DoneOpenLabel.Text = AuroraShared.Loc.T("setup.open", "Open Aurora");
        if (_info is { IsUpdate: false })
        {
            PrimaryLabel.Text = AuroraShared.Loc.T("setup.install", "Install");
        }
    }

    private void AnimateWindowIn()
    {
        WindowRoot.Opacity = 0;
        WindowRoot.RenderTransform = new TranslateTransform(0, 8);

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        WindowRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
        ((TranslateTransform)WindowRoot.RenderTransform).BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
    }

    private static void FadeSlideIn(FrameworkElement element, int delayMs, double fromY, double durationMs)
    {
        element.RenderTransform = new TranslateTransform(0, fromY);
        element.Opacity = 0;

        var delay = TimeSpan.FromMilliseconds(delayMs);
        var duration = TimeSpan.FromMilliseconds(durationMs);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { BeginTime = delay, EasingFunction = ease });
        ((TranslateTransform)element.RenderTransform).BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(fromY, 0, duration) { BeginTime = delay, EasingFunction = ease });
    }

    private void AnimateDoneBadge()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(320);
        DoneBadgeScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.7, 1, duration) { EasingFunction = ease });
        DoneBadgeScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.7, 1, duration) { EasingFunction = ease });
    }

    private void AnimatePageIn(FrameworkElement page)
    {
        foreach (var candidate in new FrameworkElement[] { LanguagePage, CongratsPage, WelcomePage, ProgressPage, DonePage })
        {
            if (ReferenceEquals(candidate, page))
            {
                continue;
            }

            candidate.BeginAnimation(OpacityProperty, null);
            candidate.Visibility = Visibility.Collapsed;
        }

        page.Visibility = Visibility.Visible;
        page.Opacity = 0;

        var translate = page.RenderTransform as TranslateTransform;
        if (translate is null)
        {
            translate = new TranslateTransform();
            page.RenderTransform = translate;
        }

        translate.BeginAnimation(TranslateTransform.YProperty, null);
        translate.Y = 12;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(230);
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, duration) { EasingFunction = ease });
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        if (_isUpdate)
        {
            return;
        }

        var initial = Directory.Exists(_installDir)
            ? _installDir
            : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        var dialog = new OpenFolderDialog
        {
            Title = "Choose an installation folder",
            InitialDirectory = initial,
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) != true || string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            return;
        }

        var chosen = dialog.FolderName.TrimEnd(Path.DirectorySeparatorChar);
        if (!string.Equals(Path.GetFileName(chosen), InstallService.AppName, StringComparison.OrdinalIgnoreCase))
        {
            chosen = Path.Combine(chosen, InstallService.AppName);
        }

        _installDir = chosen;
        FolderTextBox.Text = chosen;
    }

    private async void OnInstallClick(object sender, RoutedEventArgs e)
    {
        if (_installing)
        {
            return;
        }

        var raw = FolderTextBox.Text.Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(raw) || !Path.IsPathFullyQualified(raw))
        {
            ShowError("Choose a full folder path, such as C:\\Program Files\\Aurora Tweaking Utility.");
            return;
        }

        var targetDir = Path.GetFullPath(raw).TrimEnd(Path.DirectorySeparatorChar);
        var root = Path.GetPathRoot(targetDir)?.TrimEnd(Path.DirectorySeparatorChar);
        if (string.Equals(targetDir, root, StringComparison.OrdinalIgnoreCase))
        {
            ShowError("Choose a folder for Aurora, not the root of a drive.");
            return;
        }

        await RunInstallAsync(targetDir);
    }

    private async Task RunInstallAsync(string targetDir)
    {
        if (_installing)
        {
            return;
        }

        _installing = true;
        PrimaryButton.IsEnabled = false;
        BrowseButton.IsEnabled = false;
        FolderTextBox.IsReadOnly = true;

        StatusText.Text = _isUpdate
            ? AuroraShared.Loc.T("setup.updating", "Updating Aurora...")
            : AuroraShared.Loc.T("setup.installing", "Installing Aurora...");
        ProgressHint.Text = _isUpdate
            ? "Aurora closes briefly during the update. Your settings stay in place."
            : "This usually takes a few seconds.";
        SetProgress(0, StatusText.Text);
        AnimatePageIn(ProgressPage);

        var progress = new Progress<InstallStatus>(status => SetProgress(status.Percent, status.Message));

        try
        {
            await InstallService.InstallAsync(targetDir, progress);
            _installedDir = targetDir;
            DoneTitle.Text = _isUpdate
                ? AuroraShared.Loc.T("setup.upToDate", "Aurora is up to date")
                : AuroraShared.Loc.T("setup.ready", "Aurora is ready");
            DoneSubtitle.Text = AuroraShared.Loc.F("setup.installed", "Aurora Tweaking Utility {0} is installed on this PC.", InstallService.Version);
            SetProgress(100, "Done");
            await Task.Delay(420);
            AnimatePageIn(DonePage);
            AnimateDoneBadge();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            _installing = false;
        }
    }

    private void SetProgress(double percent, string status)
    {
        percent = Math.Clamp(percent, 0, 100);
        PercentText.Text = $"{(int)Math.Round(percent)}%";
        if (!string.IsNullOrWhiteSpace(status))
        {
            StatusText.Text = status;
        }

        var animation = new DoubleAnimation(percent / 100.0, TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        ProgressScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorPanel.BeginAnimation(OpacityProperty, null);
        ErrorPanel.Opacity = 0;
        ErrorPanel.Visibility = Visibility.Visible;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        ErrorPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
    }

    private void OnOpenClick(object sender, RoutedEventArgs e)
    {
        try
        {
            InstallService.Launch(_installedDir);
            Close();
        }
        catch (Exception ex)
        {
            ShowError("Aurora was installed, but it could not start. " + ex.Message);
        }
    }

    private void OnDoneCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (!_installing)
        {
            Close();
        }
    }

    private void OnErrorCloseClick(object sender, RoutedEventArgs e) => DismissErrorOrClose();

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || _installing)
        {
            return;
        }

        if (ErrorPanel.Visibility == Visibility.Visible)
        {
            DismissErrorOrClose();
        }
        else
        {
            Close();
        }
        e.Handled = true;
    }

    private void DismissErrorOrClose()
    {
        if (WelcomePage.Visibility == Visibility.Visible)
        {
            ErrorPanel.BeginAnimation(OpacityProperty, null);
            ErrorPanel.Opacity = 0;
            ErrorPanel.Visibility = Visibility.Collapsed;
            return;
        }

        Close();
    }
}
