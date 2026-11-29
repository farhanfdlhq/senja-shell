using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Senja
{
    /// Pengaturan di %APPDATA%\SenjaShell\settings.txt (key=value). Shell yang berjalan me-restart saat file ini berubah.
    static class Config
    {
        public static double IconSize = 48;
        public static bool Magnify = true, DockAutoHide = true, Dashboard = true;
        public static string BoardTheme = "senja";
        public static readonly string[] AllWidgets = { "system", "sticky", "calendar" };
        public static HashSet<string> Widgets = new HashSet<string>(AllWidgets);

        public static string SettingsFile { get { return Path.Combine(Shell.Dir, "settings.txt"); } }

        public static void Load()
        {
            try { Parse(File.Exists(SettingsFile) ? File.ReadAllText(SettingsFile) : ""); } catch { }
        }

        public static void Parse(string text)
        {
            foreach (var raw in text.Split('\n'))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                double d; bool b;
                if (k == "iconSize" && double.TryParse(v, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out d)) IconSize = Math.Max(32, Math.Min(72, d));
                else if (k == "magnify" && bool.TryParse(v, out b)) Magnify = b;
                else if (k == "dockAutoHide" && bool.TryParse(v, out b)) DockAutoHide = b;
                else if (k == "dashboard" && bool.TryParse(v, out b)) Dashboard = b;
                else if (k == "boardTheme" && (v == "senja" || v == "cozy")) BoardTheme = v;
                else if (k == "widgets") Widgets = new HashSet<string>(v.Split(',').Select(x => x.Trim()).Where(x => AllWidgets.Contains(x)));
            }
        }

        public static string Serialize()
        {
            return "iconSize=" + IconSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\r\nmagnify=" + Magnify +
                   "\r\ndockAutoHide=" + DockAutoHide + "\r\ndashboard=" + Dashboard + "\r\nboardTheme=" + BoardTheme +
                   "\r\nwidgets=" + string.Join(",", AllWidgets.Where(Widgets.Contains)) + "\r\n";
        }
    }

    static class Autostart
    {
        static string Lnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Senja Shell.lnk"); } }
        public static bool Enabled { get { return File.Exists(Lnk); } }

        static string Exe { get { return Process.GetCurrentProcess().MainModule.FileName; } }

        public static void Set(bool on)
        {
            if (!on) { if (File.Exists(Lnk)) File.Delete(Lnk); return; }
            Shortcut(Lnk, Exe, null);
        }

        static void Shortcut(string lnk, string target, string args)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object wsh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, wsh, new object[] { lnk });
            sc.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
            if (args != null) sc.GetType().InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args });
            sc.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(Exe) });
            sc.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        /// Start menu > Senja Shell: Pengaturan (bisa dicari di Windows Search) dan Pulihkan Taskbar
        /// (jalan keluar bila Senja Shell dimatikan paksa sehingga taskbar tidak kembali).
        public static string StartMenuDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Senja Shell"); } }

        public static void EnsureStartMenu()
        {
            try
            {
                string dir = StartMenuDir;
                Directory.CreateDirectory(dir);
                string settings = Path.Combine(dir, "Pengaturan Senja Shell.lnk");
                if (!File.Exists(settings)) Shortcut(settings, Exe, "--settings");
                string fixLnk = Path.Combine(dir, "Pulihkan Taskbar.lnk");
                if (!File.Exists(fixLnk)) Shortcut(fixLnk, Exe, "--restore-taskbar");
            }
            catch (Exception ex) { Shell.Log("Shortcut Start menu: " + ex.Message); }
        }
    }

    /// Daftar aplikasi terpasang (folder shell:AppsFolder, sama dengan daftar "All apps" di Start).
    static class InstalledApps
    {
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

        /// ID AppsFolder -> target pin: path exe nyata bila bisa (agar jendelanya dikenali), selain itu shell:AppsFolder\ID.
        public static string ToTarget(string id)
        {
            // aplikasi tanpa installer (mis. Laragon) tercatat dengan path lengkap ke exe-nya
            if (id.Length > 3 && id[1] == ':' && id[2] == '\\' && File.Exists(id)) return id;
            if (id.StartsWith("{") && id.IndexOf("}\\") > 0)
            {
                int end = id.IndexOf("}\\");
                Guid g;
                IntPtr p;
                if (Guid.TryParse(id.Substring(0, end + 1), out g) && SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out p) == 0)
                {
                    string full = Path.Combine(Marshal.PtrToStringUni(p), id.Substring(end + 2));
                    N.CoTaskMemFree(p);
                    if (File.Exists(full)) return full;
                }
            }
            return "shell:AppsFolder\\" + id;
        }

        public static List<KeyValuePair<string, string>> List()
        {
            var result = new List<KeyValuePair<string, string>>();
            var t = Type.GetTypeFromProgID("Shell.Application");
            object sh = Activator.CreateInstance(t);
            object folder = t.InvokeMember("NameSpace", BindingFlags.InvokeMethod, null, sh, new object[] { "shell:AppsFolder" });
            object items = folder.GetType().InvokeMember("Items", BindingFlags.InvokeMethod, null, folder, null);
            int count = (int)items.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, items, null);
            for (int i = 0; i < count; i++)
            {
                object it = items.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, items, new object[] { i });
                string name = (string)it.GetType().InvokeMember("Name", BindingFlags.GetProperty, null, it, null);
                string id = (string)it.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, it, null);
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(id)) continue;
                if (name.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string target = ToTarget(id);
                // dokumen, link web, dan file bantuan juga ada di AppsFolder; yang dipakai hanya aplikasi
                if (!target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                if (target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && id.IndexOf('\\') >= 0) continue;
                result.Add(new KeyValuePair<string, string>(name, target));
            }
            return result.OrderBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }

    class SettingsWindow : Window
    {
        readonly List<DockItem> pins;
        StackPanel pinList, picker, pickerList;
        TextBox search;
        ComboBox size;
        CheckBox magnify, autoHide, dashboard, autostart;
        ComboBox boardTheme;
        readonly List<CheckBox> widgetChecks = new List<CheckBox>();
        List<KeyValuePair<string, string>> apps;

        public SettingsWindow()
        {
            Title = "Pengaturan Senja Shell"; Width = 560; Height = 760; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanResize; MinWidth = 480; MinHeight = 480;
            Background = T.B(0xFF17142F); Foreground = T.TextMain; FontFamily = T.UI; FontSize = 13;
            UseLayoutRounding = true;
            Icon = AppIcon(32);
            Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Parse(Theme.Xaml));
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome
            {
                CaptionHeight = 40, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false
            });
            SourceInitialized += delegate
            {
                var h = new WindowInteropHelper(this).Handle;
                int on = 1; N.DwmSetWindowAttribute(h, 20, ref on, 4);       // mode gelap
                int round = 2; N.DwmSetWindowAttribute(h, 33, ref round, 4);  // sudut membulat Windows 11
                int border = 0x00553A48; N.DwmSetWindowAttribute(h, 34, ref border, 4);
            };

            Shell.LoadPins();
            pins = Shell.Pins;

            var body = new StackPanel { Margin = new Thickness(24, 20, 24, 12) };

            body.Children.Add(Heading("Aplikasi di Dock"));
            pinList = new StackPanel();
            body.Children.Add(Card(pinList));
            addBtn = Button("Tambah aplikasi", false, TogglePicker);
            addBtn.HorizontalAlignment = HorizontalAlignment.Left; addBtn.Margin = new Thickness(0, 10, 0, 0);
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape && picker.Visibility == Visibility.Visible) { TogglePicker(); e.Handled = true; }
            };
            body.Children.Add(addBtn);

            search = new TextBox();
            search.ContextMenu = T.EditMenu(search);
            search.MaxLength = 40;
            System.Windows.Automation.AutomationProperties.SetName(search, "Cari aplikasi");
            search.TextChanged += delegate { FillPicker(); };
            pickerList = new StackPanel();
            picker = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0) };
            picker.Children.Add(Hint("Cari aplikasi"));
            picker.Children.Add(search);
            picker.Children.Add(Card(new ScrollViewer { MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = pickerList }));
            body.Children.Add(picker);

            body.Children.Add(Heading("Tampilan"));
            size = new ComboBox { Width = 180, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };
            size.Items.Add("Kecil"); size.Items.Add("Sedang"); size.Items.Add("Besar");
            size.SelectedIndex = Config.IconSize <= 42 ? 0 : Config.IconSize >= 54 ? 2 : 1;
            body.Children.Add(Hint("Ukuran ikon dock"));
            body.Children.Add(size);
            magnify = Check("Ikon membesar saat disorot", Config.Magnify);
            autoHide = Check("Sembunyikan dock saat tertutup jendela", Config.DockAutoHide);
            body.Children.Add(magnify); body.Children.Add(autoHide);

            body.Children.Add(Heading("Papan desktop"));
            dashboard = Check("Tampilkan papan di desktop", Config.Dashboard);
            body.Children.Add(dashboard);
            boardTheme = new ComboBox { Width = 180, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };
            boardTheme.Items.Add("Senja kaca"); boardTheme.Items.Add("Cozy");
            boardTheme.SelectedIndex = Config.BoardTheme == "cozy" ? 1 : 0;
            var themeHint = Hint("Tema papan"); themeHint.Margin = new Thickness(0, 10, 0, 4);
            body.Children.Add(themeHint);
            body.Children.Add(boardTheme);
            body.Children.Add(Hint("Widget yang ditampilkan"));
            var names = new Dictionary<string, string> { { "system", "Monitor sistem" }, { "sticky", "Sticky note" }, { "calendar", "Kalender & agenda" } };
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            foreach (var w in Config.AllWidgets)
            {
                var cb = Check(names[w], Config.Widgets.Contains(w));
                cb.Tag = w; widgetChecks.Add(cb); grid.Children.Add(cb);
            }
            body.Children.Add(grid);

            body.Children.Add(Heading("Umum"));
            autostart = Check("Jalankan Senja Shell saat Windows mulai", Autostart.Enabled);
            body.Children.Add(autostart);

            body.Children.Add(Heading("Tentang"));
            body.Children.Add(new TextBlock { Text = "Senja Shell " + Shell.Version, Foreground = T.TextMain, Margin = new Thickness(0, 0, 0, 8) });
            var log = Card(new ScrollViewer { MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Changelog() });
            log.Visibility = Visibility.Collapsed; log.Margin = new Thickness(0, 10, 0, 0);
            Border logBtn = null;
            logBtn = Button("Lihat riwayat versi", false, delegate
            {
                bool show = log.Visibility != Visibility.Visible;
                log.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                ((TextBlock)logBtn.Child).Text = show ? "Tutup riwayat versi" : "Lihat riwayat versi";
            });
            logBtn.HorizontalAlignment = HorizontalAlignment.Left;
            body.Children.Add(logBtn);
            body.Children.Add(log);
            var uninstall = Button("Uninstall Senja Shell", false, Uninstall);
            ((TextBlock)uninstall.Child).Foreground = T.B(0xFFFF8A80);
            uninstall.HorizontalAlignment = HorizontalAlignment.Left; uninstall.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(uninstall);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(24, 8, 24, 20) };
            buttons.Children.Add(Button("Batal", false, Close));
            var save = Button("Simpan", true, Save); save.Margin = new Thickness(10, 0, 0, 0);
            buttons.Children.Add(save);

            var root = new DockPanel();
            var titleBar = TitleBar();
            DockPanel.SetDock(titleBar, Dock.Top);
            root.Children.Add(titleBar);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body });
            Content = root;
            // WindowChrome: saat dimaksimalkan, tepi jendela keluar layar sebesar bingkai sistem
            StateChanged += delegate { root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0); };
            FillPins();
        }

        /// Ikon dari resource program sendiri (bukan cache ikon Windows yang bisa usang).
        internal static BitmapFrame AppIcon(int px)
        {
            var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("senja.ico");
            if (stream == null) return null;
            var dec = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            return dec.Frames.OrderBy(f => Math.Abs(f.PixelWidth - px)).First();
        }

        public static string ChangelogText()
        {
            var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("changelog.md");
            if (s == null) return null;
            using (var r = new StreamReader(s)) return r.ReadToEnd();
        }

        /// CHANGELOG.md (tersemat di program) ditampilkan sebagai daftar: versi, kelompok, poin.
        static FrameworkElement Changelog()
        {
            var sp = new StackPanel();
            string text = ChangelogText();
            if (text == null) { sp.Children.Add(Hint("Riwayat versi tidak tersedia.")); return sp; }
            foreach (var raw in text.Split('\n'))
            {
                string l = raw.TrimEnd('\r').Replace("`", "");
                if (l.StartsWith("## "))
                    sp.Children.Add(new TextBlock { Text = l.Substring(3).Replace("[", "").Replace("]", ""), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.TextMain, Margin = new Thickness(0, sp.Children.Count == 0 ? 0 : 14, 0, 2) });
                else if (l.StartsWith("### "))
                    sp.Children.Add(new TextBlock { Text = l.Substring(4), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = T.TextDim, Margin = new Thickness(0, 6, 0, 2) });
                else if (l.StartsWith("- "))
                    sp.Children.Add(new TextBlock { Text = (char)0x2022 + "  " + l.Substring(2), TextWrapping = TextWrapping.Wrap, Foreground = T.TextMain, Margin = new Thickness(4, 1, 0, 1) });
                else if (l.Length > 0 && !l.StartsWith("#") && !l.StartsWith("Format"))
                    sp.Children.Add(new TextBlock { Text = l, TextWrapping = TextWrapping.Wrap, Foreground = T.TextDim, Margin = new Thickness(0, 2, 0, 2) });
            }
            return sp;
        }

        TextBlock maxGlyph;
        Border addBtn;

        FrameworkElement TitleBar()
        {
            var bar = new DockPanel { Height = 40, Background = Brushes.Transparent };
            var close = Caption(0xE8BB, "Tutup", T.B(0xFFC42B1C), Close);
            var max = Caption(0xE922, "Maksimalkan", T.B(0x1FFFFFFF), delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; });
            maxGlyph = (TextBlock)max.Child;
            var min = Caption(0xE921, "Minimalkan", T.B(0x1FFFFFFF), delegate { WindowState = WindowState.Minimized; });
            StateChanged += delegate { maxGlyph.Text = ((char)(WindowState == WindowState.Maximized ? 0xE923 : 0xE922)).ToString(); };
            foreach (var b in new[] { close, max, min }) { DockPanel.SetDock(b, Dock.Right); bar.Children.Add(b); }
            var icon = new Image { Width = 16, Height = 16, Margin = new Thickness(16, 0, 10, 0), Source = AppIcon(20) };
            DockPanel.SetDock(icon, Dock.Left);
            bar.Children.Add(icon);
            bar.Children.Add(new TextBlock { Text = "Pengaturan", VerticalAlignment = VerticalAlignment.Center, Foreground = T.TextDim, FontSize = 12 });
            return bar;
        }

        static Border Caption(int glyph, string name, Brush hover, Action click)
        {
            var b = new Border
            {
                Width = 46, Background = Brushes.Transparent,
                Child = new TextBlock { Text = ((char)glyph).ToString(), FontFamily = T.Icons, FontSize = 10, Foreground = T.TextMain, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            b.MouseEnter += delegate { b.Background = hover; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { click(); e.Handled = true; };
            return b;
        }

        void FillPins()
        {
            pinList.Children.Clear();
            if (pins.Count == 0) pinList.Children.Add(Hint("Dock kosong. Tambahkan aplikasi di bawah."));
            for (int i = 0; i < pins.Count; i++)
            {
                int idx = i;
                var p = pins[i];
                var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var tools = new StackPanel { Orientation = Orientation.Horizontal };
                tools.Children.Add(IconButton(0xE70E, "Naikkan", idx > 0, delegate { Move(idx, -1); }));
                tools.Children.Add(IconButton(0xE70D, "Turunkan", idx < pins.Count - 1, delegate { Move(idx, 1); }));
                tools.Children.Add(IconButton(0xE711, "Hapus dari dock", true, delegate { pins.RemoveAt(idx); FillPins(); }));
                DockPanel.SetDock(tools, Dock.Right);
                g.Children.Add(tools);
                var img = new Image { Width = 22, Height = 22, Margin = new Thickness(0, 0, 10, 0), Source = AppInfo.Icon(p.IconPath) ?? AppInfo.Icon(p.Target) ?? AppInfo.Icon(p.Exe) };
                DockPanel.SetDock(img, Dock.Left);
                g.Children.Add(img);
                g.Children.Add(new TextBlock { Text = p.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                pinList.Children.Add(g);
            }
        }

        void Move(int i, int d)
        {
            var p = pins[i]; pins.RemoveAt(i); pins.Insert(i + d, p); FillPins();
        }

        void TogglePicker()
        {
            var label = (TextBlock)addBtn.Child;
            if (picker.Visibility == Visibility.Visible)
            {
                picker.Visibility = Visibility.Collapsed;
                search.Text = "";
                label.Text = "Tambah aplikasi";
                return;
            }
            picker.Visibility = Visibility.Visible;
            label.Text = "Tutup daftar";
            if (apps == null && !loadingApps)
            {
                // membaca semua aplikasi terpasang butuh 1-2 detik: di thread lain agar jendela tetap responsif
                loadingApps = true;
                var th = new System.Threading.Thread(delegate()
                {
                    List<KeyValuePair<string, string>> list;
                    try { list = InstalledApps.List(); }
                    catch (Exception ex) { list = new List<KeyValuePair<string, string>>(); Shell.Log("Daftar aplikasi: " + ex.Message); }
                    Dispatcher.BeginInvoke(new Action(delegate { apps = list; loadingApps = false; FillPicker(); }));
                });
                th.SetApartmentState(System.Threading.ApartmentState.STA); // Shell.Application (COM) butuh STA
                th.IsBackground = true;
                th.Start();
            }
            FillPicker();
            search.Focus();
        }

        bool loadingApps;

        void FillPicker()
        {
            pickerList.Children.Clear();
            if (apps == null) { pickerList.Children.Add(Hint("Memuat daftar aplikasi...")); return; }
            string q = search.Text.Trim();
            foreach (var a in apps.Where(x => q.Length == 0 || x.Key.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(60))
            {
                var app = a;
                bool already = pins.Any(p => string.Equals(p.Target, app.Value, StringComparison.OrdinalIgnoreCase));
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var add = Button(already ? "Sudah ada" : "Tambah", false, delegate
                {
                    pins.Add(DockItem.FromTarget(app.Key, app.Value, null, true));
                    FillPins(); FillPicker();
                });
                add.IsEnabled = !already; add.Opacity = already ? 0.5 : 1; add.Padding = new Thickness(10, 3, 10, 4);
                DockPanel.SetDock(add, Dock.Right);
                row.Children.Add(add);
                row.Children.Add(new TextBlock { Text = app.Key, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                pickerList.Children.Add(row);
            }
        }

        /// Hapus autostart, Start menu, (opsional) data, kembalikan taskbar, lalu hapus exe ini sendiri.
        void Uninstall()
        {
            if (MessageBox.Show(this, "Uninstall Senja Shell?\n\nSenja Shell akan ditutup, taskbar Windows dikembalikan, dan autostart, shortcut Start menu, serta SenjaShell.exe dihapus.",
                    "Uninstall Senja Shell", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            bool wipe = MessageBox.Show(this, "Hapus juga catatan, agenda, daftar dock, dan pengaturan?\n\nPilih No untuk menyimpannya, supaya bisa dipakai lagi kalau install ulang.",
                    "Uninstall Senja Shell", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
            try
            {
                Autostart.Set(false);
                if (Directory.Exists(Autostart.StartMenuDir)) Directory.Delete(Autostart.StartMenuDir, true);
                Shell.StopAndRestoreTaskbar(); // tutup shell dulu agar file data tidak sedang dipakai
                if (wipe && Directory.Exists(Shell.Dir)) Directory.Delete(Shell.Dir, true);
                MessageBox.Show(this, "Senja Shell sudah di-uninstall." + (wipe ? "" : "\nData kamu tetap tersimpan di " + Shell.Dir), "Uninstall Senja Shell", MessageBoxButton.OK, MessageBoxImage.Information);
                // exe yang sedang berjalan tidak bisa menghapus dirinya: serahkan ke cmd, yang menunggu proses ini keluar
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 > nul & del /f /q \"" + Process.GetCurrentProcess().MainModule.FileName + "\"") { CreateNoWindow = true, UseShellExecute = false });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Uninstall belum selesai: " + ex.Message, "Uninstall Senja Shell", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Application.Current.Shutdown();
        }

        void Save()
        {
            try
            {
                Config.IconSize = new[] { 40.0, 48.0, 56.0 }[Math.Max(0, size.SelectedIndex)];
                Config.Magnify = magnify.IsChecked == true;
                Config.DockAutoHide = autoHide.IsChecked == true;
                Config.Dashboard = dashboard.IsChecked == true;
                Config.BoardTheme = boardTheme.SelectedIndex == 1 ? "cozy" : "senja";
                Config.Widgets = new HashSet<string>(widgetChecks.Where(c => c.IsChecked == true).Select(c => (string)c.Tag));
                Shell.Pins = pins;
                Shell.SavePins();
                File.WriteAllText(Config.SettingsFile, Config.Serialize());
                if (autostart.IsChecked == true != Autostart.Enabled) Autostart.Set(autostart.IsChecked == true);
                Close();
            }
            catch (Exception ex)
            {
                Shell.Log("Simpan pengaturan: " + ex);
                MessageBox.Show(this, "Pengaturan gagal disimpan: " + ex.Message, "Senja Shell", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ---- komponen ----
        static TextBlock Heading(string s)
        {
            return new TextBlock { Text = s, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 18, 0, 8), Foreground = T.TextMain };
        }

        static TextBlock Hint(string s)
        {
            return new TextBlock { Text = s, Foreground = T.TextDim, Margin = new Thickness(0, 0, 0, 4) };
        }

        static Border Card(UIElement child)
        {
            return new Border { Child = child, Background = T.CardFill, BorderBrush = T.CardStroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 8, 8) };
        }

        static CheckBox Check(string text, bool value)
        {
            return new CheckBox { Content = text, IsChecked = value, Foreground = T.TextMain, Margin = new Thickness(0, 6, 0, 0) };
        }

        static Border Button(string text, bool primary, Action click)
        {
            Brush normal = primary ? T.B(0xFF6A4CF0) : T.B(0xFF2A2650), hover = primary ? T.B(0xFF7C62F5) : T.B(0xFF36315F);
            var b = new Border { Background = normal, CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 7, 16, 8), Cursor = Cursors.Hand, Focusable = true,
                Child = new TextBlock { Text = text, Foreground = T.TextMain, FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal } };
            b.MouseEnter += delegate { b.Background = hover; };
            b.MouseLeave += delegate { b.Background = normal; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (b.IsEnabled) click(); e.Handled = true; };
            b.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter || e.Key == Key.Space) click(); };
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            return b;
        }

        static Border IconButton(int glyph, string tip, bool enabled, Action click)
        {
            var b = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Cursor = enabled ? Cursors.Hand : Cursors.Arrow,
                Opacity = enabled ? 1 : 0.3, ToolTip = T.Tip(tip),
                Child = new TextBlock { Text = ((char)glyph).ToString(), FontFamily = T.Icons, FontSize = 11, Foreground = T.TextMain, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            if (enabled)
            {
                b.MouseEnter += delegate { b.Background = T.HoverFill; };
                b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
                b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { click(); e.Handled = true; };
            }
            System.Windows.Automation.AutomationProperties.SetName(b, tip);
            return b;
        }
    }

    /// Gaya kontrol bawaan WPF (scrollbar, checkbox, dropdown, kotak teks) agar sewarna tema Senja.
    static class Theme
    {
        /// Varian tema untuk papan cozy: warna kertas dan cokelat menggantikan warna gelap.
        public static string CozyXaml
        {
            get
            {
                var map = new[,] {
                    { "#F5FFFFFF", "#FF3B2414" }, { "#14FFFFFF", "#FFFFFFFF" }, { "#66FFFFFF", "#994A2F17" }, { "#B0FFFFFF", "#FF4A2F17" },
                    { "#FF221E40", "#FFFFFFFF" }, { "#33FFFFFF", "#664A2F17" }, { "#40FFFFFF", "#554A2F17" }, { "#80FFFFFF", "#884A2F17" },
                    { "#A0FFFFFF", "#AA4A2F17" }, { "#CCFFFFFF", "#CC3B2414" }, { "#FF7046EE", "#FFD9553B" }, { "#FFE06BC2", "#FFF08A5D" },
                    { "#FFFFAAD7", "#FFD9553B" }, { "#24FFFFFF", "#22D9553B" }, { "#557046EE", "#44D9553B" } };
                string s = Xaml;
                for (int i = 0; i < map.GetLength(0); i++) s = s.Replace(map[i, 0], map[i, 1]);
                return s;
            }
        }

        public const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <LinearGradientBrush x:Key='Accent' StartPoint='0,0' EndPoint='1,1'>
    <GradientStop Offset='0' Color='#FF7046EE'/><GradientStop Offset='1' Color='#FFE06BC2'/>
  </LinearGradientBrush>

  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/>
    <Setter Property='MinWidth' Value='10'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent' Margin='0,4,2,4'>
            <Track x:Name='PART_Track' IsDirectionReversed='True'>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Border x:Name='T' Background='#40FFFFFF' CornerRadius='4' Width='6' HorizontalAlignment='Center'/>
                      <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='T' Property='Background' Value='#80FFFFFF'/></Trigger>
                        <Trigger Property='IsDragging' Value='True'><Setter TargetName='T' Property='Background' Value='#A0FFFFFF'/></Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#F5FFFFFF'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal' Background='Transparent'>
            <Border x:Name='Box' Width='20' Height='20' CornerRadius='6' BorderThickness='1.5' BorderBrush='#66FFFFFF' Background='#14FFFFFF' VerticalAlignment='Center'>
              <TextBlock x:Name='Mark' Text='&#xE73E;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='11' Foreground='White'
                         HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'/>
            </Border>
            <ContentPresenter Margin='10,0,0,0' VerticalAlignment='Center'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Box' Property='Background' Value='{StaticResource Accent}'/>
              <Setter TargetName='Box' Property='BorderBrush' Value='Transparent'/>
              <Setter TargetName='Mark' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#B0FFFFFF'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#FFFFAAD7'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='TextBox'>
    <Setter Property='Foreground' Value='#F5FFFFFF'/>
    <Setter Property='CaretBrush' Value='#F5FFFFFF'/>
    <Setter Property='SelectionBrush' Value='#FF7046EE'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border x:Name='B' Background='#FF221E40' BorderBrush='#33FFFFFF' BorderThickness='1' CornerRadius='8' Padding='10,7'>
            <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#66FFFFFF'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#FF7046EE'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='#F5FFFFFF'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border x:Name='B' Background='Transparent' CornerRadius='6' Padding='10,6'><ContentPresenter/></Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='B' Property='Background' Value='#24FFFFFF'/></Trigger>
            <Trigger Property='IsSelected' Value='True'><Setter TargetName='B' Property='Background' Value='#557046EE'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='#F5FFFFFF'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBox'>
          <Grid>
            <ToggleButton Focusable='False' ClickMode='Press'
                          IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
              <ToggleButton.Template>
                <ControlTemplate TargetType='ToggleButton'>
                  <Border x:Name='B' Background='#FF221E40' BorderBrush='#33FFFFFF' BorderThickness='1' CornerRadius='8'>
                    <TextBlock Text='&#xE70D;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10' Foreground='#CCFFFFFF'
                               HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,12,0'/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#66FFFFFF'/></Trigger>
                    <Trigger Property='IsChecked' Value='True'><Setter TargetName='B' Property='BorderBrush' Value='#FF7046EE'/></Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter IsHitTestVisible='False' Margin='12,8,34,8' VerticalAlignment='Center'
                              Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'/>
            <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
              <Border Background='#FF221E40' BorderBrush='#33FFFFFF' BorderThickness='1' CornerRadius='8' Margin='0,4,0,0' Padding='4'
                      MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'>
                <ScrollViewer MaxHeight='240'><ItemsPresenter/></ScrollViewer>
              </Border>
            </Popup>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
    }

    static class SelfTest
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception("GAGAL: " + what); }

        /// SenjaShell.exe --self-test: exit code 0 = lulus, 1 = gagal (detail di log).
        public static int Run()
        {
            try
            {
                Config.Parse("iconSize=56\nmagnify=false\ndockAutoHide=true\ndashboard=false\nngawur");
                Check(Config.IconSize == 56 && !Config.Magnify && Config.DockAutoHide && !Config.Dashboard, "parse settings");
                Config.IconSize = 40; Config.Magnify = true;
                Config.Parse(Config.Serialize());
                Check(Config.IconSize == 40 && Config.Magnify, "simpan lalu baca ulang settings");
                Config.Parse("iconSize=999");
                Check(Config.IconSize == 72, "ukuran ikon dibatasi");
                Check(InstalledApps.ToTarget(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\cmd.exe").EndsWith(@"\cmd.exe", StringComparison.OrdinalIgnoreCase)
                      && !InstalledApps.ToTarget(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\cmd.exe").StartsWith("shell:"), "path known folder -> exe");
                Check(InstalledApps.ToTarget("Microsoft.WindowsTerminal_8wekyb3d8bbwe!App") == @"shell:AppsFolder\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App", "AppID Store");
                string cmdExe = Environment.GetFolderPath(Environment.SpecialFolder.System) + @"\cmd.exe";
                Check(InstalledApps.ToTarget(cmdExe) == cmdExe, "aplikasi dengan path lengkap (seperti Laragon) ikut terdaftar");
                var boxed = new byte[16 * 16 * 4]; var tile = new byte[16 * 16 * 4];
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                {
                    bool rim = x == 0 || y == 0 || x == 15 || y == 15, core = x >= 5 && x <= 10 && y >= 5 && y <= 10;
                    boxed[(y * 16 + x) * 4 + 3] = (byte)(rim ? 50 : core ? 255 : 0);
                    tile[(y * 16 + x) * 4 + 3] = 255;
                }
                Check(N.IsBoxed(boxed, 16, 16) && !N.IsBoxed(tile, 16, 16) && !N.IsBoxed(new byte[16 * 16 * 4], 16, 16), "ikon berbingkai kotak dikenali, ikon kotak penuh tidak");
                Check(InstalledApps.List().Count > 5, "daftar aplikasi terpasang terbaca");
                Check(System.Windows.Markup.XamlReader.Parse(Theme.Xaml) is ResourceDictionary, "XAML tema valid");
                Check(AppInfo.ProfileOf("chrome.exe --profile-directory=\"Profile 13\"") == "Profile 13", "profil Chrome terbaca");
                Check(AppInfo.ProfileOf("chrome.exe --profile-directory=Default\" --load-extension=C:\\x") == null, "profil berisi kutip ditolak");
                Check(System.Windows.Markup.XamlReader.Parse(Theme.CozyXaml) is ResourceDictionary, "XAML tema cozy valid");
                Check(T.Menu().Style != null, "XAML menu klik kanan valid");
                var cl = SettingsWindow.ChangelogText();
                Check(cl != null && cl.Contains("## [" + Shell.Version + "]"), "CHANGELOG memuat versi " + Shell.Version);
                Config.Parse("boardTheme=cozy\nwidgets=sticky, calendar,todo,ngawur");
                Check(Config.BoardTheme == "cozy" && Config.Widgets.SetEquals(new[] { "sticky", "calendar" }), "tema & widget papan");
                var bd = new BoardData().Fix();
                bd.Stickies.Add(new StickyItem { Text = "uji \"kutip\" & emoji", Color = 2 });
                bd.Journal["2026-11-29"] = "baris1\nbaris2";
                bd.FocusSessions["2026-11-29"] = 3;
                var back = BoardData.Deserialize(BoardData.Serialize(bd));
                Check(back.Stickies[0].Text == bd.Stickies[0].Text && back.Stickies[0].Color == 2 && back.Journal["2026-11-29"] == "baris1\nbaris2" && back.FocusSessions["2026-11-29"] == 3 && back.Agenda != null, "data papan simpan-baca");
                Check(BoardData.Deserialize("{}").Agenda != null, "data papan lama tanpa field baru");
                var ag = Dashboard.ParseAgenda(new DateTime(2026, 11, 30), "9.05 rapat tim");
                Check(ag.Time == "09:05" && ag.Text == "rapat tim" && ag.Date == "2026-11-30", "agenda dengan jam");
                Check(Dashboard.ParseAgenda(new DateTime(2026, 11, 30), "seminar AI").Time == null, "agenda seharian");
                Check(Dashboard.MondayOffset(new DateTime(2026, 11, 1)) == 6 && Dashboard.MondayOffset(new DateTime(2026, 12, 1)) == 1, "kalender mulai Senin");
                var pin = Shell.ParsePinLine(Shell.PinLine("Kerja | Kantor", @"C:\x\chrome.exe", "--profile-directory=\"P 1\" --x=a|b"));
                Check(pin != null && pin.Name == "Kerja / Kantor" && pin.Target == @"C:\x\chrome.exe" && pin.Args == "--profile-directory=\"P 1\" --x=a|b" && pin.Profile == "P 1", "pins.txt simpan-baca dengan '|'");
                Check(Shell.ParsePinLine("tanpa target") == null && Shell.ParsePinLine("Nama | ") == null, "baris pins.txt rusak diabaikan");
                uint me = (uint)Process.GetCurrentProcess().Id;
                N.ProcessPath(me);
                N.KeepPids(new HashSet<uint>());
                Check(N.ProcessPathFresh(me).EndsWith(".exe", StringComparison.OrdinalIgnoreCase), "path proses tanpa cache terbaca");
                Check(!AppInfo.IsKillable(@"C:\Windows\explorer.exe", 1234) && !AppInfo.IsKillable(@"C:\Windows\System32\ApplicationFrameHost.exe", 1234)
                      && !AppInfo.IsKillable(@"C:\x\SenjaShell.exe", (uint)Process.GetCurrentProcess().Id) && !AppInfo.IsKillable(@"C:\x\a.exe", 4)
                      && AppInfo.IsKillable(@"C:\Program Files\Google\Chrome\Application\chrome.exe", 1234), "End task tidak bisa menyentuh shell/sistem");
                Check(!AppInfo.IsSafeArg("App!Id\" /e,C:\\") && AppInfo.IsSafeArg("Claude_pzs8sxrjxfjjc!Claude"), "AppID tidak aman ditolak");
                Shell.Log("self-test lulus");
                return 0;
            }
            catch (Exception ex) { Shell.Log("self-test: " + ex.Message); return 1; }
        }
    }
}
