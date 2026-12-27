using System.Windows;
using System.Windows.Controls;

namespace AuroraTweakingUtility.Views;

public partial class HomeView : UserControl
{
    public event Action<string>? NavigateRequested;
    public event Action<string>? ToastRequested;

    public HomeView()
    {
        InitializeComponent();
    }

    private void OnGeneralClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("general");

    private void OnNetworkClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("network");

    private void OnDebloatClick(object sender, RoutedEventArgs e) => NavigateRequested?.Invoke("debloat");

    private void OnBackupClick(object sender, RoutedEventArgs e) =>
        ToastRequested?.Invoke("Preview build — backups are not connected yet. No system changes were made.");
}
