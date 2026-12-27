using System.Windows;
using System.Windows.Controls;
using AuroraTweakingUtility.Data;

namespace AuroraTweakingUtility.Views;

public partial class HomeView : UserControl
{
    public event Action<string>? NavigateRequested;
    public event Action<string>? ToastRequested;

    public HomeView()
    {
        InitializeComponent();
    }

    public void RefreshStats()
    {
        var on = TweakCatalog.Pages
            .SelectMany(page => page.Tabs)
            .SelectMany(tab => tab.Cards)
            .Count(card => card.IsOn);

        TweaksCountText.Text = on.ToString();
        TweaksHintText.Text = on switch
        {
            0 => "Nothing applied yet.",
            1 => "1 tweak switched on in this preview.",
            _ => $"{on} tweaks switched on in this preview.",
        };
    }

    private void OnGeneralClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("general");

    private void OnNetworkClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("network");

    private void OnDebloatClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("debloat");

    private void OnBackupClick(object sender, RoutedEventArgs e) =>
        ToastRequested?.Invoke("Preview build — backups are not connected yet. No system changes were made.");
}
