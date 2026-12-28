using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace AuroraTweakingUtility.Services;

/// <summary>
/// Catches unhandled errors, writes them to a log file, and shows a readable message
/// instead of closing the app without a word.
/// </summary>
public static class CrashReporter
{
    public static string LogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AuroraTweakingUtility",
        "logs");

    public static string LogFile => Path.Combine(LogDirectory, "error.log");

    public const string ErrorWindowTitle = "Aurora Tweaking Utility - Error";

    public static void Attach(Application app)
    {
        app.DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    public static void ReportStartup(Exception exception)
    {
        Write("Startup", exception);
        MessageBox.Show(
            "Aurora Tweaking Utility could not start.\n\n" + Describe(exception) + "\n\nThe details were saved to:\n" + LogFile,
            ErrorWindowTitle,
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Write("UI", e.Exception);
        MessageBox.Show(
            "Something went wrong.\n\n" + Describe(e.Exception) + "\n\nThe app keeps running. Details were saved to:\n" + LogFile,
            ErrorWindowTitle,
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            Write("Background", exception);
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Write("Task", e.Exception);
        e.SetObserved();
    }

    public static void WriteHandled(string scope, Exception exception) => Write(scope, exception);

    private static string Describe(Exception exception)
    {
        var builder = new StringBuilder();
        Exception? current = exception;
        for (var depth = 0; current is not null && depth < 5; depth++)
        {
            if (depth > 0)
            {
                builder.Append("\nCaused by: ");
            }

            builder.Append(current.Message);
            current = current.InnerException;
        }

        return builder.ToString();
    }

    private static void Write(string scope, Exception exception)
    {
        var entry = new StringBuilder()
            .Append('[').Append(DateTimeOffset.Now.ToString("O")).Append("] ").AppendLine(scope)
            .AppendLine(exception.ToString())
            .AppendLine()
            .ToString();

        try
        {
            Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(LogFile, entry, Encoding.UTF8);
        }
        catch (Exception)
        {
            // Logging is best effort. The message box still shows the error.
        }
    }
}
