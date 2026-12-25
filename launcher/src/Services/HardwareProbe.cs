// Reads the PC's hardware for the graphics recommendations.
//
// Safety: the native queries (DXGI, Direct3D 12, Vulkan loader) run in a separate copy of the launcher
// ("KR2Launcher.exe --probe <file>"), so a misbehaving driver can't take the launcher down with it. If that
// child fails or times out, a registry-only fallback runs in-process (plain managed reads, can't crash).
// Every field is optional: unknown values stay 0 / empty and the recommender copes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace KR2Launcher.Services
{
    public static class HardwareProbe
    {
        // ================= launcher side =================

        /// Probes in a child process (5 s limit), then falls back to the registry. Never throws.
        public static async Task<HardwareProfile> DetectAsync(string logsDir)
        {
            HardwareProfile hw = null;
            try { hw = await Task.Run(() => RunChild()); } catch (Exception) { hw = null; }
            if (hw == null || !hw.HasGpu)
            {
                try { var fb = RegistryFallback(); if (hw == null) hw = fb; else if (!hw.HasGpu) CopyGpu(fb, hw); }
                catch (Exception) { hw ??= new HardwareProfile(); }
            }
            hw ??= new HardwareProfile();
            try { PreferAdapterFromGameLog(hw, logsDir); } catch (Exception) { }
            return hw;
        }

        static HardwareProfile RunChild()
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return null;
            var tmp = Path.Combine(Path.GetTempPath(), "kr2launcher-probe-" + Environment.ProcessId + ".json");
            try
            {
                using var p = Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "--probe " + CommandLine.Quote(tmp),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                if (p == null) return null;
                if (!p.WaitForExit(5000)) { try { p.Kill(); } catch (Exception) { } return null; }
                if (p.ExitCode != 0 || !File.Exists(tmp)) return null;
                return JsonSerializer.Deserialize<HardwareProfile>(File.ReadAllText(tmp));
            }
            finally { try { File.Delete(tmp); } catch (Exception) { } }
        }

        static void CopyGpu(HardwareProfile from, HardwareProfile to)
        {
            to.GpuName = from.GpuName; to.GpuVendorId = from.GpuVendorId;
            to.DedicatedVramMB = from.DedicatedVramMB; to.Source = from.Source; to.OtherGpus = from.OtherGpus;
        }

        /// The game logs the adapter it actually used ("DXGI adapter: NAME (vendor 0x10DE, ..."). On laptops with
        /// two GPUs that settles which one to describe.
        static void PreferAdapterFromGameLog(HardwareProfile hw, string logsDir)
        {
            if (string.IsNullOrEmpty(logsDir) || !Directory.Exists(logsDir)) return;
            FileInfo newest = null;
            foreach (var f in new DirectoryInfo(logsDir).GetFiles("kr2_*.log"))
                if (newest == null || f.LastWriteTimeUtc > newest.LastWriteTimeUtc) newest = f;
            if (newest == null) return;
            foreach (var line in File.ReadLines(newest.FullName))
            {
                int i = line.IndexOf("DXGI adapter: ", StringComparison.Ordinal);
                if (i < 0) continue;
                var rest = line.Substring(i + 14);
                int paren = rest.LastIndexOf(" (vendor", StringComparison.Ordinal);
                var name = (paren > 0 ? rest.Substring(0, paren) : rest).Trim();
                if (name.Length == 0 || string.Equals(name, hw.GpuName, StringComparison.OrdinalIgnoreCase)) return;
                // Only switch to an adapter the probe also saw (keeps its memory figure honest).
                if (hw.OtherGpus.Exists(g => g.StartsWith(name + "|", StringComparison.OrdinalIgnoreCase)))
                {
                    var g = hw.OtherGpus.Find(x => x.StartsWith(name + "|", StringComparison.OrdinalIgnoreCase));
                    var parts = g.Split('|');
                    hw.OtherGpus.Remove(g);
                    hw.OtherGpus.Add(hw.GpuName + "|" + hw.GpuVendorId + "|" + hw.DedicatedVramMB);
                    hw.GpuName = parts[0];
                    if (parts.Length > 1 && uint.TryParse(parts[1], out var v)) hw.GpuVendorId = v;
                    if (parts.Length > 2 && long.TryParse(parts[2], out var m)) hw.DedicatedVramMB = m;
                }
                return;
            }
        }

        // ================= child side: KR2Launcher.exe --probe <file> =================

        public static int RunProbeToFile(string path)
        {
            var hw = new HardwareProfile();
            Try(() => ProbeAdapters(hw));
            Try(() => hw.HasVulkan = NativeLibrary.TryLoad("vulkan-1.dll", out var h) && Free(h));
            Try(() => ProbeMemory(hw));
            Try(() => ProbeCpu(hw));
            Try(() => ProbeMonitor(hw));
            File.WriteAllText(path, JsonSerializer.Serialize(hw), new UTF8Encoding(false));
            return 0;
        }

        static void Try(Action a) { try { a(); } catch (Exception) { } }
        static bool Free(IntPtr h) { NativeLibrary.Free(h); return true; }

        // ---- DXGI adapters ----

        const int DXGI_ERROR_NOT_FOUND = unchecked((int)0x887A0002);
        const uint DXGI_ADAPTER_FLAG_SOFTWARE = 2;

        static void ProbeAdapters(HardwareProfile hw)
        {
            var iidFactory = typeof(IDXGIFactory1).GUID;
            if (CreateDXGIFactory1(ref iidFactory, out var factory) < 0 || factory == null) return;
            try
            {
                var found = new List<(DXGI_ADAPTER_DESC1 d, bool d3d12)>();
                for (uint i = 0; i < 16; i++)
                {
                    if (factory.EnumAdapters1(i, out var adapter) == DXGI_ERROR_NOT_FOUND || adapter == null) break;
                    try
                    {
                        if (adapter.GetDesc1(out var d) < 0) continue;
                        found.Add((d, SupportsD3D12(adapter)));
                    }
                    finally { Marshal.ReleaseComObject(adapter); }
                }
                // The best real (hardware) adapter: most dedicated memory. Software renderers only as a last resort.
                int best = -1;
                for (int i = 0; i < found.Count; i++)
                {
                    bool sw = (found[i].d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) != 0 || found[i].d.VendorId == 0x1414;
                    if (sw) continue;
                    if (best < 0 || (ulong)found[i].d.DedicatedVideoMemory > (ulong)found[best].d.DedicatedVideoMemory) best = i;
                }
                if (best < 0 && found.Count > 0) { best = 0; hw.IsSoftwareRenderer = true; }
                if (best < 0) return;
                var b = found[best].d;
                hw.GpuName = (b.Description ?? "").Trim();
                hw.GpuVendorId = b.VendorId;
                hw.DedicatedVramMB = (long)((ulong)b.DedicatedVideoMemory / (1024 * 1024));
                hw.SharedMemoryMB = (long)((ulong)b.SharedSystemMemory / (1024 * 1024));
                hw.SupportsD3D12 = found[best].d3d12;
                hw.Source = "dxgi";
                for (int i = 0; i < found.Count; i++)
                    if (i != best && (found[i].d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) == 0 && found[i].d.VendorId != 0x1414)
                        hw.OtherGpus.Add((found[i].d.Description ?? "").Trim() + "|" + found[i].d.VendorId + "|" +
                                         (long)((ulong)found[i].d.DedicatedVideoMemory / (1024 * 1024)));
            }
            finally { Marshal.ReleaseComObject(factory); }
        }

        static bool SupportsD3D12(IDXGIAdapter1 adapter)
        {
            IntPtr unk = IntPtr.Zero;
            try
            {
                unk = Marshal.GetIUnknownForObject(adapter);
                var iid = new Guid("189819f1-1db6-4b57-be54-1821339b85f7");   // ID3D12Device
                // With no output pointer, D3D12CreateDevice only checks support: S_FALSE (1) means "would succeed".
                int hr = D3D12CreateDevice(unk, 0xb000 /* feature level 11_0 */, ref iid, IntPtr.Zero);
                return hr == 1 || hr == 0;
            }
            catch (Exception) { return false; }   // no d3d12.dll (very old Windows)
            finally { if (unk != IntPtr.Zero) Marshal.Release(unk); }
        }

        [DllImport("dxgi.dll", ExactSpelling = true)]
        static extern int CreateDXGIFactory1(ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IDXGIFactory1 factory);

        [DllImport("d3d12.dll", ExactSpelling = true)]
        static extern int D3D12CreateDevice(IntPtr adapter, int minimumFeatureLevel, ref Guid riid, IntPtr device);

        // Vtable order matters: every inherited method is declared (unused ones as placeholders).
        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDXGIFactory1
        {
            void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();   // IDXGIObject
            void EnumAdapters(); void MakeWindowAssociation(); void GetWindowAssociation(); void CreateSwapChain(); void CreateSoftwareAdapter(); // IDXGIFactory
            [PreserveSig] int EnumAdapters1(uint index, out IDXGIAdapter1 adapter);                           // IDXGIFactory1
            [PreserveSig] int IsCurrent();
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDXGIAdapter1
        {
            void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();   // IDXGIObject
            void EnumOutputs(); void GetDesc(); void CheckInterfaceSupport();                                 // IDXGIAdapter
            [PreserveSig] int GetDesc1(out DXGI_ADAPTER_DESC1 desc);                                          // IDXGIAdapter1
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DXGI_ADAPTER_DESC1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public uint VendorId, DeviceId, SubSysId, Revision;
            public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
            public uint LuidLow; public int LuidHigh;
            public uint Flags;
        }

        // ---- memory, CPU, monitor ----

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

        static void ProbeMemory(HardwareProfile hw)
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref m)) hw.SystemRamMB = (long)(m.ullTotalPhys / (1024 * 1024));
        }

        static void ProbeCpu(HardwareProfile hw)
        {
            hw.CpuThreads = Environment.ProcessorCount;
            using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            hw.CpuName = ((k?.GetValue("ProcessorNameString") as string) ?? "").Trim();
        }

        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int index);

        static void ProbeMonitor(HardwareProfile hw)
        {
            // The launcher is per-monitor DPI aware (manifest), so these are physical pixels of the primary display.
            hw.MonitorWidth = GetSystemMetrics(0);
            hw.MonitorHeight = GetSystemMetrics(1);
            var dc = GetDC(IntPtr.Zero);
            if (dc != IntPtr.Zero) { hw.RefreshHz = GetDeviceCaps(dc, 116 /* VREFRESH */); ReleaseDC(IntPtr.Zero, dc); }
            if (hw.RefreshHz <= 1) hw.RefreshHz = 0;
        }

        // ================= registry fallback (in-process, managed only) =================

        public static HardwareProfile RegistryFallback()
        {
            var hw = new HardwareProfile();
            Try(() => ProbeMemory(hw));
            Try(() => ProbeCpu(hw));
            Try(() => ProbeMonitor(hw));
            Try(() =>
            {
                using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
                if (cls == null) return;
                foreach (var sub in cls.GetSubKeyNames())
                {
                    if (sub.Length != 4 || !char.IsDigit(sub[0])) continue;
                    try
                    {
                        using var k = cls.OpenSubKey(sub);
                        var name = (k?.GetValue("DriverDesc") as string ?? "").Trim();
                        if (name.Length == 0) continue;
                        long mem = 0;
                        var q = k.GetValue("HardwareInformation.qwMemorySize");
                        if (q is long l) mem = l;
                        else if (k.GetValue("HardwareInformation.MemorySize") is int i32) mem = (uint)i32;
                        else if (k.GetValue("HardwareInformation.MemorySize") is byte[] bytes && bytes.Length >= 4) mem = BitConverter.ToUInt32(bytes, 0);
                        uint vendor = 0;
                        var id = (k.GetValue("MatchingDeviceId") as string ?? "").ToUpperInvariant();
                        int v = id.IndexOf("VEN_", StringComparison.Ordinal);
                        if (v >= 0 && id.Length >= v + 8) uint.TryParse(id.Substring(v + 4, 4), System.Globalization.NumberStyles.HexNumber, null, out vendor);
                        long mb = mem / (1024 * 1024);
                        if (vendor == 0x1414) continue;
                        if (!hw.HasGpu || mb > hw.DedicatedVramMB)
                        {
                            if (hw.HasGpu) hw.OtherGpus.Add(hw.GpuName + "|" + hw.GpuVendorId + "|" + hw.DedicatedVramMB);
                            hw.GpuName = name; hw.GpuVendorId = vendor; hw.DedicatedVramMB = mb;
                        }
                        else hw.OtherGpus.Add(name + "|" + vendor + "|" + mb);
                    }
                    catch (Exception) { /* some subkeys are access-restricted: skip */ }
                }
                if (hw.HasGpu) hw.Source = "registry";
            });
            return hw;
        }
    }
}
