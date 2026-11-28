using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Senja
{
    /// Pratinjau jendela saat ikon dock disorot, seperti taskbar Windows:
    /// gambar live tiap jendela (DWM thumbnail), klik untuk membuka, x untuk menutup.
    /// Tidak membaca isi aplikasi sama sekali.
    static class Preview
    {
        static PreviewWindow win;
        static DispatcherTimer openT, closeT;
        static DockItem pending;
        static FrameworkElement anchor;

        public static bool IsOpen { get { return win != null && win.IsVisible; } }
        public static event Action Closed;

        static void Init()
        {
            if (win != null) return;
            win = new PreviewWindow();
            win.MouseEnter += delegate { closeT.Stop(); };
            win.MouseLeave += delegate { ScheduleClose(); };
            openT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
            openT.Tick += delegate { openT.Stop(); if (pending != null) Open(pending); };
            closeT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            closeT.Tick += delegate { closeT.Stop(); Close(); };
        }

        public static void Hover(DockItem it, FrameworkElement target)
        {
            Init();
            closeT.Stop();
            Shell.Debug("Hover " + it.Name + " windows=" + it.Windows.Count + " open=" + IsOpen);
            pending = it; anchor = target;
            if (it.Windows.Count == 0) { openT.Stop(); if (IsOpen) Close(); return; }
            if (IsOpen) Open(it); else { openT.Stop(); openT.Start(); }
        }

        public static void Leave() { Init(); openT.Stop(); pending = null; ScheduleClose(); }
        static void ScheduleClose() { closeT.Stop(); closeT.Start(); }

        public static void Close()
        {
            if (win == null || !win.IsVisible) return;
            win.Clear();
            win.Hide();
            var c = Closed; if (c != null) c();
        }

        static void Open(DockItem it)
        {
            if (IsOpen && win.Item == it) return;
            Shell.Debug("Open " + it.Name);
            win.Build(it, anchor);
            Shell.Debug("Opened visible=" + win.IsVisible + " pos=" + win.Left + "," + win.Top + " size=" + win.ActualWidth + "x" + win.ActualHeight);
        }
    }

    class PreviewWindow : Window
    {
        const double ThumbW = 224, ThumbH = 136;

        IntPtr hwnd;
        double scale = 1;
        WrapPanel cards;
        readonly List<KeyValuePair<IntPtr, Border>> thumbs = new List<KeyValuePair<IntPtr, Border>>(); // (thumb, placeholder)
        FrameworkElement anchor;
        public DockItem Item;

        public PreviewWindow()
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true;
            ShowActivated = false; SizeToContent = SizeToContent.WidthAndHeight; Title = "Senja Preview";
            Background = T.B(0xFF17142F); // jendela tidak transparan: syarat agar DWM bisa menggambar thumbnail
            UseLayoutRounding = true;
            cards = new WrapPanel { Margin = new Thickness(6), MaxWidth = (ThumbW + 20) * 5 };
            Content = cards;
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                scale = HwndSource.FromHwnd(hwnd).CompositionTarget.TransformToDevice.M11;
                N.AddExStyle(hwnd, N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE);
                int round = 2; N.DwmSetWindowAttribute(hwnd, 33, ref round, 4);           // sudut membulat Windows 11
                int border = 0x00553A48; N.DwmSetWindowAttribute(hwnd, 34, ref border, 4); // warna garis tepi (BGR)
            };
            SizeChanged += delegate { Place(); UpdateThumbs(); };
        }

        public void Clear()
        {
            foreach (var t in thumbs) N.DwmUnregisterThumbnail(t.Key);
            thumbs.Clear();
            cards.Children.Clear();
            Item = null;
        }

        public void Build(DockItem it, FrameworkElement anchorEl)
        {
            Clear();
            Item = it; anchor = anchorEl;
            if (hwnd == IntPtr.Zero) { Left = -20000; Top = -20000; Show(); }
            foreach (var h in it.Windows.ToList()) cards.Children.Add(Card(h, it));
            if (!IsVisible) Show();
            UpdateLayout();
            Place();
            UpdateThumbs();
        }

        FrameworkElement Card(IntPtr h, DockItem it)
        {
            // judul + tombol tutup
            var head = new DockPanel { Margin = new Thickness(2, 0, 0, 8), LastChildFill = true };
            var close = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Visibility = Visibility.Hidden,
                Child = new TextBlock { Text = ((char)0xE711).ToString(), FontFamily = T.Icons, FontSize = 10, Foreground = T.TextMain, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            DockPanel.SetDock(close, Dock.Right);
            var icon = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 8, 0), Source = AppInfo.Icon(it.IconPath) ?? AppInfo.Icon(it.Target) ?? AppInfo.Icon(it.Exe) };
            DockPanel.SetDock(icon, Dock.Left);
            var title = T.Text(N.TitleOf(h), 12, FontWeights.Normal, T.TextMain);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            head.Children.Add(close); head.Children.Add(icon); head.Children.Add(title);

            // tempat gambar pratinjau (ukuran mengikuti rasio jendela asli)
            var ph = new Border { Width = ThumbW, Height = ThumbH, CornerRadius = new CornerRadius(4), Background = T.B(0x14FFFFFF) };
            IntPtr thumb = IntPtr.Zero;
            int hr = N.DwmRegisterThumbnail(hwnd, h, out thumb);
            SIZE src = new SIZE();
            if (hr == 0) N.DwmQueryThumbnailSourceSize(thumb, out src);
            Shell.Debug("Thumb " + N.TitleOf(h) + " iconic=" + N.IsIconic(h) + " hr=0x" + hr.ToString("X") + " src=" + src.cx + "x" + src.cy);
            if (hr == 0)
            {
                if (src.cx > 0 && src.cy > 0)
                {
                    double r = Math.Min(ThumbW / src.cx, ThumbH / src.cy);
                    ph.Width = Math.Max(60, src.cx * r); ph.Height = Math.Max(40, src.cy * r);
                }
                ph.Background = Brushes.Transparent;
                thumbs.Add(new KeyValuePair<IntPtr, Border>(thumb, ph));
            }
            else
            {
                // DWM tidak punya gambar jendela ini: tampilkan ikon aplikasi
                ph.Child = new Image { Width = 48, Height = 48, Source = icon.Source, Opacity = 0.9 };
                ph.Height = 96;
            }

            var stack = new StackPanel { Width = ThumbW };
            stack.Children.Add(head);
            stack.Children.Add(new Grid { Children = { ph } });
            var card = new Border { Child = stack, Padding = new Thickness(10, 9, 10, 10), Margin = new Thickness(3), CornerRadius = new CornerRadius(10), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            bool fg = N.GetForegroundWindow() == h;
            if (fg) card.Background = T.B(0x16FFFFFF);
            card.MouseEnter += delegate { card.Background = T.HoverFill; close.Visibility = Visibility.Visible; };
            card.MouseLeave += delegate { card.Background = fg ? T.B(0x16FFFFFF) : Brushes.Transparent; close.Visibility = Visibility.Hidden; };
            close.MouseEnter += delegate { close.Background = T.B(0xFFC42B1C); };
            close.MouseLeave += delegate { close.Background = Brushes.Transparent; };
            close.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { N.PostMessage(h, N.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); Preview.Close(); e.Handled = true; };
            card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (N.IsIconic(h)) N.ShowWindowAsync(h, N.SW_RESTORE);
                N.SetForegroundWindow(h);
                Preview.Close(); e.Handled = true;
            };
            return card;
        }

        /// Posisikan di atas ikon dock, tetap di dalam layar.
        void Place()
        {
            if (anchor == null || PresentationSource.FromVisual(anchor) == null) return;
            Point pt = anchor.PointToScreen(new Point(anchor.ActualWidth / 2, 0)); // piksel layar
            double x = pt.X / scale - ActualWidth / 2, y = pt.Y / scale - ActualHeight - 16;
            double sw = SystemParameters.PrimaryScreenWidth;
            Left = Math.Max(8, Math.Min(sw - ActualWidth - 8, x));
            Top = Math.Max(MenuBar.BarH + 8, y);
        }

        void UpdateThumbs()
        {
            foreach (var t in thumbs)
            {
                var ph = t.Value;
                if (!ph.IsVisible) continue;
                Point p = ph.TranslatePoint(new Point(0, 0), this);
                var props = new DWM_THUMBNAIL_PROPERTIES
                {
                    dwFlags = 0x1 | 0x4 | 0x8 | 0x10, opacity = 255, fVisible = true, fSourceClientAreaOnly = false
                };
                props.rcDestination.Left = (int)Math.Round(p.X * scale);
                props.rcDestination.Top = (int)Math.Round(p.Y * scale);
                props.rcDestination.Right = (int)Math.Round((p.X + ph.Width) * scale);
                props.rcDestination.Bottom = (int)Math.Round((p.Y + ph.Height) * scale);
                N.DwmUpdateThumbnailProperties(t.Key, ref props);
            }
        }
    }
}
