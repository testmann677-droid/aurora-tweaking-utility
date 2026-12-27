using System.Windows;

namespace AuroraTweakingUtility.Installer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        new InstallerWindow().Show();
    }
}
