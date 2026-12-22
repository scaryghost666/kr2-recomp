// PC settings window: Display, Graphics, Audio, Controls. Edits a copy of the launcher settings;
// "Save" hands it back, "Cancel" discards it. Every option maps to a ReXGlue v0.14.0 setting
// (see Planner.AddPcSettings). Changes apply the next time the game starts.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace KR2Launcher
{
    sealed class SettingsForm : Form
    {
        static readonly Color Bg = Color.FromArgb(24, 22, 24);
        static readonly Color Panel = Color.FromArgb(36, 33, 36);
        static readonly Color NavSel = Color.FromArgb(60, 30, 30);
        static readonly Color Fg = Color.FromArgb(232, 228, 224);
        static readonly Color Dim = Color.FromArgb(160, 152, 148);
        static readonly Color Accent = Color.FromArgb(196, 40, 40);

        static readonly int[,] WindowPresets = { { 1280, 720 }, { 1600, 900 }, { 1920, 1080 }, { 2560, 1440 }, { 3840, 2160 } };
        static readonly int[,] GamePresets = { { 1280, 720 }, { 1600, 900 }, { 1920, 1080 }, { 2560, 1080 }, { 2560, 1440 }, { 3440, 1440 }, { 3840, 2160 } };
        static readonly string[] AspectLabels = { "Stretch to fill window", "4:3", "5:4", "3:2", "16:10", "16:9 (game's shape)", "21:9 ultrawide", "32:9 super ultrawide" };
        static readonly string[] AnisoLabels = { "Game default", "Off", "1x", "2x", "4x", "8x", "16x" };   // -1..5
        static readonly string[] ApiLabels = { "Automatic (DirectX 12)", "DirectX 12", "Vulkan" };

        public LauncherSettings Result { get; private set; }
        readonly LauncherSettings s;
        bool syncing;

        // Display
        ComboBox modeCombo, winPreset, aspectCombo;
        NumericUpDown winW, winH, monitorBox;
        // Graphics
        ComboBox qualityCombo, gamePreset, scaleCombo, anisoCombo, apiCombo;
        NumericUpDown gameW, gameH;
        CheckBox fixBox;
        // Audio
        TrackBar volume;
        Label volumeLabel;
        CheckBox muteBox, muteBgBox;
        // Controls
        CheckBox vibBox, bgInputBox, mnkBox;

        readonly Dictionary<string, Panel> pages = new Dictionary<string, Panel>();
        readonly Dictionary<string, Button> navButtons = new Dictionary<string, Button>();

        public SettingsForm(LauncherSettings current, Icon icon)
        {
            s = current.Clone();
            Text = "Settings - Ken's Rage 2 Recomp";
            if (icon != null) Icon = icon;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Font = new Font("Segoe UI", 9f);
            BackColor = Bg; ForeColor = Fg;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(680, 470);

            var nav = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 150, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, BackColor = Panel, Padding = new Padding(0, 12, 0, 0) };
            var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 8), BackColor = Bg };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft,
                BackColor = Bg, Padding = new Padding(10, 10, 10, 0) };

            var save = MakeButton("Save", true);
            save.Click += (o, e) => { Collect(); Result = s; DialogResult = DialogResult.OK; Close(); };
            var cancel = MakeButton("Cancel", false);
            cancel.Click += (o, e) => { DialogResult = DialogResult.Cancel; Close(); };
            var defaults = MakeButton("Restore defaults", false);
            defaults.Click += (o, e) => RestoreDefaults();
            bottom.Controls.Add(save); bottom.Controls.Add(cancel); bottom.Controls.Add(defaults);
            AcceptButton = save; CancelButton = cancel;

            AddPage(nav, content, "Display", BuildDisplay());
            AddPage(nav, content, "Graphics", BuildGraphics());
            AddPage(nav, content, "Audio", BuildAudio());
            AddPage(nav, content, "Controls", BuildControls());

            Controls.Add(content);
            Controls.Add(nav);
            Controls.Add(bottom);

            LoadValues();
            ShowPage("Display");
        }

        // ---------------- layout helpers ----------------

        Button MakeButton(string text, bool primary)
        {
            var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(90, 30), FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Accent : Panel, ForeColor = primary ? Color.White : Fg, Margin = new Padding(6, 0, 0, 0) };
            b.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(80, 74, 76);
            return b;
        }

        void AddPage(FlowLayoutPanel nav, Panel content, string name, Panel page)
        {
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            content.Controls.Add(page);
            pages[name] = page;
            var b = new Button { Text = "   " + name, TextAlign = ContentAlignment.MiddleLeft, Width = 150, Height = 38,
                FlatStyle = FlatStyle.Flat, BackColor = Panel, ForeColor = Fg, Margin = new Padding(0),
                Font = new Font("Segoe UI", 10f) };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (o, e) => ShowPage(name);
            nav.Controls.Add(b);
            navButtons[name] = b;
        }

        void ShowPage(string name)
        {
            foreach (var kv in pages) kv.Value.Visible = kv.Key == name;
            foreach (var kv in navButtons)
            {
                kv.Value.BackColor = kv.Key == name ? NavSel : Panel;
                kv.Value.ForeColor = kv.Key == name ? Color.White : Fg;
            }
        }

        static TableLayoutPanel Grid()
        {
            var t = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Top, BackColor = Color.Transparent };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        static void Row(TableLayoutPanel t, string label, Control c)
        {
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Fg, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 6, 6) }, 0, t.RowCount);
            c.Margin = new Padding(0, 4, 0, 4);
            t.Controls.Add(c, 1, t.RowCount);
            t.RowCount++;
        }

        static void FullRow(TableLayoutPanel t, Control c)
        {
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            c.Margin = new Padding(0, 6, 0, 4);
            t.Controls.Add(c, 0, t.RowCount);
            t.SetColumnSpan(c, 2);
            t.RowCount++;
        }

        ComboBox Combo(int width, IEnumerable<string> items)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, FlatStyle = FlatStyle.Flat, BackColor = Panel, ForeColor = Fg };
            foreach (var i in items) c.Items.Add(i);
            return c;
        }

        NumericUpDown Num(int min, int max, int width)
        {
            return new NumericUpDown { Minimum = min, Maximum = max, Width = width, BackColor = Panel, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle };
        }

        CheckBox Check(string text) { return new CheckBox { Text = text, AutoSize = true, ForeColor = Fg }; }

        static Label Note(string text, Color c)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = c, MaximumSize = new Size(470, 0) };
        }

        static Label Heading(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Fg, Font = new Font("Segoe UI", 12f, FontStyle.Bold), Margin = new Padding(0, 0, 0, 6) };
        }

        Panel Page(string title, TableLayoutPanel grid)
        {
            var p = new Panel { BackColor = Bg, AutoScroll = true };
            p.Controls.Add(grid);
            var h = Heading(title); h.Dock = DockStyle.Top;
            p.Controls.Add(h);
            return p;
        }

        FlowLayoutPanel SizeRow(ComboBox preset, NumericUpDown w, NumericUpDown h)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
            preset.Margin = new Padding(0, 0, 8, 0);
            row.Controls.Add(preset);
            row.Controls.Add(w);
            row.Controls.Add(new Label { Text = "x", AutoSize = true, ForeColor = Dim, Margin = new Padding(4, 5, 4, 0) });
            row.Controls.Add(h);
            return row;
        }

        static List<string> PresetLabels(int[,] presets)
        {
            var l = new List<string>();
            for (int i = 0; i < presets.GetLength(0); i++) l.Add(presets[i, 0] + " x " + presets[i, 1]);
            l.Add("Custom");
            return l;
        }

        void LinkPreset(ComboBox preset, int[,] presets, NumericUpDown w, NumericUpDown h, Action changed)
        {
            preset.SelectedIndexChanged += (o, e) =>
            {
                if (syncing) return;
                int i = preset.SelectedIndex;
                if (i >= 0 && i < presets.GetLength(0))
                {
                    syncing = true; w.Value = presets[i, 0]; h.Value = presets[i, 1]; syncing = false;
                }
                if (changed != null) changed();
            };
            EventHandler sync = (o, e) => { if (!syncing) { SyncPreset(preset, presets, w, h); if (changed != null) changed(); } };
            w.ValueChanged += sync; h.ValueChanged += sync;
        }

        void SyncPreset(ComboBox preset, int[,] presets, NumericUpDown w, NumericUpDown h)
        {
            syncing = true;
            int match = presets.GetLength(0);
            for (int i = 0; i < presets.GetLength(0); i++)
                if (presets[i, 0] == (int)w.Value && presets[i, 1] == (int)h.Value) { match = i; break; }
            preset.SelectedIndex = match;
            syncing = false;
        }

        // ---------------- pages ----------------

        Panel BuildDisplay()
        {
            var g = Grid();
            modeCombo = Combo(220, new[] { "Borderless fullscreen", "Exclusive fullscreen", "Windowed" });
            Row(g, "Display mode", modeCombo);
            winPreset = Combo(120, PresetLabels(WindowPresets));
            winW = Num(Planner.MinW, Planner.MaxW, 70); winH = Num(Planner.MinH, Planner.MaxH, 70);
            Row(g, "Window size", SizeRow(winPreset, winW, winH));
            LinkPreset(winPreset, WindowPresets, winW, winH, null);
            monitorBox = Num(0, 16, 60);
            Row(g, "Monitor (0 = main)", monitorBox);
            aspectCombo = Combo(220, AspectLabels);
            Row(g, "Aspect ratio", aspectCombo);
            FullRow(g, Note("Window size only applies in Windowed mode. 16:9 keeps the game's shape and adds black bars on " +
                            "ultrawide screens; Stretch fills the screen.", Dim));
            modeCombo.SelectedIndexChanged += (o, e) => { winPreset.Enabled = winW.Enabled = winH.Enabled = modeCombo.SelectedIndex == 2; };
            return Page("Display", g);
        }

        Panel BuildGraphics()
        {
            var g = Grid();
            qualityCombo = Combo(220, new[] { "Original Xbox (720p)", "Recommended (1080p)", "High (1440p)", "Ultra (4K)", "Custom" });
            Row(g, "Quality preset", qualityCombo);
            gamePreset = Combo(120, PresetLabels(GamePresets));
            gameW = Num(Planner.MinGameW, Planner.MaxGameW, 70); gameH = Num(Planner.MinGameH, Planner.MaxGameH, 70);
            Row(g, "Game resolution", SizeRow(gamePreset, gameW, gameH));
            LinkPreset(gamePreset, GamePresets, gameW, gameH, SyncQuality);
            scaleCombo = Combo(220, new[] { "1x (off)", "2x supersampling", "3x supersampling", "4x supersampling" });
            Row(g, "Render scale", scaleCombo);
            anisoCombo = Combo(220, AnisoLabels);
            Row(g, "Texture filtering", anisoCombo);
            apiCombo = Combo(220, ApiLabels);
            Row(g, "Graphics API", apiCombo);
            fixBox = Check("Fix missing character parts (recommended)");
            FullRow(g, fixBox);
            FullRow(g, Note("Game resolution is what the game renders at (the Xbox used 1280x720). Render scale sharpens " +
                            "further at a big performance cost. The game runs at its own 60 FPS; press F3 in game to see it. " +
                            "Changes apply the next time the game starts.", Dim));

            qualityCombo.SelectedIndexChanged += (o, e) => ApplyQuality();
            scaleCombo.SelectedIndexChanged += (o, e) => SyncQuality();
            anisoCombo.SelectedIndexChanged += (o, e) => SyncQuality();
            return Page("Graphics", g);
        }

        Panel BuildAudio()
        {
            var g = Grid();
            volume = new TrackBar { Minimum = 0, Maximum = 200, TickFrequency = 25, SmallChange = 5, LargeChange = 25, Width = 260, BackColor = Bg };
            volumeLabel = new Label { AutoSize = true, ForeColor = Fg, Margin = new Padding(6, 8, 0, 0) };
            var vrow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
            vrow.Controls.Add(volume); vrow.Controls.Add(volumeLabel);
            volume.ValueChanged += (o, e) => volumeLabel.Text = volume.Value + "%";
            Row(g, "Volume", vrow);
            muteBox = Check("Mute all sound");
            FullRow(g, muteBox);
            muteBgBox = Check("Mute when the game isn't the active window");
            FullRow(g, muteBgBox);
            return Page("Audio", g);
        }

        Panel BuildControls()
        {
            var g = Grid();
            vibBox = Check("Controller vibration");
            FullRow(g, vibBox);
            bgInputBox = Check("Controller works while the game isn't the active window");
            FullRow(g, bgInputBox);
            mnkBox = Check("Use keyboard and mouse as a controller");
            FullRow(g, mnkBox);
            FullRow(g, Note("Xbox-compatible controllers work out of the box. In game, F4 opens ReXGlue's own settings menu.", Dim));
            return Page("Controls", g);
        }

        // ---------------- presets ----------------

        // Original, Recommended, High, Ultra: game resolution + render scale + texture filtering.
        static readonly int[,] Quality = { { 1280, 720, 1, -1 }, { 1920, 1080, 1, 5 }, { 2560, 1440, 1, 5 }, { 3840, 2160, 1, 5 } };

        void ApplyQuality()
        {
            if (syncing) return;
            int i = qualityCombo.SelectedIndex;
            if (i < 0 || i >= Quality.GetLength(0)) return;
            syncing = true;
            gameW.Value = Quality[i, 0]; gameH.Value = Quality[i, 1];
            scaleCombo.SelectedIndex = Quality[i, 2] - 1;
            anisoCombo.SelectedIndex = Quality[i, 3] + 1;
            syncing = false;
            SyncPreset(gamePreset, GamePresets, gameW, gameH);
        }

        void SyncQuality()
        {
            if (syncing || qualityCombo == null || scaleCombo.SelectedIndex < 0 || anisoCombo.SelectedIndex < 0) return;
            int match = Quality.GetLength(0);
            for (int i = 0; i < Quality.GetLength(0); i++)
                if (Quality[i, 0] == (int)gameW.Value && Quality[i, 1] == (int)gameH.Value &&
                    Quality[i, 2] == scaleCombo.SelectedIndex + 1 && Quality[i, 3] == anisoCombo.SelectedIndex - 1) { match = i; break; }
            syncing = true; qualityCombo.SelectedIndex = match; syncing = false;
        }


        // ---------------- load / save ----------------

        static decimal Clamp(int v, decimal lo, decimal hi) { return Math.Max(lo, Math.Min(hi, v)); }

        void LoadValues()
        {
            syncing = true;
            modeCombo.SelectedIndex = !s.Fullscreen ? 2 : s.ExclusiveFullscreen ? 1 : 0;
            winW.Value = Clamp(s.WindowWidth, winW.Minimum, winW.Maximum);
            winH.Value = Clamp(s.WindowHeight, winH.Minimum, winH.Maximum);
            monitorBox.Value = Clamp(s.Monitor, 0, 16);
            int a = Array.IndexOf(LauncherSettings.AspectRatios, s.AspectRatio);
            aspectCombo.SelectedIndex = a >= 0 ? a : 5;

            gameW.Value = Clamp(s.GameWidth, gameW.Minimum, gameW.Maximum);
            gameH.Value = Clamp(s.GameHeight, gameH.Minimum, gameH.Maximum);
            scaleCombo.SelectedIndex = Math.Max(0, Math.Min(Planner.MaxRenderScale, s.RenderScale) - 1);
            anisoCombo.SelectedIndex = Math.Max(-1, Math.Min(5, s.Anisotropic)) + 1;
            int api = Array.IndexOf(LauncherSettings.GraphicsApis, s.GraphicsApi);
            apiCombo.SelectedIndex = api >= 0 ? api : 0;
            fixBox.Checked = s.FixMissingParts;

            volume.Value = Math.Max(0, Math.Min(200, s.VolumePercent));
            volumeLabel.Text = volume.Value + "%";
            muteBox.Checked = s.Mute;
            muteBgBox.Checked = s.MuteUnfocused;

            vibBox.Checked = s.Vibration;
            bgInputBox.Checked = s.BackgroundInput;
            mnkBox.Checked = s.KeyboardAsPad;
            syncing = false;

            SyncPreset(winPreset, WindowPresets, winW, winH);
            SyncPreset(gamePreset, GamePresets, gameW, gameH);
            SyncQuality();
            winPreset.Enabled = winW.Enabled = winH.Enabled = modeCombo.SelectedIndex == 2;
        }

        void Collect()
        {
            s.Fullscreen = modeCombo.SelectedIndex != 2;
            s.ExclusiveFullscreen = modeCombo.SelectedIndex == 1;
            s.WindowWidth = (int)winW.Value; s.WindowHeight = (int)winH.Value;
            s.Monitor = (int)monitorBox.Value;
            s.AspectRatio = LauncherSettings.AspectRatios[aspectCombo.SelectedIndex];
            s.GameWidth = (int)gameW.Value; s.GameHeight = (int)gameH.Value;
            s.RenderScale = scaleCombo.SelectedIndex + 1;
            s.FrameRate = 30;
            s.Anisotropic = anisoCombo.SelectedIndex - 1;
            s.GraphicsApi = LauncherSettings.GraphicsApis[apiCombo.SelectedIndex];
            s.FixMissingParts = fixBox.Checked;
            s.VolumePercent = volume.Value;
            s.Mute = muteBox.Checked;
            s.MuteUnfocused = muteBgBox.Checked;
            s.Vibration = vibBox.Checked;
            s.BackgroundInput = bgInputBox.Checked;
            s.KeyboardAsPad = mnkBox.Checked;
        }

        void RestoreDefaults()
        {
            var d = new LauncherSettings();
            // Keep paths, mods and extra arguments; reset only what this window controls.
            s.Fullscreen = d.Fullscreen; s.ExclusiveFullscreen = d.ExclusiveFullscreen;
            s.WindowWidth = d.WindowWidth; s.WindowHeight = d.WindowHeight; s.Monitor = d.Monitor; s.AspectRatio = d.AspectRatio;
            s.GameWidth = d.GameWidth; s.GameHeight = d.GameHeight; s.RenderScale = d.RenderScale; s.FrameRate = d.FrameRate;
            s.Anisotropic = d.Anisotropic; s.GraphicsApi = d.GraphicsApi; s.FixMissingParts = d.FixMissingParts;
            s.VolumePercent = d.VolumePercent; s.Mute = d.Mute; s.MuteUnfocused = d.MuteUnfocused;
            s.Vibration = d.Vibration; s.BackgroundInput = d.BackgroundInput; s.KeyboardAsPad = d.KeyboardAsPad;
            LoadValues();
        }
    }
}
