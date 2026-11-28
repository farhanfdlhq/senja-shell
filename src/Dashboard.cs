using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Senja
{
    /// Widget kartu kaca yang menempel di desktop (di bawah semua jendela).
    class Dashboard : Window
    {
        const double W = 300;
        static readonly CultureInfo ID = new CultureInfo("id-ID");

        IntPtr hwnd;
        TextBlock time, date;
        Bar cpu, ram, bat, ssd;
        StackPanel apps;
        DispatcherTimer timer;
        int tick;

        class Bar
        {
            public TextBlock Label, Value; public Border Fill; public double Width;
            public void Set(int pct)
            {
                pct = Math.Max(0, Math.Min(100, pct));
                Value.Text = pct + "%";
                Fill.Width = Math.Max(6, Width * pct / 100.0);
            }
        }

        public Dashboard()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = false; Title = "Senja Dashboard";
            SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

            var stack = new StackPanel();

            // ---- kartu jam ----
            var clock = new StackPanel();
            time = new TextBlock { FontFamily = T.UIVar, FontSize = 58, FontWeight = FontWeights.Light, Foreground = T.TextMain, Margin = new Thickness(-2, -8, 0, -4) };
            date = T.Text("", 15, FontWeights.Medium, T.TextDim);
            clock.Children.Add(time); clock.Children.Add(date);
            stack.Children.Add(T.Card(clock, W));

            // ---- kartu sistem ----
            var sys = new StackPanel();
            cpu = AddBar(sys, "CPU"); ram = AddBar(sys, "RAM"); bat = AddBar(sys, "BAT"); ssd = AddBar(sys, "SSD");
            stack.Children.Add(T.Card(sys, W));

            // ---- kartu pintasan ----
            apps = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var appCard = T.Card(apps, W); appCard.Padding = new Thickness(10, 12, 10, 12);
            stack.Children.Add(appCard);

            Content = stack;
            SourceInitialized += OnSourceInit;
        }

        Bar AddBar(StackPanel parent, string label)
        {
            const double barW = 180;
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(barW) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var b = new Bar { Width = barW };
            b.Label = T.Text(label, 12, FontWeights.SemiBold, T.TextDim);
            var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = T.Track, VerticalAlignment = VerticalAlignment.Center };
            b.Fill = new Border { Height = 6, Width = 6, CornerRadius = new CornerRadius(3), Background = T.Accent, HorizontalAlignment = HorizontalAlignment.Left };
            var tg = new Grid(); tg.Children.Add(track); tg.Children.Add(b.Fill);
            b.Value = T.Text("0%", 12, FontWeights.SemiBold, T.TextMain); b.Value.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(tg, 1); Grid.SetColumn(b.Value, 2);
            g.Children.Add(b.Label); g.Children.Add(tg); g.Children.Add(b.Value);
            parent.Children.Add(g);
            return b;
        }

        public void BuildApps()
        {
            apps.Children.Clear();
            foreach (var p in Shell.Pins.Take(8))
            {
                var pin = p;
                var img = new Image { Width = 26, Height = 26, Source = AppInfo.Icon(pin.IconPath) ?? AppInfo.Icon(pin.Target) };
                var holder = new Border { Child = img, Padding = new Thickness(5), CornerRadius = new CornerRadius(9), Background = Brushes.Transparent, Cursor = Cursors.Hand };
                holder.MouseEnter += delegate { holder.Background = T.HoverFill; };
                holder.MouseLeave += delegate { holder.Background = Brushes.Transparent; };
                holder.MouseLeftButtonUp += delegate { pin.Launch(); };
                holder.ToolTip = T.Tip(pin.Name);
                apps.Children.Add(holder);
            }
        }

        void OnSourceInit(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            N.AddExStyle(hwnd, N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE);
            // Win+D / Show desktop: desktop naik ke depan dan menutupi dashboard.
            // Begitu desktop aktif dan tidak ada jendela yang menutupi area dashboard,
            // naikkan dashboard ke depan desktop (seketika, tanpa menunggu).
            WinEvents.ForegroundChanged += RaiseOverDesktop;
            BuildApps();
            Stats.Cpu();
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += delegate { Tick(); };
            timer.Start();
            Tick();
            StickAboveDesktop(); // di bawah semua jendela aplikasi
        }


        /// True bila jendela yang sedang aktif menutupi dashboard (tidak perlu memperbarui apa pun).
        bool Covered()
        {
            IntPtr fg = N.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == hwnd || N.IsIconic(fg)) return false;
            string cls = N.ClassOf(fg);
            if (cls == "Progman" || cls == "WorkerW") return false;
            RECT me, r; N.GetWindowRect(hwnd, out me); N.GetWindowRect(fg, out r);
            return r.Left < me.Right && r.Right > me.Left && r.Top < me.Bottom && r.Bottom > me.Top;
        }

        /// Tempelkan dashboard tepat di atas lapisan desktop (Progman), di mana pun desktop berada.
        /// Normal: desktop paling bawah -> dashboard di bawah semua jendela.
        /// Win+D: Windows menaikkan desktop ke depan -> dashboard ikut naik bersamanya.
        void StickAboveDesktop()
        {
            IntPtr desk = N.FindWindow("Progman", null);
            if (desk == IntPtr.Zero) return;
            IntPtr above = N.GetWindow(desk, 3 /*GW_HWNDPREV*/);
            if (above == hwnd) return; // sudah di tempatnya
            N.SetWindowPos(hwnd, above == IntPtr.Zero ? IntPtr.Zero : above, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
            Shell.Debug("Dashboard ditempel di atas desktop");
        }

        void RaiseOverDesktop()
        {
            StickAboveDesktop();
            // Windows menaikkan/menurunkan desktop sesaat setelah fokus pindah (Win+D dan sebaliknya):
            // cek ulang sebentar lagi agar dashboard selalu ikut lapisan desktop
            foreach (var ms in new[] { 60, 200, 500 })
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
                t.Tick += delegate { t.Stop(); StickAboveDesktop(); };
                t.Start();
            }
            IntPtr fg = N.GetForegroundWindow();
            string cls = fg == IntPtr.Zero ? "" : N.ClassOf(fg);
            if ((cls == "Progman" || cls == "WorkerW") && tick > 0) { tick = 0; Tick(); } // perbarui angka yang mungkin sudah lama
        }

        void Tick()
        {
            if (tick > 0 && Covered()) { tick++; return; }
            var now = DateTime.Now;
            time.Text = now.ToString("HH\\:mm", ID);
            date.Text = now.ToString("dddd, d MMMM", ID);
            {
                cpu.Set(Stats.Cpu());
                ram.Set(Stats.Ram());
                bool ch; int b = Stats.Battery(out ch);
                bat.Set(b < 0 ? 0 : b);
                bat.Label.Text = ch ? "BAT " + (char)0x26A1 : "BAT";
            }
            if (tick % 30 == 0) ssd.Set(Stats.Disk());
            tick++;
        }

        public void PlaceTopLeft(double topOffset)
        {
            Left = 24; Top = topOffset + 20;
        }
    }
}
