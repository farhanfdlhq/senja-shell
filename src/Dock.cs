using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Senja

{

    class WinInfo
    {
        public IntPtr H; public uint Pid; public string Exe; public string Aumid;
        public string Relaunch, RelaunchName, RelaunchIcon; // diisi browser (Chrome/Edge) per profil
        public string Profile { get { return AppInfo.ProfileOf(Relaunch); } }
    }

    /// Mengenali aplikasi: nama, ikon, profil browser, pencocokan jendela dengan pin.
    static class AppInfo
    {
        static readonly Dictionary<string, BitmapSource> icons = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<IntPtr, string[]> props = new Dictionary<IntPtr, string[]>();
        static readonly System.Text.RegularExpressions.Regex profileRx =
            new System.Text.RegularExpressions.Regex("--profile-directory=(?:\"([^\"]+)\"|(\\S+))", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// [AUMID, RelaunchCommand, RelaunchDisplayName, RelaunchIcon] per jendela (di-cache).
        static string[] PropsOf(IntPtr h)
        {
            string[] p;
            if (props.TryGetValue(h, out p)) return p;
            p = N.WindowProps(h);
            if (props.Count > 400) props.Clear();
            props[h] = p;
            return p;
        }

        public static WinInfo Info(IntPtr h, uint pid)
        {
            var p = PropsOf(h);
            return new WinInfo { H = h, Pid = pid, Exe = N.ProcessPath(pid), Aumid = p[0], Relaunch = p[1], RelaunchName = p[2], RelaunchIcon = p[3] };
        }

        public static string ProfileOf(string cmdOrArgs)
        {
            if (string.IsNullOrEmpty(cmdOrArgs)) return null;
            var m = profileRx.Match(cmdOrArgs);
            if (!m.Success) return null;
            string p = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            return IsSafeArg(p) ? p : null;
        }

        /// Teks dari jendela aplikasi lain yang diteruskan ke baris perintah: tolak kutip dan karakter kontrol
        /// agar tidak bisa menyisipkan argumen tambahan.
        public static bool IsSafeArg(string s)
        {
            return !string.IsNullOrEmpty(s) && s.Length <= 200 && s.All(c => c >= ' ' && c != '"' && c != '%' && c != '^' && c != '&' && c != '|' && c != '<' && c != '>');
        }

        /// Ikon profil (logo browser + foto akun) untuk Chrome/Edge.
        public static string ProfileIconPath(string exe, string profile)
        {
            if (string.IsNullOrEmpty(exe) || string.IsNullOrEmpty(profile)) return null;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string name = System.IO.Path.GetFileName(exe).ToLowerInvariant(), path = null;
            if (name == "chrome.exe") path = System.IO.Path.Combine(local, "Google\\Chrome\\User Data", profile, "Google Profile.ico");
            else if (name == "msedge.exe") path = System.IO.Path.Combine(local, "Microsoft\\Edge\\User Data", profile, "Edge Profile.ico");
            return path != null && File.Exists(path) ? path : null;
        }

        static readonly string ownExe = Process.GetCurrentProcess().MainModule.FileName;

        static readonly Dictionary<string, BitmapSource> placeholders = new Dictionary<string, BitmapSource>();

        public static BitmapSource Placeholder(string name)
        {
            string ch = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
            BitmapSource b;
            if (placeholders.TryGetValue(ch, out b)) return b;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(T.B(0xFF4A4468), null, new Rect(4, 4, 88, 88), 20, 20);
                var ft = new FormattedText(ch, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface(T.UI, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 46, Brushes.White, 1.0);
                dc.DrawText(ft, new Point((96 - ft.Width) / 2, (96 - ft.Height) / 2));
            }
            var rt = new RenderTargetBitmap(96, 96, 96, 96, PixelFormats.Pbgra32);
            rt.Render(dv); rt.Freeze();
            return placeholders[ch] = rt;
        }

        public static BitmapSource Icon(string parsingName)
        {
            if (string.IsNullOrEmpty(parsingName)) return null;
            BitmapSource b;
            if (icons.TryGetValue(parsingName, out b)) return b;
            // ikon program sendiri dari resource: cache ikon Windows bisa masih menyimpan ikon versi lama setelah update
            b = string.Equals(parsingName, ownExe, StringComparison.OrdinalIgnoreCase) ? SettingsWindow.AppIcon(64) : N.ShellIcon(parsingName, 96);
            icons[parsingName] = b;
            return b;
        }

        public static string NameFor(string exe, string aumid)
        {
            string key = aumid ?? exe ?? "";
            string n;
            if (names.TryGetValue(key, out n)) return n;
            n = null;
            if (aumid != null) n = N.ShellDisplayName("shell:AppsFolder\\" + aumid);
            if (string.IsNullOrEmpty(n) && !string.IsNullOrEmpty(exe))
            {
                try { n = FileVersionInfo.GetVersionInfo(exe).FileDescription; } catch { }
                if (string.IsNullOrWhiteSpace(n)) n = System.IO.Path.GetFileNameWithoutExtension(exe);
            }
            if (string.IsNullOrWhiteSpace(n)) n = L.S("Aplikasi", "App");
            n = n.Trim();
            names[key] = n;
            return n;
        }

        public static string NameForWindow(IntPtr h, uint pid)
        {
            var w = Info(h, pid);
            foreach (var p in Shell.Pins) if (Matches(p, w)) return p.Name;
            if (w.Exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) return "File Explorer";
            if (w.Profile != null && !string.IsNullOrEmpty(w.RelaunchName)) return w.RelaunchName;
            return NameFor(w.Exe, w.Aumid);
        }

        /// Proses yang benar-benar memiliki jendela-jendela ini, untuk End task.
        /// Aplikasi Store: proses di balik ApplicationFrameHost (bingkainya dipakai bersama semua aplikasi Store).
        public static HashSet<uint> RealPids(IEnumerable<IntPtr> windows)
        {
            var set = new HashSet<uint>();
            foreach (var h in windows)
            {
                uint pid; N.GetWindowThreadProcessId(h, out pid);
                if (N.ProcessPathFresh(pid).EndsWith("\\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
                {
                    IntPtr core = N.FindWindowEx(h, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
                    if (core == IntPtr.Zero) continue; // aplikasi Store yang sedang ditangguhkan: tidak ada proses untuk ditutup
                    N.GetWindowThreadProcessId(core, out pid);
                }
                if (IsKillable(N.ProcessPathFresh(pid), pid)) set.Add(pid);
            }
            return set;
        }

        /// Jangan pernah menutup paksa shell Windows, proses sistem, atau Senja Shell sendiri.
        public static bool IsKillable(string exe, uint pid)
        {
            if (pid <= 4 || pid == (uint)Process.GetCurrentProcess().Id || string.IsNullOrEmpty(exe)) return false;
            string name = System.IO.Path.GetFileName(exe).ToLowerInvariant();
            return !new[] { "explorer.exe", "applicationframehost.exe", "csrss.exe", "winlogon.exe", "dwm.exe", "svchost.exe", "lsass.exe", "services.exe", "sihost.exe", "startmenuexperiencehost.exe", "shellexperiencehost.exe", "searchhost.exe" }.Contains(name);
        }

        public static bool Matches(DockItem p, WinInfo w)
        {
            string exe = w.Exe, aumid = w.Aumid;
            if (p.Exe != null && !string.IsNullOrEmpty(exe) && string.Equals(p.Exe, exe, StringComparison.OrdinalIgnoreCase))
            {
                // browser dengan banyak akun: profil harus sama ("Default" bila tidak disebut)
                return string.Equals(p.Profile ?? "Default", w.Profile ?? "Default", StringComparison.OrdinalIgnoreCase);
            }
            if (p.Aumid != null && aumid != null && string.Equals(p.Aumid, aumid, StringComparison.OrdinalIgnoreCase)) return true;
            if (p.Aumid != null && !string.IsNullOrEmpty(exe))
            {
                if (p.Aumid.Equals("Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase))
                    return exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase);
                int bang = p.Aumid.IndexOf('!');
                if (bang > 0 && exe.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string fam = p.Aumid.Substring(0, bang);
                    int us = fam.LastIndexOf('_');
                    if (us > 0)
                    {
                        string name = fam.Substring(0, us), pub = fam.Substring(us + 1);
                        if (exe.IndexOf("\\" + name + "_", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            exe.IndexOf("__" + pub + "\\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    }
                }
            }
            return false;
        }

        static readonly HashSet<string> skipClasses = new HashSet<string>
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
            "XamlExplorerHostIslandWindow", "ForegroundStaging", "MultitaskingViewFrame", "TopLevelWindowForOverflowXamlIsland"
        };

        /// Jendela aplikasi yang tampil (urutan z-order, paling atas dulu).
        public static List<WinInfo> AppWindows()
        {
            var list = new List<WinInfo>();
            uint me = (uint)Process.GetCurrentProcess().Id;
            N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!N.IsWindowVisible(h)) return true;
                if (N.GetWindow(h, N.GW_OWNER) != IntPtr.Zero) return true;
                long ex = N.GetWindowLongPtr(h, N.GWL_EXSTYLE).ToInt64();
                if ((ex & N.WS_EX_TOOLWINDOW) != 0) return true;
                if ((ex & N.WS_EX_NOACTIVATE) != 0 && (ex & N.WS_EX_APPWINDOW) == 0) return true;
                if (N.GetWindowTextLength(h) == 0) return true;
                if (N.IsCloaked(h)) return true;
                if (skipClasses.Contains(N.ClassOf(h))) return true;
                uint pid; N.GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                list.Add(Info(h, pid));
                return true;
            }, IntPtr.Zero);
            // nomor PID dan handle jendela dipakai ulang Windows: buang cache milik yang sudah tidak ada
            N.KeepPids(new HashSet<uint>(list.Select(w => w.Pid)));
            var liveH = new HashSet<IntPtr>(list.Select(w => w.H));
            foreach (var h in props.Keys.Where(k => !liveH.Contains(k)).ToList()) props.Remove(h);
            return list;
        }
    }

    class DockItem
    {
        public string Name;
        public string Target;   // path exe atau shell:AppsFolder\AUMID
        public string Args;     // argumen tambahan, mis. --profile-directory="Profile 13"
        public string Exe;      // untuk pencocokan
        public string Aumid;    // untuk pencocokan
        public string Profile;  // profil browser (null = Default)
        public string IconPath; // ikon khusus (mis. ikon profil Chrome)
        public bool Pinned;
        public List<IntPtr> Windows = new List<IntPtr>();

        public FrameworkElement View;

        /// Ikon profil, ikon target, ikon exe; bila semuanya tidak ada (aplikasi sudah di-uninstall), petak berhuruf awal.
        public BitmapSource Icon { get { return AppInfo.Icon(IconPath) ?? AppInfo.Icon(Target) ?? AppInfo.Icon(Exe) ?? AppInfo.Placeholder(Name); } }
        public ScaleTransform Scale;
        public TranslateTransform Bounce;
        public Ellipse Dot;

        public string Key { get { return ((Aumid ?? Exe ?? Target ?? Name) + "|" + (Profile ?? "")).ToLowerInvariant(); } }

        public static DockItem FromTarget(string name, string target, string args, bool pinned)
        {
            var d = new DockItem { Name = name, Pinned = pinned };
            target = Environment.ExpandEnvironmentVariables(target.Trim());
            d.Target = target;
            d.Args = string.IsNullOrEmpty(args) ? null : args.Trim();
            const string pre = "shell:AppsFolder\\";
            if (target.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) d.Aumid = target.Substring(pre.Length);
            else d.Exe = target;
            d.Profile = AppInfo.ProfileOf(d.Args);
            d.IconPath = AppInfo.ProfileIconPath(d.Exe, d.Profile);
            return d;
        }

        public void Launch()
        {
            if (Aumid == null && System.IO.Path.IsPathRooted(Target) && !File.Exists(Target) && !Directory.Exists(Target))
            {
                if (Pinned && T.Ask(L.S(Name + " tidak ditemukan di\n" + Target + "\n\nMungkin aplikasinya sudah di-uninstall atau dipindah. Lepas dari dock?",
                                         Name + " was not found at\n" + Target + "\n\nThe app may have been uninstalled or moved. Remove it from the dock?"))) Shell.Unpin(this);
                return;
            }
            try
            {
                if (Aumid != null)
                {
                    if (!AppInfo.IsSafeArg(Aumid) || Aumid.IndexOf(' ') >= 0) { Shell.Log("AppID ditolak karena berisi karakter tidak aman"); return; }
                    Process.Start("explorer.exe", "shell:AppsFolder\\" + Aumid);
                }
                else Process.Start(new ProcessStartInfo(Target, Args ?? "") { UseShellExecute = true });
            }
            catch (Exception ex) { Shell.Log("Gagal membuka " + Name + ": " + ex.Message); }
        }
    }

    /// Dock melayang ala macOS.
    class DockWindow : Window
    {
        static readonly double IconSz = Config.IconSize, Magnify = Config.Magnify ? 0.55 : 0, Headroom = Config.IconSize * 0.55 + 8;
        const double Spacing = 8, Pad = 9, BottomGap = 8;

        IntPtr hwnd;
        double scale = 1;
        Grid root;
        Border bg;
        double basePanelW, dockScale = 1;
        List<double> baseCenters = new List<double>();
        static readonly double BgH = IconSz + 22;
        const double Slack = 80;
        StackPanel panel;
        TranslateTransform slide;
        List<DockItem> items = new List<DockItem>();
        string layoutSig = "";
        DispatcherTimer refreshTimer, hideTimer;
        bool shown = true, menuOpen;
        DateTime wantHideSince = DateTime.MaxValue;

        public DockWindow()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Title = "Senja Dock";
            UseLayoutRounding = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Height = Headroom + BgH + BottomGap; Width = 600;

            panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(Pad, 0, Pad, 5) };
            bg = new Border
            {
                Background = T.DockFill, BorderBrush = T.B(0x40FFFFFF), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20), Height = BgH, VerticalAlignment = VerticalAlignment.Bottom
            };
            root = new Grid { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, BottomGap) };
            slide = new TranslateTransform();
            root.RenderTransform = slide;
            root.Children.Add(bg);
            root.Children.Add(panel);
            Content = root;

            root.MouseMove += OnMouseMove;
            root.MouseLeave += delegate { ResetMagnify(); };

            SourceInitialized += OnSourceInit;
            SizeChanged += delegate { Recenter(); };
        }

        void OnSourceInit(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            scale = HwndSource.FromHwnd(hwnd).CompositionTarget.TransformToDevice.M11;
            N.AddExStyle(hwnd, N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE);

            Refresh();
            // berbasis event; timer 5 detik hanya jaring pengaman (mis. judul jendela yang muncul belakangan)
            WinEvents.WindowsChanged += SafeRefresh;
            WinEvents.ForegroundChanged += delegate { UpdateDots(); SafeAutoHide(); };
            WinEvents.LayoutChanged += SafeAutoHide;
            refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            refreshTimer.Tick += delegate { SafeRefresh(); };
            refreshTimer.Start();
            // cek sembunyi otomatis: jarang saat tenang, cepat hanya saat transisi
            hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            hideTimer.Tick += delegate { SafeAutoHide(); };
            hideTimer.Start();
            root.MouseLeave += delegate { SafeAutoHide(); };
            Preview.Closed += SafeAutoHide;
            edge = new EdgeTrigger();
            edge.Entered += delegate { SafeAutoHide(); };
        }

        EdgeTrigger edge;
        void SafeRefresh() { try { Refresh(); } catch (Exception ex) { Shell.Log("Refresh dock: " + ex.Message); } }
        void SafeAutoHide() { try { AutoHide(); } catch { } }
        void Recenter()
        {
            Left = (SystemParameters.PrimaryScreenWidth - ActualWidth) / 2;
            Top = SystemParameters.PrimaryScreenHeight - ActualHeight;
        }

        // ---------------- data ----------------
        public void Refresh()
        {
            var pins = Shell.Pins;
            foreach (var p in pins) p.Windows.Clear();
            var running = new List<DockItem>();
            var byKey = new Dictionary<string, DockItem>();

            var wins = AppInfo.AppWindows();
            WinEvents.KnownTopLevel = new HashSet<IntPtr>(wins.Select(x => x.H));
            foreach (var w in wins)
            {
                DockItem owner = null;
                foreach (var p in pins) if (AppInfo.Matches(p, w)) { owner = p; break; }
                if (owner == null)
                {
                    string prof = w.Profile;
                    string key = (prof != null ? w.Exe + "|" + prof : (w.Aumid ?? w.Exe ?? "")).ToLowerInvariant();
                    if (key.Length == 0) continue;
                    if (!byKey.TryGetValue(key, out owner))
                    {
                        bool isExplorer = w.Exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase);
                        if (prof != null)
                        {
                            // akun/profil browser lain: ikon & nama sendiri, buka langsung ke profil itu
                            owner = DockItem.FromTarget(string.IsNullOrEmpty(w.RelaunchName) ? AppInfo.NameFor(w.Exe, null) + " (" + prof + ")" : w.RelaunchName,
                                                        w.Exe, "--profile-directory=\"" + prof + "\"", false);
                            if (owner.IconPath == null && !string.IsNullOrEmpty(w.RelaunchIcon)) owner.IconPath = w.RelaunchIcon.Split(',')[0];
                        }
                        else
                        {
                            owner = new DockItem
                            {
                                Name = isExplorer ? "File Explorer" : AppInfo.NameFor(w.Exe, w.Aumid),
                                Exe = w.Exe, Aumid = w.Aumid,
                                Target = w.Aumid != null ? "shell:AppsFolder\\" + w.Aumid : w.Exe
                            };
                        }
                        byKey[key] = owner; running.Add(owner);
                    }
                }
                owner.Windows.Add(w.H);
            }

            var all = new List<DockItem>(pins);
            all.AddRange(running);
            string sig = string.Join("|", all.Select(i => i.Key)) + "#" + pins.Count;
            if (sig != layoutSig)
            {
                // pertahankan view lama agar animasi tidak terputus
                var old = items.ToDictionary(i => i.Key, i => i);
                foreach (var it in all)
                {
                    DockItem o;
                    if (old.TryGetValue(it.Key, out o) && o.View != null) { it.View = o.View; it.Scale = o.Scale; it.Bounce = o.Bounce; it.Dot = o.Dot; it.View.Tag = it; }
                }
                items = all; layoutSig = sig;
                Rebuild(pins.Count, running.Count);
            }
            else
            {
                for (int i = 0; i < all.Count; i++) items[i].Windows = all[i].Windows;
            }

            UpdateDots();
        }

        void UpdateDots()
        {
            IntPtr fg = N.GetForegroundWindow();
            foreach (var it in items)
            {
                if (it.Dot == null) continue;
                bool run = it.Windows.Count > 0;
                it.Dot.Visibility = run ? Visibility.Visible : Visibility.Hidden;
                it.Dot.Fill = it.Windows.Contains(fg) ? T.Pink : T.TextDim;
            }
        }

        void Rebuild(int pinCount, int runCount)
        {
            panel.Children.Clear();
            panel.Children.Add(StartButton());
            panel.Children.Add(Divider());
            for (int i = 0; i < items.Count; i++)
            {
                if (i == pinCount && runCount > 0) panel.Children.Add(Divider());
                var it = items[i];
                if (it.View == null) BuildView(it);
                if (it.View.Parent != null) ((Panel)it.View.Parent).Children.Remove(it.View);
                panel.Children.Add(it.View);
            }
            baseCenters.Clear();
            double x = 0;
            foreach (FrameworkElement c in panel.Children)
            {
                double w = c.Tag is DockItem ? IconSz + Spacing : 1 + Spacing + 4;
                baseCenters.Add(x + w / 2); x += w;
            }
            basePanelW = x;
            // banyak aplikasi terbuka: perkecil seluruh dock agar tetap muat di layar (seperti macOS)
            double needed = basePanelW + 2 * Pad + 2 * Slack;
            dockScale = Math.Min(1, (SystemParameters.PrimaryScreenWidth - 8) / needed);
            root.LayoutTransform = dockScale < 1 ? new ScaleTransform(dockScale, dockScale) : null;
            Width = needed * dockScale;
            Recenter();
            Dispatcher.BeginInvoke(new Action(delegate
            {
                foreach (FrameworkElement c in panel.Children)
                {
                    var d = c.Tag as DockItem;
                    if (d == null || PresentationSource.FromVisual(c) == null) continue;
                    var sp = c.PointToScreen(new Point(c.ActualWidth / 2, c.ActualHeight / 2));
                    Shell.Debug("Icon " + d.Name + " @ " + (int)sp.X + "," + (int)sp.Y);
                }
            }), DispatcherPriority.ApplicationIdle);
        }

        FrameworkElement Divider()
        {
            return new Rectangle { Width = 1, Height = IconSz * 0.72, Fill = T.B(0x38FFFFFF), Margin = new Thickness(Spacing / 2 + 2, 0, Spacing / 2 + 2, 22), VerticalAlignment = VerticalAlignment.Bottom };
        }

        FrameworkElement StartButton()
        {
            var tile = new Border
            {
                Width = IconSz, Height = IconSz, CornerRadius = new CornerRadius(12),
                Background = new LinearGradientBrush(Color.FromRgb(98, 76, 230), Color.FromRgb(214, 96, 196), 45),
                Child = new UniformGrid2x2 { Width = 18, Height = 18 }
            };
            ((Grid)tile.Child).Children.Cast<Rectangle>().ToList().ForEach(r => { r.Width = 8.4; r.Height = 8.4; r.RadiusX = 1.5; r.RadiusY = 1.5; });
            var holder = new Grid { Margin = new Thickness(Spacing / 2, 0, Spacing / 2, 0), VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Transparent };
            var st = new ScaleTransform(1, 1);
            tile.LayoutTransform = st;
            holder.Children.Add(new StackPanel { Children = { tile, new Ellipse { Width = 4, Height = 4, Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Hidden } } });
            holder.Tag = new DockItem { Name = "Start", Scale = st };
            holder.ToolTip = T.Tip("Start"); ToolTipService.SetPlacement(holder, System.Windows.Controls.Primitives.PlacementMode.Top);
            ToolTipService.SetVerticalOffset(holder, -6);
            holder.MouseLeftButtonUp += delegate { N.PressKeys(N.VK_LWIN); };
            holder.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                Preview.Close();
                var m = Shell.AppMenu();
                m.PlacementTarget = holder; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
                menuOpen = true; m.Closed += delegate { menuOpen = false; };
                m.IsOpen = true; e.Handled = true;
            };
            return holder;
        }

        void BuildView(DockItem it)
        {
            var img = new Image { Width = IconSz, Height = IconSz, Source = it.Icon };
            it.Scale = new ScaleTransform(1, 1);
            it.Bounce = new TranslateTransform();
            img.LayoutTransform = it.Scale;
            img.RenderTransform = it.Bounce;
            it.Dot = new Ellipse { Width = 4, Height = 4, Fill = T.TextDim, Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Hidden };

            var stack = new StackPanel();
            stack.Children.Add(img); stack.Children.Add(it.Dot);
            var holder = new Grid { Margin = new Thickness(Spacing / 2, 0, Spacing / 2, 0), Background = Brushes.Transparent, Tag = it, VerticalAlignment = VerticalAlignment.Bottom };
            holder.Children.Add(stack);
            holder.ToolTip = T.Tip(it.Name);
            ToolTipService.SetPlacement(holder, System.Windows.Controls.Primitives.PlacementMode.Top);
            ToolTipService.SetVerticalOffset(holder, -6);
            ToolTipService.SetInitialShowDelay(holder, 150);
            holder.MouseEnter += delegate
            {
                var d = (DockItem)holder.Tag;
                ToolTipService.SetIsEnabled(holder, d.Windows.Count == 0);
                Preview.Hover(d, holder);
            };
            holder.MouseLeave += delegate { Preview.Leave(); };

            holder.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { Preview.Close(); OnClick((DockItem)holder.Tag); e.Handled = true; };
            holder.MouseUp += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle) { var d = (DockItem)holder.Tag; d.Launch(); Bounce(d); } };
            holder.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { Preview.Close(); ShowMenu((DockItem)holder.Tag, holder); e.Handled = true; };
            it.View = holder;
        }

        // ---------------- interaksi ----------------
        // Panel sistem yang menutup sendiri saat kehilangan fokus: Quick Settings, Start/Search, notifikasi.
        static readonly string[] Flyouts = { "ControlCenterWindow", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow" };
        static bool IsFlyout(IntPtr h) { return Array.IndexOf(Flyouts, N.ClassOf(h)) >= 0; }

        /// Dock tidak pernah mengambil fokus, jadi panel sistem tidak tertutup saat dock diklik, dan selama panel
        /// itu terbuka Windows menolak memindahkan fokus ke aplikasi lain. Tutup panelnya dengan Esc (panel itu
        /// yang sedang fokus, jadi Esc tidak sampai ke aplikasi lain), lalu lanjutkan setelah panel tertutup.
        void OnClick(DockItem it, bool flyoutClosed = false)
        {
            Shell.Debug("Klik " + it.Name + " fg=" + N.ClassOf(N.GetForegroundWindow()) + (flyoutClosed ? " (setelah panel ditutup)" : ""));
            if (!flyoutClosed && IsFlyout(N.GetForegroundWindow()))
            {
                N.PressKeys(N.VK_ESCAPE);
                int tries = 0;
                var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                wait.Tick += delegate
                {
                    if (IsFlyout(N.GetForegroundWindow()) && ++tries < 6) return; // animasi tutup panel
                    wait.Stop(); N.ForceForeground(hwnd); OnClick(it, true);
                };
                wait.Start();
                return;
            }
            if (it.Windows.Count == 0) { it.Launch(); Bounce(it); return; }
            IntPtr fg = N.GetForegroundWindow();
            int idx = it.Windows.IndexOf(fg);
            if (idx >= 0)
            {
                if (it.Windows.Count == 1) N.ShowWindowAsync(fg, N.SW_MINIMIZE);
                else Activate(it.Windows[it.Windows.Count - 1]); // putar ke jendela berikutnya
            }
            else Activate(it.Windows[0]);
        }

        static void Activate(IntPtr h)
        {
            if (N.IsIconic(h)) N.ShowWindowAsync(h, N.SW_RESTORE);
            if (!N.SetForegroundWindow(h) || N.GetForegroundWindow() != h) N.ForceForeground(h);
        }

        void Bounce(DockItem it)
        {
            if (it.Bounce == null) return;
            var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1100) };
            for (int i = 0; i < 2; i++)
            {
                a.KeyFrames.Add(new EasingDoubleKeyFrame(-16, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 500 + 220)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                a.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 500 + 450)), new BounceEase { Bounces = 1, Bounciness = 4, EasingMode = EasingMode.EaseOut }));
            }
            it.Bounce.BeginAnimation(TranslateTransform.YProperty, a);
        }

        static void EndTask(DockItem it, HashSet<uint> pids)
        {
            string exe = System.IO.Path.GetFileName(it.Exe ?? "");
            string msg = L.S("Paksa tutup " + it.Name + "?\n\nPekerjaan yang belum disimpan akan hilang.", "Force quit " + it.Name + "?\n\nUnsaved work will be lost.");
            if (new[] { "chrome.exe", "msedge.exe", "brave.exe", "vivaldi.exe", "opera.exe", "firefox.exe" }.Contains(exe.ToLowerInvariant())) msg += L.S("\nSemua jendela dan akun " + exe + " ikut tertutup.", "\nAll " + exe + " windows and profiles will close too.");
            if (!T.Ask(msg)) return;
            foreach (var pid in pids)
            {
                try { Process.GetProcessById((int)pid).Kill(); }
                catch (ArgumentException) { } // sudah tertutup sendiri
                catch (Exception ex)
                {
                    Shell.Log("End task " + exe + ": " + ex.Message);
                    T.Info(L.S(it.Name + " tidak bisa ditutup paksa (" + ex.Message + ").\nAplikasi yang berjalan sebagai administrator hanya bisa ditutup dari Task Manager.",
                            it.Name + " could not be force quit (" + ex.Message + ").\nApps running as administrator can only be closed from Task Manager."));
                }
            }
        }

        void ShowMenu(DockItem it, FrameworkElement target)
        {
            var m = T.Menu();
            var title = T.MI(it.Name, null); title.IsEnabled = false; title.FontWeight = FontWeights.SemiBold;
            m.Items.Add(title);
            m.Items.Add(new Separator());
            m.Items.Add(T.MI(L.S("Buka jendela baru", "New window"), delegate { it.Launch(); Bounce(it); }));
            if (it.Pinned) m.Items.Add(T.MI(L.S("Lepas dari Dock", "Remove from Dock"), delegate { Shell.Unpin(it); }));
            else m.Items.Add(T.MI(L.S("Sematkan di Dock", "Keep in Dock"), delegate { Shell.Pin(it); }));
            if (it.Windows.Count > 0)
            {
                m.Items.Add(new Separator());
                m.Items.Add(T.MI(it.Windows.Count > 1 ? L.S("Tutup semua jendela (", "Close all windows (") + it.Windows.Count + ")" : L.S("Tutup", "Close"), delegate
                {
                    foreach (var h in it.Windows.ToList()) N.PostMessage(h, N.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }));
                var pids = AppInfo.RealPids(it.Windows);
                if (pids.Count > 0)
                {
                    if (it.Windows.Any(N.IsHungAppWindow)) title.Header = it.Name + L.S("  (tidak merespons)", "  (not responding)");
                    m.Items.Add(T.MI(L.S("Paksa tutup (End task)", "Force quit (End task)"), delegate { EndTask(it, pids); }));
                }
            }
            m.PlacementTarget = target;
            m.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
            menuOpen = true;
            m.Closed += delegate { menuOpen = false; };
            m.IsOpen = true;
        }

        // ---------------- efek membesar ala macOS ----------------
        void OnMouseMove(object sender, MouseEventArgs e)
        {
            double x = (e.GetPosition(this).X - (ActualWidth - basePanelW * dockScale) / 2) / dockScale;
            int k = -1;
            double range = IconSz * 2.2;
            foreach (FrameworkElement c in panel.Children)
            {
                k++;
                var it = c.Tag as DockItem;
                if (it == null || it.Scale == null) continue;
                if (k >= baseCenters.Count) break;
                double center = baseCenters[k];
                double d = Math.Abs(x - center);
                double s = d >= range ? 1 : 1 + Magnify * (Math.Cos(d / range * Math.PI) + 1) / 2;
                it.Scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                it.Scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                it.Scale.ScaleX = s; it.Scale.ScaleY = s;
            }
        }

        void ResetMagnify()
        {
            foreach (FrameworkElement c in panel.Children)
            {
                var it = c.Tag as DockItem;
                if (it == null || it.Scale == null) continue;
                var a = new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new QuadraticEase() };
                it.Scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
                it.Scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
        }

        // ---------------- sembunyi otomatis (intellihide) ----------------
        void AutoHide()
        {
            if (hwnd == IntPtr.Zero) return;
            RECT wr; N.GetWindowRect(hwnd, out wr);
            int barTop = wr.Bottom - (int)Math.Round((BgH + BottomGap) * scale);
            Point bp = bg.TranslatePoint(new Point(0, 0), this);
            int barLeft = wr.Left + (int)Math.Round(bp.X * scale), barRight = barLeft + (int)Math.Round(bg.ActualWidth * scale);
            POINT p; N.GetCursorPos(out p);
            int screenH = N.GetSystemMetrics(1);

            bool atEdge = p.Y >= screenH - 3;
            bool overDock = p.Y >= barTop - (shown ? (int)(Headroom * scale) : 0) && p.X >= barLeft - 20 && p.X <= barRight + 20 && p.Y <= wr.Bottom && (shown || atEdge);
            bool overlap = false;

            if (Shell.TaskbarRevealed) overlap = true;
            else
            {
                IntPtr fg = N.GetForegroundWindow();
                if (fg != IntPtr.Zero && fg != hwnd && !N.IsIconic(fg))
                {
                    string cls = N.ClassOf(fg);
                    if (cls != "Progman" && cls != "WorkerW" && cls != "Shell_TrayWnd")
                    {
                        uint pid; N.GetWindowThreadProcessId(fg, out pid);
                        if (pid != (uint)Process.GetCurrentProcess().Id)
                        {
                            RECT r; N.GetWindowRect(fg, out r);
                            overlap = r.Bottom > barTop && r.Top < wr.Bottom && r.Right > barLeft && r.Left < barRight;
                        }
                    }
                }
            }

            bool want = !Shell.TaskbarRevealed && (atEdge || overDock || menuOpen || Preview.IsOpen || !overlap || !Config.DockAutoHide);
            // polling cepat hanya selama dock tampil di atas jendela (mis. baru dimunculkan dari tepi bawah)
            var iv = TimeSpan.FromMilliseconds(shown && overlap ? 200 : 1000);
            if (hideTimer.Interval != iv) hideTimer.Interval = iv;
            if (want)
            {
                wantHideSince = DateTime.MaxValue;
                if (!shown) Slide(true);
            }
            else
            {
                if (wantHideSince == DateTime.MaxValue) wantHideSince = DateTime.Now;
                if (shown && (DateTime.Now - wantHideSince).TotalMilliseconds > 450) Slide(false);
            }
        }

        void Slide(bool show)
        {
            shown = show;
            if (edge != null) edge.Arm(!show);
            double to = show ? 0 : BgH + BottomGap + 6;
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(show ? 200 : 260)) { EasingFunction = new CubicEase { EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn } };
            slide.BeginAnimation(TranslateTransform.YProperty, a);
            if (!show) ResetMagnify();
        }
    }

    /// Garis tak terlihat 2px di tepi bawah layar; aktif hanya saat dock tersembunyi.
    /// Menggantikan pemantauan posisi kursor terus-menerus.
    class EdgeTrigger : Window
    {
        public event Action Entered;
        public EdgeTrigger()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; Topmost = true; Title = "Senja Edge";
            Background = T.B(0x01000000); // hampir transparan tapi tetap menerima kursor
            Width = SystemParameters.PrimaryScreenWidth * 0.6; Height = 2;
            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
            Top = SystemParameters.PrimaryScreenHeight - Height;
            SourceInitialized += delegate { N.AddExStyle(new WindowInteropHelper(this).Handle, N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE); };
            MouseEnter += delegate { var a = Entered; if (a != null) a(); };
        }

        public void Arm(bool on)
        {
            if (on && !IsVisible) Show();
            else if (!on && IsVisible) Hide();
        }
    }
}
