using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Senja
{
    // ===================== AUDIO (Core Audio) =====================
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr pNotify);
    }

    class VolumeCallback : IAudioEndpointVolumeCallback
    {
        public Action Changed;
        public int OnNotify(IntPtr p) { var a = Changed; if (a != null) a(); return 0; }
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback cb);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback cb);
        [PreserveSig] int GetChannelCount(out int c);
        [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint ch, float level, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint ch, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    /// Kecerahan layar laptop lewat WMI (root\wmi). Dimuat hanya saat dipakai; layar eksternal tidak didukung.
    static class Brightness
    {
        static readonly object gate = new object();
        static int target = -1;
        static bool busy;

        /// -1 = tidak didukung
        public static int Get()
        {
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"))
                    foreach (System.Management.ManagementObject o in s.Get()) using (o) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch { }
            return -1;
        }

        static void Apply(int pct)
        {
            try
            {
                using (var c = new System.Management.ManagementClass(@"root\wmi", "WmiMonitorBrightnessMethods", null))
                    foreach (System.Management.ManagementObject o in c.GetInstances())
                        using (o) { o.InvokeMethod("WmiSetBrightness", new object[] { 0u, (byte)pct }); return; }
            }
            catch { }
        }

        /// WMI butuh puluhan ms per panggilan: dikerjakan di belakang, scroll cepat dirangkum ke nilai terakhir.
        public static void Set(int pct)
        {
            lock (gate) { target = Math.Max(0, Math.Min(100, pct)); if (busy) return; busy = true; }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                while (true)
                {
                    int t; lock (gate) t = target;
                    Apply(t);
                    lock (gate) if (t == target) { busy = false; return; }
                }
            });
        }
    }

    static class Audio
    {
        static IMMDeviceEnumerator en;
        static Guid ctx = Guid.Empty;

        static IAudioEndpointVolume Endpoint()
        {
            try
            {
                if (en == null) en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice dev;
                if (en.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return null;
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object o;
                int hr = dev.Activate(ref iid, 23, IntPtr.Zero, out o);
                Marshal.ReleaseComObject(dev);
                return hr == 0 ? (IAudioEndpointVolume)o : null;
            }
            catch { return null; }
        }

        /// -1 = tidak ada perangkat
        public static int Level(out bool muted)
        {
            muted = false;
            var ep = Endpoint(); if (ep == null) return -1;
            try { float v; ep.GetMasterVolumeLevelScalar(out v); ep.GetMute(out muted); return (int)Math.Round(v * 100); }
            finally { Marshal.ReleaseComObject(ep); }
        }

        public static void Change(float delta)
        {
            var ep = Endpoint(); if (ep == null) return;
            try
            {
                float v; ep.GetMasterVolumeLevelScalar(out v);
                v = Math.Max(0f, Math.Min(1f, v + delta));
                ep.SetMasterVolumeLevelScalar(v, ref ctx);
                if (v > 0) ep.SetMute(false, ref ctx);
            }
            finally { Marshal.ReleaseComObject(ep); }
        }

        static IAudioEndpointVolume watched;
        static VolumeCallback cb;

        /// Daftarkan notifikasi perubahan volume/mute (dipanggil ulang tiap menit untuk ganti perangkat).
        public static void Watch(Action changed)
        {
            try
            {
                if (watched != null && cb != null) { watched.UnregisterControlChangeNotify(cb); Marshal.ReleaseComObject(watched); watched = null; }
                watched = Endpoint();
                if (watched == null) return;
                cb = new VolumeCallback { Changed = changed };
                watched.RegisterControlChangeNotify(cb);
            }
            catch { }
        }

        public static void ToggleMute()
        {
            var ep = Endpoint(); if (ep == null) return;
            try { bool m; ep.GetMute(out m); ep.SetMute(!m, ref ctx); }
            finally { Marshal.ReleaseComObject(ep); }
        }
    }

    // ===================== STATISTIK SISTEM =====================
    static class Stats
    {
        static ulong lastIdle, lastTotal;

        public static int Cpu()
        {
            FILETIME64 idle, kernel, user;
            if (!N.GetSystemTimes(out idle, out kernel, out user)) return 0;
            ulong total = kernel.Value + user.Value; // kernel sudah termasuk idle
            ulong dIdle = idle.Value - lastIdle, dTotal = total - lastTotal;
            lastIdle = idle.Value; lastTotal = total;
            if (dTotal == 0) return 0;
            return (int)Math.Round(100.0 * (1.0 - (double)dIdle / dTotal));
        }

        public static int Ram()
        {
            var m = new MEMORYSTATUSEX(); m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            return N.GlobalMemoryStatusEx(ref m) ? (int)m.dwMemoryLoad : 0;
        }

        public static int Disk()
        {
            try { var d = new DriveInfo("C"); return (int)Math.Round(100.0 * (d.TotalSize - d.TotalFreeSpace) / d.TotalSize); }
            catch { return 0; }
        }

        /// -1 = tidak ada baterai
        public static int Battery(out bool charging)
        {
            SYSTEM_POWER_STATUS s; charging = false;
            if (!N.GetSystemPowerStatus(out s)) return -1;
            charging = s.ACLineStatus == 1;
            if ((s.BatteryFlag & 128) != 0 || s.BatteryLifePercent == 255) return -1;
            return s.BatteryLifePercent;
        }

        /// 2 = Wi-Fi, 1 = kabel, 0 = putus
        public static int Network()
        {
            try
            {
                var up = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up).ToList();
                if (up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)) return 2;
                if (up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet && !n.Description.ToLower().Contains("virtual") && !n.Description.ToLower().Contains("hyper-v"))) return 1;
                return 0;
            }
            catch { return 0; }
        }
    }

    // ===================== BAHASA =====================
    /// Teks antarmuka dua bahasa. "auto": Indonesia bila bahasa tampilan Windows "id" atau lokasi Windows Indonesia
    /// (banyak pengguna di Indonesia memakai Windows berbahasa English), selain itu English.
    static class L
    {
        [DllImport("kernel32.dll")] static extern int GetUserGeoID(int geoClass);
        const int GEOCLASS_NATION = 16, GEO_INDONESIA = 111;
        static readonly bool WindowsId = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "id" || GetUserGeoID(GEOCLASS_NATION) == GEO_INDONESIA;
        public static bool En { get { return Config.Lang == "en" || (Config.Lang == "auto" && !WindowsId); } }
        public static string S(string id, string en) { return En ? en : id; }
        static readonly CultureInfo IdC = new CultureInfo("id-ID"), EnC = new CultureInfo("en-US");
        public static CultureInfo Culture { get { return En ? EnC : IdC; } }
    }

    // ===================== TEMA =====================
    static class T
    {
        public static readonly FontFamily UI = new FontFamily("Segoe UI");
        public static readonly FontFamily UIVar = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public static SolidColorBrush B(uint argb)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            b.Freeze(); return b;
        }

        public static readonly Brush TextMain = B(0xF5FFFFFF);
        public static readonly Brush TextDim = B(0x9EFFFFFF);
        public static readonly Brush CardFill = B(0x1EFFFFFF);
        public static readonly Brush CardStroke = B(0x33FFFFFF);
        public static readonly Brush Track = B(0x26FFFFFF);
        public static readonly Brush HoverFill = B(0x24FFFFFF);
        public static readonly Brush Pink = B(0xFFFFAAD7);
        public static readonly Brush MenuBg = B(0xFF0D0F2A);
        public static readonly Brush DockFill = B(0xB81A1736);
        public static readonly Brush TipBg = B(0xFC17142F);

        static Brush accent;
        public static Brush Accent
        {
            get
            {
                if (accent == null)
                {
                    var g = new LinearGradientBrush(Color.FromRgb(138, 108, 255), Color.FromRgb(255, 140, 200), 0);
                    g.Freeze(); accent = g;
                }
                return accent;
            }
        }

        public static TextBlock Text(string s, double size, FontWeight w, Brush fg)
        {
            return new TextBlock { Text = s, FontSize = size, FontWeight = w, Foreground = fg, FontFamily = UI, VerticalAlignment = VerticalAlignment.Center };
        }

        public static TextBlock Glyph(string ch, double size, Brush fg)
        {
            return new TextBlock { Text = ch, FontSize = size, Foreground = fg, FontFamily = Icons, VerticalAlignment = VerticalAlignment.Center };
        }

        public static ToolTip Tip(string text)
        {
            return new ToolTip
            {
                Content = text, Background = TipBg, Foreground = TextMain, BorderBrush = CardStroke, BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 4, 10, 5), FontFamily = UI, FontSize = 12, HasDropShadow = false,
                ShowsToolTipOnKeyboardFocus = false // .NET 4.8 memunculkan tooltip saat fokus keyboard, mis. "Start" di dock setelah Win+D
            };
        }

        /// Tombol datar dengan hover lembut (untuk menu bar).
        /// Dialog dari dock dan menu bar (jendela yang tidak pernah mengambil fokus) harus dipaksa tampil di depan:
        /// tanpa itu ia muncul di belakang jendela lain, dan karena taskbar tersembunyi pengguna tidak tahu ada pertanyaan.
        /// MessageBox WPF tidak punya MB_TOPMOST / MB_SETFOREGROUND, jadi dipanggil langsung.
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
        const uint MB_YESNO = 0x4, MB_ICONWARNING = 0x30, MB_ICONINFORMATION = 0x40, MB_DEFBUTTON2 = 0x100, MB_SETFOREGROUND = 0x10000, MB_TOPMOST = 0x40000;

        /// Ya/Tidak, default Tidak.
        public static bool Ask(string text)
        {
            return MessageBoxW(IntPtr.Zero, text, "Senja Shell", MB_YESNO | MB_ICONWARNING | MB_DEFBUTTON2 | MB_SETFOREGROUND | MB_TOPMOST) == 6; // IDYES
        }

        public static void Info(string text)
        {
            MessageBoxW(IntPtr.Zero, text, "Senja Shell", MB_ICONINFORMATION | MB_SETFOREGROUND | MB_TOPMOST);
        }

        /// Klik hanya bila tombol mouse ditekan DAN dilepas di elemen yang sama, seperti tombol Windows:
        /// melepas mouse di atas tombol setelah menyeret dari tempat lain tidak ikut menjalankannya.
        public static void OnClick(FrameworkElement el, Action click)
        {
            el.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { el.CaptureMouse(); e.Handled = true; };
            el.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!el.IsMouseCaptured) return;
                el.ReleaseMouseCapture();
                e.Handled = true;
                var p = e.GetPosition(el);
                if (p.X >= 0 && p.Y >= 0 && p.X < el.ActualWidth && p.Y < el.ActualHeight) click();
            };
        }

        public static Border Item(UIElement content, Action click, string tip)
        {
            var b = new Border { Child = content, Padding = new Thickness(8, 0, 8, 0), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Margin = new Thickness(1, 3, 1, 3) };
            b.MouseEnter += delegate { b.Background = HoverFill; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            if (click != null) OnClick(b, click);
            if (tip != null) { b.ToolTip = Tip(tip); ToolTipService.SetPlacement(b, System.Windows.Controls.Primitives.PlacementMode.Bottom); }
            return b;
        }

        static ResourceDictionary menuStyles;

        /// Menu klik kanan bertema Senja: gelap, sudut membulat, sorotan lembut (bukan menu putih bawaan Windows).
        public static ContextMenu Menu()
        {
            if (menuStyles == null) menuStyles = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(MenuXaml);
            var m = new ContextMenu { FontFamily = UI, FontSize = 13, HasDropShadow = false };
            m.Resources.MergedDictionaries.Add(menuStyles);
            m.Style = (Style)menuStyles["SenjaMenu"];
            return m;
        }

        /// Menu edit bertema untuk kotak teks, menggantikan menu Cut/Copy/Paste bawaan WPF.
        public static ContextMenu EditMenu(TextBox tb)
        {
            var m = Menu();
            foreach (var c in new[] { Tuple.Create(L.S("Potong", "Cut"), (ICommand)ApplicationCommands.Cut), Tuple.Create(L.S("Salin", "Copy"), (ICommand)ApplicationCommands.Copy),
                                      Tuple.Create(L.S("Tempel", "Paste"), (ICommand)ApplicationCommands.Paste), Tuple.Create(L.S("Pilih semua", "Select all"), (ICommand)ApplicationCommands.SelectAll) })
                m.Items.Add(new MenuItem { Header = c.Item1, Command = c.Item2, CommandTarget = tb });
            return m;
        }

        public const string MenuXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='SenjaMenu' TargetType='ContextMenu'>
    <Setter Property='Foreground' Value='#F5FFFFFF'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ContextMenu'>
          <Border Background='#F61A1736' BorderBrush='#38FFFFFF' BorderThickness='1' CornerRadius='12' Padding='5' MinWidth='200' Margin='0,0,0,6'>
            <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='MenuItem'>
    <Setter Property='Foreground' Value='#F5FFFFFF'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='MenuItem'>
          <Border x:Name='B' Background='Transparent' CornerRadius='7' Padding='12,7,16,8'>
            <ContentPresenter ContentSource='Header' RecognizesAccessKey='True'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='B' Property='Background' Value='#2EFFFFFF'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Foreground' Value='#99FFFFFF'/><Setter Property='Cursor' Value='Arrow'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Separator'>
          <Border Height='1' Background='#24FFFFFF' Margin='8,4'/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";

        public static MenuItem MI(string header, Action click)
        {
            var m = new MenuItem { Header = header };
            if (click != null) m.Click += delegate { click(); };
            return m;
        }
    }
}
