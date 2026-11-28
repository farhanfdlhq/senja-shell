using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace Senja
{
    /// Pusat notifikasi dari Windows. Menggantikan polling: dock & menu bar hanya
    /// bekerja ketika memang ada jendela yang dibuat/ditutup/berpindah fokus.
    static class WinEvents
    {
        public static event Action WindowsChanged;     // jendela muncul/hilang/minimize (di-debounce)
        public static event Action ForegroundChanged;  // fokus pindah
        public static event Action LayoutChanged;      // jendela selesai dipindah/di-resize/minimize

        static N.WinEventProc proc;
        static readonly List<IntPtr> hooks = new List<IntPtr>();
        static DispatcherTimer debounce;
        public static HashSet<IntPtr> KnownTopLevel = new HashSet<IntPtr>();

        const uint EV_FOREGROUND = 0x0003, EV_MOVESIZEEND = 0x000B, EV_MINSTART = 0x0016, EV_MINEND = 0x0017;
        const uint EV_CREATE = 0x8000, EV_DESTROY = 0x8001, EV_SHOW = 0x8002, EV_HIDE = 0x8003;
        const uint EV_CLOAKED = 0x8017, EV_UNCLOAKED = 0x8018;

        public static void Start()
        {
            proc = OnEvent;
            Hook(EV_FOREGROUND, EV_FOREGROUND);
            Hook(EV_MOVESIZEEND, EV_MOVESIZEEND);
            Hook(EV_MINSTART, EV_MINEND);
            Hook(EV_CREATE, EV_HIDE);
            Hook(EV_CLOAKED, EV_UNCLOAKED);

            debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
            debounce.Tick += delegate { debounce.Stop(); Raise(WindowsChanged); };
        }

        public static void Stop()
        {
            foreach (var h in hooks) N.UnhookWinEvent(h);
            hooks.Clear();
        }

        static void Hook(uint min, uint max)
        {
            var h = N.SetWinEventHook(min, max, IntPtr.Zero, proc, 0, 0, N.WINEVENT_OUTOFCONTEXT | 0x2 /*SKIPOWNPROCESS*/);
            if (h != IntPtr.Zero) hooks.Add(h);
        }

        static void Raise(Action a) { if (a != null) try { a(); } catch (Exception ex) { Shell.Log("Event: " + ex.Message); } }

        static void Kick() { debounce.Stop(); debounce.Start(); }

        static void OnEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (ev == EV_FOREGROUND) { Raise(ForegroundChanged); Kick(); return; }
            if (ev == EV_MOVESIZEEND) { Raise(LayoutChanged); return; }
            if (ev == EV_MINSTART || ev == EV_MINEND) { Raise(LayoutChanged); Kick(); return; }

            // create/destroy/show/hide/cloak: hanya jendela tingkat atas (abaikan tombol, caret, tooltip, dll.)
            if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
            if (ev == EV_DESTROY || ev == EV_HIDE || ev == EV_CLOAKED)
            {
                if (KnownTopLevel.Contains(hwnd)) Kick();
                return;
            }
            if (N.GetAncestor(hwnd, 2 /*GA_ROOT*/) != hwnd) return;
            if (N.GetWindow(hwnd, N.GW_OWNER) != IntPtr.Zero) return;
            Kick();
        }
    }
}
