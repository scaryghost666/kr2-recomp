// Launcher logic for the UI: settings file, launch, first-run setup, DLC, folders.
// No WPF types here, so it stays testable and the views stay thin.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace KR2Launcher.Services
{
    public sealed class SetupProgress
    {
        public string Text = "";
        public double Fraction;   // 0..1
    }

    public sealed class DlcResult
    {
        public readonly List<string> Added = new List<string>();
        public readonly List<string> Skipped = new List<string>();
    }

    public sealed class GameService
    {
        public const string LauncherVersion = "2.0.0";
        public const string RecompVersion = "1.2";

        readonly Planner.RealFileSystem fs = new Planner.RealFileSystem();
        Process running;

        public string BaseDir { get; }
        public string SettingsPath { get; }
        public LauncherSettings Settings { get; private set; }
        /// launcher.ini existed when the launcher started (an existing player, not a fresh install).
        public bool SettingsFileExisted { get; }
        /// Set when launcher.ini couldn't be read; the broken file is kept as launcher.ini.bad.
        public string SettingsLoadError { get; private set; }

        /// Raised on a worker thread when a game started by this launcher exits (argument: exit code).
        public event Action<int> GameExited;

        public GameService()
        {
            // AppContext.BaseDirectory is the folder of the launcher exe, also for a single-file build.
            BaseDir = Path.GetFullPath(AppContext.BaseDirectory);
            SettingsPath = Path.Combine(BaseDir, LauncherSettings.FileName);
            SettingsFileExisted = File.Exists(SettingsPath);
            Settings = LoadSettings(out var loadError);
            if (loadError != null)
            {
                // Keep the unreadable file for reference and start from safe defaults.
                try { File.Copy(SettingsPath, SettingsPath + ".bad", true); } catch (Exception) { }
                SettingsLoadError = loadError;
            }
        }

        LauncherSettings LoadSettings(out string error)
        {
            error = null;
            try
            {
                return LauncherSettings.Load(SettingsPath);
            }
            catch (Exception ex) { error = ex.Message; return new LauncherSettings(); }
        }

        /// Saves `s` as the current settings. Returns an error message, or null on success.
        public string Save(LauncherSettings s)
        {
            try
            {
                s.Save(SettingsPath);
                Settings = s.Clone();
                return null;
            }
            catch (Exception ex) { return "Couldn't save settings to " + SettingsPath + ": " + ex.Message; }
        }

        static string SystemDir64()
        {
            if (!OperatingSystem.IsWindows()) return null;
            return Environment.SystemDirectory;   // this launcher is always a 64-bit process
        }

        public LaunchPlan Plan() { return Plan(Settings); }
        public LaunchPlan Plan(LauncherSettings s) { return Planner.Build(s, BaseDir, fs, SystemDir64()); }

        public string Resolve(string path) { return Planner.Resolve(BaseDir, path); }
        public string MakeRelative(string fullPath) { return Planner.MakeRelative(BaseDir, fullPath); }

        public bool IsRunning
        {
            get
            {
                try { return running != null && !running.HasExited; }
                catch (Exception) { return false; }
            }
        }

        // ---------------- status for the UI ----------------

        public string ExePath => Resolve(Settings.GameExe);
        public string GameDataPath => Resolve(Settings.GameDataDir);

        public bool ExeExists
        {
            get { var p = ExePath; return p.Length > 0 && File.Exists(p); }
        }

        /// True when the executable can actually be opened for reading (exists and not blocked).
        public bool ExeAccessible
        {
            get
            {
                if (!ExeExists) return false;
                try { using (File.Open(ExePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { } return true; }
                catch (Exception) { return false; }
            }
        }

        public bool GameFilesPresent
        {
            get { var d = GameDataPath; return d.Length > 0 && File.Exists(Path.Combine(d, "default.xex")); }
        }

        public string LogsDir => Path.Combine(GameFolder, "logs");

        public string GameFolder
        {
            get
            {
                try { var d = Path.GetDirectoryName(ExePath); return string.IsNullOrEmpty(d) ? BaseDir : d; }
                catch (Exception) { return BaseDir; }
            }
        }

        // ---------------- launch ----------------

        /// Starts the game. Returns null on success, or a message describing why it can't start.
        public string Launch()
        {
            if (IsRunning) return "The game is already running.";
            var plan = Plan();
            if (!plan.CanLaunch)
            {
                var msgs = new List<string>();
                foreach (var c in plan.Checks) if (c.Severity == Severity.Error) msgs.Add(c.Message);
                return string.Join("\n\n", msgs);
            }
            var psi = new ProcessStartInfo
            {
                FileName = plan.ExePath,
                Arguments = CommandLine.Join(plan.Args),
                WorkingDirectory = plan.WorkingDirectory,
                UseShellExecute = false,
            };
            try
            {
                var p = Process.Start(psi);
                if (p == null) return "Windows did not start the game process.";
                running = p;
                p.EnableRaisingEvents = true;
                p.Exited += (s, e) =>
                {
                    int code = 0;
                    try { code = p.ExitCode; } catch (Exception) { }
                    GameExited?.Invoke(code);
                };
                return null;
            }
            catch (Exception ex)
            {
                return "Couldn't start the game:\n" + plan.ExePath + "\n\n" + ex.Message;
            }
        }

        // ---------------- first-run setup ----------------

        public Task SetupFromIsoAsync(string isoPath, IProgress<SetupProgress> progress, CancellationToken cancel)
        {
            var data = Settings.GameDataDir.Trim().Length > 0 ? Settings.GameDataDir.Trim() : "game";
            var outDir = Resolve(data);
            return Task.Run(() =>
            {
                try
                {
                    GameSetup.ExtractIso(isoPath, outDir, p =>
                    {
                        var r = new SetupProgress { Text = p.Stage, Fraction = p.Total > 0 ? (double)p.Done / p.Total : 0 };
                        if (p.Total > 0) r.Text += "   " + (p.Done / 1048576) + " / " + (p.Total / 1048576) + " MB";
                        progress?.Report(r);
                    }, cancel);
                }
                catch (Exception)
                {
                    GameSetup.CleanupPartial(outDir);
                    throw;
                }
                var s = Settings.Clone();
                s.GameDataDir = MakeRelative(outDir);
                var err = Save(s);
                if (err != null) throw new IOException(err);
            }, cancel);
        }

        // ---------------- DLC ----------------

        public DlcResult AddDlc(IEnumerable<string> files)
        {
            var result = new DlcResult();
            var dlcDir = Path.Combine(GameFolder, "dlc");
            foreach (var f in files)
            {
                var problem = GameSetup.CheckDlcPackage(f, out var name);
                if (problem != null) { result.Skipped.Add(Path.GetFileName(f) + ": " + problem); continue; }
                try
                {
                    Directory.CreateDirectory(dlcDir);
                    var dest = Path.Combine(dlcDir, Path.GetFileName(f));
                    if (File.Exists(dest) && new FileInfo(dest).Length == new FileInfo(f).Length) { result.Added.Add(name + " (already added)"); continue; }
                    File.Copy(f, dest, true);
                    result.Added.Add(name);
                }
                catch (Exception ex) { result.Skipped.Add(Path.GetFileName(f) + ": " + ex.Message); }
            }
            return result;
        }

        // ---------------- shell helpers ----------------

        /// Opens a folder in Explorer. Returns null on success, else an error message.
        public static string OpenFolder(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return "Folder not found: " + dir;
                Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = CommandLine.Quote(dir), UseShellExecute = true });
                return null;
            }
            catch (Exception ex) { return "Couldn't open " + dir + ": " + ex.Message; }
        }

        public static string OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); return null; }
            catch (Exception ex) { return "Couldn't open " + url + ": " + ex.Message; }
        }
    }
}
