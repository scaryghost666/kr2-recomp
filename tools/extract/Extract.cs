// KR2Extract: extracts the game partition (XDVDFS / "XISO") of an Xbox 360 disc image into a folder.
// Usage: KR2Extract.exe [image.iso] [outputDir]   (defaults: the only .iso next to this exe, and "game")
// Targets .NET Framework 4.x so it runs on any Windows 10/11 PC with nothing to install.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KR2Extract
{
    public sealed class XisoEntry
    {
        public string Path;      // relative, '\'-separated on Windows via System.IO.Path
        public uint Sector;
        public uint Size;
        public bool IsDir;
    }

    public sealed class XisoReader : IDisposable
    {
        public const int SectorSize = 2048;
        public const long HeaderOffset = 0x10000; // sector 32 of the game partition
        public static readonly byte[] Magic = Encoding.ASCII.GetBytes("MICROSOFT*XBOX*MEDIA");

        // Where the game partition starts: rebuilt XISO, XGD3, XGD2, XGD1, XGD2 (alt).
        public static readonly long[] PartitionOffsets = { 0x0L, 0x2080000L, 0xFD90000L, 0x18300000L, 0x89D80000L };

        readonly FileStream fs;
        public readonly long Partition;
        public readonly uint RootSector, RootSize;

        public XisoReader(string path)
        {
            fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
            Partition = -1;
            foreach (var off in PartitionOffsets)
            {
                if (off + HeaderOffset + SectorSize > fs.Length) continue;
                var hdr = ReadAt(off + HeaderOffset, SectorSize);
                if (StartsWith(hdr, 0, Magic) && StartsWith(hdr, 0x7EC, Magic))
                {
                    Partition = off;
                    RootSector = BitConverter.ToUInt32(hdr, 20);
                    RootSize = BitConverter.ToUInt32(hdr, 24);
                    break;
                }
            }
            if (Partition < 0)
            {
                fs.Dispose();
                throw new InvalidDataException("This doesn't look like an Xbox / Xbox 360 game disc image (no XDVDFS header found).");
            }
        }

        static bool StartsWith(byte[] buf, int at, byte[] magic)
        {
            if (at + magic.Length > buf.Length) return false;
            for (int i = 0; i < magic.Length; i++) if (buf[at + i] != magic[i]) return false;
            return true;
        }

        byte[] ReadAt(long offset, int count)
        {
            var buf = new byte[count];
            fs.Position = offset;
            int got = 0;
            while (got < count)
            {
                int n = fs.Read(buf, got, count - got);
                if (n <= 0) throw new EndOfStreamException("Disc image is truncated (read past the end at offset 0x" + offset.ToString("X") + ").");
                got += n;
            }
            return buf;
        }

        long SectorOffset(uint sector) { return Partition + (long)sector * SectorSize; }

        /// Lists every file and folder. Directory tables are binary trees of entries:
        /// u16 left, u16 right (in 4-byte units from table start, 0xFFFF = none), u32 sector, u32 size, u8 attr, u8 nameLen, name.
        public List<XisoEntry> List()
        {
            var result = new List<XisoEntry>();
            var dirs = new Stack<KeyValuePair<string, KeyValuePair<uint, uint>>>();
            var seenTables = new HashSet<uint>();
            dirs.Push(new KeyValuePair<string, KeyValuePair<uint, uint>>("", new KeyValuePair<uint, uint>(RootSector, RootSize)));

            while (dirs.Count > 0)
            {
                var d = dirs.Pop();
                uint tSector = d.Value.Key, tSize = d.Value.Value;
                if (tSize == 0) continue;                      // empty folder
                if (!seenTables.Add(tSector)) throw new InvalidDataException("Directory loop detected; image is corrupt.");
                if (tSize > 64 * 1024 * 1024) throw new InvalidDataException("Directory table too large; image is corrupt.");
                if (SectorOffset(tSector) + tSize > fs.Length) throw new InvalidDataException("Directory table outside the image; image is truncated or corrupt.");
                var table = ReadAt(SectorOffset(tSector), (int)tSize);

                var nodes = new Stack<int>();
                var seenNodes = new HashSet<int>();
                nodes.Push(0);
                while (nodes.Count > 0)
                {
                    int at = nodes.Pop();
                    if (at + 14 > table.Length) throw new InvalidDataException("Directory entry runs past its table; image is corrupt.");
                    if (!seenNodes.Add(at)) throw new InvalidDataException("Directory entry loop; image is corrupt.");
                    ushort left = BitConverter.ToUInt16(table, at);
                    ushort right = BitConverter.ToUInt16(table, at + 2);
                    if (left == 0xFFFF && right == 0xFFFF && table[at + 4] == 0xFF && table[at + 12] == 0xFF)
                        continue;                              // padding: an empty table
                    uint sector = BitConverter.ToUInt32(table, at + 4);
                    uint size = BitConverter.ToUInt32(table, at + 8);
                    byte attr = table[at + 12];
                    int nameLen = table[at + 13];
                    if (nameLen == 0 || at + 14 + nameLen > table.Length) throw new InvalidDataException("Bad file name in directory; image is corrupt.");
                    string name = Encoding.ASCII.GetString(table, at + 14, nameLen);
                    CheckName(name);

                    var rel = d.Key.Length == 0 ? name : System.IO.Path.Combine(d.Key, name);
                    bool isDir = (attr & 0x10) != 0;
                    result.Add(new XisoEntry { Path = rel, Sector = sector, Size = size, IsDir = isDir });
                    if (isDir)
                        dirs.Push(new KeyValuePair<string, KeyValuePair<uint, uint>>(rel, new KeyValuePair<uint, uint>(sector, size)));
                    else if (SectorOffset(sector) + size > fs.Length)
                        throw new InvalidDataException("File '" + rel + "' extends past the end of the image; the dump is truncated.");

                    if (right != 0 && right != 0xFFFF) nodes.Push(right * 4);
                    if (left != 0 && left != 0xFFFF) nodes.Push(left * 4);
                }
            }
            return result;
        }

        /// Rejects names that could escape the output folder or that Windows can't create.
        public static void CheckName(string name)
        {
            if (name == "." || name == ".." || name.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }) >= 0)
                throw new InvalidDataException("Unsafe file name in image: '" + name + "'.");
            foreach (char c in name) if (c < 32 || c > 126) throw new InvalidDataException("Unsafe file name in image: '" + name + "'.");
        }

        public void CopyFile(XisoEntry e, string dest, byte[] buffer, Action<long> progress)
        {
            using (var o = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                fs.Position = SectorOffset(e.Sector);
                long left = e.Size;
                while (left > 0)
                {
                    int n = fs.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                    if (n <= 0) throw new EndOfStreamException("Disc image ended while reading '" + e.Path + "'.");
                    o.Write(buffer, 0, n);
                    left -= n;
                    progress(n);
                }
            }
        }

        public void Dispose() { fs.Dispose(); }
    }

    static class Program
    {
        static bool interactive = true;

        static int Main(string[] args)
        {
            var argList = new List<string>(args);
            if (argList.Remove("--no-pause")) interactive = false;
            Console.WriteLine("Ken's Rage 2 Recomp - disc image extractor");
            Console.WriteLine();
            int code;
            try { code = Run(argList); }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine();
                Console.WriteLine("ERROR: " + ex.Message);
                Console.ResetColor();
                code = 1;
            }
            if (interactive)
            {
                Console.WriteLine();
                Console.WriteLine("Press Enter to close.");
                try { Console.ReadLine(); } catch (Exception) { }
            }
            return code;
        }

        static int Run(List<string> args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string iso;
            if (args.Count >= 1) iso = Path.GetFullPath(args[0]);
            else
            {
                var isos = Directory.GetFiles(baseDir, "*.iso");
                if (isos.Length == 0) throw new FileNotFoundException("No .iso file found next to KR2Extract.exe.");
                if (isos.Length > 1) throw new InvalidOperationException("More than one .iso found; run it as: KR2Extract.exe \"your.iso\"");
                iso = isos[0];
            }
            string outDir = Path.GetFullPath(args.Count >= 2 ? args[1] : Path.Combine(baseDir, "game"));
            string tmpDir = outDir + ".partial";

            Console.WriteLine("Image:  " + iso);
            Console.WriteLine("Output: " + outDir);
            if (File.Exists(Path.Combine(outDir, "default.xex")))
            {
                Console.WriteLine();
                Console.WriteLine("Already extracted (default.xex is there). Nothing to do.");
                Console.WriteLine("To extract again, delete or rename the output folder first.");
                return 0;
            }
            if (Directory.Exists(outDir) && Directory.GetFileSystemEntries(outDir).Length > 0)
                throw new InvalidOperationException("The output folder exists and isn't empty: " + outDir + "\nMove or rename it first so nothing gets overwritten.");

            using (var x = new XisoReader(iso))
            {
                Console.WriteLine("Game partition found at offset 0x" + x.Partition.ToString("X") + ".");
                var entries = x.List();
                long total = 0; int files = 0;
                foreach (var e in entries) if (!e.IsDir) { total += e.Size; files++; }
                Console.WriteLine(files + " files, " + (total / 1048576.0).ToString("0") + " MB.");

                bool hasXex = false;
                foreach (var e in entries) if (!e.IsDir && string.Equals(e.Path, "default.xex", StringComparison.OrdinalIgnoreCase)) hasXex = true;
                if (!hasXex) throw new InvalidDataException("No default.xex at the root of the disc; this may not be a game disc.");

                try
                {
                    var root = Path.GetPathRoot(outDir);
                    var free = new DriveInfo(root).AvailableFreeSpace;
                    if (free < total + 64L * 1048576)
                        throw new IOException("Not enough free space on " + root + ": need " + (total / 1048576) + " MB, have " + (free / 1048576) + " MB.");
                }
                catch (ArgumentException) { /* not a normal drive letter; skip the check */ }

                // Extract into "<out>.partial" and rename at the end, so an interrupted run never looks finished.
                Directory.CreateDirectory(tmpDir);
                var buf = new byte[4 << 20];
                long done = 0; int lastPct = -1;
                var start = DateTime.UtcNow;
                foreach (var e in entries)
                {
                    var dest = Path.Combine(tmpDir, e.Path);
                    if (e.IsDir) { Directory.CreateDirectory(dest); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    x.CopyFile(e, dest, buf, n =>
                    {
                        done += n;
                        int pct = total == 0 ? 100 : (int)(done * 100 / total);
                        if (pct != lastPct)
                        {
                            lastPct = pct;
                            Console.Write("\rExtracting... " + pct + "%   ");
                        }
                    });
                }
                if (total == 0) Console.Write("\rExtracting... 100%   ");
                Console.WriteLine();

                // Verify sizes before declaring success.
                foreach (var e in entries)
                {
                    if (e.IsDir) continue;
                    var len = new FileInfo(Path.Combine(tmpDir, e.Path)).Length;
                    if (len != e.Size) throw new IOException("Size mismatch after extraction: " + e.Path);
                }

                if (Directory.Exists(outDir)) Directory.Delete(outDir); // empty (checked above)
                Directory.Move(tmpDir, outDir);
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("Done in " + (DateTime.UtcNow - start).TotalSeconds.ToString("0") + " s. Game data is in: " + outDir);
                Console.ResetColor();
            }
            return 0;
        }
    }
}
