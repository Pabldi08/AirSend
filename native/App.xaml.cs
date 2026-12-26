using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.UI.Xaml;

namespace AirSend;

public partial class App : Application
{
    private const string InstanceName = @"Local\AirSend.SingleInstance";
    private const string ShowName = @"Local\AirSend.ShowWindow";
    // Held for the whole life of the process.
    private static Mutex? instance;
    private static EventWaitHandle? showRequested;
    private MainWindow? window;

    public App()
    {
        // The app keeps running in the tray, so a second launch only brings its window back.
        if (!ClaimInstance()) Environment.Exit(0);
        InitializeComponent();
        UnhandledException += (_, args) => OnCrash(args.Exception);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.Activate();
        ThreadPool.RegisterWaitForSingleObject(showRequested!,
            (_, _) => window.DispatcherQueue.TryEnqueue(window.ShowWindow), null, Timeout.Infinite, false);
    }

    private static bool ClaimInstance()
    {
        try
        {
            instance = new Mutex(true, InstanceName, out var first);
            showRequested = new EventWaitHandle(false, EventResetMode.AutoReset, ShowName);
            if (first) return true;
            AllowSetForegroundWindow(-1);
            showRequested.Set();
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            // Another instance is running with administrator rights and cannot be reached.
            return false;
        }
    }

    private static void OnCrash(Exception error)
    {
        try
        {
            var logs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ConexionAirPlay", "logs");
            Directory.CreateDirectory(logs);
            File.WriteAllText(Path.Combine(logs, "crash.log"), $"{DateTime.UtcNow:O} AirSend {AppInfo.Version}\n{error}\n");
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException) { }
        // Windows still ends and reports the process. This restores muted outputs and releases the speaker first.
        NativeEngine.Shutdown();
    }

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);
}
