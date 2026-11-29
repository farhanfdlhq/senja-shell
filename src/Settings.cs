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
        public static string Lang = "auto"; // auto | id | en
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
                else if (k == "lang" && (v == "auto" || v == "id" || v == "en")) Lang = v;
                else if (k == "widgets") Widgets = new HashSet<string>(v.Split(',').Select(x => x.Trim()).Where(x => AllWidgets.Contains(x)));
            }
        }

        public static string Serialize()
        {
            return "iconSize=" + IconSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\r\nmagnify=" + Magnify +
                   "\r\ndockAutoHide=" + DockAutoHide + "\r\ndashboard=" + Dashboard + "\r\nboardTheme=" + BoardTheme + "\r\nlang=" + Lang +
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

        /// Dipanggil tiap Senja Shell mulai. Shortcut ditulis ulang bila belum ada atau masih menunjuk exe lain
        /// (mis. versi baru diunduh ke folder berbeda): tanpa ini "Pulihkan Taskbar" bisa menunjuk exe yang sudah dihapus.
        public static void EnsureStartMenu()
        {
            try
            {
                string dir = StartMenuDir;
                Directory.CreateDirectory(dir);
                string settings = SettingsWindow.WindowTitle, restore = L.S("Pulihkan Taskbar", "Restore Taskbar");
                foreach (var old in new[] { "Pengaturan Senja Shell", "Senja Shell Settings", "Pulihkan Taskbar", "Restore Taskbar" })
                    if (old != settings && old != restore && File.Exists(Path.Combine(dir, old + ".lnk"))) File.Delete(Path.Combine(dir, old + ".lnk")); // nama bahasa lain
                Refresh(Path.Combine(dir, settings + ".lnk"), "--settings", true);
                Refresh(Path.Combine(dir, restore + ".lnk"), "--restore-taskbar", true);
                Refresh(Lnk, null, false); // autostart: hanya diperbarui bila memang diaktifkan
            }
            catch (Exception ex) { Shell.Log("Shortcut Start menu: " + ex.Message); }
        }

        static void Refresh(string lnk, string args, bool create)
        {
            bool exists = File.Exists(lnk);
            if (!exists && !create) return;
            if (exists && string.Equals(TargetOf(lnk), Exe, StringComparison.OrdinalIgnoreCase)) return;
            Shortcut(lnk, Exe, args);
        }

        static string TargetOf(string lnk)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object wsh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, wsh, new object[] { lnk });
            return (string)sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null);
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
        ComboBox boardTheme, lang;
        public static string WindowTitle { get { return L.S("Pengaturan Senja Shell", "Senja Shell Settings"); } }
        readonly List<CheckBox> widgetChecks = new List<CheckBox>();
        List<KeyValuePair<string, string>> apps;

        public SettingsWindow()
        {
            Title = WindowTitle; Width = 560; Height = 760; WindowStartupLocation = WindowStartupLocation.CenterScreen;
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

            body.Children.Add(Heading(L.S("Aplikasi di Dock", "Dock apps")));
            pinList = new StackPanel();
            body.Children.Add(Card(pinList));
            addBtn = Button(L.S("Tambah aplikasi", "Add app"), false, TogglePicker);
            addBtn.HorizontalAlignment = HorizontalAlignment.Left; addBtn.Margin = new Thickness(0, 10, 0, 0);
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape && picker.Visibility == Visibility.Visible) { TogglePicker(); e.Handled = true; }
            };
            body.Children.Add(addBtn);

            search = new TextBox();
            search.ContextMenu = T.EditMenu(search);
            search.MaxLength = 40;
            System.Windows.Automation.AutomationProperties.SetName(search, L.S("Cari aplikasi", "Search apps"));
            search.TextChanged += delegate { FillPicker(); };
            pickerList = new StackPanel();
            picker = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0) };
            picker.Children.Add(Hint(L.S("Cari aplikasi", "Search apps")));
            picker.Children.Add(search);
            picker.Children.Add(Card(new ScrollViewer { MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = pickerList }));
            body.Children.Add(picker);

            body.Children.Add(Heading(L.S("Tampilan", "Appearance")));
            size = new ComboBox { Width = 180, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };
            size.Items.Add(L.S("Kecil", "Small")); size.Items.Add(L.S("Sedang", "Medium")); size.Items.Add(L.S("Besar", "Large"));
            size.SelectedIndex = Config.IconSize <= 42 ? 0 : Config.IconSize >= 54 ? 2 : 1;
            body.Children.Add(Hint(L.S("Ukuran ikon dock", "Dock icon size")));
            body.Children.Add(size);
            magnify = Check(L.S("Ikon membesar saat disorot", "Magnify icons on hover"), Config.Magnify);
            autoHide = Check(L.S("Sembunyikan dock saat tertutup jendela", "Hide the dock when a window covers it"), Config.DockAutoHide);
            body.Children.Add(magnify); body.Children.Add(autoHide);

            body.Children.Add(Heading(L.S("Papan desktop", "Desktop board")));
            dashboard = Check(L.S("Tampilkan papan di desktop", "Show the board on the desktop"), Config.Dashboard);
            body.Children.Add(dashboard);
            boardTheme = new ComboBox { Width = 180, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };
            boardTheme.Items.Add(L.S("Senja kaca", "Senja glass")); boardTheme.Items.Add("Cozy");
            boardTheme.SelectedIndex = Config.BoardTheme == "cozy" ? 1 : 0;
            var themeHint = Hint(L.S("Tema papan", "Board theme")); themeHint.Margin = new Thickness(0, 10, 0, 4);
            body.Children.Add(themeHint);
            body.Children.Add(boardTheme);
            body.Children.Add(Hint(L.S("Widget yang ditampilkan", "Widgets")));
            var names = new Dictionary<string, string> { { "system", L.S("Monitor sistem", "System monitor") }, { "sticky", "Sticky notes" }, { "calendar", L.S("Kalender & agenda", "Calendar & agenda") } };
            var widgetList = new StackPanel();
            foreach (var w in Config.AllWidgets)
            {
                var cb = Check(names[w], Config.Widgets.Contains(w));
                cb.Tag = w; widgetChecks.Add(cb); widgetList.Children.Add(cb);
            }
            body.Children.Add(widgetList);
            // tema dan widget tidak berlaku saat papan dimatikan
            Action boardOn = delegate { boardTheme.IsEnabled = widgetList.IsEnabled = dashboard.IsChecked == true; };
            dashboard.Checked += delegate { boardOn(); };
            dashboard.Unchecked += delegate { boardOn(); };
            boardOn();

            body.Children.Add(Heading(L.S("Umum", "General")));
            autostart = Check(L.S("Jalankan Senja Shell saat Windows mulai", "Start Senja Shell with Windows"), Autostart.Enabled);
            body.Children.Add(autostart);
            var langHint = Hint(L.S("Bahasa", "Language")); langHint.Margin = new Thickness(0, 10, 0, 4);
            body.Children.Add(langHint);
            lang = new ComboBox { Width = 180, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };
            lang.Items.Add(L.S("Otomatis", "Automatic")); lang.Items.Add("Bahasa Indonesia"); lang.Items.Add("English");
            lang.SelectedIndex = Config.Lang == "id" ? 1 : Config.Lang == "en" ? 2 : 0;
            body.Children.Add(lang);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(24, 8, 24, 20) };
            buttons.Children.Add(Button(L.S("Batal", "Cancel"), false, Close));
            var save = Button(L.S("Simpan", "Save"), true, Save); save.Margin = new Thickness(10, 0, 0, 0);
            buttons.Children.Add(save);

            var pages = new FrameworkElement[] { body, AboutPage(), new Border { Margin = new Thickness(24, 20, 24, 20), Child = Changelog() } };
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body };
            var tabBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 20, 0) };
            var tabs = new List<Border>();
            foreach (var name in new[] { L.S("Konfigurasi", "Settings"), L.S("Tentang", "About"), L.S("Log versi", "Changelog") })
            {
                int idx = tabs.Count;
                tabs.Add(Tab(name, delegate
                {
                    scroll.Content = pages[idx]; scroll.ScrollToTop();
                    buttons.Visibility = idx == 0 ? Visibility.Visible : Visibility.Collapsed; // Simpan hanya untuk konfigurasi
                    for (int j = 0; j < tabs.Count; j++) SetTab(tabs[j], j == idx);
                }));
                tabBar.Children.Add(tabs[idx]);
            }
            SetTab(tabs[0], true);

            var root = new DockPanel();
            var titleBar = TitleBar();
            DockPanel.SetDock(titleBar, Dock.Top);
            root.Children.Add(titleBar);
            DockPanel.SetDock(tabBar, Dock.Top);
            root.Children.Add(tabBar);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            root.Children.Add(scroll);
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
            var asm = Assembly.GetExecutingAssembly();
            var s = (L.En ? null : asm.GetManifestResourceStream("changelog.id.md")) ?? asm.GetManifestResourceStream("changelog.md");
            if (s == null) return null;
            using (var r = new StreamReader(s)) return r.ReadToEnd();
        }

        /// CHANGELOG.md (tersemat di program) sebagai timeline: titik per versi, garis menyambung ke versi sebelumnya.
        static FrameworkElement Changelog()
        {
            var sp = new StackPanel();
            string text = ChangelogText();
            if (text == null) { sp.Children.Add(Hint(L.S("Riwayat versi tidak tersedia.", "Version history is not available."))); return sp; }
            var accent = T.B(0xFF7046EE);
            StackPanel cur = null;
            Border tail = null;
            foreach (var raw in text.Split('\n'))
            {
                string l = raw.TrimEnd('\r').Replace("`", "").Replace("**", "");
                if (l.StartsWith("## "))
                {
                    bool latest = cur == null;
                    var parts = l.Substring(3).Replace("[", "").Replace("]", "").Split(new[] { " - " }, 2, StringSplitOptions.None);
                    var row = new Grid();
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    tail = new Border { Width = 2, Background = T.B(0x33FFFFFF), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, latest ? 10 : 0, 0, 0) };
                    row.Children.Add(tail);
                    row.Children.Add(new System.Windows.Shapes.Ellipse { Width = 12, Height = 12, Margin = new Thickness(0, 5, 0, 0), VerticalAlignment = VerticalAlignment.Top,
                        Fill = latest ? (Brush)accent : T.B(0xFF17142F), Stroke = accent, StrokeThickness = 2 });
                    cur = new StackPanel { Margin = new Thickness(8, 0, 0, 20) };
                    Grid.SetColumn(cur, 1);
                    row.Children.Add(cur);
                    var head = new StackPanel { Orientation = Orientation.Horizontal };
                    head.Children.Add(new TextBlock { Text = parts[0], FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = T.TextMain });
                    if (parts.Length > 1) head.Children.Add(new TextBlock { Text = parts[1], Foreground = T.TextDim, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                    if (latest) head.Children.Add(new Border { Background = T.B(0x557046EE), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock { Text = L.S("terbaru", "latest"), FontSize = 11, Foreground = T.TextMain } });
                    cur.Children.Add(head);
                    sp.Children.Add(row);
                }
                else if (cur == null) continue; // judul dan pengantar berkas
                else if (l.StartsWith("### "))
                    cur.Children.Add(new TextBlock { Text = l.Substring(4), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = T.TextDim, Margin = new Thickness(0, 8, 0, 2) });
                else if (l.StartsWith("- "))
                    cur.Children.Add(new TextBlock { Text = (char)0x2022 + "  " + l.Substring(2), TextWrapping = TextWrapping.Wrap, Foreground = T.TextMain, Margin = new Thickness(4, 1, 0, 1) });
                else if (l.Length > 0)
                    cur.Children.Add(new TextBlock { Text = l, TextWrapping = TextWrapping.Wrap, Foreground = T.TextDim, Margin = new Thickness(0, 4, 0, 0) });
            }
            if (tail != null) { tail.VerticalAlignment = VerticalAlignment.Top; tail.Height = 8; } // versi tertua: garis berhenti di titiknya
            return sp;
        }

        FrameworkElement AboutPage()
        {
            var p = new StackPanel { Margin = new Thickness(24, 24, 24, 12) };
            var head = new DockPanel();
            var logo = new Image { Width = 56, Height = 56, Margin = new Thickness(0, 0, 14, 0), Source = AppIcon(64) };
            DockPanel.SetDock(logo, Dock.Left);
            head.Children.Add(logo);
            var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            title.Children.Add(new TextBlock { Text = "Senja Shell", FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = T.TextMain });
            title.Children.Add(Hint(L.S("Versi ", "Version ") + Shell.Version + (Shell.Version.StartsWith("0.") ? " (beta)" : "")));
            head.Children.Add(title);
            p.Children.Add(head);
            p.Children.Add(new TextBlock { Text = L.S("Menu bar, dock, dan papan desktop bergaya macOS untuk Windows. Satu file program kecil, tanpa aplikasi pihak ketiga, dan tanpa pelacakan.",
                "A macOS-style menu bar, dock, and desktop board for Windows. One small program file, no third-party apps, and no tracking."),
                TextWrapping = TextWrapping.Wrap, Foreground = T.TextMain, Margin = new Thickness(0, 16, 0, 0) });

            p.Children.Add(Heading(L.S("Proyek", "Project")));
            p.Children.Add(Hint(L.S("Kode sumber terbuka, lisensi MIT.", "Open source, MIT license.")));
            var gh = Button(L.S("Buka halaman GitHub", "Open GitHub page"), false, delegate { try { Process.Start(RepoUrl); } catch { } });
            gh.HorizontalAlignment = HorizontalAlignment.Left; gh.Margin = new Thickness(0, 6, 0, 0);
            p.Children.Add(gh);

            p.Children.Add(Heading("Update"));
            var updHint = Hint(L.S("Senja Shell hanya terhubung ke internet (GitHub) saat tombol ini ditekan.", "Senja Shell only connects to the internet (GitHub) when you press this button."));
            p.Children.Add(updHint);
            var updRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            Updater.Release found = null;
            bool busy = false;
            Border upd = null;
            var notes = Button(L.S("Lihat perubahan", "What's new"), false, delegate { try { Process.Start(Updater.ReleasesUrl); } catch { } });
            notes.Visibility = Visibility.Collapsed; notes.Margin = new Thickness(10, 0, 0, 0);
            Action<bool> ready = delegate(bool on) { busy = !on; upd.IsEnabled = on; upd.Opacity = on ? 1 : 0.5; };
            upd = Button(L.S("Periksa update", "Check for updates"), false, delegate
            {
                if (busy) return;
                ready(false);
                var rel = found;
                Action<string> say = delegate(string s) { Dispatcher.BeginInvoke(new Action(delegate { updHint.Text = s; })); };
                var th = new System.Threading.Thread(delegate()
                {
                    try
                    {
                        if (rel == null)
                        {
                            say(L.S("Memeriksa...", "Checking..."));
                            var r = Updater.Check();
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                ready(true);
                                if (r == null) { updHint.Text = L.S("Sudah versi terbaru (", "You have the latest version (") + Shell.Version + ")."; return; }
                                found = r;
                                updHint.Text = L.S("Versi " + r.Version.ToString(3) + " tersedia.", "Version " + r.Version.ToString(3) + " is available.");
                                ((TextBlock)upd.Child).Text = L.S("Update ke ", "Update to ") + r.Version.ToString(3);
                                notes.Visibility = Visibility.Visible;
                            }));
                        }
                        else
                        {
                            Updater.Install(rel, say);
                            Dispatcher.BeginInvoke(new Action(delegate
                            {
                                try { Updater.RestartShell(); Close(); }
                                catch (Exception ex) { Shell.Log("Restart setelah update: " + ex.Message); updHint.Text = L.S("Update terpasang. Pilih Muat ulang Senja Shell di menu logo untuk memakainya.", "Update installed. Choose Reload Senja Shell from the logo menu to use it."); }
                            }));
                        }
                    }
                    catch (Exception ex)
                    {
                        Shell.Log("Update gagal: " + ex.Message);
                        Dispatcher.BeginInvoke(new Action(delegate { ready(true); updHint.Text = L.S("Gagal: ", "Failed: ") + ex.Message; }));
                    }
                });
                th.IsBackground = true;
                th.Start();
            });
            updRow.Children.Add(upd);
            updRow.Children.Add(notes);
            p.Children.Add(updRow);

            p.Children.Add(Heading(L.S("Darurat", "Emergency")));
            p.Children.Add(Hint(L.S("Kalau taskbar Windows tidak kembali, cari \"Pulihkan Taskbar\" di Start menu.", "If the Windows taskbar does not come back, search the Start menu for \"Restore Taskbar\".")));

            p.Children.Add(Heading("Uninstall"));
            p.Children.Add(Hint(L.S("Menutup Senja Shell, mengembalikan taskbar Windows, lalu menghapus autostart, shortcut Start menu, dan SenjaShell.exe.", "Quits Senja Shell, restores the Windows taskbar, then removes autostart, the Start menu shortcuts, and SenjaShell.exe.")));
            var uninstall = Button("Uninstall Senja Shell", false, Uninstall);
            ((TextBlock)uninstall.Child).Foreground = T.B(0xFFFF8A80);
            uninstall.HorizontalAlignment = HorizontalAlignment.Left; uninstall.Margin = new Thickness(0, 6, 0, 0);
            p.Children.Add(uninstall);
            return p;
        }

        const string RepoUrl = "https://github.com/farhanfdlhq/senja-shell";

        static Border Tab(string text, Action click)
        {
            var b = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 6, 14, 7), Margin = new Thickness(4, 0, 0, 0), Cursor = Cursors.Hand, Focusable = true,
                Background = Brushes.Transparent, Child = new TextBlock { Text = text } };
            b.MouseEnter += delegate { if (b.Tag == null) b.Background = T.HoverFill; };
            b.MouseLeave += delegate { if (b.Tag == null) b.Background = Brushes.Transparent; };
            T.OnClick(b, click);
            b.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter || e.Key == Key.Space) click(); };
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            FocusRing(b);
            return b;
        }

        /// Garis tepi saat dipilih dengan keyboard (Tab), agar terlihat tombol mana yang aktif.
        static void FocusRing(Border b)
        {
            b.BorderThickness = new Thickness(1.5); b.BorderBrush = Brushes.Transparent; b.FocusVisualStyle = null;
            b.GotKeyboardFocus += delegate { b.BorderBrush = T.B(0xFFFFAAD7); };
            b.LostKeyboardFocus += delegate { b.BorderBrush = Brushes.Transparent; };
        }

        static void SetTab(Border b, bool on)
        {
            b.Tag = on ? (object)true : null;
            b.Background = on ? T.B(0xFF2A2650) : Brushes.Transparent;
            var t = (TextBlock)b.Child;
            t.Foreground = on ? T.TextMain : T.TextDim;
            t.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
        }

        TextBlock maxGlyph;
        Border addBtn;

        FrameworkElement TitleBar()
        {
            var bar = new DockPanel { Height = 40, Background = Brushes.Transparent };
            var close = Caption(0xE8BB, L.S("Tutup", "Close"), T.B(0xFFC42B1C), Close);
            var max = Caption(0xE922, L.S("Maksimalkan", "Maximize"), T.B(0x1FFFFFFF), delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; });
            maxGlyph = (TextBlock)max.Child;
            var min = Caption(0xE921, L.S("Minimalkan", "Minimize"), T.B(0x1FFFFFFF), delegate { WindowState = WindowState.Minimized; });
            StateChanged += delegate { maxGlyph.Text = ((char)(WindowState == WindowState.Maximized ? 0xE923 : 0xE922)).ToString(); };
            foreach (var b in new[] { close, max, min }) { DockPanel.SetDock(b, Dock.Right); bar.Children.Add(b); }
            var icon = new Image { Width = 16, Height = 16, Margin = new Thickness(16, 0, 10, 0), Source = AppIcon(20) };
            DockPanel.SetDock(icon, Dock.Left);
            bar.Children.Add(icon);
            bar.Children.Add(new TextBlock { Text = L.S("Pengaturan", "Settings"), VerticalAlignment = VerticalAlignment.Center, Foreground = T.TextDim, FontSize = 12 });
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
            T.OnClick(b, click);
            return b;
        }

        void FillPins()
        {
            pinList.Children.Clear();
            if (pins.Count == 0) pinList.Children.Add(Hint(L.S("Dock kosong. Tambahkan aplikasi di bawah.", "The dock is empty. Add apps below.")));
            for (int i = 0; i < pins.Count; i++)
            {
                int idx = i;
                var p = pins[i];
                var g = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var tools = new StackPanel { Orientation = Orientation.Horizontal };
                tools.Children.Add(IconButton(0xE70E, L.S("Naikkan", "Move up"), idx > 0, delegate { Move(idx, -1); }));
                tools.Children.Add(IconButton(0xE70D, L.S("Turunkan", "Move down"), idx < pins.Count - 1, delegate { Move(idx, 1); }));
                tools.Children.Add(IconButton(0xE711, L.S("Hapus dari dock", "Remove from dock"), true, delegate { pins.RemoveAt(idx); FillPins(); }));
                DockPanel.SetDock(tools, Dock.Right);
                g.Children.Add(tools);
                var img = new Image { Width = 22, Height = 22, Margin = new Thickness(0, 0, 10, 0), Source = p.Icon };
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
                label.Text = L.S("Tambah aplikasi", "Add app");
                return;
            }
            picker.Visibility = Visibility.Visible;
            label.Text = L.S("Tutup daftar", "Close list");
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
            if (apps == null) { pickerList.Children.Add(Hint(L.S("Memuat daftar aplikasi...", "Loading apps..."))); return; }
            string q = search.Text.Trim();
            foreach (var a in apps.Where(x => q.Length == 0 || x.Key.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(60))
            {
                var app = a;
                bool already = pins.Any(p => string.Equals(p.Target, app.Value, StringComparison.OrdinalIgnoreCase));
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var add = Button(already ? L.S("Sudah ada", "Added") : L.S("Tambah", "Add"), false, delegate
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
            if (MessageBox.Show(this, L.S("Uninstall Senja Shell?\n\nSenja Shell akan ditutup, taskbar Windows dikembalikan, dan autostart, shortcut Start menu, serta SenjaShell.exe dihapus.",
                    "Uninstall Senja Shell?\n\nSenja Shell will quit, the Windows taskbar comes back, and autostart, the Start menu shortcuts, and SenjaShell.exe are removed."),
                    "Uninstall Senja Shell", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            bool wipe = MessageBox.Show(this, L.S("Hapus juga catatan, agenda, daftar dock, dan pengaturan?\n\nPilih No untuk menyimpannya, supaya bisa dipakai lagi kalau install ulang.",
                    "Also delete notes, agenda, dock apps, and settings?\n\nChoose No to keep them for a later reinstall."),
                    "Uninstall Senja Shell", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
            try
            {
                Autostart.Set(false);
                if (Directory.Exists(Autostart.StartMenuDir)) Directory.Delete(Autostart.StartMenuDir, true);
                Shell.StopAndRestoreTaskbar(); // tutup shell dulu agar file data tidak sedang dipakai
                if (wipe && Directory.Exists(Shell.Dir)) Directory.Delete(Shell.Dir, true);
                MessageBox.Show(this, L.S("Senja Shell sudah di-uninstall.", "Senja Shell has been uninstalled.") + (wipe ? "" : L.S("\nData kamu tetap tersimpan di ", "\nYour data is kept in ") + Shell.Dir), "Uninstall Senja Shell", MessageBoxButton.OK, MessageBoxImage.Information);
                // exe yang sedang berjalan tidak bisa menghapus dirinya: serahkan ke cmd, yang menunggu proses ini keluar
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 > nul & del /f /q \"" + Shell.ExePath + "\" \"" + Shell.ExePath + ".old\"") { CreateNoWindow = true, UseShellExecute = false });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.S("Uninstall belum selesai: ", "Uninstall did not finish: ") + ex.Message, "Uninstall Senja Shell", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                Config.Lang = new[] { "auto", "id", "en" }[Math.Max(0, lang.SelectedIndex)];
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
                MessageBox.Show(this, L.S("Pengaturan gagal disimpan: ", "Settings could not be saved: ") + ex.Message, "Senja Shell", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ---- komponen ----
        static TextBlock Heading(string s)
        {
            return new TextBlock { Text = s, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 18, 0, 8), Foreground = T.TextMain };
        }

        static TextBlock Hint(string s)
        {
            return new TextBlock { Text = s, Foreground = T.TextDim, Margin = new Thickness(0, 0, 0, 4), TextWrapping = TextWrapping.Wrap };
        }

        static Border Card(UIElement child)
        {
            return new Border { Child = child, Background = T.CardFill, BorderBrush = T.CardStroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 8, 8) };
        }

        static CheckBox Check(string text, bool value)
        {
            return new CheckBox { Content = text, IsChecked = value, Foreground = T.TextMain, Margin = new Thickness(0, 8, 0, 0) };
        }

        static Border Button(string text, bool primary, Action click)
        {
            Brush normal = primary ? T.B(0xFF6A4CF0) : T.B(0xFF2A2650), hover = primary ? T.B(0xFF7C62F5) : T.B(0xFF36315F);
            var b = new Border { Background = normal, CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 7, 16, 8), Cursor = Cursors.Hand, Focusable = true,
                Child = new TextBlock { Text = text, Foreground = T.TextMain, FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal } };
            b.MouseEnter += delegate { b.Background = hover; };
            b.MouseLeave += delegate { b.Background = normal; };
            T.OnClick(b, delegate { if (b.IsEnabled) click(); });
            b.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter || e.Key == Key.Space) click(); };
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            FocusRing(b);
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
                T.OnClick(b, click);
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
          <DockPanel Background='Transparent'>
            <Border x:Name='Track' DockPanel.Dock='Right' Width='40' Height='22' CornerRadius='11' BorderThickness='1.5' BorderBrush='#66FFFFFF' Background='#14FFFFFF'
                    VerticalAlignment='Center' Margin='16,0,0,0'>
              <Ellipse x:Name='Knob' Width='12' Height='12' Fill='#B0FFFFFF' HorizontalAlignment='Left' VerticalAlignment='Center' Margin='4,0,0,0'/>
            </Border>
            <ContentPresenter VerticalAlignment='Center'/>
          </DockPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Track' Property='BorderBrush' Value='#B0FFFFFF'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Track' Property='BorderBrush' Value='#FFFFAAD7'/></Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Track' Property='Background' Value='{StaticResource Accent}'/>
              <Setter TargetName='Track' Property='BorderBrush' Value='Transparent'/>
              <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/>
              <Setter TargetName='Knob' Property='Margin' Value='0,0,3,0'/>
              <Setter TargetName='Knob' Property='Width' Value='15'/>
              <Setter TargetName='Knob' Property='Height' Value='15'/>
              <Setter TargetName='Knob' Property='Fill' Value='White'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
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
    <Style.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger></Style.Triggers>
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
                foreach (var lang in new[] { "en", "id" })
                {
                    Config.Parse("lang=" + lang);
                    var cl = SettingsWindow.ChangelogText();
                    Check(cl != null && cl.Contains("## [" + Shell.Version + "]") && cl.Contains(lang == "en" ? "# Changelog" : "# Riwayat"), "CHANGELOG " + lang + " memuat versi " + Shell.Version);
                }
                Check(!L.En && L.S("a", "b") == "a", "bahasa Indonesia");
                Config.Parse("lang=en");
                Check(L.En && L.S("a", "b") == "b", "bahasa English");
                Config.Parse("lang=ngawur");
                Check(Config.Lang == "en", "nilai bahasa tidak dikenal diabaikan");
                Config.Parse("lang=auto");
                var rel = Updater.Parse("{\"tag_name\":\"v1.2.3\",\"assets\":[{\"name\":\"SenjaShell.exe\",\"uploader\":{\"login\":\"x\"},\"digest\":\"sha256:" + new string('a', 64) + "\"}]}");
                Check(rel.Tag == "v1.2.3" && rel.Version == new Version(1, 2, 3) && rel.Sha256 == new string('a', 64), "data rilis update terbaca");
                bool bad = false;
                try { Updater.Parse("{\"tag_name\":\"v1.2.3/../x\",\"assets\":[]}"); } catch { bad = true; }
                Check(bad, "tag rilis tidak wajar ditolak");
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
