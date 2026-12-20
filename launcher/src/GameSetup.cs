// First-run setup for players: verify their own Ken's Rage 2 disc image and extract it, and add
// their own DLC packages. No game files ship with the release; only the fingerprint below.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace KR2Launcher
{
    public static class GameSetup
    {
        /// SHA-256 of the default.xex this recomp was built from (Fist of the North Star: Ken's Rage 2,
        /// Xbox 360, USA/Europe disc, title 4B5607E3, media 51CFBFD9). The recompiled code only runs
        /// with this exact executable.
        public const string SupportedXexSha256 = "4e02c1a4a72b188ce90e8543e87bfeda9a622318195e94528b35d5dd5d28fca0";
        public const long SupportedXexSize = 8269824;
        public const uint TitleId = 0x4B5607E3;

        public sealed class Progress
        {
            public string Stage = "";
            public long Done, Total;
        }

        public static string Sha256Hex(Stream s)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(s);
                var sb = new StringBuilder(64);
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static string Sha256OfFile(string path)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16))
                return Sha256Hex(f);
        }

        /// True when the file is the supported default.xex (size checked first, so it's cheap to call).
        public static bool IsSupportedXex(string path)
        {
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists || fi.Length != SupportedXexSize) return false;
                return string.Equals(Sha256OfFile(path), SupportedXexSha256, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        /// Checks the disc image, then extracts it into outDir via "outDir.partial" so an interrupted
        /// setup never looks finished. Throws with a player-readable message on any problem.
        public static void ExtractIso(string isoPath, string outDir, Action<Progress> report, CancellationToken cancel,
                                      string expectedSha256 = SupportedXexSha256)
        {
            var p = new Progress();
            Action<string> stage = s => { p.Stage = s; if (report != null) report(p); };

            if (File.Exists(Path.Combine(outDir, "default.xex")))
                throw new InvalidOperationException("The game is already set up in:\n" + outDir);
            if (Directory.Exists(outDir) && Directory.GetFileSystemEntries(outDir).Length > 0)
                throw new InvalidOperationException("The folder '" + outDir + "' already has files in it. Move or rename it first so nothing gets overwritten.");

            stage("Reading the disc image...");
            using (var x = new XisoReader(isoPath))
            {
                var entries = x.List();
                XisoEntry xex = null;
                long total = 0;
                foreach (var e in entries)
                {
                    if (e.IsDir) continue;
                    total += e.Size;
                    if (string.Equals(e.Path, "default.xex", StringComparison.OrdinalIgnoreCase)) xex = e;
                }
                if (xex == null) throw new InvalidDataException("This disc image has no default.xex, so it isn't an Xbox 360 game disc.");

                stage("Checking it's the supported version of Ken's Rage 2...");
                string hash;
                var tmp = Path.GetTempFileName();
                try
                {
                    x.CopyFile(xex, tmp, new byte[1 << 20], n => { });
                    hash = Sha256OfFile(tmp);
                }
                finally { try { File.Delete(tmp); } catch (Exception) { } }
                if (!string.Equals(hash, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(
                        "This isn't the supported version of Fist of the North Star: Ken's Rage 2.\n\n" +
                        "The recomp needs the Xbox 360 USA/Europe disc (title 4B5607E3). Other versions, " +
                        "other games and modified copies can't work with it.");

                try
                {
                    var root = Path.GetPathRoot(Path.GetFullPath(outDir));
                    var free = new DriveInfo(root).AvailableFreeSpace;
                    if (free < total + 64L * 1048576)
                        throw new IOException("Not enough free space on " + root + ": the game needs " +
                                              (total / 1048576) + " MB, " + (free / 1048576) + " MB is free.");
                }
                catch (ArgumentException) { /* not a drive letter path; skip the check */ }

                var partial = outDir + ".partial";
                if (Directory.Exists(partial)) Directory.Delete(partial, true);  // our own leftover
                Directory.CreateDirectory(partial);
                var buffer = new byte[4 << 20];
                p.Total = total;
                p.Done = 0;
                stage("Extracting game files...");
                long lastReport = 0;
                foreach (var e in entries)
                {
                    cancel.ThrowIfCancellationRequested();
                    var dest = Path.Combine(partial, e.Path);
                    if (e.IsDir) { Directory.CreateDirectory(dest); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    x.CopyFile(e, dest, buffer, n =>
                    {
                        cancel.ThrowIfCancellationRequested();
                        p.Done += n;
                        if (p.Done - lastReport >= 16L * 1048576 || p.Done == p.Total)
                        {
                            lastReport = p.Done;
                            if (report != null) report(p);
                        }
                    });
                }
                cancel.ThrowIfCancellationRequested();
                stage("Verifying...");
                foreach (var e in entries)
                {
                    if (e.IsDir) continue;
                    if (new FileInfo(Path.Combine(partial, e.Path)).Length != e.Size)
                        throw new IOException("A file didn't extract completely: " + e.Path);
                }
                if (!string.Equals(Sha256OfFile(Path.Combine(partial, "default.xex")), expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("default.xex changed during extraction. Please try again.");
                cancel.ThrowIfCancellationRequested();  // last point a Cancel can still stop setup
                if (Directory.Exists(outDir)) Directory.Delete(outDir);  // empty, checked above
                Directory.Move(partial, outDir);
                stage("Done.");
            }
        }

        /// Removes a partial extraction left by a cancelled or failed setup.
        public static void CleanupPartial(string outDir)
        {
            try
            {
                var partial = outDir + ".partial";
                if (Directory.Exists(partial)) Directory.Delete(partial, true);
            }
            catch (Exception) { }
        }

        // ---------------------------------------------------------------- DLC

        /// Checks an Xbox 360 content package header: CON/LIVE/PIRS magic, title ID at 0x360,
        /// display name (UTF-16BE) at 0x411. Returns null when it's a valid Ken's Rage 2 package,
        /// otherwise the reason it can't be used.
        public static string CheckDlcPackage(string path, out string displayName)
        {
            displayName = Path.GetFileName(path);
            byte[] h = new byte[0x491];
            try
            {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    int got = 0;
                    while (got < h.Length)
                    {
                        int n = f.Read(h, got, h.Length - got);
                        if (n <= 0) break;
                        got += n;
                    }
                    if (got < h.Length) return "too small to be an Xbox 360 content package";
                }
            }
            catch (Exception ex) { return "can't be read (" + ex.Message + ")"; }

            string magic = Encoding.ASCII.GetString(h, 0, 4);
            if (magic != "LIVE" && magic != "PIRS" && magic != "CON ")
                return "not an Xbox 360 content package (if it's a .zip, unzip it first)";
            uint title = (uint)(h[0x360] << 24 | h[0x361] << 16 | h[0x362] << 8 | h[0x363]);
            var name = Encoding.BigEndianUnicode.GetString(h, 0x411, 0x80);
            int z = name.IndexOf('\0');
            if (z >= 0) name = name.Substring(0, z);
            if (name.Trim().Length > 0) displayName = name.Trim();
            if (title != TitleId)
                return "content for a different game (title " + title.ToString("X8") + "), not Ken's Rage 2";
            return null;
        }
    }
}
