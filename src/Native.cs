using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Senja
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA
    {
        public int cbSize; public IntPtr hWnd; public int uCallbackMessage; public int uEdge; public RECT rc; public IntPtr lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus; public byte BatteryFlag; public byte BatteryLifePercent; public byte SystemStatusFlag;
        public int BatteryLifeTime; public int BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MEMORYSTATUSEX
    {
        public uint dwLength; public uint dwMemoryLoad; public ulong ullTotalPhys; public ulong ullAvailPhys;
        public ulong ullTotalPageFile; public ulong ullAvailPageFile; public ulong ullTotalVirtual; public ulong ullAvailVirtual; public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FILETIME64
    {
        public uint Low; public uint High;
        public ulong Value { get { return ((ulong)High << 32) | Low; } }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE { public int cx, cy; }

    [StructLayout(LayoutKind.Sequential)]
    public struct DWM_THUMBNAIL_PROPERTIES
    {
        public int dwFlags; public RECT rcDestination; public RECT rcSource; public byte opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
        [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAP
    {
        public int bmType; public int bmWidth; public int bmHeight; public int bmWidthBytes;
        public ushort bmPlanes; public ushort bmBitsPixel; public IntPtr bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER
    {
        public uint biSize; public int biWidth; public int biHeight; public ushort biPlanes; public ushort biBitCount;
        public uint biCompression; public uint biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter;
        public uint biClrUsed; public uint biClrImportant;
        public uint pad0, pad1, pad2, pad3; // ruang cadangan untuk color masks
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROPERTYKEY
    {
        public Guid fmtid; public int pid;
        public PROPERTYKEY(Guid g, int p) { fmtid = g; pid = p; }
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    public struct PROPVARIANT
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr p;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint c);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItem
    {
        [PreserveSig] int BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int GetParent(out IShellItem ppsi);
        [PreserveSig] int GetDisplayName(uint sigdnName, out IntPtr ppszName);
        [PreserveSig] int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        [PreserveSig] int Compare(IShellItem psi, uint hint, out int piOrder);
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm);
    }

    public static class N
    {
        // ---- konstanta ----
        public const int ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3;
        public const int ABN_POSCHANGED = 1, ABN_FULLSCREENAPP = 2;
        public const int ABE_TOP = 1;
        public const int SW_HIDE = 0, SW_SHOW = 5, SW_MINIMIZE = 6, SW_RESTORE = 9;
        public const int GWL_EXSTYLE = -20;
        public const long WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000;
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_BOTTOM = new IntPtr(1);
        public const uint GW_OWNER = 4;
        public const uint WM_CLOSE = 0x10;
        public const byte VK_LWIN = 0x5B, VK_A = 0x41, VK_N = 0x4E, VK_ESCAPE = 0x1B;
        public const uint EVENT_SYSTEM_FOREGROUND = 3, WINEVENT_OUTOFCONTEXT = 0;

        // ---- user32 ----
        [DllImport("shell32.dll")] public static extern uint SHAppBarMessage(int msg, ref APPBARDATA data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int idx, IntPtr v);
        public delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint attach, uint to, bool on);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);
        [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE size);

        // ---- kernel32 ----
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out FILETIME64 idle, out FILETIME64 kernel, out FILETIME64 user);
        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("psapi.dll")] public static extern bool EmptyWorkingSet(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);

        // ---- shell / gdi ----
        [DllImport("shell32.dll")] public static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
        [DllImport("ole32.dll")] public static extern int PropVariantClear(ref PROPVARIANT pv);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);
        [DllImport("ole32.dll")] public static extern void CoTaskMemFree(IntPtr p);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] public static extern int GetObject(IntPtr h, int size, out BITMAP bm);
        [DllImport("gdi32.dll")] public static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER bi, uint usage);

        // ================= helper =================
        public static void AddExStyle(IntPtr h, long add)
        {
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(ex | add));
        }

        public static string ClassOf(IntPtr h)
        {
            var sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString();
        }

        public static string TitleOf(IntPtr h)
        {
            int len = GetWindowTextLength(h); if (len <= 0) return "";
            var sb = new StringBuilder(len + 1); GetWindowText(h, sb, len + 1); return sb.ToString();
        }

        static readonly Dictionary<uint, string> pidPath = new Dictionary<uint, string>();
        public static string ProcessPath(uint pid)
        {
            string s;
            if (pidPath.TryGetValue(pid, out s)) return s;
            s = ProcessPathFresh(pid);
            if (pidPath.Count > 500) pidPath.Clear();
            pidPath[pid] = s;
            return s;
        }

        /// Tanpa cache: dipakai saat keputusan berbahaya (End task), karena Windows memakai ulang nomor PID.
        public static string ProcessPathFresh(uint pid)
        {
            string s = "";
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h != IntPtr.Zero)
            {
                var sb = new StringBuilder(1024); int size = 1024;
                if (QueryFullProcessImageName(h, 0, sb, ref size)) s = sb.ToString();
                CloseHandle(h);
            }
            return s;
        }

        /// Buang PID yang sudah tidak punya jendela; PID itu bisa dipakai ulang oleh proses lain.
        public static void KeepPids(HashSet<uint> live)
        {
            foreach (var pid in pidPath.Keys.Where(p => !live.Contains(p)).ToList()) pidPath.Remove(pid);
        }

        public static bool IsCloaked(IntPtr h)
        {
            int v; return DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0;
        }

        static Guid IID_IPropertyStore = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
        static PROPERTYKEY PKEY_AUMID = new PROPERTYKEY(new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);
        /// [AUMID, RelaunchCommand, RelaunchDisplayName, RelaunchIcon] dari property store jendela.
        public static string[] WindowProps(IntPtr h)
        {
            var r = new string[4];
            IPropertyStore store = null;
            try
            {
                if (SHGetPropertyStoreForWindow(h, ref IID_IPropertyStore, out store) != 0 || store == null) return r;
                int[] pids = { 5, 2, 4, 3 };
                for (int i = 0; i < 4; i++)
                {
                    var key = new PROPERTYKEY(PKEY_AUMID.fmtid, pids[i]);
                    PROPVARIANT pv;
                    if (store.GetValue(ref key, out pv) != 0) continue;
                    if (pv.vt == 31 && pv.p != IntPtr.Zero) r[i] = Marshal.PtrToStringUni(pv.p);
                    PropVariantClear(ref pv);
                    if (r[i] == "") r[i] = null;
                }
            }
            catch { }
            finally { if (store != null) Marshal.ReleaseComObject(store); }
            return r;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr pbc, int flags, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

        /// AppID (AUMID) yang tersimpan di file shortcut .lnk, atau null.
        public static string FileAumid(string path)
        {
            IPropertyStore store = null;
            try
            {
                if (SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0, ref IID_IPropertyStore, out store) != 0 || store == null) return null;
                PROPVARIANT pv;
                if (store.GetValue(ref PKEY_AUMID, out pv) != 0) return null;
                string s = pv.vt == 31 && pv.p != IntPtr.Zero ? Marshal.PtrToStringUni(pv.p) : null;
                PropVariantClear(ref pv);
                return string.IsNullOrEmpty(s) ? null : s;
            }
            catch { return null; }
            finally { if (store != null) Marshal.ReleaseComObject(store); }
        }

        /// SetForegroundWindow ditolak Windows bila proses ini bukan penerima input terakhir. Menumpang antrean
        /// input jendela depan sebentar membuatnya diizinkan. Dilewati bila jendela depan hang, agar tidak ikut macet.
        public static void ForceForeground(IntPtr h)
        {
            IntPtr fg = GetForegroundWindow();
            uint pid, other = fg == IntPtr.Zero || IsHungAppWindow(fg) ? 0 : GetWindowThreadProcessId(fg, out pid), me = GetCurrentThreadId();
            bool attached = other != 0 && other != me && AttachThreadInput(me, other, true);
            SetForegroundWindow(h);
            if (attached) AttachThreadInput(me, other, false);
        }

        public static void PressKeys(params byte[] keys)
        {
            foreach (var k in keys) keybd_event(k, 0, 0, UIntPtr.Zero);
            for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, 2, UIntPtr.Zero);
        }

        static Guid IID_IShellItem = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");

        public static string ShellDisplayName(string parsingName)
        {
            IShellItem item = null;
            try
            {
                if (SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref IID_IShellItem, out item) != 0 || item == null) return null;
                IntPtr p;
                if (item.GetDisplayName(0, out p) != 0) return null;
                string s = Marshal.PtrToStringUni(p); CoTaskMemFree(p);
                return s;
            }
            catch { return null; }
            finally { if (item != null) Marshal.ReleaseComObject(item); }
        }

        /// Bingkai Windows: garis tepi tipis semi-transparan dengan bagian 2 px di dalamnya kosong, di keempat sisi.
        public static bool IsBoxed(byte[] bgra, int w, int h)
        {
            if (w < 8 || h < 8) return false;
            int mx = w / 2, my = h / 2;
            int[,] edge = { { 0, my, 2, my }, { w - 1, my, w - 3, my }, { mx, 0, mx, 2 }, { mx, h - 1, mx, h - 3 } };
            for (int i = 0; i < 4; i++)
            {
                byte outer = bgra[(edge[i, 1] * w + edge[i, 0]) * 4 + 3], inner = bgra[(edge[i, 3] * w + edge[i, 2]) * 4 + 3];
                if (outer == 0 || outer > 160 || inner != 0) return false;
            }
            return true;
        }

        /// Mengambil ikon aplikasi (exe atau shell:AppsFolder\AUMID) dengan alpha utuh.
        public static BitmapSource ShellIcon(string parsingName, int px)
        {
            IShellItem item = null;
            IntPtr hbmp = IntPtr.Zero;
            try
            {
                if (SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref IID_IShellItem, out item) != 0 || item == null) return null;
                var fac = (IShellItemImageFactory)item;
                SIZE sz; sz.cx = px; sz.cy = px;
                if (fac.GetImage(sz, 0x4, out hbmp) != 0 || hbmp == IntPtr.Zero) return null;
                BITMAP bm;
                GetObject(hbmp, Marshal.SizeOf(typeof(BITMAP)), out bm);
                int w = bm.bmWidth, hgt = bm.bmHeight;
                if (w <= 0 || hgt <= 0) return null;
                var bi = new BITMAPINFOHEADER();
                bi.biSize = 40; bi.biWidth = w; bi.biHeight = -hgt; bi.biPlanes = 1; bi.biBitCount = 32; bi.biCompression = 0;
                var bits = new byte[w * hgt * 4];
                IntPtr dc = GetDC(IntPtr.Zero);
                GetDIBits(dc, hbmp, 0, (uint)hgt, bits, ref bi, 0);
                ReleaseDC(IntPtr.Zero, dc);
                bool anyAlpha = false;
                for (int i = 3; i < bits.Length; i += 4) if (bits[i] != 0) { anyAlpha = true; break; }
                if (!anyAlpha) for (int i = 3; i < bits.Length; i += 4) bits[i] = 255;
                // exe yang hanya punya ikon kecil (mis. Laragon) dibingkai kotak oleh Windows bila diminta besar: ambil ukuran kecil saja
                if (px > 48 && IsBoxed(bits, w, hgt)) return ShellIcon(parsingName, 48);
                var src = BitmapSource.Create(w, hgt, 96, 96, PixelFormats.Pbgra32, null, bits, w * 4);
                src.Freeze();
                return src;
            }
            catch { return null; }
            finally
            {
                if (hbmp != IntPtr.Zero) DeleteObject(hbmp);
                if (item != null) Marshal.ReleaseComObject(item);
            }
        }
    }
}
