using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace Senja
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--self-test") { Environment.Exit(SelfTest.Run()); }
            if (args.Length == 1 && args[0] == "--restore-taskbar") { Shell.StopAndRestoreTaskbar(); return; }
            if (args.Length == 1 && args[0] == "--settings")
            {
                bool first;
                using (new Mutex(true, "Local\\SenjaShellSettings", out first))
                {
                    Config.Load();
                    if (!first)
                    {
                        // sudah terbuka (mungkin diminimize atau tertutup jendela lain): bawa ke depan
                        IntPtr h = N.FindWindow(null, SettingsWindow.WindowTitle);
                        if (h != IntPtr.Zero) { if (N.IsIconic(h)) N.ShowWindow(h, N.SW_RESTORE); N.SetForegroundWindow(h); }
                        return;
                    }
                    Directory.CreateDirectory(Shell.Dir);
                    try { new Application().Run(new SettingsWindow()); }
                    catch (Exception ex) { Shell.Log("Pengaturan crash: " + ex); }
                }
                return;
            }
            if (args.Length == 2 && args[0] == "--default-pins") { File.WriteAllText(args[1], Shell.DefaultPins()); return; }

            bool created;
            var mutex = new Mutex(true, "Local\\SenjaShell", out created);
            if (!created)
            {
                try { if (!mutex.WaitOne(6000)) return; } catch (AbandonedMutexException) { }
            }

            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Shell.Log("CRASH: " + e.ExceptionObject);
                Shell.RestoreTaskbar();
            };
            AppDomain.CurrentDomain.ProcessExit += delegate { Shell.RestoreTaskbar(); };

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                Shell.Log("Error: " + e.Exception);
                e.Handled = true; // jangan sampai seluruh shell mati karena satu error kecil
            };
            app.Startup += delegate { Shell.Start(); };
            try { app.Run(); }
            finally { Shell.RestoreTaskbar(); mutex.ReleaseMutex(); }
        }
    }

    static class Shell
    {
        public static readonly string Version = typeof(Shell).Assembly.GetName().Version.ToString(3);
        public static readonly string ExePath = Process.GetCurrentProcess().MainModule.FileName; // dicatat saat mulai: tetap path asli walau exe diganti saat update
        public static readonly string Dir =Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SenjaShell");
        public static string PinsFile { get { return Path.Combine(Dir, "pins.txt"); } }

        public static List<DockItem> Pins = new List<DockItem>();
        public static MenuBar Bar;
        public static DockWindow Dock;
        public static Dashboard Dash;

        static DispatcherTimer taskbarTimer;
        static DateTime revealUntil = DateTime.MinValue;
        static FileSystemWatcher pinsWatcher, settingsWatcher;
        public static bool TaskbarRevealed { get { return DateTime.Now < revealUntil; } }

        public static void Start()
        {
            Directory.CreateDirectory(Dir);
            Config.Load();
            Log("Senja Shell mulai");
            try { File.Delete(ExePath + ".old"); } catch { } // sisa update; gagal bila jendela Pengaturan lama masih terbuka, dicoba lagi lain kali
            LoadPins();

            WinEvents.Start();

            Bar = new MenuBar();
            Bar.Show();

            if (Config.Dashboard)
            {
                Dash = new Dashboard();
                Dash.PlaceTopLeft(MenuBar.BarH);
                Dash.Show();
            }

            Dock = new DockWindow();
            Dock.Show();

            HideTaskbar();
            Autostart.EnsureStartMenu();
            WinEvents.WindowsChanged +=delegate { if (!TaskbarRevealed) HideTaskbar(); };
            WinEvents.ForegroundChanged += delegate { if (!TaskbarRevealed) HideTaskbar(); };
            taskbarTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            taskbarTimer.Tick += delegate { if (!TaskbarRevealed) HideTaskbar(); };
            taskbarTimer.Start();

            // lepas memori awal WPF yang tidak terpakai lagi
            var trim = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            trim.Tick += delegate { trim.Stop(); GC.Collect(); GC.WaitForPendingFinalizers(); N.EmptyWorkingSet(Process.GetCurrentProcess().Handle); };
            trim.Start();

            // Posisi dock/dashboard dihitung dari ukuran layar saat mulai; restart lebih andal daripada menghitung ulang semuanya.
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate
            {
                Application.Current.Dispatcher.BeginInvoke(new Action(delegate { Log("Pengaturan layar berubah, restart"); Restart(); }));
            };

            try
            {
                pinsWatcher = new FileSystemWatcher(Dir, "pins.txt") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
                pinsWatcher.Changed += delegate { Application.Current.Dispatcher.BeginInvoke(new Action(ScheduleReloadPins)); };
                settingsWatcher = new FileSystemWatcher(Dir, "settings.txt") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
                settingsWatcher.Changed += delegate { Application.Current.Dispatcher.BeginInvoke(new Action(Restart)); };
                settingsWatcher.EnableRaisingEvents = true;
                pinsWatcher.EnableRaisingEvents = true;
            }
            catch { }
        }

        // ---------------- taskbar ----------------
        static IEnumerable<IntPtr> TaskbarWindows()
        {
            var main = N.FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero) yield return main;
            IntPtr h = IntPtr.Zero;
            while ((h = N.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) yield return h;
        }

        static void HideTaskbar()
        {
            foreach (var h in TaskbarWindows()) if (N.IsWindowVisible(h)) N.ShowWindow(h, N.SW_HIDE);
        }

        public static void RestoreTaskbar()
        {
            try { foreach (var h in TaskbarWindows()) N.ShowWindow(h, N.SW_SHOW); } catch { }
        }

        /// Tampilkan taskbar asli 10 detik (untuk ikon tray aplikasi background).
        public static void RevealTaskbar()
        {
            revealUntil = DateTime.Now.AddSeconds(10);
            var main = N.FindWindow("Shell_TrayWnd", null);
            if (main == IntPtr.Zero) return;
            N.ShowWindow(main, N.SW_SHOW);
            N.SetForegroundWindow(main);
        }

        // ---------------- pin ----------------
        const string PinsHeader =
            "# Daftar aplikasi di Dock Senja.  Format:  Nama | Target | Argumen (opsional)\r\n" +
            "# Target bisa path .exe atau shell:AppsFolder\\<AppID>  (lihat AppID dengan PowerShell: Get-StartApps)\r\n" +
            "# Simpan file ini, dock langsung ter-update.\r\n";

        /// Isi awal dock: File Explorer, aplikasi yang disematkan di taskbar Windows, lalu Settings.
        public static string DefaultPins()
        {
            var lines = new List<string> { "File Explorer | shell:AppsFolder\\Microsoft.Windows.Explorer" };
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if (Directory.Exists(dir))
            {
                var wshType = Type.GetTypeFromProgID("WScript.Shell");
                object wsh = Activator.CreateInstance(wshType);
                foreach (var lnk in Directory.GetFiles(dir, "*.lnk"))
                {
                    try
                    {
                        object sc = wshType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, wsh, new object[] { lnk });
                        string target = (string)sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null);
                        string args = (string)sc.GetType().InvokeMember("Arguments", System.Reflection.BindingFlags.GetProperty, null, sc, null);
                        string name = Path.GetFileNameWithoutExtension(lnk);
                        if (string.IsNullOrEmpty(target))
                        {
                            // aplikasi Store tidak punya path exe, hanya AppID
                            string aumid = N.FileAumid(lnk);
                            if (aumid != null) lines.Add(name + " | shell:AppsFolder\\" + aumid);
                        }
                        else if (!target.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase))
                            lines.Add(name + " | " + target + (string.IsNullOrEmpty(args) ? "" : " | " + args));
                    }
                    catch (Exception ex) { Log("Pin taskbar " + lnk + ": " + ex.Message); }
                }
            }
            lines.Add("Settings | shell:AppsFolder\\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel");
            return PinsHeader + string.Join("\r\n", lines.Distinct()) + "\r\n";
        }

        public static void LoadPins()
        {
            if (!File.Exists(PinsFile)) File.WriteAllText(PinsFile, DefaultPins());
            var list = new List<DockItem>();
            string[] lines;
            try { lines = File.ReadAllLines(PinsFile); } catch { return; }
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var pin = ParsePinLine(line);
                if (pin != null && !list.Any(p => p.Key == pin.Key)) list.Add(pin); // baris ganda merusak penyusunan dock
            }
            Pins = list;
        }

        /// Satu baris pins.txt: "Nama | Target | Argumen". '|' di nama diganti '/' agar baris tidak terbelah.
        public static string PinLine(string name, string target, string args)
        {
            return name.Replace('|', '/') + " | " + target + (args != null ? " | " + args : "");
        }

        public static DockItem ParsePinLine(string line)
        {
            var parts = line.Split(new[] { '|' }, 3); // argumen boleh berisi '|'
            if (parts.Length < 2 || parts[0].Trim().Length == 0 || parts[1].Trim().Length == 0) return null;
            return DockItem.FromTarget(parts[0].Trim(), parts[1].Trim(), parts.Length > 2 ? parts[2].Trim() : null, true);
        }

        static DispatcherTimer pinsTimer;

        /// pins.txt berubah: tunggu penulisan selesai (timer, tidak memblokir tampilan), lalu muat ulang.
        static void ScheduleReloadPins()
        {
            if (pinsTimer == null)
            {
                pinsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                pinsTimer.Tick += delegate { pinsTimer.Stop(); ReloadPins(); };
            }
            pinsTimer.Stop(); pinsTimer.Start();
        }

        static void ReloadPins()
        {
            try
            {
                LoadPins();
                if (Dock != null) Dock.Refresh();
            }
            catch (Exception ex) { Log("Reload pins: " + ex.Message); }
        }

        public static void SavePins()
        {
            File.WriteAllText(PinsFile, PinsHeader +string.Join("\r\n", Pins.Select(p => PinLine(p.Name, p.Target, p.Args))) + "\r\n");
        }

        public static void Pin(DockItem it)
        {
            if (Pins.Any(p => p.Key == it.Key)) return;
            var pin = DockItem.FromTarget(it.Name, it.Target, it.Args, true);
            if (pin.IconPath == null) pin.IconPath = it.IconPath;
            Pins.Add(pin);
            SavePins();
        }

        public static void Unpin(DockItem it)
        {
            Pins.RemoveAll(p => p.Key == it.Key);
            SavePins();
        }

        // ---------------- keluar / restart ----------------
        public static void Exit()
        {
            Log("Keluar");
            WinEvents.Stop();
            if (Bar != null) Bar.Unregister();
            RestoreTaskbar();
            Application.Current.Shutdown();
        }

        /// Menu Senja Shell: dari klik kanan logo di menu bar dan tombol Start di dock.
        public static System.Windows.Controls.ContextMenu AppMenu()
        {
            var m = T.Menu();
            var about = T.MI("Senja Shell " + Version, null); about.IsEnabled = false;
            m.Items.Add(about);
            m.Items.Add(new System.Windows.Controls.Separator());
            m.Items.Add(T.MI(SettingsWindow.WindowTitle, delegate { Process.Start(Process.GetCurrentProcess().MainModule.FileName, "--settings"); }));
            m.Items.Add(T.MI("Start menu", delegate { N.PressKeys(N.VK_LWIN); }));
            m.Items.Add(new System.Windows.Controls.Separator());
            m.Items.Add(T.MI(L.S("Muat ulang Senja Shell", "Reload Senja Shell"), Restart));
            m.Items.Add(T.MI(L.S("Keluar (kembalikan taskbar Windows)", "Quit (restore Windows taskbar)"), Exit));
            return m;
        }

        /// Matikan Senja Shell lain lalu nyalakan ulang Explorer agar taskbar dan ruang layar pulih.
        /// Dipakai Pulihkan Taskbar (--restore-taskbar) dan Uninstall.
        public static void StopAndRestoreTaskbar()
        {
            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName("SenjaShell").Where(p => p.Id != me)) try { p.Kill(); p.WaitForExit(3000); } catch { }
            foreach (var p in Process.GetProcessesByName("explorer")) try { p.Kill(); p.WaitForExit(3000); } catch { }
            Thread.Sleep(1500); // Windows biasanya menyalakan ulang Explorer sendiri
            if (Process.GetProcessesByName("explorer").Length == 0) Process.Start("explorer.exe");
        }

        static bool restarting;

        public static void Restart()
        {
            if (restarting) return; // watcher file sering memicu dua kali per simpan
            restarting = true;
            Process.Start(ExePath);
            Exit();
        }

        static bool? dbg;
        /// Log diagnostik, aktif hanya bila file %APPDATA%\SenjaShell\debug ada.
        public static void Debug(string msg)
        {
            if (dbg == null) dbg = File.Exists(Path.Combine(Dir, "debug"));
            if (dbg.Value) Log("[debug] " + msg);
        }

        public static void Log(string msg)
        {
            try
            {
                var f = Path.Combine(Dir, "log.txt");
                if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + "\r\n");
            }
            catch { }
        }
    }
}
