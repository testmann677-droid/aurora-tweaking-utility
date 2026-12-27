using System.Windows;
using AuroraTweakingUtility.Windows;

namespace AuroraTweakingUtility;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            new UninstallDialog().Show();
            return;
        }

        new MainWindow().Show();
    }
}
