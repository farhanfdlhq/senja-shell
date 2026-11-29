using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Senja
{
    /// Menu bar ala macOS di atas layar. Terdaftar sebagai AppBar sehingga Windows
    /// menyisakan ruang dan jendela yang dimaksimalkan tidak menutupinya.
    class MenuBar : Window
    {
        public const double BarH = 28;
        static CultureInfo ID { get { return L.Culture; } }
        static string G(int code) { return ((char)code).ToString(); }

        IntPtr hwnd;
        int cbMsg, taskbarCreatedMsg;
        bool registered;
        double scale = 1;

        TextBlock appName, clock, batPct, volIcon, netIcon, charging;
        Border batFill, batItem;
        Border volItem, briItem, netItem;
        int bri = -1;          // kecerahan terakhir yang diketahui; -1 = belum dibaca
        bool briUnsupported;   // layar tanpa kontrol kecerahan (mis. PC dengan monitor eksternal)
        double briAcc;         // sisa scroll touchpad yang belum mencapai 1%
        N.WinEventProc fgProc;
        IntPtr fgHook;
        DispatcherTimer timer;
        int tick;

        public MenuBar()
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true;
            Background = T.MenuBg; Title = "Senja Menu Bar";
            Left = 0; Top = 0; Height = BarH; Width = SystemParameters.PrimaryScreenWidth;
            UseLayoutRounding = true; SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            var root = new Grid();
            root.Children.Add(new Border { BorderBrush = T.B(0x1CFFFFFF), BorderThickness = new Thickness(0, 0, 0, 1) });
            var dock = new DockPanel { LastChildFill = false, Margin = new Thickness(8, 0, 8, 0) };
            root.Children.Add(dock);

            // ---- kiri: logo Windows + nama aplikasi aktif ----
            var logo = new UniformGrid2x2();
            var logoItem = T.Item(logo, delegate { N.PressKeys(N.VK_LWIN); }, null);
            logoItem.ContextMenu = BuildMenu();
            logoItem.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { logoItem.ContextMenu.PlacementTarget = logoItem; logoItem.ContextMenu.IsOpen = true; e.Handled = true; };
            DockPanel.SetDock(logoItem, Dock.Left); dock.Children.Add(logoItem);

            appName = T.Text("Desktop", 13, FontWeights.Bold, T.TextMain);
            var nameItem = T.Item(appName, null, null);
            DockPanel.SetDock(nameItem, Dock.Left); dock.Children.Add(nameItem);

            // ---- kanan (urutan dari paling kanan) ----
            clock = T.Text("", 13, FontWeights.SemiBold, T.TextMain);
            var clockItem = T.Item(clock, delegate { N.PressKeys(N.VK_LWIN, N.VK_N); }, L.S("Notifikasi & kalender", "Notifications & calendar"));
            DockPanel.SetDock(clockItem, Dock.Right); dock.Children.Add(clockItem);

            // baterai
            var batStack = new StackPanel { Orientation = Orientation.Horizontal };
            charging = T.Glyph(G(0xE945), 10, T.Pink); charging.Margin = new Thickness(0, 0, 3, 0); charging.Visibility = Visibility.Collapsed;
            var shell = new Grid { Width = 25, Height = 12, VerticalAlignment = VerticalAlignment.Center };
            shell.Children.Add(new Border { Width = 22, Height = 12, HorizontalAlignment = HorizontalAlignment.Left, BorderBrush = T.B(0xB0FFFFFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3.5) });
            batFill = new Border { Width = 10, Height = 8, Margin = new Thickness(2, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Background = T.TextMain, CornerRadius = new CornerRadius(1.5) };
            shell.Children.Add(batFill);
            shell.Children.Add(new Border { Width = 2, Height = 4, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0.5, 0), Background = T.B(0xB0FFFFFF), CornerRadius = new CornerRadius(0, 1, 1, 0) });
            batPct = T.Text("", 13, FontWeights.SemiBold, T.TextMain); batPct.Margin = new Thickness(6, 0, 0, 0);
            batStack.Children.Add(charging); batStack.Children.Add(shell); batStack.Children.Add(batPct);
            batItem = T.Item(batStack, QuickSettings, L.S("Baterai", "Battery"));
            DockPanel.SetDock(batItem, Dock.Right); dock.Children.Add(batItem);

            // volume
            volIcon = T.Glyph(G(0xE767), 14, T.TextMain);
            volItem = T.Item(volIcon, QuickSettings, "Volume");
            // 4% per takik roda mouse; touchpad mengirim takik kecil sehingga perubahannya halus
            volItem.MouseWheel += delegate(object s, MouseWheelEventArgs e) { Audio.Change(e.Delta / 120f * 0.04f); UpdateAudio(); ShowTip(volItem); e.Handled = true; };
            volItem.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { Audio.ToggleMute(); UpdateAudio(); ShowTip(volItem); e.Handled = true; };
            DockPanel.SetDock(volItem, Dock.Right); dock.Children.Add(volItem);

            // kecerahan (layar laptop)
            briItem = T.Item(T.Glyph(G(0xE706), 14, T.TextMain), QuickSettings, L.S("Kecerahan", "Brightness"));
            briItem.Visibility = Visibility.Collapsed;
            briItem.MouseEnter += delegate { ReadBrightness(); };
            briItem.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                e.Handled = true;
                if (bri < 0) return;
                briAcc += e.Delta / 120.0 * 5;
                int step = (int)briAcc; briAcc -= step;
                if (step == 0) return;
                bri = Math.Max(0, Math.Min(100, bri + step));
                Brightness.Set(bri);
                ShowBrightness(); ShowTip(briItem);
            };
            DockPanel.SetDock(briItem, Dock.Right); dock.Children.Add(briItem);

            // jaringan
            netIcon = T.Glyph(G(0xE701), 14, T.TextMain);
            netItem = T.Item(netIcon, QuickSettings, "Wi-Fi");
            DockPanel.SetDock(netItem, Dock.Right); dock.Children.Add(netItem);

            // ikon tray tersembunyi (membuka taskbar asli sebentar)
            var trayItem = T.Item(T.Glyph(G(0xE70E), 11, T.TextDim), delegate { Shell.RevealTaskbar(); }, L.S("Ikon tray (aplikasi background)", "Tray icons (background apps)"));
            DockPanel.SetDock(trayItem, Dock.Right); dock.Children.Add(trayItem);

            Content = root;
            SourceInitialized += OnSourceInit;
            Closed += OnClosed;
        }

        ContextMenu BuildMenu() { return Shell.AppMenu(); }

        static void QuickSettings() { N.PressKeys(N.VK_LWIN, N.VK_A); }

        void OnSourceInit(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            var src = HwndSource.FromHwnd(hwnd);
            scale = src.CompositionTarget.TransformToDevice.M11;
            src.AddHook(WndProc);
            N.AddExStyle(hwnd, N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE);
            RegisterBar();

            fgProc = OnForeground;
            fgHook = N.SetWinEventHook(N.EVENT_SYSTEM_FOREGROUND, N.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, fgProc, 0, 0, N.WINEVENT_OUTOFCONTEXT);

            // jam: cukup diperbarui tepat saat pergantian menit
            timer = new DispatcherTimer();
            timer.Tick += delegate { Tick(); };
            Tick();
            timer.Start();

            // volume & jaringan: berbasis notifikasi Windows, bukan polling
            Audio.Watch(delegate { Dispatcher.BeginInvoke(new Action(UpdateAudio)); });
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += delegate { Dispatcher.BeginInvoke(new Action(UpdateNet)); };
            System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += delegate { Dispatcher.BeginInvoke(new Action(UpdateNet)); };
        }

        void Tick()
        {
            var now = DateTime.Now;
            clock.Text = now.ToString("ddd d MMM   HH\\:mm", ID);
            UpdateBattery(); UpdateAudio(); UpdateNet();
            if (tick % 10 == 0) Audio.Watch(delegate { Dispatcher.BeginInvoke(new Action(UpdateAudio)); }); // jika perangkat audio berganti
            tick++;
            timer.Interval = TimeSpan.FromMilliseconds((60 - now.Second) * 1000 - now.Millisecond + 30);
        }

        void UpdateBattery()
        {
            bool ch; int b = Stats.Battery(out ch);
            if (b < 0) { batItem.Visibility = briItem.Visibility = Visibility.Collapsed; return; }
            batItem.Visibility = Visibility.Visible;
            if (!briUnsupported) briItem.Visibility = Visibility.Visible; // ada baterai = laptop, layarnya biasanya bisa diatur
            batPct.Text = b + "%";
            batFill.Width = Math.Max(1.5, 18.0 * b / 100.0);
            batFill.Background = (b <= 15 && !ch) ? T.B(0xFFFF6B6B) : T.TextMain;
            charging.Visibility = ch ? Visibility.Visible : Visibility.Collapsed;
            SetTip(batItem, L.S("Baterai ", "Battery ") + b + "%" + (ch ? L.S(" - sedang dicas", " - charging") : ""));
        }

        void UpdateAudio()
        {
            bool muted; int v = Audio.Level(out muted);
            if (v < 0) { volIcon.Text = G(0xE74F); SetTip(volItem, L.S("Tidak ada perangkat audio", "No audio device")); return; }
            volIcon.Text = muted ? G(0xE74F) : v == 0 ? G(0xE992) : v < 34 ? G(0xE993) : v < 67 ? G(0xE994) : G(0xE995);
            SetTip(volItem, muted ? L.S("Volume: mute (klik kanan untuk unmute)", "Volume: muted (right-click to unmute)") : "Volume " + v + L.S("%  -  scroll untuk mengatur, klik kanan untuk mute", "%  -  scroll to adjust, right-click to mute"));
        }

        /// Dibaca saat ikon disorot (bisa saja diubah lewat tombol Fn), di belakang karena WMI lambat.
        void ReadBrightness()
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                int b = Brightness.Get();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (b < 0) { briUnsupported = true; briItem.Visibility = Visibility.Collapsed; return; }
                    bri = b; ShowBrightness();
                }));
            });
        }

        void ShowBrightness()
        {
            SetTip(briItem, L.S("Kecerahan ", "Brightness ") + bri + L.S("%  -  scroll untuk mengatur", "%  -  scroll to adjust"));
        }

        /// Isi tooltip diganti di tempat, sehingga angkanya ikut berubah saat tooltip sedang tampil.
        static void SetTip(Border item, string text)
        {
            var tt = item.ToolTip as ToolTip;
            if (tt != null) tt.Content = text; else item.ToolTip = T.Tip(text);
        }

        /// Saat di-scroll, tooltip langsung dibuka (tanpa jeda hover) dan angkanya ikut berubah; tidak menggeser ikon lain.
        static void ShowTip(Border item)
        {
            var tt = item.ToolTip as ToolTip;
            if (tt == null || tt.IsOpen) return;
            tt.PlacementTarget = item; tt.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            tt.IsOpen = true;
            MouseEventHandler close = null;
            close = delegate { tt.IsOpen = false; item.MouseLeave -= close; };
            item.MouseLeave += close;
        }

        void UpdateNet()
        {
            int n = Stats.Network();
            netIcon.Text = n == 1 ? G(0xE839) : G(0xE701);
            netIcon.Foreground = n == 0 ? T.TextDim : T.TextMain;
            SetTip(netItem, n == 2 ? L.S("Wi-Fi tersambung", "Wi-Fi connected") : n == 1 ? L.S("Ethernet tersambung", "Ethernet connected") : L.S("Tidak tersambung", "Not connected"));
        }

        void OnForeground(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            try
            {
                if (h == IntPtr.Zero) return;
                uint pid; N.GetWindowThreadProcessId(h, out pid);
                if (pid == (uint)Process.GetCurrentProcess().Id) { if (N.TitleOf(h) == "Senja Dashboard") appName.Text = "Desktop"; return; }
                string cls = N.ClassOf(h);
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") { appName.Text = "Desktop"; return; }
                if (cls == "Windows.UI.Core.CoreWindow" || cls == "XamlExplorerHostIslandWindow" || cls == "ForegroundStaging") return; // Start/Quick Settings
                string name = AppInfo.NameForWindow(h, pid);
                if (!string.IsNullOrEmpty(name)) appName.Text = name;
            }
            catch { }
        }

        // ---------------- AppBar ----------------
        APPBARDATA NewAbd()
        {
            var a = new APPBARDATA(); a.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(APPBARDATA)); a.hWnd = hwnd; return a;
        }

        public int HeightPx { get { return (int)Math.Round(BarH * scale); } }

        void RegisterBar()
        {
            cbMsg = N.RegisterWindowMessage("SenjaShellAppBar");
            taskbarCreatedMsg = N.RegisterWindowMessage("TaskbarCreated");
            var abd = NewAbd(); abd.uCallbackMessage = cbMsg;
            N.SHAppBarMessage(N.ABM_NEW, ref abd);
            registered = true;
            SetPos();
        }

        void SetPos()
        {
            var abd = NewAbd();
            abd.uEdge = N.ABE_TOP;
            abd.rc.Left = 0; abd.rc.Top = 0; abd.rc.Right = N.GetSystemMetrics(0); abd.rc.Bottom = HeightPx;
            N.SHAppBarMessage(N.ABM_QUERYPOS, ref abd);
            abd.rc.Bottom = abd.rc.Top + HeightPx;
            N.SHAppBarMessage(N.ABM_SETPOS, ref abd);
            N.SetWindowPos(hwnd, N.HWND_TOPMOST, abd.rc.Left, abd.rc.Top, abd.rc.Right - abd.rc.Left, HeightPx, N.SWP_NOACTIVATE);
        }

        public void Unregister()
        {
            if (!registered) return;
            var abd = NewAbd();
            N.SHAppBarMessage(N.ABM_REMOVE, ref abd);
            registered = false;
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x0218 /*WM_POWERBROADCAST*/ && w.ToInt32() == 0x0A /*PBT_APMPOWERSTATUSCHANGE*/) UpdateBattery();
            if (taskbarCreatedMsg != 0 && msg == taskbarCreatedMsg)
            {
                // Explorer baru restart: daftarkan ulang menu bar agar ruangnya tetap dipesan
                registered = false;
                var abd = NewAbd(); abd.uCallbackMessage = cbMsg;
                N.SHAppBarMessage(N.ABM_NEW, ref abd);
                registered = true;
                SetPos();
                Shell.Log("Explorer restart terdeteksi, menu bar didaftarkan ulang");
            }
            if (registered && msg == cbMsg)
            {
                int code = w.ToInt32();
                if (code == N.ABN_POSCHANGED) SetPos();
                else if (code == N.ABN_FULLSCREENAPP)
                {
                    bool full = l != IntPtr.Zero;
                    Topmost = !full;
                    N.SetWindowPos(hwnd, full ? N.HWND_BOTTOM : N.HWND_TOPMOST, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
                }
                handled = true;
            }
            return IntPtr.Zero;
        }

        void OnClosed(object sender, EventArgs e)
        {
            if (timer != null) timer.Stop();
            if (fgHook != IntPtr.Zero) N.UnhookWinEvent(fgHook);
            Unregister();
        }
    }

    /// Logo Windows kecil (4 kotak).
    class UniformGrid2x2 : Grid
    {
        public UniformGrid2x2()
        {
            Width = 14; Height = 14; VerticalAlignment = VerticalAlignment.Center;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rectangle { Width = 6, Height = 6, RadiusX = 1.2, RadiusY = 1.2, Fill = T.TextMain,
                    HorizontalAlignment = i % 2 == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                    VerticalAlignment = i < 2 ? VerticalAlignment.Top : VerticalAlignment.Bottom };
                Children.Add(r);
            }
        }
    }
}
