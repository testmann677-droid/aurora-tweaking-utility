using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using AuroraTweakingUtility.Data;
using AuroraTweakingUtility.Services;
using AuroraTweakingUtility.Windows;

namespace AuroraTweakingUtility;

public partial class App : Application
{
    public static TweakService Tweaks { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CrashReporter.Attach(this);

        if (e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            if (!IsElevated())
            {
                RelaunchElevated("--uninstall");
                Shutdown();
                return;
            }

            try
            {
                new UninstallDialog().Show();
            }
            catch (Exception ex)
            {
                CrashReporter.ReportStartup(ex);
                Shutdown(1);
            }
            return;
        }

        try
        {
            AuroraShared.Loc.Load();
            TweakCatalog.Build();
            Tweaks = new TweakService();
            Tweaks.RegisterCards(TweakCatalog.AllCards);
            new MainWindow().Show();
        }
        catch (Exception ex)
        {
            CrashReporter.ReportStartup(ex);
            Shutdown(1);
        }
    }

    private static bool IsElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void RelaunchElevated(string arguments)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = arguments,
                Verb = "runas",
                UseShellExecute = true,
            });
        }
        catch (Exception)
        {
            // The user declined the elevation prompt. Nothing else to do.
        }
    }
}
