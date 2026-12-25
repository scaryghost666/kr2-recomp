// The Settings screen: edits a working copy of LauncherSettings; Save writes launcher.ini.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace KR2Launcher.ViewModels
{
    public sealed class SettingsTab
    {
        public string Title { get; }
        public List<object> Rows { get; } = new List<object>();   // Choice, Toggle, PathField, TextField, Info
        public SettingsTab(string title) { Title = title; }
    }

    public sealed class PathField : ObservableObject
    {
        string value;
        public string Label { get; }
        public string Hint { get; }
        public string BrowseKind { get; }   // "exe", "image", "folder"
        public PathField(string label, string browseKind, string hint = null) { Label = label; BrowseKind = browseKind; Hint = hint; }
        public string Value { get => value; set => Set(ref this.value, value ?? ""); }
    }

    public sealed class TextField : ObservableObject
    {
        string value;
        public string Label { get; }
        public string Hint { get; }
        public TextField(string label, string hint = null) { Label = label; Hint = hint; }
        public string Value { get => value; set => Set(ref this.value, value ?? ""); }
    }

    public sealed class InfoRow : ObservableObject
    {
        string text;
        public string Label { get; }
        public InfoRow(string label) { Label = label; }
        public string Text { get => text; set => Set(ref text, value); }
    }

    public sealed class InfoPair
    {
        public string Label { get; }
        public string Value { get; }
        public InfoPair(string label, string value) { Label = label; Value = value; }
    }

    /// Detected hardware + the recommendation, shown at the top of the Graphics tab.
    public sealed class HardwareCard : ObservableObject
    {
        List<InfoPair> lines = new List<InfoPair> { new InfoPair("GRAPHICS", "Detecting…") };
        string recommended = "…";
        public List<InfoPair> Lines { get => lines; set => Set(ref lines, value); }
        public string Recommended { get => recommended; set => Set(ref recommended, value); }
        public System.Windows.Input.ICommand AutoConfigureCommand { get; set; }
        public System.Windows.Input.ICommand ResetRecommendedCommand { get; set; }
    }

    public sealed class SettingsViewModel : ObservableObject
    {
        // GAME
        public readonly PathField Exe = new PathField("GAME EXECUTABLE", "exe", "The program that starts the game (in this release: bin\\kr2.exe).");
        public readonly PathField Data = new PathField("GAME FILES FOLDER", "folder", "Created by \"Set up from ISO\". Contains default.xex.");
        public readonly TextField Args = new TextField("LAUNCH ARGUMENTS", "Extra options passed to the game, e.g. --gpu.vsync=false");
        public readonly Choice Language = new Choice("GAME LANGUAGE", "Menus and subtitles. The voices are Japanese in every version.");
        public readonly Toggle Mods = new Toggle("LOAD MODS", "Files in the mods folder replace game files at the same path.");
        public readonly Toggle CloseOnLaunch = new Toggle("CLOSE LAUNCHER ON PLAY");

        // DISPLAY
        public readonly Choice Mode = new Choice("DISPLAY MODE");
        public readonly Choice Resolution = new Choice("OUTPUT RESOLUTION", "The size of the picture the game sends to your screen. Render scale (Graphics) sets how much detail is drawn.");
        public readonly Choice Window = new Choice("WINDOW SIZE", "Used in windowed mode.");
        public readonly Choice Aspect = new Choice("ASPECT RATIO");
        public readonly Choice Monitor = new Choice("MONITOR");
        public readonly InfoRow ResolutionInfo = new InfoRow("RESOLUTION SUMMARY");

        // GRAPHICS
        public readonly HardwareCard Hardware = new HardwareCard();
        public readonly Choice Preset = new Choice("GRAPHICS PRESET", "Low, Medium, High and Ultra set render scale, anti-aliasing and texture filtering together. Change any of them and it becomes Custom.");
        public readonly Choice AA = new Choice("ANTI-ALIASING", "Smooths jagged edges. FXAA is very light; at render scale 2× or higher edges are already smooth.");
        public readonly Choice Fps = new Choice("FPS LIMIT", "60 is the game's own frame rate. 30 halves the graphics work on weak PCs and saves battery.");
        public readonly InfoRow VSyncInfo = new InfoRow("VSYNC: ALWAYS ON");
        public readonly Toggle AsyncShaders = new Toggle("SMOOTH SHADER LOADING", "On: no hitches the first time an effect appears, but a texture can be missing for a split second. Off: no pop-ins, small first-time hitches.");
        public readonly InfoRow LiveStats = new InfoRow("LIVE FPS AND FRAME TIME");
        public readonly Choice Scale = new Choice("RENDER SCALE", "Draws the game at more detail for a much sharper picture. 2× suits most gaming laptops; 3× is for powerful desktop graphics cards. Lower it if fights drop below 60 FPS (F3 shows it).");
        public readonly Choice Aniso = new Choice("TEXTURE FILTERING");
        public readonly Choice Api = new Choice("GRAPHICS API");
        public readonly Toggle FixParts = new Toggle("FIX MISSING CHARACTER PARTS", "Keep this on (fixes e.g. missing arms).");

        // AUDIO
        public readonly Choice Volume = new Choice("GAME VOLUME");
        public readonly Toggle Mute = new Toggle("MUTE GAME");
        public readonly Toggle MuteUnfocused = new Toggle("MUTE WHEN NOT FOCUSED");

        // CONTROLS
        public readonly Toggle Vibration = new Toggle("VIBRATION");
        public readonly Toggle BackgroundInput = new Toggle("CONTROLLER IN BACKGROUND", "Keep controller input when the game isn't the active window.");
        public readonly Toggle KeyboardAsPad = new Toggle("KEYBOARD AND MOUSE AS CONTROLLER");

        // LAUNCHER
        public readonly PathField Background = new PathField("BACKGROUND IMAGE", "image", "Any picture on this PC. Leave empty for the built-in artwork.");
        public readonly Toggle Animations = new Toggle("BACKGROUND ANIMATION", "Particles, glow and slow camera motion.");
        public readonly Toggle Music = new Toggle("LAUNCHER MUSIC");

        public List<SettingsTab> Tabs { get; } = new List<SettingsTab>();

        SettingsTab selected;
        public SettingsTab SelectedTab { get => selected; set => Set(ref selected, value); }

        LauncherSettings source = new LauncherSettings();

        public SettingsViewModel()
        {
            Language.Add("ENGLISH", 1).Add("FRANÇAIS (FRENCH)", 4).Add("ITALIANO (ITALIAN)", 6).Add("MATCH WINDOWS", 0);
            Mode.Add("BORDERLESS FULLSCREEN", "borderless").Add("EXCLUSIVE FULLSCREEN", "exclusive").Add("WINDOWED", "windowed");
            foreach (var r in new[] { "1280x720", "1600x900", "1920x1080", "2560x1440", "3200x1800", "3840x2160" })
                Resolution.Add(r.Replace("x", " × "), r);
            foreach (var r in new[] { "1280x720", "1600x900", "1920x1080", "2560x1440", "3840x2160" })
                Window.Add(r.Replace("x", " × "), r);
            foreach (var a in LauncherSettings.AspectRatios) Aspect.Add(a == "stretch" ? "STRETCH" : a, a);
            for (int i = 0; i < 4; i++) Monitor.Add(i == 0 ? "PRIMARY" : "MONITOR " + (i + 1), i);
            for (int i = 1; i <= 3; i++) Scale.Add(i == 1 ? "1× (ORIGINAL DETAIL)" : i + "×", i);
            Preset.Add("LOW", GraphicsPreset.Low).Add("MEDIUM", GraphicsPreset.Medium).Add("HIGH", GraphicsPreset.High)
                  .Add("ULTRA", GraphicsPreset.Ultra).Add("CUSTOM", GraphicsPreset.Custom);
            AA.Add("OFF", "none").Add("FXAA", "fxaa").Add("FXAA EXTREME", "fxaa_extreme");
            Fps.Add("60 (NATIVE)", 0).Add("30 (POWER SAVING)", 30);
            VSyncInfo.Text = "The game times itself off the display refresh. With VSync off it runs too fast, so it stays on.";
            LiveStats.Text = "In game, press F3 for the live frame rate and frame time. Press F4 for the in-game settings overlay.";
            Preset.Changed += OnPresetChanged;
            foreach (var c in new[] { Scale, AA, Aniso }) c.Changed += OnPresetPartChanged;
            Aniso.Add("GAME DEFAULT", -1).Add("OFF", 0).Add("2×", 1).Add("4×", 2).Add("8×", 3).Add("16×", 5);
            Api.Add("AUTOMATIC (DIRECTX 12)", "any").Add("DIRECTX 12", "d3d12").Add("VULKAN", "vulkan");
            for (int v = 0; v <= 200; v += 10) Volume.Add(v + "%", v);

            foreach (var c in new[] { Mode, Resolution, Scale }) c.Changed += UpdateResolutionInfo;

            var game = new SettingsTab("GAME");
            game.Rows.AddRange(new object[] { Language, Exe, Data, Args, Mods, CloseOnLaunch });
            var display = new SettingsTab("DISPLAY");
            display.Rows.AddRange(new object[] { Mode, Resolution, Window, Aspect, Monitor, ResolutionInfo });
            var gfx = new SettingsTab("GRAPHICS");
            gfx.Rows.AddRange(new object[] { Hardware, Preset, Scale, AA, Aniso, Fps, VSyncInfo, AsyncShaders, Api, FixParts, LiveStats });
            var audio = new SettingsTab("AUDIO");
            audio.Rows.AddRange(new object[] { Volume, Mute, MuteUnfocused });
            var controls = new SettingsTab("CONTROLS");
            controls.Rows.AddRange(new object[] { Vibration, BackgroundInput, KeyboardAsPad });
            var launcher = new SettingsTab("LAUNCHER");
            launcher.Rows.AddRange(new object[] { Background, Animations, Music });
            Tabs.AddRange(new[] { game, display, gfx, audio, controls, launcher });
            selected = game;
        }

        static string Size(int w, int h) { return w.ToString(CultureInfo.InvariantCulture) + "x" + h.ToString(CultureInfo.InvariantCulture); }

        static bool ParseSize(object v, out int w, out int h)
        {
            w = h = 0;
            var s = v as string;
            if (s == null) return false;
            var parts = s.Split('x');
            return parts.Length == 2 && int.TryParse(parts[0], out w) && int.TryParse(parts[1], out h);
        }

        public void Load(LauncherSettings s)
        {
            source = s.Clone();
            Exe.Value = s.GameExe;
            Data.Value = s.GameDataDir;
            Args.Value = s.ExtraArgs;
            Language.Select(s.Language);
            Mods.On = s.ModsEnabled;
            CloseOnLaunch.On = s.CloseOnLaunch;

            Mode.Select(!s.Fullscreen ? "windowed" : s.ExclusiveFullscreen ? "exclusive" : "borderless");
            var gr = Size(s.GameWidth, s.GameHeight);
            Resolution.Select(gr, gr.Replace("x", " × ") + " (CUSTOM)");
            var wr = Size(s.WindowWidth, s.WindowHeight);
            Window.Select(wr, wr.Replace("x", " × ") + " (CUSTOM)");
            Aspect.Select(s.AspectRatio);
            Monitor.Select(s.Monitor, "MONITOR " + (s.Monitor + 1));

            Scale.Select(Math.Max(1, Math.Min(Planner.MaxRenderScale, s.RenderScale)), s.RenderScale + "×");
            Aniso.Select(s.Anisotropic, s.Anisotropic + " (CUSTOM)");
            AA.Select(s.AntiAliasing);
            Fps.Select(s.FpsLimit);
            AsyncShaders.On = s.AsyncShaders;
            SyncPreset();
            Api.Select(s.GraphicsApi);
            FixParts.On = s.FixMissingParts;

            int vol = Math.Max(0, Math.Min(200, (int)Math.Round(s.VolumePercent / 10.0) * 10));
            Volume.Select(vol);
            Mute.On = s.Mute;
            MuteUnfocused.On = s.MuteUnfocused;

            Vibration.On = s.Vibration;
            BackgroundInput.On = s.BackgroundInput;
            KeyboardAsPad.On = s.KeyboardAsPad;

            Background.Value = s.BackgroundImage;
            Animations.On = s.Animations;
            Music.On = s.Music;
            UpdateResolutionInfo();
        }

        /// Builds settings from the screen, on top of the loaded file (keeps keys this screen doesn't show).
        public LauncherSettings ToSettings()
        {
            var s = source.Clone();
            s.GameExe = Exe.Value.Trim();
            s.GameDataDir = Data.Value.Trim();
            s.ExtraArgs = Args.Value.Trim();
            s.Language = (int)Language.Value;
            s.ModsEnabled = Mods.On;
            s.CloseOnLaunch = CloseOnLaunch.On;

            var mode = (string)Mode.Value;
            s.Fullscreen = mode != "windowed";
            s.ExclusiveFullscreen = mode == "exclusive";
            if (ParseSize(Resolution.Value, out var gw, out var gh)) { s.GameWidth = gw; s.GameHeight = gh; }
            if (ParseSize(Window.Value, out var ww, out var wh)) { s.WindowWidth = ww; s.WindowHeight = wh; }
            s.AspectRatio = (string)Aspect.Value;
            s.Monitor = (int)Monitor.Value;

            s.RenderScale = (int)Scale.Value;
            s.Anisotropic = (int)Aniso.Value;
            s.AntiAliasing = (string)AA.Value;
            s.FpsLimit = (int)Fps.Value;
            s.AsyncShaders = AsyncShaders.On;
            s.Preset = Graphics.Match(s).ToString().ToLowerInvariant();
            s.GraphicsApi = (string)Api.Value;
            s.FixMissingParts = FixParts.On;

            s.VolumePercent = (int)Volume.Value;
            s.Mute = Mute.On;
            s.MuteUnfocused = MuteUnfocused.On;

            s.Vibration = Vibration.On;
            s.BackgroundInput = BackgroundInput.On;
            s.KeyboardAsPad = KeyboardAsPad.On;

            s.BackgroundImage = Background.Value.Trim();
            s.Animations = Animations.On;
            s.Music = Music.On;
            return s;
        }

        /// Restores every setting to its default (the game paths too).
        public void RestoreDefaults()
        {
            var d = new LauncherSettings();
            Load(d);
            source = d;
        }

        bool syncing;

        void OnPresetChanged()
        {
            if (syncing || !(Preset.Value is GraphicsPreset p) || p == GraphicsPreset.Custom) return;
            syncing = true;
            try
            {
                var tmp = new LauncherSettings();
                Graphics.Apply(tmp, p);
                Scale.Select(tmp.RenderScale, tmp.RenderScale + "×");
                AA.Select(tmp.AntiAliasing);
                Aniso.Select(tmp.Anisotropic);
            }
            finally { syncing = false; }
        }

        void OnPresetPartChanged() { if (!syncing) SyncPreset(); }

        void SyncPreset()
        {
            if (!(Scale.Value is int sc) || !(Aniso.Value is int an) || !(AA.Value is string aa)) return;
            var tmp = new LauncherSettings { RenderScale = sc, Anisotropic = an, AntiAliasing = aa };
            syncing = true;
            try { Preset.Select(Graphics.Match(tmp)); }
            finally { syncing = false; }
        }

        /// Shows the detected hardware and offers the display's own size as an output resolution.
        public void SetHardware(HardwareProfile hw, Recommendation rec, List<InfoPair> lines)
        {
            Hardware.Lines = lines;
            Hardware.Recommended = Graphics.Name(rec.Preset);
            if (Graphics.NativeOutput(hw, out var w, out var h))
            {
                var key = w.ToString(CultureInfo.InvariantCulture) + "x" + h.ToString(CultureInfo.InvariantCulture);
                Resolution.AddIfMissing(w + " × " + h + " (YOUR DISPLAY)", key);
            }
        }

        void UpdateResolutionInfo()
        {
            if (!ParseSize(Resolution.Value, out var w, out var h)) { ResolutionInfo.Text = ""; return; }
            int sc = Scale.Value is int i ? i : 1;
            var mode = (string)Mode.Value;
            var how = mode == "windowed" ? "in a window" : mode == "exclusive" ? "exclusive fullscreen" : "borderless fullscreen";
            ResolutionInfo.Text = sc > 1
                ? string.Format(CultureInfo.InvariantCulture, "{0} × {1} output, {2}, with {3}× render scale for extra detail.", w, h, how, sc)
                : string.Format(CultureInfo.InvariantCulture, "{0} × {1} output, {2}.", w, h, how);
        }
    }
}
