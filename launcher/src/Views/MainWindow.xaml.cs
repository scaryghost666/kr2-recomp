// View code: animations, transitions, background loading, dialogs. All launcher logic is in the view models.
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using KR2Launcher.ViewModels;
using Screen = KR2Launcher.ViewModels.Screen;

namespace KR2Launcher.Views
{
    public partial class MainWindow : Window, IDialogs
    {
        readonly MainViewModel vm;
        readonly DispatcherTimer infoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        readonly DispatcherTimer statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        int infoIndex = -1;
        bool closing, animations = true;
        TaskCompletionSource<bool> dialogResult;

        static readonly IEasingFunction EaseOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        static readonly IEasingFunction EaseInOut = new SineEase { EasingMode = EasingMode.EaseInOut };

        public MainWindow(MainViewModel vm)
        {
            this.vm = vm;
            InitializeComponent();
            DataContext = vm;

            StatusItems.ItemsSource = new[] { vm.StatusVersion, vm.StatusGame, vm.StatusInstall, vm.StatusGpu, vm.StatusLauncher };
            vm.PropertyChanged += OnVmChanged;
            vm.RequestClose += CloseAnimated;
            vm.AppearanceChanged += ApplyAppearance;

            infoTimer.Tick += (s, e) => NextInfo();
            statusTimer.Tick += (s, e) => { if (!IsActive) return; vm.Refresh(); };   // picks up files changed outside

            Loaded += OnLoaded;
            SizeChanged += (s, e) => UpdateCaches();
            DpiChanged += (s, e) => UpdateCaches();
            Activated += (s, e) => { vm.Refresh(); UpdateAmbient(); };
            Deactivated += (s, e) => UpdateAmbient();
            StateChanged += (s, e) => { vm.PauseMusic(WindowState == WindowState.Minimized); UpdateAmbient(); };
            PreviewKeyDown += OnKey;
            Closing += OnClosing;
        }

        // Elements with glow/shadow effects are cached as bitmaps, so the moving background doesn't
        // make the GPU redraw their effects every frame. The cache is rendered at the real screen
        // scale (the stage is designed at 1920x1080 and scaled to fit), so it stays sharp at 4K.
        readonly BitmapCache glowCache = new BitmapCache { SnapsToDevicePixels = true };

        void UpdateCaches()
        {
            double dpi = 1;
            try { dpi = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1; } catch (Exception) { }
            double w = ActualWidth > 0 ? ActualWidth : SystemParameters.PrimaryScreenWidth;
            double h = ActualHeight > 0 ? ActualHeight : SystemParameters.PrimaryScreenHeight;
            double stage = Math.Min(w / 1920.0, h / 1080.0);
            glowCache.RenderAtScale = Math.Max(0.5, Math.Min(4, stage * dpi));
            foreach (UIElement el in new UIElement[] { Kanji, TitleTop, PlayButton, InfoCard })
                if (el.CacheMode != glowCache) el.CacheMode = glowCache;
        }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            UpdateCaches();
            vm.Attach(this);
            animations = vm.Settings.Animations;
            LoadBackground();
            BuildInfoDots();
            NextInfo();
            PlayIntro();
            vm.PauseMusic(false);   // starts the music if it's on; the intro handles the visuals
            statusTimer.Start();
        }

        // ================= background & appearance =================

        void LoadBackground()
        {
            var custom = vm.Settings.BackgroundImage;
            if (!string.IsNullOrWhiteSpace(custom))
            {
                try
                {
                    var path = System.IO.Path.IsPathRooted(custom) ? custom : System.IO.Path.Combine(vm.BaseDir, custom);
                    if (!File.Exists(path)) throw new FileNotFoundException("not found", path);
                    var img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;           // don't keep the file locked
                    img.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    img.UriSource = new Uri(path, UriKind.Absolute);
                    img.DecodePixelWidth = DecodeWidth();
                    img.EndInit();
                    img.Freeze();
                    Bg.Source = img;
                    return;
                }
                catch (Exception ex)
                {
                    vm.Toast("Couldn't load the background image (" + ex.Message + "). Using the built-in artwork.", true);
                }
            }
            Bg.Source = new BitmapImage(new Uri("pack://application:,,,/assets/wallpaper.jpg", UriKind.Absolute));
        }

        /// Screen width in physical pixels plus room for the camera zoom (max 3840).
        int DecodeWidth()
        {
            double scale = 1;
            try { scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1; } catch (Exception) { }
            return (int)Math.Min(3840, Math.Max(1280, SystemParameters.PrimaryScreenWidth * scale * 1.1));
        }

        void ApplyAppearance()
        {
            animations = vm.Settings.Animations;
            LoadBackground();
            StartAmbientMotion();
        }

        // ---- ambient motion (camera drift, haze pulse, particles) ----
        // One storyboard capped at 30 FPS. It runs only while it can be seen: the launcher is
        // the active window, not minimized, and the game isn't running. Otherwise everything is
        // paused, so the launcher uses no CPU/GPU behind the game.
        Storyboard ambient;
        bool ambientStarted, introDone;

        Storyboard BuildAmbient()
        {
            var sb = new Storyboard();
            Timeline.SetDesiredFrameRate(sb, 30);
            DoubleAnimation Loop(double from, double to, double seconds, DependencyObject target, string path)
            {
                var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = EaseInOut };
                Storyboard.SetTarget(a, target);
                Storyboard.SetTargetProperty(a, new PropertyPath(path));
                sb.Children.Add(a);
                return a;
            }
            const string tg = "(UIElement.RenderTransform).(TransformGroup.Children)";
            Loop(1.02, 1.09, 28, Bg, tg + "[0].(ScaleTransform.ScaleX)");
            Loop(1.02, 1.09, 28, Bg, tg + "[0].(ScaleTransform.ScaleY)");
            Loop(0, -30, 34, Bg, tg + "[1].(TranslateTransform.X)");
            Loop(0.35, 0.75, 4.5, Haze, "Opacity");
            return sb;
        }

        bool Visible => IsActive && WindowState != WindowState.Minimized && !vm.IsGameRunning && !closing;
        bool AmbientVisible => animations && introDone && Visible;

        /// Starts, pauses or resumes the ambient motion to match AmbientVisible. Cheap to call often.
        void UpdateAmbient()
        {
            bool run = AmbientVisible;
            Particles.IsRunning = animations && Visible;   // dust already drifts during the intro
            if (run) infoTimer.Start(); else infoTimer.Stop();
            if (!animations || !introDone)
            {
                if (ambientStarted) { ambient.Stop(this); ambientStarted = false; }
                if (!animations && introDone)
                {
                    BgScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                    BgScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    BgScale.ScaleX = BgScale.ScaleY = 1.02;
                    BgShift.X = 0;
                    Haze.Opacity = 0.55;
                }
                return;
            }
            ambient ??= BuildAmbient();
            if (!ambientStarted)
            {
                if (!run) return;
                BgScale.ScaleX = BgScale.ScaleY = 1.02;                         // where the intro ends
                BgScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);   // hand over from the intro
                BgScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                ambient.Begin(this, true);
                ambientStarted = true;
                return;
            }
            if (run && ambient.GetIsPaused(this)) ambient.Resume(this);
            else if (!run && !ambient.GetIsPaused(this)) ambient.Pause(this);
        }

        void StartAmbientMotion()
        {
            introDone = true;
            UpdateAmbient();
        }

        // ================= intro =================

        static DoubleAnimation Anim(double? from, double to, double seconds, double delay, IEasingFunction ease = null)
        {
            var a = new DoubleAnimation { To = to, Duration = TimeSpan.FromSeconds(seconds), BeginTime = TimeSpan.FromSeconds(delay), EasingFunction = ease ?? EaseOut };
            if (from.HasValue) a.From = from.Value;
            return a;
        }

        static TranslateTransform Shift(UIElement el)
        {
            if (el.RenderTransform is TranslateTransform t) return t;
            t = new TranslateTransform();
            el.RenderTransform = t;
            return t;
        }

        /// Fade + slide an element in.
        static void Reveal(UIElement el, double delay, double dx = -40, double dy = 0, double seconds = 0.7)
        {
            el.Opacity = 0;
            var t = Shift(el);
            el.BeginAnimation(OpacityProperty, Anim(0, 1, seconds, delay));
            if (dx != 0) t.BeginAnimation(TranslateTransform.XProperty, Anim(dx, 0, seconds, delay));
            if (dy != 0) t.BeginAnimation(TranslateTransform.YProperty, Anim(dy, 0, seconds, delay));
        }

        void PlayIntro()
        {
            if (!animations)
            {
                TitleMain.CacheMode = glowCache;
                IntroBlack.BeginAnimation(OpacityProperty, Anim(1, 0, 0.35, 0));
                StartAmbientMotion();
                PlayButton.Focus();
                return;
            }

            // black → artwork, with a slow settle from a closer camera
            IntroBlack.BeginAnimation(OpacityProperty, Anim(1, 0, 1.6, 0.35, EaseInOut));
            BgScale.ScaleX = BgScale.ScaleY = 1.14;
            var settle = Anim(1.14, 1.02, 2.6, 0.2);
            settle.Completed += (s, e) => StartAmbientMotion();
            BgScale.BeginAnimation(ScaleTransform.ScaleXProperty, settle);
            BgScale.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1.14, 1.02, 2.6, 0.2));

            // red light sweep across the screen
            var sweepScale = new ScaleTransform(0, 1);
            IntroSweep.RenderTransform = sweepScale;
            IntroSweep.Opacity = 1;
            sweepScale.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(0, 1, 0.75, 0.15));
            IntroSweep.BeginAnimation(OpacityProperty, Anim(1, 0, 0.6, 0.95));

            // title reveal
            Reveal(Tagline, 0.75, -30);
            Reveal(TitleTop, 0.9, -50);
            TitleMain.Opacity = 0;
            var blur = new BlurEffect { Radius = 24 };
            var mainScale = new ScaleTransform(1.18, 1.18);
            TitleMain.RenderTransformOrigin = new Point(0, 0.5);
            TitleMain.RenderTransform = mainScale;
            var glow = TitleMain.Effect;
            TitleMain.Effect = blur;
            TitleMain.BeginAnimation(OpacityProperty, Anim(0, 1, 0.9, 1.05));
            mainScale.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(1.18, 1, 1.1, 1.05));
            mainScale.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1.18, 1, 1.1, 1.05));
            var unblur = Anim(24, 0, 1.0, 1.05);
            unblur.Completed += (s, e) => { TitleMain.Effect = glow; TitleMain.CacheMode = glowCache; };
            blur.BeginAnimation(BlurEffect.RadiusProperty, unblur);

            var lineScale = new ScaleTransform(0, 1);
            TitleLine.RenderTransform = lineScale;
            lineScale.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(0, 1, 0.9, 1.6));
            Reveal(Subtitle, 1.85, -24);

            // menu, staggered
            double d = 2.1;
            foreach (UIElement el in new UIElement[] { PlayButton, PlayHint, SettingsButton, FilesButton, ExitButton })
            {
                Reveal(el, d, -36, 0, 0.55);
                d += 0.09;
            }
            Reveal(StatusBar, 2.5, 0, 24);
            Reveal(InfoCard, 2.75, 40);
            Kanji.Opacity = 0;
            Kanji.BeginAnimation(OpacityProperty, Anim(0, 0.07, 2.5, 1.2));

            var focus = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
            focus.Tick += (s, e) => { focus.Stop(); if (vm.Screen == Screen.Main) PlayButton.Focus(); };
            focus.Start();
        }

        // ================= info cards =================

        void BuildInfoDots()
        {
            InfoDots.Items.Clear();
            for (int i = 0; i < vm.InfoCards.Count; i++)
                InfoDots.Items.Add(new Rectangle { Width = 18, Height = 3, Margin = new Thickness(0, 0, 6, 0), Fill = Brushes.White, Opacity = 0.25 });
        }

        void NextInfo()
        {
            infoIndex = (infoIndex + 1) % vm.InfoCards.Count;
            var parts = vm.InfoCards[infoIndex].Split('|');
            void Show()
            {
                InfoTitle.Text = parts[0];
                InfoBody.Text = parts.Length > 1 ? parts[1] : "";
                for (int i = 0; i < InfoDots.Items.Count; i++)
                    if (InfoDots.Items[i] is Rectangle r) { r.Opacity = i == infoIndex ? 1 : 0.25; r.Fill = i == infoIndex ? (Brush)FindResource("Red") : Brushes.White; }
            }
            if (!animations || InfoTitle.Text.Length == 0) { Show(); return; }
            var t = Shift(InfoTitle);
            var outA = Anim(null, 0, 0.25, 0);
            outA.Completed += (s, e) =>
            {
                Show();
                InfoTitle.BeginAnimation(OpacityProperty, Anim(0, 1, 0.45, 0));
                InfoBody.BeginAnimation(OpacityProperty, Anim(0, 1, 0.45, 0.08));
                t.BeginAnimation(TranslateTransform.XProperty, Anim(18, 0, 0.45, 0));
            };
            InfoTitle.BeginAnimation(OpacityProperty, outA);
            InfoBody.BeginAnimation(OpacityProperty, Anim(null, 0, 0.25, 0));
        }

        // ================= screens =================

        void OnVmChanged(object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.Screen): ShowScreen(vm.Screen); break;
                case nameof(MainViewModel.ToastSerial): ShowToast(); break;
                case nameof(MainViewModel.ShowSetup): ShowSetupLayer(vm.ShowSetup); break;
                case nameof(MainViewModel.IsGameRunning):
                    // Get out of the way while the game runs; everything pauses.
                    if (vm.IsGameRunning && !vm.Settings.CloseOnLaunch) WindowState = WindowState.Minimized;
                    UpdateAmbient();
                    break;
            }
        }

        void ShowScreen(Screen s)
        {
            Grid target = s == Screen.Settings ? SettingsScreen : s == Screen.Files ? FilesScreen : null;
            Border panel = s == Screen.Settings ? SettingsPanel : s == Screen.Files ? FilesPanel : null;

            foreach (var g in new[] { SettingsScreen, FilesScreen })
            {
                if (g == target || g.Visibility != Visibility.Visible) continue;
                var hide = g;
                var p = hide == SettingsScreen ? SettingsPanel : FilesPanel;
                if (!animations) { hide.Visibility = Visibility.Collapsed; continue; }
                var fade = Anim(null, 0, 0.28, 0);
                fade.Completed += (o, a) => { if (vm.Screen != (hide == SettingsScreen ? Screen.Settings : Screen.Files)) hide.Visibility = Visibility.Collapsed; };
                hide.BeginAnimation(OpacityProperty, fade);
                Shift(p).BeginAnimation(TranslateTransform.XProperty, Anim(null, 160, 0.3, 0));
            }

            // main menu steps back while a panel is open
            double menuTo = target == null ? 1 : 0.25;
            if (animations)
            {
                LeftColumn.BeginAnimation(OpacityProperty, Anim(null, menuTo, 0.35, 0));
                InfoCard.BeginAnimation(OpacityProperty, Anim(null, target == null ? 1 : 0, 0.3, 0));
                StatusBar.BeginAnimation(OpacityProperty, Anim(null, target == null ? 1 : 0.25, 0.35, 0));
            }
            else
            {
                LeftColumn.BeginAnimation(OpacityProperty, null); LeftColumn.Opacity = menuTo;
                InfoCard.BeginAnimation(OpacityProperty, null); InfoCard.Opacity = target == null ? 1 : 0;
                StatusBar.BeginAnimation(OpacityProperty, null); StatusBar.Opacity = target == null ? 1 : 0.25;
            }
            LeftColumn.IsEnabled = target == null;

            if (target != null)
            {
                target.Visibility = Visibility.Visible;
                if (animations)
                {
                    target.BeginAnimation(OpacityProperty, Anim(0, 1, 0.35, 0));
                    Shift(panel).BeginAnimation(TranslateTransform.XProperty, Anim(220, 0, 0.5, 0));
                }
                else { target.BeginAnimation(OpacityProperty, null); target.Opacity = 1; Shift(panel).BeginAnimation(TranslateTransform.XProperty, null); Shift(panel).X = 0; }
                if (s == Screen.Settings) SettingsScroll.ScrollToTop();
                panel.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First))));
            }
            else
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => PlayButton.Focus()));
            }
        }

        void ShowSetupLayer(bool show)
        {
            if (!show)
            {
                if (SetupLayer.Visibility != Visibility.Visible) return;
                if (!animations) { SetupLayer.Visibility = Visibility.Collapsed; return; }
                var fade = Anim(null, 0, 0.25, 0);
                fade.Completed += (s, e) => { if (!vm.ShowSetup) SetupLayer.Visibility = Visibility.Collapsed; };
                SetupLayer.BeginAnimation(OpacityProperty, fade);
                return;
            }
            SetupLayer.Visibility = Visibility.Visible;
            if (animations)
            {
                SetupLayer.BeginAnimation(OpacityProperty, Anim(0, 1, 0.35, 0));
                Shift(SetupBox).BeginAnimation(TranslateTransform.YProperty, Anim(30, 0, 0.45, 0));
            }
            else { SetupLayer.BeginAnimation(OpacityProperty, null); SetupLayer.Opacity = 1; }
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => SetupApplyButton.Focus()));
        }

        void ShowToast()
        {
            ToastLabel.Text = vm.ToastText;
            ToastLabel.Foreground = vm.ToastError ? (Brush)FindResource("Red") : (Brush)FindResource("Text");
            var a = new DoubleAnimationUsingKeyFrames();
            a.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.25))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(vm.ToastError ? 7 : 4.5))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(vm.ToastError ? 7.5 : 5))));
            ToastBox.BeginAnimation(OpacityProperty, a);
        }

        // ================= input =================

        void OnKey(object sender, KeyEventArgs e)
        {
            if (SetupLayer.Visibility == Visibility.Visible && DialogLayer.Visibility != Visibility.Visible)
            {
                if (e.Key == Key.Escape) e.Handled = true;   // the recommendation needs an answer
                return;
            }
            if (DialogLayer.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Escape) { CloseDialog(false); e.Handled = true; }
                return;
            }
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (vm.Screen != Screen.Main) vm.Screen = Screen.Main;
                else vm.ExitCommand.Execute(null);
            }
            else if (e.Key == Key.Enter && vm.Screen == Screen.Main && !(Keyboard.FocusedElement is Button))
            {
                e.Handled = true;
                if (vm.PlayCommand.CanExecute(null)) vm.PlayCommand.Execute(null);
            }
        }

        void Minimize_Click(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }

        // ================= closing =================

        void CloseAnimated()
        {
            if (closing) return;
            if (vm.SetupRunning)
            {
                _ = ConfirmThenClose();
                return;
            }
            FadeOutAndClose();
        }

        async Task ConfirmThenClose()
        {
            if (await Confirm("SETUP IS RUNNING", "Exit anyway? The setup will be cancelled and its partial files removed.", "EXIT", "KEEP GOING"))
                FadeOutAndClose();
        }

        void FadeOutAndClose()
        {
            closing = true;
            var a = Anim(null, 1, animations ? 0.35 : 0.01, 0);
            a.Completed += (s, e) => Close();
            IntroBlack.BeginAnimation(OpacityProperty, a);
        }

        void OnClosing(object sender, CancelEventArgs e)
        {
            infoTimer.Stop();
            statusTimer.Stop();
            Particles.IsRunning = false;
            if (ambientStarted) ambient.Stop(this);
            vm.Shutdown();
        }

        // ================= IDialogs =================

        public void RunOnUi(Action a) { Dispatcher.BeginInvoke(a); }

        public void Message(string title, string body, bool error = false)
        {
            _ = ShowDialog(title, body, "OK", null, error);
        }

        public Task<bool> Confirm(string title, string body, string yes, string no)
        {
            return ShowDialog(title, body, yes, no, false);
        }

        Task<bool> ShowDialog(string title, string body, string yes, string no, bool error)
        {
            dialogResult?.TrySetResult(false);
            dialogResult = new TaskCompletionSource<bool>();
            DialogTitle.Text = title;
            DialogTitle.Foreground = error ? (Brush)FindResource("Red") : (Brush)FindResource("Text");
            DialogBody.Text = body;
            DialogYes.Content = yes;
            DialogNo.Content = no;
            DialogNo.Visibility = no == null ? Visibility.Collapsed : Visibility.Visible;
            DialogLayer.Visibility = Visibility.Visible;
            if (animations)
            {
                DialogLayer.BeginAnimation(OpacityProperty, Anim(0, 1, 0.2, 0));
                var sc = new ScaleTransform(0.94, 0.94);
                DialogBox.RenderTransformOrigin = new Point(0.5, 0.5);
                DialogBox.RenderTransform = sc;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(0.94, 1, 0.25, 0));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(0.94, 1, 0.25, 0));
            }
            else { DialogLayer.BeginAnimation(OpacityProperty, null); DialogLayer.Opacity = 1; }
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => DialogYes.Focus()));
            return dialogResult.Task;
        }

        void CloseDialog(bool result)
        {
            DialogLayer.Visibility = Visibility.Collapsed;
            var t = dialogResult;
            dialogResult = null;
            t?.TrySetResult(result);
            if (vm.Screen == Screen.Main) PlayButton.Focus();
        }

        void DialogYes_Click(object sender, RoutedEventArgs e) { CloseDialog(true); }
        void DialogNo_Click(object sender, RoutedEventArgs e) { CloseDialog(false); }

        public string PickFile(string title, string filter, string initialDir)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
            if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir)) d.InitialDirectory = initialDir;
            return d.ShowDialog(this) == true ? d.FileName : null;
        }

        public string[] PickFiles(string title, string filter)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true, Multiselect = true };
            return d.ShowDialog(this) == true ? d.FileNames : null;
        }

        public string PickFolder(string title, string initialDir)
        {
            var d = new Microsoft.Win32.OpenFolderDialog { Title = title };
            if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir)) d.InitialDirectory = initialDir;
            return d.ShowDialog(this) == true ? d.FolderName : null;
        }
    }
}
