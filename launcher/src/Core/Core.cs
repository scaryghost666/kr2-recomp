// Ken's Rage 2 Recomp Launcher - core logic (no UI).
// Shared by the launcher UI and the tests. Plain C#, no UI dependencies.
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

        // ---- PC settings (all map to ReXGlue v0.14.0 settings, see Planner) ----
        public bool ExclusiveFullscreen = false;   // ui.fullscreen_exclusive (false = borderless)
        public int Monitor = 0;                    // ui.monitor
        public int GameWidth = 1920;               // ui.video_mode_width: the resolution the game renders at
        public int GameHeight = 1080;              // ui.video_mode_height
        public int RenderScale = 1;                // gpu.resolution_scale_x/y: extra supersampling on top
        public string AspectRatio = "16:9";        // ui.aspect_ratio
        public int FrameRate = 30;                 // always original pacing; the game already presents 60 FPS itself.
                                                   // Raising the vblank rate broke menus/story transitions (v1.1 testing).
        public int Anisotropic = 5;                // gpu.anisotropic_override: -1 game, 0 off, 1..5 = 1x..16x
        public string GraphicsApi = "any";         // gpu.driver: any (D3D12 on Windows), d3d12, vulkan
        public bool FixMissingParts = true;        // xenos.allow_invalid_fetch_constants
        public bool Mute = false;                  // apu.mute
        public bool MuteUnfocused = false;         // apu.mute_unfocused
        public int VolumePercent = 100;            // apu.gain (0..200%)
        public bool Vibration = true;              // hid.vibration
        public bool BackgroundInput = false;       // hid.background_input
        public bool KeyboardAsPad = false;         // hid.mnk_mode
        public int Language = 1;                   // kernel.user_language: XLanguage ID (see Languages)

        // ---- graphics system (v1.2.1) ----
        public string Preset = "custom";           // low / medium / high / ultra / custom (see Graphics)
        public string AntiAliasing = "none";       // gpu.xenos.swap_post_effect: none / fxaa / fxaa_extreme
        public int FpsLimit = 0;                   // gpu.frame_limit: 0 = the game's own 60, or 30 (power saving)
        public bool AsyncShaders = true;           // gpu.xenos.async_shader_compilation
        public bool GraphicsConfigured = false;    // the first-launch recommendation was answered

        public static readonly string[] AspectRatios = { "stretch", "4:3", "5:4", "3:2", "16:10", "16:9", "21:9", "32:9" };
        public static readonly int[] FrameRates = { 30 };
        public static readonly string[] GraphicsApis = { "any", "d3d12", "vulkan" };
        // Text languages on the supported (USA/Europe) disc, as Xbox XLanguage IDs.
        // 0 = follow the PC's language (the SDK picks the closest one the game has, else English).
        public static readonly int[] Languages = { 1, 4, 6, 0 };
        // Fixes missing body parts (e.g. Bat's arms): the game uses fetch constants the GPU
        // backend would otherwise reject and skip.
        public const string FixMissingPartsArg = "--xenos.allow_invalid_fetch_constants=true";
        public const string DefaultExtraArgs = "";   // the fix is now its own setting (FixMissingParts)
        public string ExtraArgs = DefaultExtraArgs;
        public bool CloseOnLaunch = false;

        // ---- launcher presentation (v2) ----
        public string BackgroundImage = "";       // any image on this PC; empty = built-in artwork
        public bool Animations = true;             // particles, glow and background motion
        public bool Music = true;                  // ambient launcher music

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
                    case "exclusivefullscreen": s.ExclusiveFullscreen = ParseBool(val, s.ExclusiveFullscreen); break;
                    case "monitor": s.Monitor = ParseInt(val, s.Monitor); break;
                    case "gamewidth": s.GameWidth = ParseInt(val, s.GameWidth); break;
                    case "gameheight": s.GameHeight = ParseInt(val, s.GameHeight); break;
                    case "renderscale": s.RenderScale = ParseInt(val, s.RenderScale); break;
                    case "aspectratio": if (Array.IndexOf(AspectRatios, val) >= 0) s.AspectRatio = val; break;
                    case "framerate": { int f = ParseInt(val, s.FrameRate); if (Array.IndexOf(FrameRates, f) >= 0) s.FrameRate = f; break; }
                    case "anisotropic": s.Anisotropic = ParseInt(val, s.Anisotropic); break;
                    case "graphicsapi": if (Array.IndexOf(GraphicsApis, val) >= 0) s.GraphicsApi = val; break;
                    case "fixmissingparts": s.FixMissingParts = ParseBool(val, s.FixMissingParts); break;
                    case "mute": s.Mute = ParseBool(val, s.Mute); break;
                    case "muteunfocused": s.MuteUnfocused = ParseBool(val, s.MuteUnfocused); break;
                    case "volume": s.VolumePercent = ParseInt(val, s.VolumePercent); break;
                    case "vibration": s.Vibration = ParseBool(val, s.Vibration); break;
                    case "backgroundinput": s.BackgroundInput = ParseBool(val, s.BackgroundInput); break;
                    case "keyboardaspad": s.KeyboardAsPad = ParseBool(val, s.KeyboardAsPad); break;
                    case "language": { int l = ParseInt(val, s.Language); if (Array.IndexOf(Languages, l) >= 0) s.Language = l; break; }
                    case "preset": { var v = val.ToLowerInvariant(); if (v == "low" || v == "medium" || v == "high" || v == "ultra" || v == "custom") s.Preset = v; break; }
                    case "antialiasing": if (Array.IndexOf(Graphics.AntiAliasingModes, val.ToLowerInvariant()) >= 0) s.AntiAliasing = val.ToLowerInvariant(); break;
                    case "fpslimit": { int f = ParseInt(val, s.FpsLimit); if (Array.IndexOf(Graphics.FpsLimits, f) >= 0) s.FpsLimit = f; break; }
                    case "asyncshaders": s.AsyncShaders = ParseBool(val, s.AsyncShaders); break;
                    case "graphicsconfigured": s.GraphicsConfigured = ParseBool(val, s.GraphicsConfigured); break;
                    case "closeonlaunch": s.CloseOnLaunch = ParseBool(val, s.CloseOnLaunch); break;
                    case "backgroundimage": s.BackgroundImage = val; break;
                    case "animations": s.Animations = ParseBool(val, s.Animations); break;
                    case "music": s.Music = ParseBool(val, s.Music); break;
                }
            }
            // v1.0.0 kept the body-parts fix in Extra arguments; it's a checkbox now.
            if (s.ExtraArgs.IndexOf(FixMissingPartsArg, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                s.ExtraArgs = s.ExtraArgs.Replace(FixMissingPartsArg, " ").Trim();
                while (s.ExtraArgs.Contains("  ")) s.ExtraArgs = s.ExtraArgs.Replace("  ", " ");
                s.FixMissingParts = true;
            }
            return s;
        }

        public LauncherSettings Clone() { return Parse(Serialize()); }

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
            Action<string, string> kv = (k, v) => sb.Append(k).Append('=').Append(v).Append("\r\n");
            Func<bool, string> b = x => x ? "true" : "false";
            Func<int, string> n = x => x.ToString(CultureInfo.InvariantCulture);
            kv("ExclusiveFullscreen", b(ExclusiveFullscreen));
            kv("Monitor", n(Monitor));
            kv("GameWidth", n(GameWidth));
            kv("GameHeight", n(GameHeight));
            kv("RenderScale", n(RenderScale));
            kv("AspectRatio", AspectRatio);
            kv("FrameRate", n(FrameRate));
            kv("Anisotropic", n(Anisotropic));
            kv("GraphicsApi", GraphicsApi);
            kv("FixMissingParts", b(FixMissingParts));
            kv("Mute", b(Mute));
            kv("MuteUnfocused", b(MuteUnfocused));
            kv("Volume", n(VolumePercent));
            kv("Vibration", b(Vibration));
            kv("BackgroundInput", b(BackgroundInput));
            kv("KeyboardAsPad", b(KeyboardAsPad));
            kv("Language", n(Language));
            kv("Preset", Preset);
            kv("AntiAliasing", AntiAliasing);
            kv("FpsLimit", n(FpsLimit));
            kv("AsyncShaders", b(AsyncShaders));
            kv("GraphicsConfigured", b(GraphicsConfigured));
            sb.Append("ExtraArgs=").Append(OneLine(ExtraArgs)).Append("\r\n");
            sb.Append("CloseOnLaunch=").Append(CloseOnLaunch ? "true" : "false").Append("\r\n");
            sb.Append("BackgroundImage=").Append(OneLine(BackgroundImage)).Append("\r\n");
            kv("Animations", b(Animations));
            kv("Music", b(Music));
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

            AddPcSettings(s, plan, overridden);

            plan.Args.AddRange(extra);
            return plan;
        }

        // ---------------- PC settings → ReXGlue arguments ----------------
        public const int MinGameW = 640, MaxGameW = 4095, MinGameH = 480, MaxGameH = 4095;  // SDK ranges
        public const int MaxRenderScale = 4;

        static string Inv(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        static void AddArg(LaunchPlan plan, HashSet<string> overridden, string name, string value)
        {
            if (!overridden.Contains(name)) plan.Args.Add("--" + name + "=" + value);
        }

        static void AddPcSettings(LauncherSettings s, LaunchPlan plan, HashSet<string> overridden)
        {
            // Display
            AddArg(plan, overridden, "ui.fullscreen_exclusive", s.Fullscreen && s.ExclusiveFullscreen ? "true" : "false");
            if (s.Monitor < 0 || s.Monitor > 16)
                plan.Checks.Add(new Check(Severity.Error, "Monitor must be between 0 and 16."));
            else
                AddArg(plan, overridden, "ui.monitor", Inv(s.Monitor));
            if (Array.IndexOf(LauncherSettings.AspectRatios, s.AspectRatio) < 0)
                plan.Checks.Add(new Check(Severity.Error, "Unknown aspect ratio: " + s.AspectRatio));
            else
                AddArg(plan, overridden, "ui.aspect_ratio", s.AspectRatio);

            // Game resolution: what the game itself renders at (the Xbox used 1280x720)
            if (s.GameWidth < MinGameW || s.GameWidth > MaxGameW || s.GameHeight < MinGameH || s.GameHeight > MaxGameH)
                plan.Checks.Add(new Check(Severity.Error, string.Format(CultureInfo.InvariantCulture,
                    "Game resolution must be between {0}x{1} and {2}x{3}.", MinGameW, MinGameH, MaxGameW, MaxGameH)));
            else
            {
                AddArg(plan, overridden, "ui.video_mode_width", Inv(s.GameWidth));
                AddArg(plan, overridden, "ui.video_mode_height", Inv(s.GameHeight));
                if (s.GameWidth != 1280 || s.GameHeight != 720)
                    plan.Checks.Add(new Check(Severity.Warning, "Game resolution " + s.GameWidth + "x" + s.GameHeight +
                        " (Xbox original: 1280x720). If menus or effects look wrong, try 1280x720."));
            }

            // Render scale: extra supersampling on top
            if (s.RenderScale < 1 || s.RenderScale > MaxRenderScale)
                plan.Checks.Add(new Check(Severity.Error, "Render scale must be 1 to " + MaxRenderScale + "."));
            else
            {
                AddArg(plan, overridden, "gpu.resolution_scale_x", Inv(s.RenderScale));
                AddArg(plan, overridden, "gpu.resolution_scale_y", Inv(s.RenderScale));
                // At render scale > 1 the game must read its off-screen images back at the right size,
                // or it stops drawing enemies and parts of character models (v1.2.1 testing).
                if (s.RenderScale > 1) AddArg(plan, overridden, "gpu.xenos.readback_resolve", "true");
            }

            // Frame rate. The game waits on the console's vblank signal and draws every 2nd one (30 FPS at
            // the default 60 Hz vblank). Raising gpu.vblank_rate lets it draw faster; gpu.frame_limit caps
            // the result at the chosen target. Unlocked turns guest vsync off entirely.
            if (Array.IndexOf(LauncherSettings.FrameRates, s.FrameRate) < 0)
                plan.Checks.Add(new Check(Severity.Error, "Unknown frame rate setting: " + s.FrameRate));
            else if (s.FrameRate == 30)
            {
                // VSync stays on: the game times itself off the vblank signal; with it off the game ran
                // too fast (v1.1 testing). An FPS limit only caps how often frames are shown.
                AddArg(plan, overridden, "gpu.vsync", "true");
                AddArg(plan, overridden, "gpu.vblank_rate", "0");
                if (Array.IndexOf(Graphics.FpsLimits, s.FpsLimit) < 0)
                    plan.Checks.Add(new Check(Severity.Error, "FPS limit must be 60 (off) or 30."));
                else
                    AddArg(plan, overridden, "gpu.frame_limit", Inv(s.FpsLimit));
            }
            else
            {
                if (s.FrameRate == 0)
                {
                    AddArg(plan, overridden, "gpu.vsync", "false");
                    AddArg(plan, overridden, "gpu.frame_limit", "0");
                }
                else
                {
                    AddArg(plan, overridden, "gpu.vsync", "true");
                    AddArg(plan, overridden, "gpu.vblank_rate", Inv(s.FrameRate * 2));
                    AddArg(plan, overridden, "gpu.frame_limit", Inv(s.FrameRate));
                }
                plan.Checks.Add(new Check(Severity.Warning, "Frame rate " + (s.FrameRate == 0 ? "unlocked" : s.FrameRate + " FPS") +
                    " is experimental. If anything runs too fast (fights, cutscenes, timers), set it back to 30."));
            }

            // Graphics
            if (s.Anisotropic < -1 || s.Anisotropic > 5)
                plan.Checks.Add(new Check(Severity.Error, "Texture filtering setting must be -1 to 5."));
            else
                AddArg(plan, overridden, "gpu.anisotropic_override", Inv(s.Anisotropic));
            if (Array.IndexOf(LauncherSettings.GraphicsApis, s.GraphicsApi) < 0)
                plan.Checks.Add(new Check(Severity.Error, "Unknown graphics API: " + s.GraphicsApi));
            else
                AddArg(plan, overridden, "gpu.driver", s.GraphicsApi);
            if (s.FixMissingParts) AddArg(plan, overridden, "gpu.xenos.allow_invalid_fetch_constants", "true");
            if (Array.IndexOf(Graphics.AntiAliasingModes, s.AntiAliasing) < 0)
                plan.Checks.Add(new Check(Severity.Error, "Unknown anti-aliasing mode: " + s.AntiAliasing));
            else
                AddArg(plan, overridden, "gpu.xenos.swap_post_effect", s.AntiAliasing);
            AddArg(plan, overridden, "gpu.xenos.async_shader_compilation", s.AsyncShaders ? "true" : "false");

            // Audio
            AddArg(plan, overridden, "apu.mute", s.Mute ? "true" : "false");
            AddArg(plan, overridden, "apu.mute_unfocused", s.MuteUnfocused ? "true" : "false");
            if (s.VolumePercent < 0 || s.VolumePercent > 200)
                plan.Checks.Add(new Check(Severity.Error, "Volume must be 0 to 200%."));
            else
                AddArg(plan, overridden, "apu.gain", (s.VolumePercent / 100.0).ToString("0.##", CultureInfo.InvariantCulture));

            // Controls
            AddArg(plan, overridden, "hid.vibration", s.Vibration ? "true" : "false");
            AddArg(plan, overridden, "hid.background_input", s.BackgroundInput ? "true" : "false");
            AddArg(plan, overridden, "hid.mnk_mode", s.KeyboardAsPad ? "true" : "false");

            // Language (menus and subtitles; the voices are Japanese in every version)
            if (Array.IndexOf(LauncherSettings.Languages, s.Language) < 0)
                plan.Checks.Add(new Check(Severity.Error, "Unknown game language: " + s.Language));
            else
                AddArg(plan, overridden, "kernel.user_language", Inv(s.Language));
        }

        /// One-line summary for the main window, e.g. "1920x1080 · Fullscreen · 2x render · 30 FPS".
        public static string Summary(LauncherSettings s)
        {
            string mode = !s.Fullscreen ? "Windowed " + s.WindowWidth + "x" + s.WindowHeight
                        : s.ExclusiveFullscreen ? "Exclusive fullscreen" : "Borderless fullscreen";
            return s.GameWidth + "x" + s.GameHeight + "  ·  " + mode + "  ·  " + s.RenderScale + "x render";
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
                case "allow_invalid_fetch_constants": case "xenos.allow_invalid_fetch_constants": return "gpu.xenos.allow_invalid_fetch_constants";
                case "vsync": return "gpu.vsync";
                case "frame_limit": return "gpu.frame_limit";
                case "vblank_rate": return "gpu.vblank_rate";
                case "resolution_scale_x": return "gpu.resolution_scale_x";
                case "resolution_scale_y": return "gpu.resolution_scale_y";
                case "user_language": return "kernel.user_language";
                case "readback_resolve": case "xenos.readback_resolve": return "gpu.xenos.readback_resolve";
                case "swap_post_effect": case "xenos.swap_post_effect": return "gpu.xenos.swap_post_effect";
                case "async_shader_compilation": case "xenos.async_shader_compilation": return "gpu.xenos.async_shader_compilation";
                case "video_mode_width": return "ui.video_mode_width";
                case "video_mode_height": return "ui.video_mode_height";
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
