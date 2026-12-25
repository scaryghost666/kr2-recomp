// Graphics presets and hardware-based recommendations. Plain C#, no Windows calls (testable anywhere).
// The hardware itself is read by Services/HardwareProbe.cs.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace KR2Launcher
{
    /// What the probe found. Any field can be unknown (0 / empty / false): every consumer must cope.
    public sealed class HardwareProfile
    {
        public string GpuName { get; set; } = "";
        public uint GpuVendorId { get; set; }
        public long DedicatedVramMB { get; set; }
        public long SharedMemoryMB { get; set; }
        public bool IsSoftwareRenderer { get; set; }
        public bool SupportsD3D12 { get; set; }
        public bool HasVulkan { get; set; }
        public long SystemRamMB { get; set; }
        public string CpuName { get; set; } = "";
        public int CpuThreads { get; set; }
        public int MonitorWidth { get; set; }
        public int MonitorHeight { get; set; }
        public int RefreshHz { get; set; }
        /// "dxgi" (Windows graphics interface), "registry" (fallback) or "" (nothing found).
        public string Source { get; set; } = "";
        public List<string> OtherGpus { get; set; } = new List<string>();

        public bool HasGpu => GpuName.Length > 0 || GpuVendorId != 0;

        public string Vendor
        {
            get
            {
                switch (GpuVendorId)
                {
                    case 0x10DE: return "NVIDIA";
                    case 0x1002: case 0x1022: return "AMD";
                    case 0x8086: return "Intel";
                    case 0x1414: return "Microsoft";
                    case 0x5143: return "Qualcomm";
                }
                var n = GpuName.ToUpperInvariant();
                if (n.Contains("NVIDIA") || n.Contains("GEFORCE") || n.Contains("RTX") || n.Contains("GTX")) return "NVIDIA";
                if (n.Contains("AMD") || n.Contains("RADEON")) return "AMD";
                if (n.Contains("INTEL")) return "Intel";
                return "";
            }
        }

        /// Integrated graphics share system memory and have little or no dedicated video memory.
        public bool IsIntegrated
        {
            get
            {
                if (!HasGpu || IsSoftwareRenderer) return false;
                if (DedicatedVramMB > 0 && DedicatedVramMB < 512) return true;
                // Intel's dedicated cards (Arc) report gigabytes; its integrated ones report ~128 MB or less.
                if (Vendor == "Intel" && DedicatedVramMB < 2048) return true;
                return false;
            }
        }

        /// Laptop graphics run at lower power limits than the desktop part with the same name.
        public bool IsLaptopGpu
        {
            get
            {
                var n = " " + GpuName.ToUpperInvariant() + " ";
                return n.Contains("LAPTOP") || n.Contains("MOBILE") || n.Contains("MAX-Q") || n.Contains(" MAX Q");
            }
        }
    }

    public enum GraphicsPreset { Low, Medium, High, Ultra, Custom }

    public sealed class Recommendation
    {
        public GraphicsPreset Preset;
        public LauncherSettings Settings;          // the input settings with the recommendation applied
        public readonly List<string> Reasons = new List<string>();
        public readonly List<string> Warnings = new List<string>();
    }

    public static class Graphics
    {
        public static readonly string[] AntiAliasingModes = { "none", "fxaa", "fxaa_extreme" };
        public static readonly int[] FpsLimits = { 0, 30 };

        public static string Name(GraphicsPreset p) { return p.ToString().ToUpperInvariant(); }

        public static GraphicsPreset ParsePreset(string s, GraphicsPreset fallback)
        {
            return Enum.TryParse(s, true, out GraphicsPreset p) ? p : fallback;
        }

        // ---------------- presets ----------------
        // Only settings that exist in ReXGlue v0.14.0 and were verified on this game:
        //   render scale (whole numbers; above 1x the launcher adds readback_resolve), FXAA, texture filtering.
        // Presets never touch the output resolution, graphics API, language, audio or controls.

        struct PresetValues { public int Scale, Aniso; public string AA; }

        static PresetValues Values(GraphicsPreset p)
        {
            switch (p)
            {
                case GraphicsPreset.Low: return new PresetValues { Scale = 1, Aniso = 2, AA = "none" };     // 4x filtering
                case GraphicsPreset.Medium: return new PresetValues { Scale = 1, Aniso = 5, AA = "fxaa" };  // 16x + FXAA
                case GraphicsPreset.High: return new PresetValues { Scale = 2, Aniso = 5, AA = "none" };    // 2x detail (also smooths edges)
                case GraphicsPreset.Ultra: return new PresetValues { Scale = 3, Aniso = 5, AA = "none" };   // 3x detail
                default: throw new ArgumentException("Custom has no fixed values");
            }
        }

        public static void Apply(LauncherSettings s, GraphicsPreset p)
        {
            if (p == GraphicsPreset.Custom) { s.Preset = "custom"; return; }
            var v = Values(p);
            s.RenderScale = v.Scale;
            s.Anisotropic = v.Aniso;
            s.AntiAliasing = v.AA;
            s.Preset = p.ToString().ToLowerInvariant();
        }

        /// The preset these settings match exactly, else Custom.
        public static GraphicsPreset Match(LauncherSettings s)
        {
            foreach (var p in new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High, GraphicsPreset.Ultra })
            {
                var v = Values(p);
                if (s.RenderScale == v.Scale && s.Anisotropic == v.Aniso && s.AntiAliasing == v.AA) return p;
            }
            return GraphicsPreset.Custom;
        }

        // ---------------- recommendation ----------------

        static string Gb(long mb)
        {
            if (mb <= 0) return "unknown";
            return mb >= 1024 ? (mb / 1024.0).ToString(mb % 1024 == 0 ? "0" : "0.#", CultureInfo.InvariantCulture) + " GB"
                              : mb.ToString(CultureInfo.InvariantCulture) + " MB";
        }

        /// The largest 16:9 resolution that fits the monitor (the game is 16:9), within the SDK's range.
        public static bool NativeOutput(HardwareProfile hw, out int w, out int h)
        {
            w = h = 0;
            if (hw.MonitorWidth < Planner.MinGameW || hw.MonitorHeight < Planner.MinGameH) return false;
            double aspect = (double)hw.MonitorWidth / hw.MonitorHeight;
            if (Math.Abs(aspect - 16.0 / 9.0) < 0.02 && hw.MonitorWidth <= Planner.MaxGameW)
            {   // a 16:9 screen (1366x768 and friends are only nearly 16:9): use it exactly
                w = hw.MonitorWidth - hw.MonitorWidth % 2; h = hw.MonitorHeight - hw.MonitorHeight % 2;
                return true;
            }
            h = Math.Min(hw.MonitorHeight, hw.MonitorWidth * 9 / 16);
            h -= h % 2;
            w = h * 16 / 9;
            w -= w % 2;
            if (w > Planner.MaxGameW) { w = Planner.MaxGameW - Planner.MaxGameW % 2; h = w * 9 / 16; h -= h % 2; }
            return w >= Planner.MinGameW && h >= Planner.MinGameH;
        }

        /// Recommends settings for this hardware, on top of `current` (keeps everything presets don't own).
        /// Deliberately conservative: smooth 60 FPS first, then image quality.
        public static Recommendation Recommend(HardwareProfile hw, LauncherSettings current)
        {
            var r = new Recommendation { Settings = current.Clone() };
            var preset = GraphicsPreset.Medium;

            if (!hw.HasGpu)
            {
                preset = GraphicsPreset.Low;
                r.Reasons.Add("The graphics card couldn't be identified, so the safest settings are used.");
            }
            else if (hw.IsSoftwareRenderer)
            {
                preset = GraphicsPreset.Low;
                r.Warnings.Add("Windows is using its basic software display driver. Install your graphics card's driver for the game to run well.");
            }
            else if (hw.IsIntegrated)
            {
                preset = GraphicsPreset.Low;
                r.Reasons.Add("Integrated graphics (" + hw.GpuName + "): original detail keeps the frame rate steady.");
            }
            else if (hw.DedicatedVramMB <= 0)
            {
                preset = GraphicsPreset.Medium;
                r.Reasons.Add(hw.GpuName + ": video memory unknown, so a balanced preset is used.");
            }
            else
            {
                long gb = hw.DedicatedVramMB;
                if (gb < 3 * 1024 - 256) preset = GraphicsPreset.Low;
                else if (gb < 5 * 1024 + 512) preset = GraphicsPreset.Medium;
                else if (gb < 11 * 1024) preset = GraphicsPreset.High;
                else preset = GraphicsPreset.Ultra;
                r.Reasons.Add(hw.GpuName + " with " + Gb(hw.DedicatedVramMB) + " of video memory.");
                if (hw.IsLaptopGpu && (preset == GraphicsPreset.High || preset == GraphicsPreset.Ultra))
                {
                    preset = preset == GraphicsPreset.Ultra ? GraphicsPreset.High : GraphicsPreset.Medium;
                    r.Reasons.Add("Laptop graphics run at lower power than desktop cards: one step more conservative.");
                }
            }

            if (hw.SystemRamMB > 0 && hw.SystemRamMB < 8 * 1024 - 512)
            {
                if (preset == GraphicsPreset.High || preset == GraphicsPreset.Ultra) preset = GraphicsPreset.Medium;
                r.Warnings.Add("Only " + Gb(hw.SystemRamMB) + " of system memory. Close other programs while playing.");
            }
            if (hw.CpuThreads > 0 && hw.CpuThreads < 4)
                r.Warnings.Add("This processor has " + hw.CpuThreads + " threads. The game may slow down in big fights.");

            Apply(r.Settings, preset);
            r.Preset = preset;

            // Output resolution: the monitor's own size (largest 16:9 that fits).
            if (NativeOutput(hw, out var w, out var h))
            {
                r.Settings.GameWidth = w; r.Settings.GameHeight = h;
                r.Settings.WindowWidth = w; r.Settings.WindowHeight = h;
                r.Reasons.Add(string.Format(CultureInfo.InvariantCulture, "Output resolution {0} × {1} to match your {2} × {3} display.", w, h, hw.MonitorWidth, hw.MonitorHeight));
            }

            // Graphics API: DirectX 12 when the card supports it, else Vulkan.
            if (hw.Source == "dxgi" && !hw.SupportsD3D12 && hw.HasVulkan)
            {
                r.Settings.GraphicsApi = "vulkan";
                r.Reasons.Add("This card doesn't support DirectX 12 feature level 11, so Vulkan is used.");
            }
            else if (hw.Source == "dxgi" && !hw.SupportsD3D12 && !hw.HasVulkan)
            {
                r.Settings.GraphicsApi = "any";
                r.Warnings.Add("Neither DirectX 12 nor Vulkan was found. Update your graphics driver; the game needs one of them.");
            }
            else r.Settings.GraphicsApi = "any";

            r.Settings.FpsLimit = 0;          // the game's own 60 FPS
            r.Settings.AsyncShaders = true;   // fewer hitches; the rare brief pop-in is the trade-off
            r.Settings.GraphicsConfigured = true;
            return r;
        }
    }
}
