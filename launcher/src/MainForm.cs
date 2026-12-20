using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace KR2Launcher
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch (Exception) { /* not on Windows / very old Windows */ }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => ShowFatal(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowFatal(e.ExceptionObject as Exception);
            Application.Run(new MainForm());
        }

        static void ShowFatal(Exception ex)
        {
            MessageBox.Show("Unexpected error:\n\n" + (ex == null ? "unknown" : ex.ToString()),
                "Ken's Rage 2 Recomp Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    sealed class MainForm : Form
    {
        const string AppTitle = "Ken's Rage 2 Recomp Launcher";
        static readonly Color Bg = Color.FromArgb(24, 22, 24);
        static readonly Color Panel = Color.FromArgb(36, 33, 36);
        static readonly Color Fg = Color.FromArgb(232, 228, 224);
        static readonly Color Dim = Color.FromArgb(160, 152, 148);
        static readonly Color Accent = Color.FromArgb(196, 40, 40);
        static readonly Color OkC = Color.FromArgb(96, 200, 120);
        static readonly Color WarnC = Color.FromArgb(230, 180, 60);
        static readonly Color ErrC = Color.FromArgb(240, 90, 90);

        static readonly int[,] Presets = {
            { 1280, 720 }, { 1600, 900 }, { 1920, 1080 }, { 2560, 1080 },
            { 2560, 1440 }, { 3440, 1440 }, { 3840, 2160 } };

        readonly string baseDir;
        readonly string settingsPath;
        LauncherSettings settings;

        TextBox exeBox, dataBox, updBox, modsBox, extraBox, previewBox;
        CheckBox fullscreenBox, closeBox, modsOnBox;
        ComboBox resCombo;
        NumericUpDown wBox, hBox;
        TableLayoutPanel statusPanel;
        Button launchBtn;
        Label footer;
        TableLayoutPanel root;
        Button setupBtn, dlcBtn, vcBtn, setupCancelBtn;
        ProgressBar setupBar;
        Label setupLabel;
        Panel setupPanel;
        CancellationTokenSource setupCts;
        Thread setupThread;
        GroupBox filesGroup;
        Image wallpaper;
        bool wallpaperIsCustom;
        Bitmap backCache;
        public static readonly string[] CustomWallpaperNames = { "wallpaper.jpg", "wallpaper.jpeg", "wallpaper.png", "wallpaper.bmp" };
        bool syncing;
        readonly List<Label> rowLabels = new List<Label>();
        Process running;

        public MainForm()
        {
            baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            settingsPath = Path.Combine(baseDir, LauncherSettings.FileName);
            try { settings = LauncherSettings.Load(settingsPath); }
            catch (Exception ex)
            {
                settings = new LauncherSettings();
                MessageBox.Show("Couldn't read " + LauncherSettings.FileName + "; using defaults.\n\n" + ex.Message,
                    AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            Text = AppTitle;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Font = new Font("Segoe UI", 9f);
            BackColor = Bg; ForeColor = Fg;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(640, 880);
            MinimumSize = new Size(560, 870);
            DoubleBuffered = true;
            LoadWallpaper();

            BuildUi();
            LoadIntoUi();
            RefreshStatus();
            FormClosing += (s, e) =>
            {
                if (SetupRunning)
                {
                    MessageBox.Show(this, "Setup is still running. Press Cancel first, or wait for it to finish.", AppTitle);
                    e.Cancel = true;
                    return;
                }
                TrySave(false);
            };
        }

        // ---------------- layout ----------------

        void BuildUi()
        {
            root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14), BackColor = Color.Transparent };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(root);

            // Top margin leaves a band where the wallpaper shows through clearly.
            var title = new ShadowLabel { Text = "FIST OF THE NORTH STAR: KEN'S RAGE 2", AutoSize = true,
                Font = new Font("Segoe UI", 15f, FontStyle.Bold), ForeColor = Fg, Margin = new Padding(0, 136, 0, 0) };
            var sub = new ShadowLabel { Text = "Native PC recomp  ·  ReXGlue", AutoSize = true, ForeColor = Accent,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(2, 0, 0, 10) };
            AddRoot(title);
            AddRoot(sub);

            // Game files
            var files = Section("Game files");
            exeBox = AddPathRow(files, "Game executable", true);
            dataBox = AddPathRow(files, "Game data folder", false);
            updBox = AddPathRow(files, "Title update (optional)", false);
            modsBox = AddPathRow(files, "Mods folder", false);
            modsOnBox = new CheckBox { Text = "Load mods (files here replace the game's)", AutoSize = true, ForeColor = Fg, Margin = new Padding(0, 2, 0, 4) };
            files.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            files.Controls.Add(new Label { AutoSize = true, Text = "" }, 0, files.RowCount);
            files.Controls.Add(modsOnBox, 1, files.RowCount);
            files.SetColumnSpan(modsOnBox, 2);
            files.RowCount++;
            filesGroup = (GroupBox)files.Parent;
            AddRoot(files.Parent);

            // First-run setup actions
            var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8), BackColor = Color.Transparent };
            setupBtn = SmallButton("Set up from ISO...");
            setupBtn.Margin = new Padding(0, 0, 6, 0);
            setupBtn.Click += (s, e) => SetupFromIso();
            dlcBtn = SmallButton("Add DLC...");
            dlcBtn.Margin = new Padding(0, 0, 6, 0);
            dlcBtn.Click += (s, e) => AddDlc();
            vcBtn = SmallButton("Get VC++ runtime");
            vcBtn.Margin = new Padding(0, 0, 6, 0);
            vcBtn.Visible = false;
            vcBtn.Click += (s, e) => OpenUrl(Planner.VcRedistUrl);
            actions.Controls.Add(setupBtn);
            actions.Controls.Add(dlcBtn);
            actions.Controls.Add(vcBtn);
            AddRoot(actions);

            // Setup progress (hidden until a setup runs)
            setupPanel = new Panel { Dock = DockStyle.Fill, Height = 52, Visible = false, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 8) };
            setupLabel = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 20, ForeColor = Fg, BackColor = Color.Transparent, Text = "" };
            var barRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 28, ColumnCount = 2, BackColor = Color.Transparent };
            barRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            barRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            setupBar = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 1000, Margin = new Padding(0, 3, 6, 3) };
            setupCancelBtn = SmallButton("Cancel");
            setupCancelBtn.Click += (s, e) => { if (setupCts != null) setupCts.Cancel(); setupCancelBtn.Enabled = false; setupLabel.Text = "Cancelling..."; };
            barRow.Controls.Add(setupBar, 0, 0);
            barRow.Controls.Add(setupCancelBtn, 1, 0);
            setupPanel.Controls.Add(barRow);
            setupPanel.Controls.Add(setupLabel);
            AddRoot(setupPanel);

            // Display
            var disp = Section("Display");
            fullscreenBox = new CheckBox { Text = "Fullscreen", AutoSize = true, ForeColor = Fg, Margin = new Padding(0, 4, 0, 4) };
            disp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            disp.Controls.Add(new Label { AutoSize = true, Text = "" }, 0, disp.RowCount);
            disp.Controls.Add(fullscreenBox, 1, disp.RowCount);
            disp.SetColumnSpan(fullscreenBox, 2);
            disp.RowCount++;

            resCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Panel, ForeColor = Fg, Width = 150, Margin = new Padding(0, 3, 10, 3) };
            for (int i = 0; i < Presets.GetLength(0); i++) resCombo.Items.Add(Presets[i, 0] + " x " + Presets[i, 1]);
            resCombo.Items.Add("Custom");
            wBox = new NumericUpDown { BackColor = Panel, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle, Minimum = Planner.MinW, Maximum = Planner.MaxW, Width = 70, Margin = new Padding(0, 3, 4, 3) };
            hBox = new NumericUpDown { BackColor = Panel, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle, Minimum = Planner.MinH, Maximum = Planner.MaxH, Width = 70, Margin = new Padding(4, 3, 0, 3) };
            var resRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            resRow.Controls.Add(resCombo);
            resRow.Controls.Add(wBox);
            resRow.Controls.Add(new Label { Text = "x", AutoSize = true, ForeColor = Dim, Margin = new Padding(0, 6, 0, 0) });
            resRow.Controls.Add(hBox);
            AddRow(disp, "Window size", resRow);
            AddRoot(disp.Parent);

            // Advanced
            var adv = Section("Advanced");
            extraBox = new TextBox { Dock = DockStyle.Fill, BackColor = Panel, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle };
            AddRow(adv, "Extra arguments", extraBox);
            previewBox = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = Bg, ForeColor = Dim,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 8.5f) };
            var copyBtn = SmallButton("Copy");
            copyBtn.Click += (s, e) => { try { Clipboard.SetText(previewBox.Text.Length > 0 ? previewBox.Text : " "); } catch (Exception) { } };
            AddRow(adv, "Command", previewBox, copyBtn);
            AddRoot(adv.Parent);

            // Status
            var statusGroup = Section("Status");
            statusPanel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Margin = new Padding(0) };
            statusGroup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            statusGroup.Controls.Add(statusPanel, 0, 0);
            statusGroup.SetColumnSpan(statusPanel, 3);
            statusGroup.RowCount = 1;
            AddRoot(statusGroup.Parent);

            // Bottom bar
            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 10, 0, 0) };
            bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            closeBox = new CheckBox { Text = "Close launcher after starting", AutoSize = true, ForeColor = Fg, Anchor = AnchorStyles.Left };
            var openBtn = SmallButton("Open folder");
            openBtn.Click += (s, e) => OpenFolder();
            var saveBtn = SmallButton("Save");
            saveBtn.Click += (s, e) => { if (TrySave(true)) SetFooter("Settings saved.", OkC); };
            launchBtn = new Button { Text = "LAUNCH", Width = 130, Height = 38, FlatStyle = FlatStyle.Flat,
                BackColor = Accent, ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Margin = new Padding(8, 0, 0, 0), Cursor = Cursors.Hand };
            launchBtn.FlatAppearance.BorderSize = 0;
            launchBtn.Click += (s, e) => Launch();
            bottom.Controls.Add(closeBox, 0, 0);
            bottom.Controls.Add(openBtn, 1, 0);
            bottom.Controls.Add(saveBtn, 2, 0);
            bottom.Controls.Add(launchBtn, 3, 0);
            AddRoot(bottom);

            footer = new Label { AutoSize = true, ForeColor = Dim, Margin = new Padding(0, 8, 0, 0), Text = "Settings: " + settingsPath };
            AddRoot(footer);

            // change tracking
            EventHandler changed = (s, e) => RefreshStatus();
            exeBox.TextChanged += changed; dataBox.TextChanged += changed; updBox.TextChanged += changed;
            modsBox.TextChanged += changed; modsOnBox.CheckedChanged += changed;
            extraBox.TextChanged += changed; fullscreenBox.CheckedChanged += changed;
            resCombo.SelectedIndexChanged += (s, e) =>
            {
                if (syncing) return;
                int i = resCombo.SelectedIndex;
                if (i >= 0 && i < Presets.GetLength(0))
                {
                    syncing = true;
                    wBox.Value = Presets[i, 0]; hBox.Value = Presets[i, 1];
                    syncing = false;
                }
                RefreshStatus();
            };
            EventHandler sizeChanged = (s, e) => { if (!syncing) SyncPreset(); RefreshStatus(); };
            wBox.ValueChanged += sizeChanged; hBox.ValueChanged += sizeChanged;
        }

        void AddRoot(Control c)
        {
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(c, 0, root.RowCount);
            root.RowCount++;
        }

        TableLayoutPanel Section(string name)
        {
            var g = new GroupBox { Text = name, BackColor = Color.Transparent, Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ForeColor = Dim,
                Padding = new Padding(10, 6, 10, 8), Margin = new Padding(0, 0, 0, 8) };
            var t = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, RowCount = 0, ForeColor = Fg };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            g.Controls.Add(t);
            return t;
        }

        void AddRow(TableLayoutPanel t, string label, Control main, Control extra = null)
        {
            int r = t.RowCount;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var l = new Label { Text = label, AutoSize = true, ForeColor = Fg, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 6, 6) };
            rowLabels.Add(l);
            t.Controls.Add(l, 0, r);
            main.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            t.Controls.Add(main, 1, r);
            if (extra != null) t.Controls.Add(extra, 2, r);
            else t.SetColumnSpan(main, 2);
            t.RowCount = r + 1;
        }

        TextBox AddPathRow(TableLayoutPanel t, string label, bool isFile)
        {
            var box = new TextBox { BackColor = Panel, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle };
            var btn = SmallButton("Browse…");
            btn.Click += (s, e) => Browse(box, isFile, label);
            AddRow(t, label, box, btn);
            return box;
        }

        Button SmallButton(string text)
        {
            var b = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Panel, ForeColor = Fg,
                Margin = new Padding(6, 2, 0, 2), Padding = new Padding(6, 0, 6, 0), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = Color.FromArgb(80, 74, 76);
            return b;
        }

        // ---------------- wallpaper ----------------

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED: no flicker with see-through panels
                return cp;
            }
        }

        void LoadWallpaper()
        {
            // A wallpaper.jpg/png next to the launcher replaces the built-in one.
            foreach (var name in CustomWallpaperNames)
            {
                var path = Path.Combine(baseDir, name);
                if (!File.Exists(path)) continue;
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var img = Image.FromStream(fs))
                        wallpaper = new Bitmap(img);
                    wallpaperIsCustom = true;
                    return;
                }
                catch (Exception) { /* unreadable image: fall back to the built-in one */ }
            }
            try
            {
                using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("KR2Launcher.wallpaper.jpg"))
                {
                    if (st == null) return;
                    using (var img = Image.FromStream(st)) wallpaper = new Bitmap(img);
                }
            }
            catch (Exception) { wallpaper = null; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (backCache != null) { backCache.Dispose(); backCache = null; }
            Invalidate(true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (wallpaper == null || ClientSize.Width <= 0 || ClientSize.Height <= 0) { base.OnPaintBackground(e); return; }
            if (backCache == null || backCache.Size != ClientSize) BuildBackCache();
            e.Graphics.DrawImageUnscaled(backCache, 0, 0);
        }

        void BuildBackCache()
        {
            if (backCache != null) backCache.Dispose();
            int w = ClientSize.Width, h = ClientSize.Height;
            backCache = new Bitmap(w, h);
            using (var g = Graphics.FromImage(backCache))
            {
                g.Clear(Bg);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                // "cover" scaling: fill the window, crop the overflow (built-in art keeps its sky at the top).
                float scale = Math.Max((float)w / wallpaper.Width, (float)h / wallpaper.Height);
                float dw = wallpaper.Width * scale, dh = wallpaper.Height * scale;
                float dx = (w - dw) / 2f;
                float dy = wallpaperIsCustom ? (h - dh) / 2f : 0f;
                g.DrawImage(wallpaper, dx, dy, dw, dh);

                // Darken behind the controls so text stays readable; keep the header band bright.
                int bandEnd = filesGroup != null ? Math.Max(1, filesGroup.Top - 70) : h / 4;
                int fullDark = Math.Min(h, bandEnd + 90);
                using (var light = new SolidBrush(Color.FromArgb(wallpaperIsCustom ? 70 : 25, 0, 0, 0)))
                    g.FillRectangle(light, 0, 0, w, bandEnd);
                if (fullDark > bandEnd)
                    using (var ramp = new System.Drawing.Drawing2D.LinearGradientBrush(
                        new Rectangle(0, bandEnd - 1, w, fullDark - bandEnd + 2),
                        Color.FromArgb(wallpaperIsCustom ? 70 : 25, 0, 0, 0), Color.FromArgb(185, 8, 6, 8), 90f))
                        g.FillRectangle(ramp, 0, bandEnd, w, fullDark - bandEnd);
                using (var dark = new SolidBrush(Color.FromArgb(185, 8, 6, 8)))
                    g.FillRectangle(dark, 0, fullDark, w, h - fullDark);
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // Line up the label column across all sections (after DPI scaling has happened).
            int w = 0;
            foreach (var l in rowLabels) w = Math.Max(w, l.PreferredWidth);
            foreach (var l in rowLabels) l.MinimumSize = new Size(w, 0);
            RefreshStatus();
            if (backCache != null) { backCache.Dispose(); backCache = null; } // layout is final now
            Invalidate(true);
            ActiveControl = launchBtn.Enabled ? (Control)launchBtn : exeBox;
            exeBox.SelectionLength = 0;
        }

        // ---------------- data ----------------

        void LoadIntoUi()
        {
            exeBox.Text = settings.GameExe;
            dataBox.Text = settings.GameDataDir;
            updBox.Text = settings.UpdateDataDir;
            modsBox.Text = settings.ModsDir;
            modsOnBox.Checked = settings.ModsEnabled;
            fullscreenBox.Checked = settings.Fullscreen;
            syncing = true;
            wBox.Value = Clamp(settings.WindowWidth, Planner.MinW, Planner.MaxW);
            hBox.Value = Clamp(settings.WindowHeight, Planner.MinH, Planner.MaxH);
            syncing = false;
            SyncPreset();
            extraBox.Text = settings.ExtraArgs;
            closeBox.Checked = settings.CloseOnLaunch;
        }

        static decimal Clamp(int v, int lo, int hi) { return Math.Max(lo, Math.Min(hi, v)); }

        void SyncPreset()
        {
            syncing = true;
            int match = Presets.GetLength(0); // "Custom"
            for (int i = 0; i < Presets.GetLength(0); i++)
                if (Presets[i, 0] == (int)wBox.Value && Presets[i, 1] == (int)hBox.Value) { match = i; break; }
            resCombo.SelectedIndex = match;
            syncing = false;
        }

        LauncherSettings FromUi()
        {
            return new LauncherSettings
            {
                GameExe = exeBox.Text.Trim(),
                GameDataDir = dataBox.Text.Trim(),
                UpdateDataDir = updBox.Text.Trim(),
                ModsDir = modsBox.Text.Trim(),
                ModsEnabled = modsOnBox.Checked,
                Fullscreen = fullscreenBox.Checked,
                WindowWidth = (int)wBox.Value,
                WindowHeight = (int)hBox.Value,
                ExtraArgs = extraBox.Text.Trim(),
                CloseOnLaunch = closeBox.Checked,
            };
        }

        bool TrySave(bool showErrors)
        {
            try { settings = FromUi(); settings.Save(settingsPath); return true; }
            catch (Exception ex)
            {
                if (showErrors)
                    MessageBox.Show("Couldn't save settings to:\n" + settingsPath + "\n\n" + ex.Message,
                        AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        // ---------------- status / launch ----------------

        readonly Planner.RealFileSystem realFs = new Planner.RealFileSystem();

        static string SystemDir64()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return null;  // check only on Windows
            if (Environment.Is64BitProcess) return Environment.SystemDirectory;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative");
        }

        LaunchPlan CurrentPlan() { return Planner.Build(FromUi(), baseDir, realFs, SystemDir64()); }

        bool SetupRunning { get { return setupThread != null && setupThread.IsAlive; } }

        void RefreshStatus()
        {
            if (statusPanel == null || syncing) return;
            var plan = CurrentPlan();
            previewBox.Text = plan.CommandPreview;

            statusPanel.SuspendLayout();
            statusPanel.Controls.Clear();
            statusPanel.RowCount = 0;
            statusPanel.RowStyles.Clear();
            foreach (var c in plan.Checks)
            {
                var col = c.Severity == Severity.Ok ? OkC : c.Severity == Severity.Warning ? WarnC : ErrC;
                var mark = "\u25CF  ";
                statusPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                statusPanel.Controls.Add(new Label { Text = mark + c.Message, AutoSize = true, ForeColor = col,
                    MaximumSize = new Size(Math.Max(200, ClientSize.Width - 70), 0), Margin = new Padding(0, 2, 0, 2) },
                    0, statusPanel.RowCount++);
            }
            statusPanel.ResumeLayout();

            bool isRunning = running != null && !running.HasExited;
            setupBtn.Enabled = !SetupRunning && !isRunning;
            setupBtn.FlatAppearance.BorderColor = plan.NeedsSetup ? Accent : Color.FromArgb(80, 74, 76);
            dlcBtn.Enabled = !SetupRunning;
            vcBtn.Visible = plan.NeedsVcRuntime;
            launchBtn.Enabled = plan.CanLaunch && !isRunning && !SetupRunning;
            launchBtn.BackColor = launchBtn.Enabled ? Accent : Color.FromArgb(70, 60, 60);
            launchBtn.Text = isRunning ? "RUNNING" : "LAUNCH";
        }

        void Launch()
        {
            if (running != null && !running.HasExited) return;
            var plan = CurrentPlan();
            if (!plan.CanLaunch)
            {
                var sb = new StringBuilder("Can't launch yet:\n");
                foreach (var c in plan.Checks) if (c.Severity == Severity.Error) sb.Append("\n• ").Append(c.Message);
                MessageBox.Show(sb.ToString(), AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            TrySave(false);

            var psi = new ProcessStartInfo
            {
                FileName = plan.ExePath,
                Arguments = CommandLine.Join(plan.Args),
                WorkingDirectory = plan.WorkingDirectory,
                UseShellExecute = false,
            };
            try
            {
                var p = Process.Start(psi);
                if (p == null) throw new InvalidOperationException("The process did not start.");
                if (closeBox.Checked) { Close(); return; }
                running = p;
                p.EnableRaisingEvents = true;
                p.Exited += (s, e) =>
                {
                    int code = 0;
                    try { code = p.ExitCode; } catch (Exception) { }
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            running = null;
                            SetFooter(code == 0 ? "Game closed." : "Game exited with code " + code + " (0x" + code.ToString("X8") + ").",
                                code == 0 ? Dim : ErrC);
                            RefreshStatus();
                        }));
                    }
                    catch (Exception) { /* launcher already closed */ }
                };
                SetFooter("Game started (PID " + p.Id + ").", OkC);
                RefreshStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Couldn't start the game:\n" + plan.ExePath + "\n\n" + ex.Message,
                    AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void Browse(TextBox box, bool isFile, string label)
        {
            var current = Planner.Resolve(baseDir, box.Text);
            if (isFile)
            {
                using (var d = new OpenFileDialog { Title = label, Filter = "Programs (*.exe)|*.exe|All files (*.*)|*.*", CheckFileExists = true })
                {
                    try
                    {
                        var dir = current.Length > 0 ? Path.GetDirectoryName(current) : baseDir;
                        d.InitialDirectory = Directory.Exists(dir) ? dir : baseDir;
                    }
                    catch (Exception) { d.InitialDirectory = baseDir; }
                    if (d.ShowDialog(this) == DialogResult.OK) box.Text = Planner.MakeRelative(baseDir, d.FileName);
                }
            }
            else
            {
                using (var d = new FolderBrowserDialog { Description = label, ShowNewFolderButton = false })
                {
                    d.SelectedPath = Directory.Exists(current) ? current : baseDir;
                    if (d.ShowDialog(this) == DialogResult.OK) box.Text = Planner.MakeRelative(baseDir, d.SelectedPath);
                }
            }
        }

        void OpenFolder()
        {
            try { Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = CommandLine.Quote(baseDir), UseShellExecute = true }); }
            catch (Exception ex) { SetFooter("Couldn't open folder: " + ex.Message, ErrC); }
        }

        void SetFooter(string text, Color c) { footer.Text = text; footer.ForeColor = c; }

        static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show("Couldn't open " + url + "\n\n" + ex.Message, AppTitle); }
        }

        // ---------------- first-run setup ----------------

        void SetupFromIso()
        {
            if (SetupRunning) return;
            string iso;
            using (var d = new OpenFileDialog { Title = "Select your Ken's Rage 2 disc image",
                Filter = "Xbox 360 disc image (*.iso)|*.iso|All files (*.*)|*.*", CheckFileExists = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                iso = d.FileName;
            }
            var data = dataBox.Text.Trim().Length > 0 ? dataBox.Text.Trim() : "game";
            var outDir = Planner.Resolve(baseDir, data);

            setupCts = new CancellationTokenSource();
            var token = setupCts.Token;
            setupPanel.Visible = true;
            setupBar.Value = 0;
            setupLabel.Text = "Starting...";
            setupCancelBtn.Enabled = true;
            RefreshStatus();

            setupThread = new Thread(() =>
            {
                string error = null;
                bool cancelled = false;
                try
                {
                    GameSetup.ExtractIso(iso, outDir, p =>
                    {
                        string stageText = p.Stage;
                        int value = p.Total > 0 ? (int)(p.Done * 1000 / p.Total) : 0;
                        string text = p.Total > 0
                            ? stageText + "  " + (p.Done / 1048576) + " / " + (p.Total / 1048576) + " MB"
                            : stageText;
                        try { BeginInvoke((Action)(() => { setupBar.Value = Math.Max(0, Math.Min(1000, value)); setupLabel.Text = text; })); }
                        catch (Exception) { }
                    }, token);
                }
                catch (OperationCanceledException) { cancelled = true; GameSetup.CleanupPartial(outDir); }
                catch (Exception ex) { error = ex.Message; GameSetup.CleanupPartial(outDir); }

                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        setupPanel.Visible = false;
                        if (cancelled) SetFooter("Setup cancelled.", Dim);
                        else if (error != null)
                        {
                            SetFooter("Setup failed.", ErrC);
                            MessageBox.Show(this, error, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        else
                        {
                            dataBox.Text = Planner.MakeRelative(baseDir, outDir);
                            TrySave(false);
                            SetFooter("Game set up and verified. You can delete or keep your ISO; the game no longer needs it.", OkC);
                        }
                        RefreshStatus();
                    }));
                }
                catch (Exception) { }
            }) { IsBackground = true, Name = "KR2 setup" };
            setupThread.Start();
        }

        void AddDlc()
        {
            var exe = Planner.Resolve(baseDir, exeBox.Text);
            string exeDir;
            try { exeDir = Path.GetDirectoryName(exe); } catch (Exception) { exeDir = null; }
            if (string.IsNullOrEmpty(exeDir) || !Directory.Exists(exeDir))
            {
                MessageBox.Show(this, "Set the game executable first.", AppTitle);
                return;
            }
            string[] files;
            using (var d = new OpenFileDialog { Title = "Select your Ken's Rage 2 DLC packages (the files inside the DLC download, not the .zip)",
                Filter = "All files (*.*)|*.*", Multiselect = true, CheckFileExists = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                files = d.FileNames;
            }
            var dlcDir = Path.Combine(exeDir, "dlc");
            var added = new List<string>();
            var skipped = new List<string>();
            foreach (var f in files)
            {
                string name;
                var problem = GameSetup.CheckDlcPackage(f, out name);
                if (problem != null) { skipped.Add(Path.GetFileName(f) + ": " + problem); continue; }
                try
                {
                    Directory.CreateDirectory(dlcDir);
                    var dest = Path.Combine(dlcDir, Path.GetFileName(f));
                    if (File.Exists(dest) && new FileInfo(dest).Length == new FileInfo(f).Length) { added.Add(name + " (already added)"); continue; }
                    File.Copy(f, dest, true);
                    added.Add(name);
                }
                catch (Exception ex) { skipped.Add(Path.GetFileName(f) + ": " + ex.Message); }
            }
            var sb = new StringBuilder();
            if (added.Count > 0)
            {
                sb.Append("Added (installs the next time the game starts):\n");
                foreach (var a in added) sb.Append("  - ").Append(a).Append("\n");
            }
            if (skipped.Count > 0)
            {
                if (sb.Length > 0) sb.Append("\n");
                sb.Append("Not added:\n");
                foreach (var k in skipped) sb.Append("  - ").Append(k).Append("\n");
            }
            MessageBox.Show(this, sb.ToString(), AppTitle, MessageBoxButtons.OK,
                skipped.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
    }

    /// Label with a soft drop shadow so it reads over the wallpaper.
    sealed class ShadowLabel : Label
    {
        public ShadowLabel() { BackColor = Color.Transparent; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var flags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            var r = ClientRectangle;
            r.Offset(2, 2);
            TextRenderer.DrawText(e.Graphics, Text, Font, r, Color.FromArgb(10, 4, 4), flags);
            r.Offset(-1, -1);
            TextRenderer.DrawText(e.Graphics, Text, Font, r, Color.FromArgb(30, 10, 10), flags);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, flags);
        }

        public override Size GetPreferredSize(Size proposed)
        {
            var sz = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return new Size(sz.Width + 3 + Padding.Horizontal, sz.Height + 3 + Padding.Vertical);
        }
    }
}
