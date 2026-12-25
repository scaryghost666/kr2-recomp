using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using KR2Launcher.Services;
using KR2Launcher.ViewModels;
using KR2Launcher.Views;

namespace KR2Launcher
{
    public partial class App : Application
    {
        Mutex single;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Hardware probe child ("--probe <file>"): see Services/HardwareProbe.cs. No window, no mutex.
            if (e.Args.Length == 2 && e.Args[0] == "--probe")
            {
                int code = 1;
                try { code = HardwareProbe.RunProbeToFile(e.Args[1]); } catch (Exception) { code = 1; }
                Shutdown(code);
                return;
            }
            DispatcherUnhandledException += OnUiException;
            AppDomain.CurrentDomain.UnhandledException += (s, a) => WriteCrashLog(a.ExceptionObject as Exception);

            // One launcher at a time.
            single = new Mutex(true, "kr2recomp.KR2Launcher.single", out bool first);
            if (!first)
            {
                MessageBox.Show("The Ken's Rage 2 launcher is already open. Check the taskbar.\n\n" +
                    "If you can't see it, open Task Manager (Ctrl+Shift+Esc), end \"Ken's Rage 2 Recomp Launcher\" and start it again.",
                    "Ken's Rage 2 Recomp Launcher");
                Shutdown();
                return;
            }

            var game = new GameService();
            var vm = new MainViewModel(game);
            var window = new MainWindow(vm);
            MainWindow = window;
            window.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try { single?.ReleaseMutex(); } catch (Exception) { }
            single?.Dispose();
            base.OnExit(e);
        }

        void OnUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            var log = WriteCrashLog(e.Exception);
            MessageBox.Show("Something went wrong in the launcher:\n\n" + e.Exception.Message +
                (log != null ? "\n\nDetails were saved to:\n" + log : ""), "Ken's Rage 2 Recomp Launcher",
                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
            // An error before the window finished opening leaves nothing usable: exit instead of
            // lingering invisibly (which would also block the next start with "already open").
            if (!(MainWindow is MainWindow w && w.IsLoaded && w.IsVisible)) Shutdown(1);
        }

        static string WriteCrashLog(Exception ex)
        {
            if (ex == null) return null;
            try
            {
                var path = Path.Combine(AppContext.BaseDirectory, "launcher-error.log");
                File.AppendAllText(path, DateTime.Now.ToString("u") + "  " + ex + Environment.NewLine + Environment.NewLine);
                return path;
            }
            catch (Exception) { return null; }
        }
    }
}
