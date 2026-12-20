using System;
using System.IO;
using System.Threading;
using KR2Launcher;

static class SetupTests
{
    static int fails = 0, passes = 0;
    static void Check(bool c, string name) { if (c) passes++; else { fails++; Console.WriteLine("FAIL " + name); } }

    static int Main(string[] args)
    {
        string d = args[0];
        // The xex inside the synthetic images: extract once with no hash requirement to learn it.
        string xexHash;
        using (var x = new XisoReader(Path.Combine(d, "xgd3.iso")))
        {
            var tmp = Path.GetTempFileName();
            foreach (var e in x.List()) if (e.Path == "default.xex") x.CopyFile(e, tmp, new byte[65536], n => { });
            xexHash = GameSetup.Sha256OfFile(tmp);
            File.Delete(tmp);
        }

        // 1. Right version: extracts, no .partial left, xex verified.
        string out1 = Path.Combine(d, "out1", "game");
        int reports = 0;
        GameSetup.ExtractIso(Path.Combine(d, "xgd3.iso"), out1, p => reports++, CancellationToken.None, xexHash);
        Check(File.Exists(Path.Combine(out1, "default.xex")), "extracted default.xex");
        Check(File.Exists(Path.Combine(out1, "media", "sub", "deep", "a.txt")), "nested file extracted");
        Check(Directory.GetFiles(Path.Combine(out1, "many")).Length == 120, "120 files in 'many'");
        Check(!Directory.Exists(out1 + ".partial"), "no partial left");
        Check(reports > 0, "progress reported");

        // 2. Running setup again refuses (already set up).
        bool threw = false;
        try { GameSetup.ExtractIso(Path.Combine(d, "xgd3.iso"), out1, null, CancellationToken.None, xexHash); }
        catch (InvalidOperationException) { threw = true; }
        Check(threw, "already set up refused");

        // 3. Wrong version (the real fingerprint won't match the synthetic xex): nothing extracted.
        string out2 = Path.Combine(d, "out2", "game");
        threw = false; string msg = "";
        try { GameSetup.ExtractIso(Path.Combine(d, "xgd3.iso"), out2, null, CancellationToken.None); }
        catch (InvalidDataException ex) { threw = true; msg = ex.Message; }
        Check(threw && msg.Contains("supported version"), "wrong version refused: " + msg.Split('\n')[0]);
        Check(!Directory.Exists(out2) && !Directory.Exists(out2 + ".partial"), "wrong version: nothing written");

        // 4. Not a game disc / no default.xex.
        threw = false;
        try { GameSetup.ExtractIso(Path.Combine(d, "not.iso"), Path.Combine(d, "out3", "game"), null, CancellationToken.None, xexHash); }
        catch (InvalidDataException) { threw = true; }
        Check(threw, "random file refused");
        threw = false;
        try { GameSetup.ExtractIso(Path.Combine(d, "noxex.iso"), Path.Combine(d, "out4", "game"), null, CancellationToken.None, xexHash); }
        catch (InvalidDataException) { threw = true; }
        Check(threw, "disc without default.xex refused");

        // 5. Non-empty target folder is never overwritten.
        string out5 = Path.Combine(d, "out5", "game");
        Directory.CreateDirectory(out5);
        File.WriteAllText(Path.Combine(out5, "keep.txt"), "mine");
        threw = false;
        try { GameSetup.ExtractIso(Path.Combine(d, "xgd3.iso"), out5, null, CancellationToken.None, xexHash); }
        catch (InvalidOperationException) { threw = true; }
        Check(threw && File.ReadAllText(Path.Combine(out5, "keep.txt")) == "mine", "non-empty folder untouched");

        // 6. Cancel mid-extraction: throws, leaves no "game", cleanup removes the partial folder.
        string out6 = Path.Combine(d, "out6", "game");
        var cts = new CancellationTokenSource();
        threw = false;
        try { GameSetup.ExtractIso(Path.Combine(d, "xgd3.iso"), out6, p => { if (p.Done > 0) cts.Cancel(); }, cts.Token, xexHash); }
        catch (OperationCanceledException) { threw = true; }
        Check(threw, "cancel throws");
        Check(!File.Exists(Path.Combine(out6, "default.xex")), "cancel: game not marked set up");
        GameSetup.CleanupPartial(out6);
        Check(!Directory.Exists(out6 + ".partial"), "cancel: partial cleaned");
        // and a retry after cancel works
        GameSetup.ExtractIso(Path.Combine(d, "xgd3.iso"), out6, null, CancellationToken.None, xexHash);
        Check(File.Exists(Path.Combine(out6, "default.xex")), "retry after cancel works");

        // 7. IsSupportedXex uses the real fingerprint: the synthetic xex is not it.
        Check(!GameSetup.IsSupportedXex(Path.Combine(out1, "default.xex")), "synthetic xex not supported");
        Check(!GameSetup.IsSupportedXex(Path.Combine(d, "missing.xex")), "missing xex not supported");

        // 8. DLC package checks.
        string name;
        Check(GameSetup.CheckDlcPackage(Path.Combine(d, "good_live"), out name) == null && name == "FotNS KR2 Download Pack Scroll 1", "LIVE KR2 package ok, name read");
        Check(GameSetup.CheckDlcPackage(Path.Combine(d, "good_con"), out name) == null, "CON KR2 package ok");
        var r = GameSetup.CheckDlcPackage(Path.Combine(d, "kr1"), out name);
        Check(r != null && r.Contains("4B4F07FE"), "Ken's Rage 1 pack refused: " + r);
        r = GameSetup.CheckDlcPackage(Path.Combine(d, "notpkg.zip"), out name);
        Check(r != null && r.Contains("unzip"), "zip refused with hint: " + r);
        Check(GameSetup.CheckDlcPackage(Path.Combine(d, "tiny"), out name) != null, "truncated refused");
        Check(GameSetup.CheckDlcPackage(Path.Combine(d, "nope"), out name) != null, "missing refused");

        Console.WriteLine(passes + " passed, " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }
}
