// Xbox / Xbox 360 disc image (XDVDFS / "XISO") reader. Same code as the standalone KR2Extract
// tool, which was verified byte-for-byte against the independent xdvdfs implementation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KR2Launcher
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
}
