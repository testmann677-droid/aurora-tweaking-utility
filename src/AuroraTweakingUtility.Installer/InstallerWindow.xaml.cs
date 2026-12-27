using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Installer.Interop;
using AuroraTweakingUtility.Installer.Services;
using Microsoft.Win32;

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

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var info = InstallService.Detect();
        _isUpdate = info.IsUpdate;
        _installDir = info.InstallDir;
        _installedDir = info.InstallDir;
        FolderTextBox.Text = info.InstallDir;

        if (_isUpdate)
        {
            FolderTextBox.IsReadOnly = true;
            FolderTextBox.Foreground = (Brush)FindResource("TextSecondaryBrush");
            BrowseButton.IsEnabled = false;
            var sameVersion = string.Equals(info.ExistingVersion, InstallService.Version, StringComparison.OrdinalIgnoreCase);
            SubtitleText.Text = info.ExistingVersion is null
                ? "Update"
                : sameVersion ? $"Version {info.ExistingVersion}" : $"Update from version {info.ExistingVersion}";
            FooterNote.Text = info.ExistingVersion is null || sameVersion
                ? "Aurora Tweaking Utility is already installed. Setup will update it in place."
                : $"Version {info.ExistingVersion} is installed. Setup will update it to version {InstallService.Version}.";
            PrimaryLabel.Text = "Update";
            System.Windows.Automation.AutomationProperties.SetName(PrimaryButton, "Update");
        }
        else
        {
            SubtitleText.Text = "Tweaking Utility";
            FooterNote.Text = "By continuing, you install Aurora Tweaking Utility on this PC. Windows 10 and 11, 64-bit.";
            PrimaryLabel.Text = "Install";
        }

        AnimateWindowIn();
        AnimatePageIn(WelcomePage);
        FadeSlideIn(WelcomeBrand, 60, 12, 300);
        FadeSlideIn(WelcomeFooter, 130, 12, 300);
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
        foreach (var candidate in new FrameworkElement[] { WelcomePage, ProgressPage, DonePage })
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

        _installing = true;
        PrimaryButton.IsEnabled = false;
        BrowseButton.IsEnabled = false;
        FolderTextBox.IsReadOnly = true;

        StatusText.Text = _isUpdate ? "Updating Aurora..." : "Installing Aurora...";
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
            DoneTitle.Text = _isUpdate ? "Aurora is up to date" : "Aurora is ready";
            DoneSubtitle.Text = $"Aurora Tweaking Utility {InstallService.Version} is installed on this PC.";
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
