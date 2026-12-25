// Atmospheric particles: drifting dust and rising embers. Draws in OnRender on each frame
// (throttled to 30 FPS) and stops completely when IsRunning is false.
using System;
using System.Windows;
using System.Windows.Media;

namespace KR2Launcher.Views
{
    public sealed class ParticleLayer : FrameworkElement
    {
        struct P
        {
            public double X, Y, Vx, Vy, R, Life, Age, Phase;
            public bool Ember;
        }

        readonly P[] ps = new P[100];
        readonly Random rng = new Random(1985);
        readonly Brush[] dust = new Brush[8];
        readonly Brush[] ember = new Brush[8];
        TimeSpan last;
        bool hooked, seeded;

        public ParticleLayer()
        {
            IsHitTestVisible = false;
            for (int i = 0; i < 8; i++)
            {
                double a = (i + 1) / 8.0;
                dust[i] = Freeze(new SolidColorBrush(Color.FromArgb((byte)(70 * a), 235, 225, 215)));
                var g = new RadialGradientBrush();
                g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(230 * a), 255, 140, 80), 0));
                g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(160 * a), 224, 38, 43), 0.45));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 224, 38, 43), 1));
                ember[i] = Freeze(g);
            }
            Loaded += (s, e) => UpdateHook();
            Unloaded += (s, e) => Unhook();
        }

        static Brush Freeze(Brush b) { b.Freeze(); return b; }

        public static readonly DependencyProperty IsRunningProperty = DependencyProperty.Register(
            nameof(IsRunning), typeof(bool), typeof(ParticleLayer),
            new PropertyMetadata(true, (d, e) => ((ParticleLayer)d).UpdateHook()));

        public bool IsRunning
        {
            get => (bool)GetValue(IsRunningProperty);
            set => SetValue(IsRunningProperty, value);
        }

        void UpdateHook()
        {
            if (IsRunning && IsLoaded) { if (!hooked) { CompositionTarget.Rendering += OnFrame; hooked = true; } }
            else Unhook();
            Visibility = IsRunning ? Visibility.Visible : Visibility.Hidden;
        }

        void Unhook()
        {
            if (hooked) { CompositionTarget.Rendering -= OnFrame; hooked = false; }
            last = TimeSpan.Zero;
        }

        void Spawn(ref P p, double w, double h, bool anywhere)
        {
            p.Ember = rng.NextDouble() < 0.28;
            p.Age = 0;
            p.Phase = rng.NextDouble() * Math.PI * 2;
            if (p.Ember)
            {
                // embers rise from the lower part of the screen, mostly on the right half
                p.X = w * (0.35 + 0.65 * rng.NextDouble());
                p.Y = anywhere ? h * rng.NextDouble() : h + 10;
                p.Vx = -6 + rng.NextDouble() * 18;
                p.Vy = -(18 + rng.NextDouble() * 38);
                p.R = 1.2 + rng.NextDouble() * 2.6;
                p.Life = 6 + rng.NextDouble() * 8;
            }
            else
            {
                p.X = anywhere ? w * rng.NextDouble() : -10;
                p.Y = h * rng.NextDouble();
                p.Vx = 8 + rng.NextDouble() * 22;
                p.Vy = -3 + rng.NextDouble() * 6;
                p.R = 0.6 + rng.NextDouble() * 1.6;
                p.Life = 12 + rng.NextDouble() * 18;
            }
        }

        void OnFrame(object sender, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime;
            if (last == TimeSpan.Zero) { last = now; return; }
            double dt = (now - last).TotalSeconds;
            if (dt < 1 / 31.0) return;   // 30 FPS is plenty for slow dust
            last = now;
            dt = Math.Min(dt, 0.1);

            double w = ActualWidth, h = ActualHeight;
            if (w < 1 || h < 1) return;
            if (!seeded) { for (int i = 0; i < ps.Length; i++) Spawn(ref ps[i], w, h, true); seeded = true; }

            for (int i = 0; i < ps.Length; i++)
            {
                ref var p = ref ps[i];
                p.Age += dt;
                p.Phase += dt * (p.Ember ? 2.2 : 0.6);
                p.X += (p.Vx + Math.Sin(p.Phase) * (p.Ember ? 10 : 4)) * dt;
                p.Y += p.Vy * dt;
                if (p.Age > p.Life || p.X > w + 20 || p.Y < -20 || p.Y > h + 30) Spawn(ref p, w, h, false);
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (!seeded) return;
            for (int i = 0; i < ps.Length; i++)
            {
                var p = ps[i];
                // fade in for the first second, out over the last 30% of life
                double a = Math.Min(1, p.Age) * Math.Min(1, (p.Life - p.Age) / (p.Life * 0.3));
                if (p.Ember) a *= 0.6 + 0.4 * Math.Sin(p.Phase * 3);
                int k = (int)Math.Round(Math.Clamp(a, 0, 1) * 7);
                if (k <= 0) continue;
                if (p.Ember) dc.DrawEllipse(ember[k], null, new Point(p.X, p.Y), p.R * 2.4, p.R * 2.4);
                else dc.DrawEllipse(dust[k], null, new Point(p.X, p.Y), p.R, p.R);
            }
        }
    }
}
