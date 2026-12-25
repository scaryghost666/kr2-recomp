// Main screen logic: status, PLAY, panels, game files actions. Dialogs come from the view via IDialogs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using KR2Launcher.Services;

namespace KR2Launcher.ViewModels
{
    public enum Screen { Main, Settings, Files }

    /// Implemented by the window: custom message overlay and the Windows file pickers.
    public interface IDialogs
    {
        void Message(string title, string body, bool error = false);
        Task<bool> Confirm(string title, string body, string yes, string no);
        string PickFile(string title, string filter, string initialDir);
        string[] PickFiles(string title, string filter);
        string PickFolder(string title, string initialDir);
        void RunOnUi(Action a);
    }

    public sealed class StatusItem : ObservableObject
    {
        string value; bool ok;
        public string Label { get; }
        public StatusItem(string label) { Label = label; }
        public string Value { get => value; set => Set(ref this.value, value); }
        public bool Ok { get => ok; set => Set(ref ok, value); }
    }

    public sealed class MainViewModel : ObservableObject
    {
        readonly GameService game;
        readonly AmbientAudio audio = new AmbientAudio();
        IDialogs dialogs;
        CancellationTokenSource setupCts;

        public SettingsViewModel SettingsVm { get; } = new SettingsViewModel();

        public StatusItem StatusVersion { get; } = new StatusItem("VERSION");
        public StatusItem StatusGame { get; } = new StatusItem("GAME");
        public StatusItem StatusInstall { get; } = new StatusItem("INSTALLATION");
        public StatusItem StatusLauncher { get; } = new StatusItem("LAUNCHER");
        public StatusItem StatusGpu { get; } = new StatusItem("GRAPHICS");

        public ICommand PlayCommand { get; }
        public ICommand SettingsCommand { get; }
        public ICommand FilesCommand { get; }
        public ICommand ExitCommand { get; }
        public ICommand BackCommand { get; }
        public ICommand SaveSettingsCommand { get; }
        public ICommand RestoreDefaultsCommand { get; }
        public ICommand BrowseCommand { get; }
        public ICommand SelectTabCommand { get; }
        public ICommand SelectExeCommand { get; }
        public ICommand OpenGameFolderCommand { get; }
        public ICommand OpenLauncherFolderCommand { get; }
        public ICommand OpenModsCommand { get; }
        public ICommand OpenSavesCommand { get; }
        public ICommand OpenLogsCommand { get; }
        public ICommand SetupIsoCommand { get; }
        public ICommand CancelSetupCommand { get; }
        public ICommand AddDlcCommand { get; }
        public ICommand VcRuntimeCommand { get; }
        public ICommand SetupApplyCommand { get; }
        public ICommand SetupCustomizeCommand { get; }
        public ICommand SetupKeepCommand { get; }

        public event Action RequestClose;
        public event Action AppearanceChanged;   // background image / animations / music changed

        public MainViewModel(GameService game)
        {
            this.game = game;
            game.GameExited += code => dialogs?.RunOnUi(() =>
            {
                Toast(code == 0 ? "Game closed." : "Game exited with code " + code + " (0x" + code.ToString("X8") + ").", code != 0);
                Refresh();
                PauseMusic(false);
            });

            PlayCommand = new RelayCommand(Play, () => !SetupRunning);
            SettingsCommand = new RelayCommand(() => { SettingsVm.Load(game.Settings); Screen = Screen.Settings; });
            FilesCommand = new RelayCommand(() => { Refresh(); Screen = Screen.Files; });
            ExitCommand = new RelayCommand(() => RequestClose?.Invoke());
            BackCommand = new RelayCommand(() => Screen = Screen.Main);
            SaveSettingsCommand = new RelayCommand(SaveSettings);
            RestoreDefaultsCommand = new RelayCommand(RestoreDefaults);
            BrowseCommand = new RelayCommand(p => Browse(p as PathField), p => p is PathField);
            SelectTabCommand = new RelayCommand(p => { if (p is SettingsTab t) SettingsVm.SelectedTab = t; }, p => p is SettingsTab);
            SelectExeCommand = new RelayCommand(SelectExe, () => !SetupRunning);
            OpenGameFolderCommand = new RelayCommand(() => Open(game.GameFolder));
            OpenLauncherFolderCommand = new RelayCommand(() => Open(game.BaseDir));
            OpenModsCommand = new RelayCommand(OpenMods);
            OpenSavesCommand = new RelayCommand(() => Open(Path.Combine(game.GameFolder, "user")));
            OpenLogsCommand = new RelayCommand(() => Open(Path.Combine(game.GameFolder, "logs")));
            SetupIsoCommand = new RelayCommand(SetupFromIso, () => !SetupRunning && !game.IsRunning);
            CancelSetupCommand = new RelayCommand(() => setupCts?.Cancel(), () => SetupRunning);
            AddDlcCommand = new RelayCommand(AddDlc, () => !SetupRunning);
            VcRuntimeCommand = new RelayCommand(() => { var e = GameService.OpenUrl(Planner.VcRedistUrl); if (e != null) Toast(e, true); });

            SetupApplyCommand = new RelayCommand(SetupApply, () => recommendation != null);
            SetupCustomizeCommand = new RelayCommand(SetupCustomize, () => recommendation != null);
            SetupKeepCommand = new RelayCommand(SetupKeep);
            SettingsVm.Hardware.AutoConfigureCommand = new RelayCommand(AutoConfigure, () => !detecting);
            SettingsVm.Hardware.ResetRecommendedCommand = new RelayCommand(ResetToRecommended, () => hardware != null);
            StatusGpu.Value = "DETECTING…";
            StatusGpu.Ok = true;

            StatusVersion.Value = "KEN'S RAGE 2 RECOMP v" + GameService.RecompVersion;
            StatusVersion.Ok = true;
            StatusLauncher.Value = "v" + GameService.LauncherVersion;
            StatusLauncher.Ok = true;
        }

        public void Attach(IDialogs d)
        {
            dialogs = d;
            Refresh();
            if (game.SettingsLoadError != null)
                Toast("Your settings file couldn't be read, so defaults are used (old file kept as launcher.ini.bad).", true);
            _ = DetectHardware(firstRun: true);
        }

        // ---------------- hardware & recommendations ----------------

        HardwareProfile hardware;
        Recommendation recommendation;
        bool detecting;

        public HardwareProfile Hardware => hardware;

        async System.Threading.Tasks.Task DetectHardware(bool firstRun)
        {
            if (detecting) return;
            detecting = true;
            CommandManager.InvalidateRequerySuggested();
            try
            {
                hardware = await HardwareProbe.DetectAsync(game.LogsDir);
                recommendation = Graphics.Recommend(hardware, game.Settings);
                var lines = HardwareLines(hardware);
                SettingsVm.SetHardware(hardware, recommendation, lines);
                SetupLines = lines;
                SetupPreset = Graphics.Name(recommendation.Preset);
                SetupReasons = recommendation.Reasons;
                SetupWarnings = recommendation.Warnings;
                StatusGpu.Value = hardware.HasGpu ? Short(hardware.GpuName) : "UNKNOWN";
                StatusGpu.Ok = hardware.HasGpu && !hardware.IsSoftwareRenderer;
                if (firstRun && !game.Settings.GraphicsConfigured)
                {
                    CanKeepSettings = game.SettingsFileExisted;
                    ShowSetup = true;
                }
            }
            catch (Exception)
            {
                StatusGpu.Value = "UNKNOWN"; StatusGpu.Ok = false;
            }
            finally
            {
                detecting = false;
                CommandManager.InvalidateRequerySuggested();
            }
        }

        static string Short(string gpu)
        {
            var s = (gpu ?? "").Replace("(R)", "").Replace("(TM)", "").Replace("NVIDIA ", "").Replace("GeForce ", "").Trim();
            s = s.ToUpperInvariant();
            return s.Length > 30 ? s.Substring(0, 29) + "…" : s;
        }

        static string Gb(long mb)
        {
            return mb >= 1024 ? (mb / 1024.0).ToString(mb % 1024 == 0 ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture) + " GB" : mb + " MB";
        }

        static List<InfoPair> HardwareLines(HardwareProfile hw)
        {
            var l = new List<InfoPair>();
            l.Add(new InfoPair("GRAPHICS", hw.HasGpu ? hw.GpuName + (hw.Vendor.Length > 0 && !hw.GpuName.ToUpperInvariant().Contains(hw.Vendor.ToUpperInvariant()) ? "  (" + hw.Vendor + ")" : "") : "Not detected"));
            string vram = hw.IsSoftwareRenderer ? "No graphics driver installed"
                : hw.IsIntegrated ? "Shared with system memory (integrated graphics)"
                : hw.DedicatedVramMB > 0 ? Gb(hw.DedicatedVramMB) + " dedicated" : "Unknown";
            l.Add(new InfoPair("VIDEO MEMORY", vram));
            if (hw.CpuName.Length > 0 || hw.CpuThreads > 0)
                l.Add(new InfoPair("PROCESSOR", (hw.CpuName.Length > 0 ? hw.CpuName : "Unknown") + (hw.CpuThreads > 0 ? "  ·  " + hw.CpuThreads + " threads" : "")));
            if (hw.SystemRamMB > 0) l.Add(new InfoPair("SYSTEM MEMORY", Gb(hw.SystemRamMB)));
            if (hw.MonitorWidth > 0)
                l.Add(new InfoPair("DISPLAY", hw.MonitorWidth + " × " + hw.MonitorHeight + (hw.RefreshHz > 0 ? "  ·  " + hw.RefreshHz + " Hz" : "")));
            if (hw.Source == "dxgi")
                l.Add(new InfoPair("GRAPHICS APIs", (hw.SupportsD3D12 ? "DirectX 12 ✓" : "DirectX 12 ✗") + "   " + (hw.HasVulkan ? "Vulkan ✓" : "Vulkan ✗")));
            foreach (var g in hw.OtherGpus)
            {
                var name = g.Split('|')[0];
                if (name.Length > 0) l.Add(new InfoPair("ALSO INSTALLED", name));
            }
            return l;
        }

        bool showSetup, canKeep;
        List<InfoPair> setupLines = new List<InfoPair>();
        List<string> setupReasons = new List<string>(), setupWarnings = new List<string>();
        string setupPreset = "";
        public bool ShowSetup { get => showSetup; private set => Set(ref showSetup, value); }
        public bool CanKeepSettings { get => canKeep; private set => Set(ref canKeep, value); }
        public List<InfoPair> SetupLines { get => setupLines; private set => Set(ref setupLines, value); }
        public string SetupPreset { get => setupPreset; private set => Set(ref setupPreset, value); }
        public List<string> SetupReasons { get => setupReasons; private set => Set(ref setupReasons, value); }
        public List<string> SetupWarnings { get => setupWarnings; private set => Set(ref setupWarnings, value); }

        void SetupApply()
        {
            var err = game.Save(recommendation.Settings);
            ShowSetup = false;
            if (err != null) { dialogs?.Message("COULDN'T SAVE", err, true); return; }
            Toast(Graphics.Name(recommendation.Preset) + " settings applied. You can change them any time in Settings › Graphics.");
            ApplyAppearance();
            Refresh();
        }

        void SetupCustomize()
        {
            ShowSetup = false;
            SettingsVm.Load(recommendation.Settings);     // not saved until SAVE
            SettingsVm.SelectedTab = SettingsVm.Tabs.Find(t => t.Title == "GRAPHICS");
            Screen = Screen.Settings;
        }

        void SetupKeep()
        {
            var s = game.Settings.Clone();
            s.GraphicsConfigured = true;
            s.Preset = Graphics.Match(s).ToString().ToLowerInvariant();
            game.Save(s);
            ShowSetup = false;
            Toast("Kept your settings. Recommendations are in Settings › Graphics whenever you want them.");
        }

        void ResetToRecommended()
        {
            if (hardware == null) return;
            var rec = Graphics.Recommend(hardware, SettingsVm.ToSettings());
            SettingsVm.Load(rec.Settings);
            Toast("Recommended " + Graphics.Name(rec.Preset) + " settings loaded. Press SAVE to keep them.");
        }

        async void AutoConfigure()
        {
            Toast("Detecting your hardware…");
            await DetectHardware(firstRun: false);
            ResetToRecommended();
        }

        public LauncherSettings Settings => game.Settings;
        public string BaseDir => game.BaseDir;

        // ---------------- state ----------------

        Screen screen = Screen.Main;
        public Screen Screen { get => screen; set => Set(ref screen, value); }

        string toast; bool toastError; int toastSerial;
        public string ToastText { get => toast; private set => Set(ref toast, value); }
        public bool ToastError { get => toastError; private set => Set(ref toastError, value); }
        public int ToastSerial { get => toastSerial; private set => Set(ref toastSerial, value); }

        public void Toast(string text, bool error = false)
        {
            ToastError = error;
            ToastText = text;
            ToastSerial++;
        }

        bool setupRunning; double setupFraction; string setupText;
        public bool SetupRunning { get => setupRunning; private set { Set(ref setupRunning, value); CommandManager.InvalidateRequerySuggested(); } }
        public double SetupFraction { get => setupFraction; private set => Set(ref setupFraction, value); }
        public string SetupText { get => setupText; private set => Set(ref setupText, value); }

        bool gameRunning;
        public bool IsGameRunning { get => gameRunning; private set => Set(ref gameRunning, value); }

        bool canPlay; string playHint;
        public bool CanPlay { get => canPlay; private set => Set(ref canPlay, value); }
        public string PlayHint { get => playHint; private set => Set(ref playHint, value); }

        // Game Files screen
        string exePath, exeState, dataPath, dataState, folderPath; bool exeOk, dataOk, needsVc, needsSetup;
        public string ExePath { get => exePath; private set => Set(ref exePath, value); }
        public string ExeState { get => exeState; private set => Set(ref exeState, value); }
        public bool ExeOk { get => exeOk; private set => Set(ref exeOk, value); }
        public string DataPath { get => dataPath; private set => Set(ref dataPath, value); }
        public string DataState { get => dataState; private set => Set(ref dataState, value); }
        public bool DataOk { get => dataOk; private set => Set(ref dataOk, value); }
        public string FolderPath { get => folderPath; private set => Set(ref folderPath, value); }
        public bool NeedsVcRuntime { get => needsVc; private set => Set(ref needsVc, value); }
        public bool NeedsSetup { get => needsSetup; private set => Set(ref needsSetup, value); }

        public void Refresh()
        {
            var plan = game.Plan();
            bool running = game.IsRunning;
            IsGameRunning = running;

            bool exeExists = game.ExeExists, exeAccessible = exeExists && game.ExeAccessible;
            ExePath = game.ExePath.Length > 0 ? game.ExePath : "(not set)";
            ExeOk = exeAccessible;
            ExeState = !exeExists ? "NOT FOUND" : exeAccessible ? "FOUND AND ACCESSIBLE" : "FOUND, BUT WINDOWS BLOCKS ACCESS";
            FolderPath = game.GameFolder;

            DataPath = game.GameDataPath.Length > 0 ? game.GameDataPath : "(not set)";
            NeedsSetup = plan.NeedsSetup;
            NeedsVcRuntime = plan.NeedsVcRuntime;
            bool dataVerified = true;
            foreach (var c in plan.Checks)
                if (c.Severity == Severity.Error && (c.Message.Contains("not the supported version") || c.Message.Contains("isn't set up"))) dataVerified = false;
            DataOk = game.GameFilesPresent && dataVerified;
            DataState = !game.GameFilesPresent ? "NOT SET UP: USE \"SET UP FROM ISO\"" : dataVerified ? "VERIFIED (TITLE 4B5607E3)" : "UNSUPPORTED VERSION";

            StatusGame.Ok = exeAccessible;
            StatusGame.Value = running ? "RUNNING" : exeAccessible ? "DETECTED" : exeExists ? "BLOCKED" : "NOT FOUND";
            StatusInstall.Ok = DataOk && !plan.NeedsVcRuntime;
            StatusInstall.Value = SetupRunning ? "SETTING UP…" : !game.GameFilesPresent ? "SETUP NEEDED"
                : !dataVerified ? "UNSUPPORTED FILES" : plan.NeedsVcRuntime ? "VC++ RUNTIME MISSING" : "READY";

            CanPlay = plan.CanLaunch && !running && !SetupRunning;
            if (running) PlayHint = "THE GAME IS RUNNING";
            else if (SetupRunning) PlayHint = "SETUP IN PROGRESS";
            else if (plan.CanLaunch) PlayHint = Planner.Summary(game.Settings).ToUpperInvariant();
            else
            {
                string first = null;
                foreach (var c in plan.Checks) if (c.Severity == Severity.Error) { first = c.Message; break; }
                PlayHint = first == null ? "" : first.ToUpperInvariant();
            }
            CommandManager.InvalidateRequerySuggested();
        }

        // ---------------- actions ----------------

        void Play()
        {
            Refresh();
            if (game.IsRunning) { Toast("The game is already running."); return; }
            var plan = game.Plan();
            if (!plan.CanLaunch)
            {
                var sb = new StringBuilder();
                foreach (var c in plan.Checks) if (c.Severity == Severity.Error) sb.Append("• ").Append(c.Message).Append("\n\n");
                if (plan.NeedsSetup) sb.Append("Open GAME FILES and choose SET UP FROM ISO.\n");
                else if (!game.ExeExists) sb.Append("Open GAME FILES and choose SELECT EXECUTABLE.\n");
                dialogs?.Message("CAN'T START YET", sb.ToString().Trim(), true);
                return;
            }
            var err = game.Launch();
            if (err != null) { dialogs?.Message("COULDN'T START THE GAME", err, true); return; }
            audio.Stop();
            Toast("Game started. Have fun!");
            Refresh();
            if (game.Settings.CloseOnLaunch) RequestClose?.Invoke();
        }

        void SaveSettings()
        {
            var s = SettingsVm.ToSettings();
            var plan = game.Plan(s);
            var err = game.Save(s);
            if (err != null) { dialogs?.Message("COULDN'T SAVE", err, true); return; }
            Screen = Screen.Main;
            bool argsBad = false;
            foreach (var c in plan.Checks) if (c.Message.Contains("unclosed quote")) argsBad = true;
            Toast(argsBad ? "Saved, but the launch arguments have an unclosed quote (\")." : "Settings saved. They apply the next time the game starts.", argsBad);
            ApplyAppearance();
            Refresh();
        }

        async void RestoreDefaults()
        {
            if (dialogs == null) return;
            if (!await dialogs.Confirm("RESTORE DEFAULTS", "Reset every setting on all tabs, including the game paths, to its default? Nothing is saved until you press SAVE.", "RESTORE", "CANCEL")) return;
            SettingsVm.RestoreDefaults();
            Toast("Defaults restored. Press SAVE to keep them.");
        }

        void Browse(PathField f)
        {
            if (dialogs == null || f == null) return;
            var current = game.Resolve(f.Value);
            string initial = null;
            try { initial = f.BrowseKind == "folder" ? current : Path.GetDirectoryName(current); } catch (Exception) { }
            if (string.IsNullOrEmpty(initial) || !Directory.Exists(initial)) initial = game.BaseDir;
            string picked = f.BrowseKind switch
            {
                "exe" => dialogs.PickFile("Select the game executable", "Programs (*.exe)|*.exe|All files (*.*)|*.*", initial),
                "image" => dialogs.PickFile("Select a background image", "Images (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp|All files (*.*)|*.*", initial),
                _ => dialogs.PickFolder("Select the game files folder", initial),
            };
            if (picked == null) return;
            f.Value = f.BrowseKind == "image" ? picked : game.MakeRelative(picked);
        }

        void SelectExe()
        {
            if (dialogs == null) return;
            var dir = game.GameFolder;
            var picked = dialogs.PickFile("Select the game executable", "Programs (*.exe)|*.exe|All files (*.*)|*.*", Directory.Exists(dir) ? dir : game.BaseDir);
            if (picked == null) return;
            var s = game.Settings.Clone();
            s.GameExe = game.MakeRelative(picked);
            var err = game.Save(s);
            if (err != null) dialogs.Message("COULDN'T SAVE", err, true);
            else Toast("Executable selected: " + Path.GetFileName(picked));
            Refresh();
        }

        void Open(string dir)
        {
            var err = GameService.OpenFolder(dir);
            if (err != null) Toast(err, true);
        }

        void OpenMods()
        {
            var dir = game.Resolve(game.Settings.ModsDir.Length > 0 ? game.Settings.ModsDir : "mods");
            try { Directory.CreateDirectory(dir); } catch (Exception) { }
            Open(dir);
        }

        async void SetupFromIso()
        {
            if (dialogs == null || SetupRunning) return;
            var iso = dialogs.PickFile("Select your Ken's Rage 2 disc image", "Xbox 360 disc image (*.iso)|*.iso|All files (*.*)|*.*", null);
            if (iso == null) return;
            setupCts = new CancellationTokenSource();
            SetupRunning = true;
            SetupFraction = 0;
            SetupText = "STARTING…";
            Refresh();
            var progress = new Progress<SetupProgress>(p => { SetupFraction = p.Fraction; SetupText = p.Text.ToUpperInvariant(); });
            try
            {
                await game.SetupFromIsoAsync(iso, progress, setupCts.Token);
                Toast("Game set up and verified. The ISO isn't needed anymore.");
            }
            catch (OperationCanceledException) { Toast("Setup cancelled."); }
            catch (Exception ex) { dialogs.Message("SETUP FAILED", ex.Message, true); }
            finally
            {
                SetupRunning = false;
                setupCts.Dispose();
                setupCts = null;
                Refresh();
            }
        }

        async void AddDlc()
        {
            if (dialogs == null) return;
            if (!game.ExeExists) { dialogs.Message("ADD DLC", "Select the game executable first.", true); return; }
            var files = dialogs.PickFiles("Select your Ken's Rage 2 DLC packages (the files inside the DLC download, not .zip files)", "All files (*.*)|*.*");
            if (files == null || files.Length == 0) return;
            var result = await Task.Run(() => game.AddDlc(files));
            var sb = new StringBuilder();
            if (result.Added.Count > 0)
            {
                sb.Append("Added. They install the next time the game starts:\n");
                foreach (var a in result.Added) sb.Append("  • ").Append(a).Append('\n');
            }
            if (result.Skipped.Count > 0)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("Not added:\n");
                foreach (var k in result.Skipped) sb.Append("  • ").Append(k).Append('\n');
            }
            dialogs.Message("DLC", sb.ToString().Trim(), result.Skipped.Count > 0 && result.Added.Count == 0);
        }

        // ---------------- presentation settings ----------------

        public void ApplyAppearance()
        {
            if (game.Settings.Music) audio.Play(); else audio.Stop();
            AppearanceChanged?.Invoke();
        }

        public void PauseMusic(bool paused)
        {
            if (paused) audio.Stop();
            else if (game.Settings.Music && !game.IsRunning) audio.Play();
        }

        public void Shutdown() { setupCts?.Cancel(); audio.Dispose(); }

        public IReadOnlyList<string> InfoCards { get; } = new[]
        {
            "PRESS F3 IN GAME|Shows the frame-rate counter and debug info.",
            "PRESS F4 IN GAME|Opens the in-game settings overlay. Untick ui › fullscreen to leave fullscreen.",
            "YOUR SAVES|Kept in the game's user folder. Open them from GAME FILES.",
            "DLC|Own the DLC? Add the package files from GAME FILES. They install on the next start.",
            "MODS|Files in the mods folder replace game files at the same path.",
            "LANGUAGES|English, French or Italian menus and subtitles: Settings › Game › Game language.",
            "SHARPER PICTURE|Settings › Graphics › Render scale 2× draws the game at twice the detail, if your graphics card can keep up.",
            "NATIVE PC CODE|The Xbox 360 code was recompiled ahead of time into a Windows program. No emulator.",
        };
    }
}
