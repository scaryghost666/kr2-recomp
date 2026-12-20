// Ken's Rage 2 Recomp Launcher - core logic (no UI).
// Targets .NET Framework 4.x so it runs on any Windows 10/11 PC with nothing to install.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace KR2Launcher
{
    public sealed class LauncherSettings
    {
        public const string FileName = "launcher.ini";

        public string GameExe = "bin\\kr2.exe";
        public string GameDataDir = "game";
        public string UpdateDataDir = "";
        public string ModsDir = "mods";
        public bool ModsEnabled = true;
        public bool Fullscreen = true;
        public int WindowWidth = 1920;
        public int WindowHeight = 1080;
        // Fixes missing body parts (e.g. Bat's arms): the game uses fetch constants the GPU
        // backend would otherwise reject and skip.
        public const string DefaultExtraArgs = "--xenos.allow_invalid_fetch_constants=true";
        public string ExtraArgs = DefaultExtraArgs;
        public bool CloseOnLaunch = false;

        public static LauncherSettings Parse(string text)
        {
            var s = new LauncherSettings();
            if (text == null) return s;
            foreach (var rawLine in text.Replace("\r\n", "\n").Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                var val = line.Substring(eq + 1).Trim();
                switch (key)
                {
                    case "gameexe": s.GameExe = val; break;
                    case "gamedatadir": s.GameDataDir = val; break;
                    case "updatedatadir": s.UpdateDataDir = val; break;
                    case "modsdir": s.ModsDir = val; break;
                    case "modsenabled": s.ModsEnabled = ParseBool(val, s.ModsEnabled); break;
                    case "fullscreen": s.Fullscreen = ParseBool(val, s.Fullscreen); break;
                    case "windowwidth": s.WindowWidth = ParseInt(val, s.WindowWidth); break;
                    case "windowheight": s.WindowHeight = ParseInt(val, s.WindowHeight); break;
                    case "extraargs": s.ExtraArgs = val; break;
                    case "closeonlaunch": s.CloseOnLaunch = ParseBool(val, s.CloseOnLaunch); break;
                }
            }
            return s;
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("; Ken's Rage 2 Recomp launcher settings\r\n");
            sb.Append("; Relative paths are relative to the launcher's folder.\r\n");
            sb.Append("GameExe=").Append(OneLine(GameExe)).Append("\r\n");
            sb.Append("GameDataDir=").Append(OneLine(GameDataDir)).Append("\r\n");
            sb.Append("UpdateDataDir=").Append(OneLine(UpdateDataDir)).Append("\r\n");
            sb.Append("ModsDir=").Append(OneLine(ModsDir)).Append("\r\n");
            sb.Append("ModsEnabled=").Append(ModsEnabled ? "true" : "false").Append("\r\n");
            sb.Append("Fullscreen=").Append(Fullscreen ? "true" : "false").Append("\r\n");
            sb.Append("WindowWidth=").Append(WindowWidth.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append("WindowHeight=").Append(WindowHeight.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            sb.Append("ExtraArgs=").Append(OneLine(ExtraArgs)).Append("\r\n");
            sb.Append("CloseOnLaunch=").Append(CloseOnLaunch ? "true" : "false").Append("\r\n");
            return sb.ToString();
        }

        public static LauncherSettings Load(string path)
        {
            if (!File.Exists(path)) return new LauncherSettings();
            return Parse(File.ReadAllText(path, Encoding.UTF8));
        }

        public void Save(string path)
        {
            // Write to a temp file first so a crash never leaves a half-written settings file.
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, Serialize(), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        static string OneLine(string v)
        {
            return (v ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        static bool ParseBool(string v, bool fallback)
        {
            switch (v.Trim().ToLowerInvariant())
            {
                case "true": case "1": case "yes": case "on": return true;
                case "false": case "0": case "no": case "off": return false;
                default: return fallback;
            }
        }

        static int ParseInt(string v, int fallback)
        {
            int r;
            return int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : fallback;
        }
    }

    /// Windows command-line quoting/splitting that follows the CommandLineToArgvW / MSVC CRT rules.
    public static class CommandLine
    {
        public static string Quote(string arg)
        {
            if (arg == null) arg = "";
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;

            var sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { backslashes++; continue; }
                if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(c);
                }
                backslashes = 0;
            }
            // Backslashes right before the closing quote must be doubled.
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static string Join(IEnumerable<string> args)
        {
            var parts = new List<string>();
            foreach (var a in args) parts.Add(Quote(a));
            return string.Join(" ", parts.ToArray());
        }

        /// Splits like CommandLineToArgvW (arguments after the program name).
        /// unbalancedQuote is set when a quoted section was never closed.
        public static List<string> Split(string line, out bool unbalancedQuote)
        {
            var result = new List<string>();
            unbalancedQuote = false;
            if (string.IsNullOrEmpty(line)) return result;

            int i = 0, n = line.Length;
            while (true)
            {
                while (i < n && (line[i] == ' ' || line[i] == '\t')) i++;
                if (i >= n) break;

                var cur = new StringBuilder();
                bool inQuotes = false;
                while (i < n)
                {
                    char c = line[i];
                    if (!inQuotes && (c == ' ' || c == '\t')) break;
                    if (c == '\\')
                    {
                        int bs = 0;
                        while (i < n && line[i] == '\\') { bs++; i++; }
                        if (i < n && line[i] == '"')
                        {
                            cur.Append('\\', bs / 2);
                            if (bs % 2 == 1) { cur.Append('"'); i++; }
                            // even: the quote is handled as a delimiter on the next loop pass
                        }
                        else cur.Append('\\', bs);
                        continue;
                    }
                    if (c == '"')
                    {
                        if (inQuotes && i + 1 < n && line[i + 1] == '"')
                        {
                            cur.Append('"'); i += 2; // "" inside quotes = literal quote
                            continue;
                        }
                        inQuotes = !inQuotes; i++;
                        continue;
                    }
                    cur.Append(c); i++;
                }
                if (inQuotes) unbalancedQuote = true;
                result.Add(cur.ToString());
            }
            return result;
        }
    }

    public enum Severity { Ok, Warning, Error }

    public sealed class Check
    {
        public Severity Severity;
        public string Message;
        public Check(Severity s, string m) { Severity = s; Message = m; }
    }

    public sealed class LaunchPlan
    {
        public string ExePath;
        public string WorkingDirectory;
        public List<string> Args = new List<string>();
        public List<Check> Checks = new List<Check>();
        public bool NeedsSetup;      // no game files yet: offer "Set up from ISO"
        public bool NeedsVcRuntime;  // offer the VC++ runtime download

        public bool CanLaunch
        {
            get { foreach (var c in Checks) if (c.Severity == Severity.Error) return false; return true; }
        }

        public string CommandPreview
        {
            get
            {
                var all = new List<string>();
                all.Add(ExePath ?? "");
                all.AddRange(Args);
                return CommandLine.Join(all);
            }
        }
    }

    /// Turns settings into a ReXGlue command line and checks everything before launch.
    /// Only settings confirmed in the ReXGlue SDK v0.14.0 headers/binaries are set here:
    /// title.game_root, title.update_root, ui.fullscreen, ui.window_width, ui.window_height.
    /// Anything else goes in ExtraArgs.
    public static class Planner
    {
        public const int MinW = 640, MaxW = 7680, MinH = 480, MaxH = 4320; // SDK accepts 0..16384

        /// Abstracted so tests don't need real files.
        public interface IFileSystem
        {
            bool FileExists(string path);
            bool DirectoryExists(string path);
            /// True when the file is the default.xex this recomp was built from.
            bool IsSupportedXex(string path);
        }

        public sealed class RealFileSystem : IFileSystem
        {
            public bool FileExists(string p) { return File.Exists(p); }
            public bool DirectoryExists(string p) { return Directory.Exists(p); }

            // Hashing 8 MB on every status refresh would be wasteful: cache by path, size and time.
            string cachedPath; long cachedLen; DateTime cachedTime; bool cachedOk;
            public bool IsSupportedXex(string p)
            {
                try
                {
                    var fi = new FileInfo(p);
                    if (!fi.Exists) return false;
                    if (p == cachedPath && fi.Length == cachedLen && fi.LastWriteTimeUtc == cachedTime) return cachedOk;
                    cachedOk = GameSetup.IsSupportedXex(p);
                    cachedPath = p; cachedLen = fi.Length; cachedTime = fi.LastWriteTimeUtc;
                    return cachedOk;
                }
                catch (Exception) { return false; }
            }
        }

        /// The Microsoft Visual C++ runtime files kr2.exe and the ReXGlue DLLs import.
        public static readonly string[] VcRuntimeFiles = { "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll", "msvcp140_atomic_wait.dll" };
        public const string VcRedistUrl = "https://aka.ms/vs/17/release/vc_redist.x64.exe";

        public static string Resolve(string baseDir, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            string full;
            try { full = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDir, path)); }
            catch (Exception) { return path; }
            // Strip trailing separators (but keep a drive root such as D:\).
            while (full.Length > 3 && (full.EndsWith("\\") || full.EndsWith("/"))) full = full.Substring(0, full.Length - 1);
            return full;
        }

        public static LaunchPlan Build(LauncherSettings s, string baseDir, IFileSystem fs)
        {
            return Build(s, baseDir, fs, null);
        }

        /// systemDir: the 64-bit Windows system folder, to check for the Visual C++ runtime
        /// (null skips the check, e.g. in tests or on other systems).
        public static LaunchPlan Build(LauncherSettings s, string baseDir, IFileSystem fs, string systemDir)
        {
            var plan = new LaunchPlan();

            // --- executable ---
            plan.ExePath = Resolve(baseDir, s.GameExe);
            if (plan.ExePath.Length == 0)
                plan.Checks.Add(new Check(Severity.Error, "No game executable set."));
            else if (!fs.FileExists(plan.ExePath))
                plan.Checks.Add(new Check(Severity.Error, "Game executable not found: " + plan.ExePath + "  (was the whole release folder extracted?)"));
            else
                plan.Checks.Add(new Check(Severity.Ok, "Game executable found."));
            try { plan.WorkingDirectory = plan.ExePath.Length > 0 ? Path.GetDirectoryName(plan.ExePath) : baseDir; }
            catch (Exception) { plan.WorkingDirectory = baseDir; }
            if (string.IsNullOrEmpty(plan.WorkingDirectory)) plan.WorkingDirectory = baseDir;

            // --- Visual C++ runtime (system-wide, or app-local next to kr2.exe) ---
            if (systemDir != null)
            {
                var missing = new List<string>();
                foreach (var dll in VcRuntimeFiles)
                    if (!fs.FileExists(Path.Combine(systemDir, dll)) && !fs.FileExists(Path.Combine(plan.WorkingDirectory, dll)))
                        missing.Add(dll);
                if (missing.Count > 0)
                    plan.Checks.Add(new Check(Severity.Error, "Microsoft Visual C++ Redistributable (x64) is missing or too old (" +
                        string.Join(", ", missing.ToArray()) + "). Use the \"Get VC++ runtime\" button, install it, then reopen the launcher."));
                plan.NeedsVcRuntime = missing.Count > 0;
            }

            // --- extra args (parsed first so they can take over a launcher-managed cvar) ---
            bool unbalanced;
            var extra = CommandLine.Split(s.ExtraArgs, out unbalanced);
            if (unbalanced)
                plan.Checks.Add(new Check(Severity.Error, "Extra arguments have an unclosed quote (\")."));
            var overridden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in extra)
            {
                var name = CanonicalName(CvarName(a));
                if (name != null) overridden.Add(name);
            }

            // --- game data ---
            var data = Resolve(baseDir, s.GameDataDir);
            if (overridden.Contains(GameRoot))
                plan.Checks.Add(new Check(Severity.Warning, "Game data folder is set in Extra arguments; the field above is ignored."));
            else if (data.Length == 0)
                plan.Checks.Add(new Check(Severity.Error, "No game data folder set."));
            else if (!fs.DirectoryExists(data) || !fs.FileExists(Path.Combine(data, "default.xex")))
                plan.Checks.Add(new Check(Severity.Error, "The game isn't set up yet: press \"Set up from ISO\" and choose your own Ken's Rage 2 disc image."));
            else if (!fs.IsSupportedXex(Path.Combine(data, "default.xex")))
                plan.Checks.Add(new Check(Severity.Error, "The game files are not the supported version (Xbox 360 USA/Europe disc, title 4B5607E3)."));
            else
                plan.Checks.Add(new Check(Severity.Ok, "Game files found and verified."));
            plan.NeedsSetup = !overridden.Contains(GameRoot) && (data.Length == 0 || !fs.FileExists(Path.Combine(data, "default.xex")));
            if (!overridden.Contains(GameRoot) && data.Length > 0)
                plan.Args.Add("--" + GameRoot + "=" + data);

            // --- title update (optional) ---
            var upd = Resolve(baseDir, s.UpdateDataDir);
            if (!overridden.Contains(UpdateRoot) && upd.Length > 0)
            {
                if (!fs.DirectoryExists(upd))
                    plan.Checks.Add(new Check(Severity.Error, "Update folder not found: " + upd));
                else
                    plan.Checks.Add(new Check(Severity.Ok, "Title update folder found."));
                plan.Args.Add("--" + UpdateRoot + "=" + upd);
            }

            // --- mods: one folder laid over game:, its files win over the game's ---
            var mods = Resolve(baseDir, s.ModsDir);
            if (overridden.Contains(ModsOverlay))
                plan.Checks.Add(new Check(Severity.Warning, "Mods folder is set in Extra arguments; the field above is ignored."));
            else if (s.ModsEnabled && mods.Length > 0)
            {
                if (fs.DirectoryExists(mods))
                {
                    plan.Checks.Add(new Check(Severity.Ok, "Mods on: files in " + mods + " replace the game's."));
                    plan.Args.Add("--" + ModsOverlay + "=" + mods);
                }
                else
                    plan.Checks.Add(new Check(Severity.Warning, "Mods folder not found, starting without mods: " + mods));
            }

            // --- display ---
            if (!overridden.Contains(Fullscreen))
                plan.Args.Add("--" + Fullscreen + "=" + (s.Fullscreen ? "true" : "false"));
            bool sizeOk = true;
            if (!overridden.Contains(WindowWidth))
            {
                if (s.WindowWidth < MinW || s.WindowWidth > MaxW) sizeOk = false;
                plan.Args.Add("--" + WindowWidth + "=" + s.WindowWidth.ToString(CultureInfo.InvariantCulture));
            }
            if (!overridden.Contains(WindowHeight))
            {
                if (s.WindowHeight < MinH || s.WindowHeight > MaxH) sizeOk = false;
                plan.Args.Add("--" + WindowHeight + "=" + s.WindowHeight.ToString(CultureInfo.InvariantCulture));
            }
            if (!sizeOk)
                plan.Checks.Add(new Check(Severity.Error, string.Format(CultureInfo.InvariantCulture,
                    "Window size must be between {0}x{1} and {2}x{3}.", MinW, MinH, MaxW, MaxH)));

            plan.Args.AddRange(extra);
            return plan;
        }

        /// Stores paths inside the launcher folder as relative, so the whole folder can be moved.
        public static string MakeRelative(string baseDir, string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return "";
            var b = baseDir.TrimEnd('\\', '/');
            if (fullPath.Length > b.Length + 1
                && fullPath.StartsWith(b, StringComparison.OrdinalIgnoreCase)
                && (fullPath[b.Length] == '\\' || fullPath[b.Length] == '/'))
                return fullPath.Substring(b.Length + 1);
            return fullPath;
        }

        public const string GameRoot = "title.game_root", UpdateRoot = "title.update_root",
            ModsOverlay = "title.game_vfs_overlay",
            Fullscreen = "ui.fullscreen", WindowWidth = "ui.window_width", WindowHeight = "ui.window_height";

        /// Maps older / short spellings onto the v0.14.0 setting names, so an override typed
        /// either way in Extra arguments replaces the launcher's own value.
        public static string CanonicalName(string name)
        {
            if (name == null) return null;
            switch (name.ToLowerInvariant())
            {
                case "game_data_root": case "paths.game_data_root": case "game_root": case "title.game_root": return GameRoot;
                case "update_data_root": case "paths.update_data_root": case "update_root": case "title.update_root": return UpdateRoot;
                case "game_vfs_overlay": case "title.game_vfs_overlay": return ModsOverlay;
                case "fullscreen": case "ui.fullscreen": return Fullscreen;
                case "window_width": case "ui.window_width": return WindowWidth;
                case "window_height": case "ui.window_height": return WindowHeight;
                default: return name;
            }
        }

        /// "--fullscreen=false" / "--fullscreen" / "-fullscreen" -> "fullscreen"; non-flags -> null.
        public static string CvarName(string arg)
        {
            if (string.IsNullOrEmpty(arg) || arg[0] != '-') return null;
            var t = arg.TrimStart('-');
            int eq = t.IndexOf('=');
            if (eq >= 0) t = t.Substring(0, eq);
            return t.Length == 0 ? null : t;
        }
    }
}
