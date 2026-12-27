using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AuroraTweakingUtility.Interop;
using AuroraTweakingUtility.Services;

namespace AuroraTweakingUtility.Windows;

public partial class UninstallDialog : Window
{
    private bool _working;
    private string? _removedInstallDir;

    public UninstallDialog()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DwmHelper.ApplyWindowAttributes(this);
        Loaded += (_, _) =>
        {
            ContentRoot.RenderTransform = new TranslateTransform(0, 10);
            var ease = Motion.Ease;
            ContentRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Motion.Slow) { EasingFunction = ease });
            ((TranslateTransform)ContentRoot.RenderTransform).BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(10, 0, Motion.Slow) { EasingFunction = ease });
        };
        Closed += (_, _) =>
        {
            if (_removedInstallDir is not null)
            {
                UninstallService.ScheduleFolderRemoval(_removedInstallDir);
            }
        };
    }

    private async void OnUninstallClick(object sender, RoutedEventArgs e)
    {
        if (_working)
        {
            return;
        }

        _working = true;
        UninstallButton.IsEnabled = false;
        CancelButton.IsEnabled = false;
        HeadingText.Text = "Removing Aurora";
        BodyText.Text = "Deleting app files, shortcuts and local data. This takes a moment.";

        try
        {
            _removedInstallDir = await Task.Run(UninstallService.Run);
            HeadingText.Text = "Aurora was removed";
            BodyText.Text = "Aurora Tweaking Utility and its local data are gone. The install folder is deleted when you close this window.";
            UninstallButton.Visibility = Visibility.Collapsed;
            CancelButton.Content = "Close";
            CancelButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            HeadingText.Text = "Could not remove Aurora";
            BodyText.Text = ex.Message;
            UninstallButton.Visibility = Visibility.Collapsed;
            CancelButton.Content = "Close";
            CancelButton.IsEnabled = true;
        }
        finally
        {
            _working = false;
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        if (!_working)
        {
            Close();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (!_working)
        {
            Close();
        }
    }
}
