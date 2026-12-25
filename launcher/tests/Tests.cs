using System;
using System.Collections.Generic;
using System.IO;
using KR2Launcher;

static class Tests
{
    static int failed = 0, passed = 0;

    static void Eq<T>(T expected, T actual, string name)
    {
        if (Equals(expected, actual)) { passed++; return; }
        failed++;
        Console.WriteLine("FAIL " + name + "\n  expected: [" + expected + "]\n  actual:   [" + actual + "]");
    }
    static void True(bool c, string name) { Eq(true, c, name); }

    sealed class FakeFs : Planner.IFileSystem
    {
        public HashSet<string> Files = new HashSet<string>();
        public HashSet<string> Dirs = new HashSet<string>();
        public bool FileExists(string p) { return Files.Contains(p); }
        public bool DirectoryExists(string p) { return Dirs.Contains(p); }
        public HashSet<string> GoodXex = new HashSet<string>();
        public bool IsSupportedXex(string p) { return GoodXex.Contains(p); }
    }

    // Planner tests were written for an exe next to the launcher and no extra args.
    static LauncherSettings Norm(LauncherSettings st)
    {
        if (st.GameExe == new LauncherSettings().GameExe) st.GameExe = "kr2.exe";
        if (st.ExtraArgs == LauncherSettings.DefaultExtraArgs) st.ExtraArgs = "";
        return st;
    }

    static readonly string[] PcPrefixes = { "--ui.fullscreen_exclusive=", "--ui.monitor=", "--ui.aspect_ratio=",
        "--ui.video_mode_", "--gpu.", "--xenos.", "--apu.", "--hid.", "--kernel." };
    static string Core(List<string> args)
    {
        var keep = new List<string>();
        foreach (var a in args)
        {
            bool pc = false;
            foreach (var pre in PcPrefixes) if (a.StartsWith(pre)) pc = true;
            if (!pc) keep.Add(a);
        }
        return string.Join("|", keep.ToArray());
    }
    static bool Has(LaunchPlan p, string arg) { return p.Args.Contains(arg); }
    static int CountPrefix(LaunchPlan p, string pre) { return p.Args.FindAll(a => a.StartsWith(pre)).Count; }

    static int Main()
    {
        // ---- quoting round-trips through the splitter ----
        var cases = new[] {
            "simple", "", "with space", "D:\\Games\\KR2", "D:\\Path With Space\\",
            "C:\\trailing\\\\", "quote\"inside", "back\\\"slash-quote", "\\\\server\\share\\x y",
            "--game_data_root=D:\\My Games\\Ken's Rage 2\\game", "tab\there", "ends with backslash\\",
            "\"", "\\", "a\\\\b", "uni©ode ケン"
        };
        foreach (var c in cases)
        {
            bool unb;
            var back = CommandLine.Split(CommandLine.Quote(c), out unb);
            Eq(1, back.Count, "roundtrip count: " + c);
            if (back.Count == 1) Eq(c, back[0], "roundtrip value: " + c);
            Eq(false, unb, "roundtrip balanced: " + c);
        }
        {
            bool unb;
            var joined = CommandLine.Join(cases);
            var back = CommandLine.Split(joined, out unb);
            Eq(cases.Length, back.Count, "join all count");
            for (int i = 0; i < Math.Min(cases.Length, back.Count); i++) Eq(cases[i], back[i], "join all #" + i);
        }
        // Known CommandLineToArgvW results (documented MS examples)
        {
            bool unb;
            var r = CommandLine.Split("\"a b c\" d e", out unb);
            Eq("a b c|d|e", string.Join("|", r.ToArray()), "ms ex1");
            r = CommandLine.Split("\"ab\\\"c\" \"\\\\\" d", out unb);
            Eq("ab\"c|\\|d", string.Join("|", r.ToArray()), "ms ex2");
            r = CommandLine.Split("a\\\\\\b d\"e f\"g h", out unb);
            Eq("a\\\\\\b|de fg|h", string.Join("|", r.ToArray()), "ms ex3");
            r = CommandLine.Split("a\\\\\\\"b c d", out unb);
            Eq("a\\\"b|c|d", string.Join("|", r.ToArray()), "ms ex4");
            r = CommandLine.Split("a\\\\\\\\\"b c\" d e", out unb);
            Eq("a\\\\b c|d|e", string.Join("|", r.ToArray()), "ms ex5");
            r = CommandLine.Split("--x \"unclosed", out unb);
            Eq(true, unb, "unbalanced detected");
            r = CommandLine.Split("   ", out unb);
            Eq(0, r.Count, "blank");
        }

        // ---- settings ----
        {
            var s = Norm(new LauncherSettings {
                GameExe = "build\\kr2.exe", GameDataDir = "D:\\X Y\\game", UpdateDataDir = "tu",
                Fullscreen = false, WindowWidth = 2560, WindowHeight = 1440,
                ExtraArgs = "--vsync=true \"--foo=a b\"", CloseOnLaunch = true });
            var t = LauncherSettings.Parse(s.Serialize());
            Eq(s.GameExe, t.GameExe, "ini exe"); Eq(s.GameDataDir, t.GameDataDir, "ini data");
            Eq(s.UpdateDataDir, t.UpdateDataDir, "ini upd"); Eq(s.Fullscreen, t.Fullscreen, "ini fs");
            Eq(s.WindowWidth, t.WindowWidth, "ini w"); Eq(s.WindowHeight, t.WindowHeight, "ini h");
            Eq(s.ExtraArgs, t.ExtraArgs, "ini extra"); Eq(s.CloseOnLaunch, t.CloseOnLaunch, "ini close");

            var d = LauncherSettings.Parse("garbage\n[section]\nWindowWidth=abc\nFullscreen=maybe\n; c\nGAMEEXE = x.exe \nExtraArgs=--a=b=c");
            Eq(1920, d.WindowWidth, "bad int falls back"); Eq(true, d.Fullscreen, "bad bool falls back");
            Eq("x.exe", d.GameExe, "case-insensitive key + trim"); Eq("--a=b=c", d.ExtraArgs, "value keeps '='");
            Eq("bin\\kr2.exe", LauncherSettings.Parse(null).GameExe, "null text defaults");

            var tmp = Path.Combine(Path.GetTempPath(), "kr2test_" + Guid.NewGuid().ToString("N") + ".ini");
            s.Save(tmp); s.Save(tmp); // second save overwrites existing
            Eq(s.Serialize(), LauncherSettings.Load(tmp).Serialize(), "save/load file");
            File.Delete(tmp);
            Eq("bin\\kr2.exe", LauncherSettings.Load(tmp).GameExe, "missing file -> defaults");
        }

        // ---- planner ----
        string b = Path.Combine(Path.GetTempPath(), "kr2base");
        string exe = Path.Combine(b, "kr2.exe"), game = Path.Combine(b, "game");
        {
            var fs = new FakeFs();
            var p = Planner.Build(Norm(new LauncherSettings()), b, fs);
            Eq(false, p.CanLaunch, "nothing exists -> cannot launch");
            Eq(exe, p.ExePath, "exe resolved");
            Eq(b, p.WorkingDirectory, "working dir = exe dir");

            fs.Files.Add(exe);
            p = Planner.Build(Norm(new LauncherSettings()), b, fs);
            Eq(false, p.CanLaunch, "no data -> cannot launch");

            fs.Dirs.Add(game);
            p = Planner.Build(Norm(new LauncherSettings()), b, fs);
            Eq(false, p.CanLaunch, "no default.xex -> cannot launch");
            Eq(true, p.NeedsSetup, "no default.xex -> setup offered");

            fs.Files.Add(Path.Combine(game, "default.xex"));
            p = Planner.Build(Norm(new LauncherSettings()), b, fs);
            Eq(false, p.CanLaunch, "unsupported xex version -> cannot launch");
            Eq(false, p.NeedsSetup, "xex present -> no setup offered");
            fs.GoodXex.Add(Path.Combine(game, "default.xex"));
            p = Planner.Build(Norm(new LauncherSettings()), b, fs);
            Eq(true, p.CanLaunch, "all present -> can launch");
            Eq("--title.game_root=" + game + "|--ui.fullscreen=true|--ui.window_width=1920|--ui.window_height=1080",
               Core(p.Args), "default args");

            var s = Norm(new LauncherSettings { GameDataDir = game + Path.DirectorySeparatorChar, Fullscreen = false });
            p = Planner.Build(s, b, fs);
            Eq("--title.game_root=" + game, p.Args[0], "trailing separator stripped");
            Eq("--ui.fullscreen=false", p.Args[1], "windowed");

            s = Norm(new LauncherSettings { UpdateDataDir = "tu" });
            p = Planner.Build(s, b, fs);
            Eq(false, p.CanLaunch, "missing update dir blocks");
            fs.Dirs.Add(Path.Combine(b, "tu"));
            p = Planner.Build(s, b, fs);
            Eq(true, p.CanLaunch, "update dir ok");
            True(p.Args.Contains("--title.update_root=" + Path.Combine(b, "tu")), "update arg passed");

            s = Norm(new LauncherSettings { WindowWidth = 100 });
            Eq(false, Planner.Build(s, b, fs).CanLaunch, "too small blocked");
            s = Norm(new LauncherSettings { WindowHeight = 9999 });
            Eq(false, Planner.Build(s, b, fs).CanLaunch, "too tall blocked");

            s = Norm(new LauncherSettings { ExtraArgs = "--fullscreen false --vsync=true \"--x=a b\"" });
            p = Planner.Build(s, b, fs);
            Eq(true, p.CanLaunch, "extra args ok");
            Eq("--title.game_root=" + game + "|--ui.window_width=1920|--ui.window_height=1080|--fullscreen|false|--vsync=true|--x=a b",
               Core(p.Args), "extra args override managed fullscreen, appended last");

            s = Norm(new LauncherSettings { ExtraArgs = "--game_data_root=E:\\other" });
            p = Planner.Build(s, b, fs);
            True(!string.Join("|", p.Args.ToArray()).Contains("--title.game_root=" + game), "old-name data override drops field");
            s = Norm(new LauncherSettings { ExtraArgs = "--ui.window_width=800 --title.update_root=x" });
            p = Planner.Build(s, b, fs);
            Eq("--title.game_root=" + game + "|--ui.fullscreen=true|--ui.window_height=1080|--ui.window_width=800|--title.update_root=x", Core(p.Args), "new-name overrides");
            Eq("title.game_root", Planner.CanonicalName("paths.game_data_root"), "alias canonical");

            s = Norm(new LauncherSettings { ExtraArgs = "--a \"oops" });
            Eq(false, Planner.Build(s, b, fs).CanLaunch, "unbalanced quote blocks");

            s = Norm(new LauncherSettings { GameExe = "" });
            Eq(false, Planner.Build(s, b, fs).CanLaunch, "empty exe blocks");

            s = Norm(new LauncherSettings { GameExe = "\"" + exe + "\"" });
            Eq(exe, Planner.Build(s, b, fs).ExePath, "pasted quotes stripped");

            // VC++ runtime check
            string sys = Path.Combine(b, "sys32");
            p = Planner.Build(Norm(new LauncherSettings()), b, fs, sys);
            Eq(false, p.CanLaunch, "no VC++ runtime -> cannot launch"); Eq(true, p.NeedsVcRuntime, "vc flag");
            foreach (var d in Planner.VcRuntimeFiles) fs.Files.Add(Path.Combine(sys, d));
            p = Planner.Build(Norm(new LauncherSettings()), b, fs, sys);
            Eq(true, p.CanLaunch, "VC++ runtime present -> ok"); Eq(false, p.NeedsVcRuntime, "vc flag off");
            foreach (var d in Planner.VcRuntimeFiles) fs.Files.Remove(Path.Combine(sys, d));
            foreach (var d in Planner.VcRuntimeFiles) fs.Files.Add(Path.Combine(b, d));  // app-local next to kr2.exe
            Eq(true, Planner.Build(Norm(new LauncherSettings()), b, fs, sys).CanLaunch, "app-local VC++ runtime ok");
            // release defaults
            Eq("bin\\kr2.exe", new LauncherSettings().GameExe, "release default exe");
            Eq(true, new LauncherSettings().FixMissingParts, "fetch-constant fix on by default");
            // ---- PC settings ----
            {
                var d = new LauncherSettings();
                Eq(1920, d.GameWidth, "default game width is PC 1080p"); Eq(1080, d.GameHeight, "default game height");
                Eq(30, d.FrameRate, "frame rate defaults to original 30"); Eq(true, d.FixMissingParts, "fix on by default");
                Eq("", d.ExtraArgs, "extra args empty by default");

                p = Planner.Build(Norm(new LauncherSettings()), b, fs);
                True(Has(p, "--ui.video_mode_width=1920") && Has(p, "--ui.video_mode_height=1080"), "game resolution args");
                True(Has(p, "--gpu.resolution_scale_x=1") && Has(p, "--gpu.resolution_scale_y=1"), "render scale args");
                True(Has(p, "--gpu.vsync=true") && Has(p, "--gpu.vblank_rate=0") && Has(p, "--gpu.frame_limit=0"), "30 FPS = original pacing");
                True(Has(p, "--gpu.xenos.allow_invalid_fetch_constants=true"), "fix arg");
                True(Has(p, "--gpu.anisotropic_override=5") && Has(p, "--ui.aspect_ratio=16:9") && Has(p, "--apu.gain=1"), "graphics/audio args");
                True(p.Checks.Exists(c => c.Severity == Severity.Warning && c.Message.Contains("1920x1080")), "non-720p game res warns");

                // The vblank-rate "unlock" broke story/menu transitions; only original pacing is offered.
                Eq(false, Planner.Build(Norm(new LauncherSettings { FrameRate = 60 }), b, fs).CanLaunch, "60 no longer allowed");
                Eq(30, LauncherSettings.Parse("FrameRate=60").FrameRate, "old ini 60 falls back to original");
                // 120/144/unlocked made the game run too fast in testing, so they are no longer offered
                Eq(false, Planner.Build(Norm(new LauncherSettings { FrameRate = 144 }), b, fs).CanLaunch, "144 no longer allowed");
                Eq(false, Planner.Build(Norm(new LauncherSettings { FrameRate = 0 }), b, fs).CanLaunch, "unlocked no longer allowed");
                Eq(30, LauncherSettings.Parse("FrameRate=144").FrameRate, "old ini 144 falls back to 30");
                Eq(false, Planner.Build(Norm(new LauncherSettings { FrameRate = 45 }), b, fs).CanLaunch, "bad frame rate blocked");

                p = Planner.Build(Norm(new LauncherSettings { GameWidth = 1280, GameHeight = 720, RenderScale = 3 }), b, fs);
                True(Has(p, "--gpu.resolution_scale_x=3") && !p.Checks.Exists(c => c.Message.Contains("Game resolution 1280x720")), "720p+3x no res warning");
                Eq(false, Planner.Build(Norm(new LauncherSettings { RenderScale = 9 }), b, fs).CanLaunch, "render scale capped");
                // Render scale > 1 needs readback_resolve, or enemies/body parts vanish
                Eq(0, CountPrefix(Planner.Build(Norm(new LauncherSettings()), b, fs), "--gpu.xenos.readback_resolve"), "1x: no readback");
                True(Has(Planner.Build(Norm(new LauncherSettings { RenderScale = 2 }), b, fs), "--gpu.xenos.readback_resolve=true"), "2x: readback on");
                p = Planner.Build(Norm(new LauncherSettings { RenderScale = 2, ExtraArgs = "--readback_resolve=false" }), b, fs);
                Eq(0, CountPrefix(p, "--gpu.xenos.readback_resolve"), "extra args can override readback");
                Eq(false, Planner.Build(Norm(new LauncherSettings { GameWidth = 5000 }), b, fs).CanLaunch, "game res range");
                Eq(false, Planner.Build(Norm(new LauncherSettings { AspectRatio = "7:3" }), b, fs).CanLaunch, "bad aspect blocked");
                Eq(false, Planner.Build(Norm(new LauncherSettings { VolumePercent = 300 }), b, fs).CanLaunch, "volume range");
                p = Planner.Build(Norm(new LauncherSettings { VolumePercent = 150, Mute = true, Fullscreen = true, ExclusiveFullscreen = true }), b, fs);
                True(Has(p, "--apu.gain=1.5") && Has(p, "--apu.mute=true") && Has(p, "--ui.fullscreen_exclusive=true"), "audio + exclusive");
                p = Planner.Build(Norm(new LauncherSettings { Fullscreen = false, ExclusiveFullscreen = true }), b, fs);
                True(Has(p, "--ui.fullscreen_exclusive=false"), "windowed never exclusive");
                p = Planner.Build(Norm(new LauncherSettings { FixMissingParts = false }), b, fs);
                Eq(0, CountPrefix(p, "--gpu.xenos.allow_invalid_fetch_constants"), "fix off -> no arg");

                // ---------- graphics system ----------
                {
                    var hw9070 = new HardwareProfile { GpuName = "AMD Radeon RX 9070 XT", GpuVendorId = 0x1002, DedicatedVramMB = 16304, SupportsD3D12 = true, HasVulkan = true,
                        SystemRamMB = 32768, CpuThreads = 16, MonitorWidth = 3840, MonitorHeight = 2160, Source = "dxgi" };
                    var r = Graphics.Recommend(hw9070, new LauncherSettings());
                    Eq(GraphicsPreset.Ultra, r.Preset, "16 GB desktop -> ultra");
                    Eq(3, r.Settings.RenderScale, "ultra = 3x"); Eq(3840, r.Settings.GameWidth, "4K monitor -> 4K output");
                    Eq(true, r.Settings.GraphicsConfigured, "recommendation marks configured");

                    var hwLaptop = new HardwareProfile { GpuName = "NVIDIA GeForce RTX 3050 Laptop GPU", GpuVendorId = 0x10DE, DedicatedVramMB = 4096, SupportsD3D12 = true,
                        SystemRamMB = 16384, CpuThreads = 12, MonitorWidth = 1920, MonitorHeight = 1080, Source = "dxgi" };
                    r = Graphics.Recommend(hwLaptop, new LauncherSettings());
                    Eq(GraphicsPreset.Medium, r.Preset, "4 GB laptop -> medium (2x ran ~45 FPS in testing)");
                    Eq(1, r.Settings.RenderScale, "medium = 1x"); Eq("fxaa", r.Settings.AntiAliasing, "medium = FXAA");
                    Eq(1920, r.Settings.GameWidth, "1080p monitor -> 1080p output");

                    var hw3070m = new HardwareProfile { GpuName = "NVIDIA GeForce RTX 3070 Laptop GPU", GpuVendorId = 0x10DE, DedicatedVramMB = 8192, SupportsD3D12 = true, Source = "dxgi" };
                    Eq(GraphicsPreset.Medium, Graphics.Recommend(hw3070m, new LauncherSettings()).Preset, "8 GB laptop steps down high -> medium");
                    var hw3070 = new HardwareProfile { GpuName = "NVIDIA GeForce RTX 3070", GpuVendorId = 0x10DE, DedicatedVramMB = 8192, SupportsD3D12 = true, Source = "dxgi" };
                    Eq(GraphicsPreset.High, Graphics.Recommend(hw3070, new LauncherSettings()).Preset, "8 GB desktop -> high");
                    var hw1050 = new HardwareProfile { GpuName = "NVIDIA GeForce GTX 1050", GpuVendorId = 0x10DE, DedicatedVramMB = 2048, SupportsD3D12 = true, Source = "dxgi" };
                    Eq(GraphicsPreset.Low, Graphics.Recommend(hw1050, new LauncherSettings()).Preset, "2 GB -> low");
                    var hwArc = new HardwareProfile { GpuName = "Intel(R) Arc(TM) A770 Graphics", GpuVendorId = 0x8086, DedicatedVramMB = 16384, SupportsD3D12 = true, Source = "dxgi" };
                    Eq(false, hwArc.IsIntegrated, "Arc is dedicated");
                    Eq(GraphicsPreset.Ultra, Graphics.Recommend(hwArc, new LauncherSettings()).Preset, "Arc 16 GB -> ultra");

                    var hwIgpu = new HardwareProfile { GpuName = "Intel(R) UHD Graphics 620", GpuVendorId = 0x8086, DedicatedVramMB = 128, SharedMemoryMB = 8000, SupportsD3D12 = true, Source = "dxgi",
                        SystemRamMB = 8192, CpuThreads = 8, MonitorWidth = 1366, MonitorHeight = 768 };
                    r = Graphics.Recommend(hwIgpu, new LauncherSettings());
                    Eq(true, hwIgpu.IsIntegrated, "UHD 620 is integrated"); Eq(GraphicsPreset.Low, r.Preset, "integrated -> low");
                    Eq(1366, r.Settings.GameWidth, "1366x768 output width"); Eq(768, r.Settings.GameHeight, "1366x768 output height");
                    var hwApu = new HardwareProfile { GpuName = "AMD Radeon(TM) Graphics", GpuVendorId = 0x1002, DedicatedVramMB = 512 - 1, Source = "dxgi", SupportsD3D12 = true };
                    Eq(GraphicsPreset.Low, Graphics.Recommend(hwApu, new LauncherSettings()).Preset, "APU with tiny carve-out -> low");

                    var hwBasic = new HardwareProfile { GpuName = "Microsoft Basic Render Driver", GpuVendorId = 0x1414, IsSoftwareRenderer = true, Source = "dxgi" };
                    r = Graphics.Recommend(hwBasic, new LauncherSettings());
                    Eq(GraphicsPreset.Low, r.Preset, "no driver -> low"); True(r.Warnings.Count > 0, "no driver warns");

                    r = Graphics.Recommend(new HardwareProfile(), new LauncherSettings());
                    Eq(GraphicsPreset.Low, r.Preset, "nothing detected -> low, no crash");
                    Eq(1920, r.Settings.GameWidth, "nothing detected keeps output resolution");

                    var hwOld = new HardwareProfile { GpuName = "Old card", GpuVendorId = 0x10DE, DedicatedVramMB = 8192, SupportsD3D12 = false, HasVulkan = true, Source = "dxgi" };
                    Eq("vulkan", Graphics.Recommend(hwOld, new LauncherSettings()).Settings.GraphicsApi, "no D3D12 -> vulkan");
                    var hwLowRam = new HardwareProfile { GpuName = "NVIDIA GeForce RTX 4090", GpuVendorId = 0x10DE, DedicatedVramMB = 24576, SystemRamMB = 4096, Source = "dxgi", SupportsD3D12 = true };
                    r = Graphics.Recommend(hwLowRam, new LauncherSettings());
                    Eq(GraphicsPreset.Medium, r.Preset, "4 GB system RAM caps at medium"); True(r.Warnings.Count > 0, "low RAM warns");

                    var hwWide = new HardwareProfile { GpuName = "x", GpuVendorId = 0x10DE, DedicatedVramMB = 8192, MonitorWidth = 3440, MonitorHeight = 1440, Source = "dxgi", SupportsD3D12 = true };
                    r = Graphics.Recommend(hwWide, new LauncherSettings());
                    Eq(2560, r.Settings.GameWidth, "ultrawide -> 16:9 that fits (w)"); Eq(1440, r.Settings.GameHeight, "ultrawide -> 16:9 that fits (h)");
                    var hw5k = new HardwareProfile { GpuName = "x", GpuVendorId = 0x10DE, DedicatedVramMB = 8192, MonitorWidth = 5120, MonitorHeight = 2880, Source = "dxgi", SupportsD3D12 = true };
                    True(Graphics.Recommend(hw5k, new LauncherSettings()).Settings.GameWidth <= Planner.MaxGameW, "5K monitor clamped to SDK max");

                    // recommendation keeps things presets don't own
                    var mine = new LauncherSettings { Language = 4 };
                    r = Graphics.Recommend(hwLaptop, mine);
                    Eq(4, r.Settings.Language, "recommendation keeps language");

                    // presets round-trip and match
                    var gs = new LauncherSettings();
                    foreach (var pr in new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High, GraphicsPreset.Ultra })
                    { Graphics.Apply(gs, pr); Eq(pr, Graphics.Match(gs), "preset matches " + pr); }
                    gs.Anisotropic = 3; Eq(GraphicsPreset.Custom, Graphics.Match(gs), "edited -> custom");
                    var rt = LauncherSettings.Parse(new LauncherSettings { Preset = "high", AntiAliasing = "fxaa_extreme", FpsLimit = 30, AsyncShaders = false, GraphicsConfigured = true }.Serialize());
                    Eq("high", rt.Preset, "preset round-trips"); Eq("fxaa_extreme", rt.AntiAliasing, "AA round-trips");
                    Eq(30, rt.FpsLimit, "fps limit round-trips"); Eq(false, rt.AsyncShaders, "async round-trips"); Eq(true, rt.GraphicsConfigured, "configured round-trips");
                    Eq("none", LauncherSettings.Parse("AntiAliasing=msaa16x").AntiAliasing, "bad AA ignored");
                    Eq(0, LauncherSettings.Parse("FpsLimit=144").FpsLimit, "bad fps limit ignored");
                    Eq(false, new LauncherSettings().GraphicsConfigured, "old ini -> not configured (gets the prompt)");

                    // arguments
                    var pp = Planner.Build(Norm(new LauncherSettings { AntiAliasing = "fxaa" }), b, fs);
                    True(Has(pp, "--gpu.xenos.swap_post_effect=fxaa"), "fxaa arg");
                    True(Has(Planner.Build(Norm(new LauncherSettings()), b, fs), "--gpu.xenos.swap_post_effect=none"), "aa off arg");
                    True(Has(Planner.Build(Norm(new LauncherSettings { AsyncShaders = false }), b, fs), "--gpu.xenos.async_shader_compilation=false"), "async off arg");
                    pp = Planner.Build(Norm(new LauncherSettings { FpsLimit = 30 }), b, fs);
                    True(Has(pp, "--gpu.frame_limit=30") && Has(pp, "--gpu.vsync=true"), "30 cap keeps vsync on");
                    Eq(1, CountPrefix(pp, "--gpu.frame_limit"), "frame_limit passed once");
                    Eq(false, Planner.Build(Norm(new LauncherSettings { FpsLimit = 45 }), b, fs).CanLaunch, "bad fps limit blocked");
                    Eq(false, Planner.Build(Norm(new LauncherSettings { AntiAliasing = "taa" }), b, fs).CanLaunch, "bad AA blocked");
                    pp = Planner.Build(Norm(new LauncherSettings { AntiAliasing = "fxaa", ExtraArgs = "--swap_post_effect=fxaa_extreme" }), b, fs);
                    Eq(0, CountPrefix(pp, "--gpu.xenos.swap_post_effect"), "extra args override AA");
                }

                // Game language: English by default; French/Italian/match-Windows map to XLanguage IDs
                Eq(1, new LauncherSettings().Language, "language defaults to English");
                True(Has(Planner.Build(Norm(new LauncherSettings()), b, fs), "--kernel.user_language=1"), "english arg");
                True(Has(Planner.Build(Norm(new LauncherSettings { Language = 4 }), b, fs), "--kernel.user_language=4"), "french arg");
                True(Has(Planner.Build(Norm(new LauncherSettings { Language = 6 }), b, fs), "--kernel.user_language=6"), "italian arg");
                True(Has(Planner.Build(Norm(new LauncherSettings { Language = 0 }), b, fs), "--kernel.user_language=0"), "match windows arg");
                Eq(false, Planner.Build(Norm(new LauncherSettings { Language = 3 }), b, fs).CanLaunch, "language not on disc blocked");
                Eq(4, LauncherSettings.Parse("Language=4").Language, "ini french");
                Eq(1, LauncherSettings.Parse("Language=2").Language, "ini japanese (not on disc) -> english");
                Eq(6, LauncherSettings.Parse(new LauncherSettings { Language = 6 }.Serialize()).Language, "language round-trips");
                p = Planner.Build(Norm(new LauncherSettings { Language = 4, ExtraArgs = "--user_language=6" }), b, fs);
                Eq(0, CountPrefix(p, "--kernel.user_language"), "extra args override language (short name)");

                // Extra arguments still win, by full or short name
                p = Planner.Build(Norm(new LauncherSettings { FrameRate = 60, ExtraArgs = "--vblank_rate=90" }), b, fs);
                Eq(0, CountPrefix(p, "--gpu.vblank_rate="), "short-name override drops managed vblank");
                True(p.Args[p.Args.Count - 1] == "--vblank_rate=90", "override appended");

                // ini round trip + v1.0.0 migration
                var all = new LauncherSettings { GameWidth = 2560, GameHeight = 1440, RenderScale = 2, AspectRatio = "21:9",
                    Anisotropic = -1, GraphicsApi = "vulkan", FixMissingParts = false, Mute = true, MuteUnfocused = true, VolumePercent = 80,
                    Vibration = false, BackgroundInput = true, KeyboardAsPad = true, ExclusiveFullscreen = true, Monitor = 2 };
                Eq(all.Serialize(), LauncherSettings.Parse(all.Serialize()).Serialize(), "pc settings round trip");
                var old = LauncherSettings.Parse("GameExe=x.exe\r\nExtraArgs=--xenos.allow_invalid_fetch_constants=true --foo=1\r\n");
                Eq("--foo=1", old.ExtraArgs, "v1.0 fix arg migrated out of extra args");
                Eq(true, old.FixMissingParts, "v1.0 fix migrated to checkbox");
                var bad = LauncherSettings.Parse("FrameRate=999\nAspectRatio=wide\nGraphicsApi=metal\n");
                Eq(30, bad.FrameRate, "bad framerate ignored"); Eq("16:9", bad.AspectRatio, "bad aspect ignored"); Eq("any", bad.GraphicsApi, "bad api ignored");
                Eq("1920x1080  ·  Borderless fullscreen  ·  1x render", Planner.Summary(new LauncherSettings()), "summary");
            }

            Eq("game", Planner.MakeRelative("D:\\KensRage2Recomp", "D:\\KensRage2Recomp\\game"), "rel inside");
            Eq("game\\x", Planner.MakeRelative("D:\\KensRage2Recomp\\", "d:\\kensrage2recomp\\game\\x"), "rel case-insensitive");
            Eq("D:\\KensRage2RecompOld\\g", Planner.MakeRelative("D:\\KensRage2Recomp", "D:\\KensRage2RecompOld\\g"), "rel sibling prefix kept absolute");
            Eq("E:\\g", Planner.MakeRelative("D:\\KensRage2Recomp", "E:\\g"), "rel other drive");
            // mods
            string mods = Path.Combine(b, "mods");
            p = Planner.Build(Norm(new LauncherSettings()), b, fs);
            Eq(true, p.CanLaunch, "missing mods folder never blocks");
            True(!string.Join("|", p.Args.ToArray()).Contains("game_vfs_overlay"), "no overlay when folder missing");
            fs.Dirs.Add(mods);
            p = Planner.Build(Norm(new LauncherSettings()), b, fs);
            True(p.Args.Contains("--title.game_vfs_overlay=" + mods), "overlay passed when folder exists");
            p = Planner.Build(Norm(new LauncherSettings { ModsEnabled = false }), b, fs);
            True(!string.Join("|", p.Args.ToArray()).Contains("game_vfs_overlay"), "mods off -> no overlay");
            p = Planner.Build(Norm(new LauncherSettings { ExtraArgs = "--game_vfs_overlay=E:\\other" }), b, fs);
            Eq(1, p.Args.FindAll(a => a.Contains("game_vfs_overlay")).Count, "extra-arg overlay replaces field");
            var ms = LauncherSettings.Parse(new LauncherSettings { ModsDir = "my mods", ModsEnabled = false }.Serialize());
            Eq("my mods", ms.ModsDir, "ini mods dir"); Eq(false, ms.ModsEnabled, "ini mods enabled");
            Eq(true, LauncherSettings.Parse("GameExe=x").ModsEnabled, "old ini -> mods on by default");
            Eq("fullscreen", Planner.CvarName("--fullscreen=false"), "cvar name =");
            Eq("fullscreen", Planner.CvarName("-fullscreen"), "cvar name single dash");
            Eq(null, Planner.CvarName("false"), "non-flag");
            Eq(null, Planner.CvarName("--"), "bare dashes");
        }

        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
