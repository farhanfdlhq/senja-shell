using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Senja
{
    // ===================== DATA PAPAN =====================
    [DataContract] class StickyItem { [DataMember] public string Text; [DataMember] public int Color; }
    [DataContract] class AgendaItem { [DataMember] public string Date; [DataMember] public string Time; [DataMember] public string Text; }

    [DataContract]
    class BoardData
    {
        // Journal, Focus*: fiturnya dihapus di 0.3.0; tetap disimpan agar data lama pengguna tidak hilang.
        [DataMember] public List<StickyItem> Stickies;
        [DataMember] public List<AgendaItem> Agenda;
        [DataMember] public Dictionary<string, string> Journal;
        [DataMember] public Dictionary<string, int> FocusSessions;
        [DataMember] public Dictionary<string, int> FocusMinutes;

        static string FilePath { get { return System.IO.Path.Combine(Shell.Dir, "board.json"); } }
        const long MaxFileBytes = 1024 * 1024; // catatan singkat tidak pernah sebesar ini; lebih besar = rusak atau disengaja
        static readonly DataContractJsonSerializer json = new DataContractJsonSerializer(typeof(BoardData));

        /// Serializer JSON tidak menjalankan initializer: isi koleksi yang belum ada.
        public BoardData Fix()
        {
            if (Stickies == null) Stickies = new List<StickyItem>();
            if (Agenda == null) Agenda = new List<AgendaItem>();
            if (Journal == null) Journal = new Dictionary<string, string>();
            if (FocusSessions == null) FocusSessions = new Dictionary<string, int>();
            if (FocusMinutes == null) FocusMinutes = new Dictionary<string, int>();
            return this;
        }

        public static string Serialize(BoardData d)
        {
            using (var ms = new MemoryStream()) { json.WriteObject(ms, d); return System.Text.Encoding.UTF8.GetString(ms.ToArray()); }
        }

        public static BoardData Deserialize(string text)
        {
            using (var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text))) return ((BoardData)json.ReadObject(ms)).Fix();
        }

        public static BoardData Load()
        {
            if (!File.Exists(FilePath)) return new BoardData().Fix();
            if (new FileInfo(FilePath).Length > MaxFileBytes) return SetAside("terlalu besar");
            try { return Deserialize(File.ReadAllText(FilePath)); }
            catch (Exception ex) { return SetAside(ex.Message); }
        }

        /// File bermasalah disisihkan (bukan ditimpa) supaya isinya masih bisa diselamatkan.
        static BoardData SetAside(string why)
        {
            string bad = FilePath + ".rusak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            try { File.Move(FilePath, bad); } catch { }
            Shell.Log("board.json disisihkan ke " + bad + ": " + why);
            return new BoardData().Fix();
        }

        public void Save()
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, Serialize(this));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak");
            else File.Move(tmp, FilePath);
        }
    }

    // ===================== TEMA PAPAN =====================
    class Skin
    {
        public bool Cozy;
        public Brush Bg, CardBg, CardBorder, Text, TextDim, Title, Accent, Pill, PillText, Track;
        public FontFamily TitleFont, NoteFont;
        public FontStyle TitleStyle;
        public double Radius, BorderW;
        public Brush[] Sticky;

        public static Skin Make(bool cozy)
        {
            if (cozy)
            {
                var bg = new DrawingBrush(new DrawingGroup { Children = {
                    new GeometryDrawing(T.B(0xFFE9A23B), null, new RectangleGeometry(new Rect(0, 0, 22, 22))),
                    new GeometryDrawing(T.B(0x55603A10), null, new EllipseGeometry(new Point(11, 11), 2.4, 2.4)) } })
                { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 22, 22), ViewportUnits = BrushMappingMode.Absolute };
                RenderOptions.SetCachingHint(bg, CachingHint.Cache); // pola titik digambar sekali, bukan tiap ada yang berubah
                bg.Freeze();
                return new Skin
                {
                    Cozy = true, Bg = bg, CardBg = T.B(0xFFFFF6E6), CardBorder = T.B(0xFF4A2F17), Text = T.B(0xFF3B2414), TextDim = T.B(0xFF8A6A52),
                    Title = T.B(0xFFC2412D), Accent = T.B(0xFFD9553B), Pill = T.B(0xFF3B2414), PillText = T.B(0xFFFFE7B8), Track = T.B(0x334A2F17),
                    TitleFont = new FontFamily("Georgia"), TitleStyle = FontStyles.Italic, Radius = 14, BorderW = 2,
                    Sticky = new[] { T.B(0xFFFFE27A), T.B(0xFFFFB7C9), T.B(0xFFBFE3C0), T.B(0xFFB9D7F2), T.B(0xFFD9C8FF), T.B(0xFFFFCFA8) },
                    NoteFont = new FontFamily("Segoe Print, Ink Free, Segoe UI")
                };
            }
            return new Skin
            {
                Cozy = false, Bg = Wallpaper(), CardBg = T.B(0x2E1A1736), CardBorder = T.CardStroke, Text = T.TextMain, TextDim = T.TextDim,
                Title = T.TextMain, Accent = T.Accent, Pill = T.B(0x33FFFFFF), PillText = T.TextMain, Track = T.Track,
                TitleFont = T.UI, TitleStyle = FontStyles.Normal, Radius = 18, BorderW = 1,
                Sticky = new[] { T.B(0xCCFFE27A), T.B(0xCCFFB7C9), T.B(0xCCBFE3C0), T.B(0xCCB9D7F2), T.B(0xCCD9C8FF), T.B(0xCCFFCFA8) },
                NoteFont = T.UI
            };
        }

        /// Wallpaper Windows saat ini sebagai latar papan (papan tidak transparan agar ringan digambar).
        static Brush Wallpaper()
        {
            try
            {
                var path = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", "") as string;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    var img = new BitmapImage();
                    img.BeginInit(); img.UriSource = new Uri(path); img.CacheOption = BitmapCacheOption.OnLoad;
                    img.DecodePixelWidth = N.GetSystemMetrics(0); img.EndInit(); img.Freeze();
                    var b = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; b.Freeze();
                    return b;
                }
            }
            catch (Exception ex) { Shell.Log("Wallpaper: " + ex.Message); }
            return new LinearGradientBrush(Color.FromRgb(11, 16, 48), Color.FromRgb(60, 40, 120), 90);
        }
    }

    // ===================== PAPAN DESKTOP =====================
    /// Papan layar penuh di lapisan desktop: monitor sistem, sticky note, kalender + agenda.
    /// Di bawah semua jendela, tapi bisa diklik dan diketik.
    class Dashboard : Window
    {
        static CultureInfo ID { get { return L.Culture; } }
        readonly Skin S = Skin.Make(Config.BoardTheme == "cozy");
        readonly BoardData data = BoardData.Load();

        IntPtr hwnd;
        DispatcherTimer timer, saveTimer;
        int tick;
        DateTime shownDay = DateTime.Today;

        StackPanel stickyWrap, calGrid, agendaList;
        TextBlock calTitle, agendaHint;
        TextBox agendaInput;
        Bar cpu, ram, bat, ssd;
        DateTime calMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), selectedDay = DateTime.Today;

        class Bar
        {
            public TextBlock Label, Value; public Border Fill; public double Width;
            public void Set(int pct) { pct = Math.Max(0, Math.Min(100, pct)); Value.Text = pct + "%"; Fill.Width = Math.Max(6, Width * pct / 100.0); }
        }

        public const int MaxStickyChars = 120, MaxStickies = 12;
        Border stickyAdd;

        static bool On(string w) { return Config.Widgets.Contains(w); }
        static string DayKey(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        public Dashboard()
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = false;
            Title = "Senja Dashboard"; UseLayoutRounding = true; Background = S.Bg; Foreground = S.Text; FontFamily = T.UI;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Parse(S.Cozy ? Theme.CozyXaml : Theme.Xaml));

            var cols = new Grid { Margin = new Thickness(24, 20, 24, 112) };
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
            var c1 = Column(cols, 0); var c2 = Column(cols, 1);
            if (On("system")) c1.Children.Add(BuildSystem());
            if (On("sticky")) c1.Children.Add(BuildStickies());
            if (On("calendar")) c2.Children.Add(BuildCalendar());

            Content = cols;
            SourceInitialized += OnSourceInit;
            Closed += delegate { SaveNow(); };
        }

        StackPanel Column(Grid cols, int col)
        {
            var sp = new StackPanel { Margin = new Thickness(10, 0, 10, 0), MaxWidth = 560, HorizontalAlignment = col == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right };
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = sp, Focusable = false };
            Grid.SetColumn(sv, col); cols.Children.Add(sv);
            return sp;
        }

        // ---------- komponen ----------
        FrameworkElement Card(UIElement content, double pad = 16)
        {
            var b = new Border { Child = content, Padding = new Thickness(pad), CornerRadius = new CornerRadius(S.Radius),
                Background = S.CardBg, BorderBrush = S.CardBorder, BorderThickness = new Thickness(S.BorderW) };
            if (!S.Cozy) { b.Margin = new Thickness(0, 0, 0, 16); return b; }
            var g = new Grid { Margin = new Thickness(0, 0, 4, 20) };
            g.Children.Add(new Border { CornerRadius = b.CornerRadius, Background = S.CardBorder, Margin = new Thickness(4, 4, -4, -4) }); // bayangan datar ala stiker
            g.Children.Add(b);
            return g;
        }

        TextBlock Heading(string s, double size = 20)
        {
            return new TextBlock { Text = s, FontFamily = S.TitleFont, FontStyle = S.TitleStyle, FontWeight = FontWeights.Bold, FontSize = size, Foreground = S.Title };
        }

        TextBlock Small(string s, Brush fg = null)
        {
            return new TextBlock { Text = s, FontSize = 12, Foreground = fg ?? S.TextDim, VerticalAlignment = VerticalAlignment.Center };
        }

        Border Chip(string text, Action click)
        {
            var b = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 5, 12, 6), Cursor = Cursors.Hand, Background = Brushes.Transparent,
                BorderBrush = S.CardBorder, BorderThickness = new Thickness(S.Cozy ? 2 : 1),
                Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = S.Text } };
            T.OnClick(b, click);
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            return b;
        }

        Border GlyphButton(int glyph, string name, Action click, double size = 32)
        {
            var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Cursor = Cursors.Hand, Background = S.Cozy ? S.CardBg : T.B(0x22FFFFFF),
                BorderBrush = S.CardBorder, BorderThickness = new Thickness(S.Cozy ? 2 : 1),
                Child = new TextBlock { Text = ((char)glyph).ToString(), FontFamily = T.Icons, FontSize = size * 0.38, Foreground = S.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            T.OnClick(b, click);
            b.ToolTip = T.Tip(name);
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            return b;
        }

        /// Tombol hapus kecil yang muncul saat baris disorot.
        Border RemoveButton(FrameworkElement row, Action remove)
        {
            var x = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Visibility = Visibility.Hidden, Cursor = Cursors.Hand,
                Child = new TextBlock { Text = ((char)0xE711).ToString(), FontFamily = T.Icons, FontSize = 9, Foreground = S.TextDim, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            x.ToolTip = T.Tip(L.S("Hapus", "Delete"));
            System.Windows.Automation.AutomationProperties.SetName(x, L.S("Hapus", "Delete"));
            row.MouseEnter += delegate { x.Visibility = Visibility.Visible; };
            row.MouseLeave += delegate { x.Visibility = Visibility.Hidden; };
            T.OnClick(x, remove);
            return x;
        }

        FrameworkElement Input(TextBox tb, string placeholder, out TextBlock hint)
        {
            var g = new Grid();
            g.Children.Add(tb);
            var ph = new TextBlock { Text = placeholder, Foreground = S.TextDim, IsHitTestVisible = false, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
            tb.TextChanged += delegate { ph.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            if (tb.Text.Length > 0) ph.Visibility = Visibility.Collapsed; // isi tersimpan sudah ada saat papan dibuka
            System.Windows.Automation.AutomationProperties.SetName(tb, placeholder);
            g.Children.Add(ph);
            hint = ph;
            return g;
        }

        // ---------- monitor sistem ----------
        FrameworkElement BuildSystem()
        {
            var sys = new StackPanel();
            cpu = AddBar(sys, "CPU"); ram = AddBar(sys, "RAM"); bat = AddBar(sys, "BAT"); ssd = AddBar(sys, "SSD");
            return Card(sys);
        }

        Bar AddBar(StackPanel parent, string label)
        {
            const double barW = 220;
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(barW) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var b = new Bar { Width = barW };
            b.Label = Small(label); b.Label.FontWeight = FontWeights.SemiBold;
            var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = S.Track, VerticalAlignment = VerticalAlignment.Center };
            b.Fill = new Border { Height = 6, Width = 6, CornerRadius = new CornerRadius(3), Background = S.Accent, HorizontalAlignment = HorizontalAlignment.Left };
            var tg = new Grid(); tg.Children.Add(track); tg.Children.Add(b.Fill);
            b.Value = Small("0%", S.Text); b.Value.HorizontalAlignment = HorizontalAlignment.Right; b.Value.FontWeight = FontWeights.SemiBold; b.Value.MinWidth = 40; b.Value.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(tg, 1); Grid.SetColumn(b.Value, 2);
            g.Children.Add(b.Label); g.Children.Add(tg); g.Children.Add(b.Value);
            parent.Children.Add(g);
            return b;
        }

        // ---------- sticky note ----------
        FrameworkElement BuildStickies()
        {
            stickyWrap = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var add = Chip("+ sticky", delegate
            {
                if (data.Stickies.Count >= MaxStickies) return;
                data.Stickies.Add(new StickyItem { Text = "", Color = data.Stickies.Count % S.Sticky.Length }); RenderStickies(true); Changed();
            });
            stickyAdd = add;
            DockPanel.SetDock(add, Dock.Right); head.Children.Add(add);
            head.Children.Add(Heading(L.S("catatan", "notes")));
            RenderStickies(false);
            return Card(new StackPanel { Children = { head, stickyWrap } });
        }

        void RenderStickies(bool focusLast)
        {
            stickyWrap.Children.Clear();
            var wrap = new WrapPanel();
            TextBox last = null;
            for (int i = 0; i < data.Stickies.Count; i++)
            {
                var it = data.Stickies[i];
                var tb = new TextBox { Text = it.Text, MaxLength = MaxStickyChars, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Foreground = T.B(0xFF3B2414), FontSize = S.Cozy ? 14 : 13, FontFamily = S.NoteFont, Style = null, Template = PlainTextBoxTemplate(), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
                System.Windows.Automation.AutomationProperties.SetName(tb, L.S("Catatan ", "Note ") + (i + 1));
                tb.TextChanged += delegate { it.Text = tb.Text; Changed(); };
                tb.ContextMenu = StickyMenu(tb, it);
                var note = new Grid { Width = 150, Height = 130, Margin = new Thickness(0, 0, 12, 12), Background = S.Sticky[it.Color % S.Sticky.Length] };
                if (S.Cozy) note.RenderTransform = new RotateTransform(i % 2 == 0 ? -2 : 1.5, 75, 65);
                var x = RemoveButton(note, delegate { data.Stickies.Remove(it); RenderStickies(false); Changed(); });
                x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new Thickness(0, 4, 4, 0);
                note.Children.Add(new Border { Padding = new Thickness(12, 14, 12, 10), Child = tb });
                note.Children.Add(x);
                if (S.Cozy) note.Children.Add(new Border { Width = 46, Height = 14, Background = T.B(0x88FFFFFF), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -6, 0, 0) }); // selotip
                wrap.Children.Add(note);
                last = tb;
            }
            if (data.Stickies.Count == 0) stickyWrap.Children.Add(Small(L.S("Klik + sticky untuk menempel catatan.", "Click + sticky to add a note.")));
            if (stickyAdd != null) { bool full = data.Stickies.Count >= MaxStickies; stickyAdd.Opacity = full ? 0.4 : 1; stickyAdd.ToolTip = full ? T.Tip(L.S("Maksimal " + MaxStickies + " catatan", "Up to " + MaxStickies + " notes")) : null; }
            stickyWrap.Children.Add(wrap);
            if (focusLast && last != null) Dispatcher.BeginInvoke(new Action(delegate { last.Focus(); }), DispatcherPriority.Input);
        }

        static string[] stickyNames { get { return L.En ? new[] { "Yellow", "Pink", "Green", "Blue", "Purple", "Orange" } : new[] { "Kuning", "Pink", "Hijau", "Biru", "Ungu", "Oranye" }; } }

        /// Klik kanan sticky: edit teks, ganti warna, hapus.
        ContextMenu StickyMenu(TextBox tb, StickyItem it)
        {
            var m = T.EditMenu(tb);
            m.Items.Add(new Separator());
            for (int c = 0; c < S.Sticky.Length; c++)
            {
                int color = c;
                var header = new StackPanel { Orientation = Orientation.Horizontal };
                header.Children.Add(new Ellipse { Width = 12, Height = 12, Fill = S.Sticky[c], Stroke = T.B(0x55FFFFFF), StrokeThickness = 1, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
                header.Children.Add(new TextBlock { Text = stickyNames[c] + (it.Color % S.Sticky.Length == c ? "  " + (char)0x2713 : ""), VerticalAlignment = VerticalAlignment.Center });
                m.Items.Add(T.MI(null, delegate { it.Color = color; RenderStickies(false); Changed(); }));
                ((MenuItem)m.Items[m.Items.Count - 1]).Header = header;
            }
            m.Items.Add(new Separator());
            m.Items.Add(T.MI(L.S("Hapus catatan", "Delete note"), delegate { data.Stickies.Remove(it); RenderStickies(false); Changed(); }));
            return m;
        }

        static ControlTemplate plainTb;
        /// Kotak teks tanpa bingkai untuk sticky note (gaya bawaan tema berlatar gelap).
        static ControlTemplate PlainTextBoxTemplate()
        {
            if (plainTb == null)
                plainTb = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TextBox'><ScrollViewer x:Name='PART_ContentHost' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'/></ControlTemplate>");
            return plainTb;
        }

        // ---------- kalender + agenda ----------
        FrameworkElement BuildCalendar()
        {
            calTitle = Heading("", 20); calTitle.TextTrimming = TextTrimming.CharacterEllipsis; calTitle.Margin = new Thickness(0, 0, 8, 0);
            var prev = GlyphButton(0xE76B, L.S("Bulan sebelumnya", "Previous month"), delegate { calMonth = calMonth.AddMonths(-1); RenderCalendar(); }, 28);
            var next = GlyphButton(0xE76C, L.S("Bulan berikutnya", "Next month"), delegate { calMonth = calMonth.AddMonths(1); RenderCalendar(); }, 28);
            next.Margin = new Thickness(6, 0, 0, 0);
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(next, Dock.Right); DockPanel.SetDock(prev, Dock.Right);
            head.Children.Add(next); head.Children.Add(prev); head.Children.Add(calTitle);

            calGrid = new StackPanel();
            agendaList = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            agendaInput = new TextBox();
            agendaInput.ContextMenu = T.EditMenu(agendaInput);
            agendaInput.MaxLength = 80;
            var input = Input(agendaInput, "", out agendaHint);
            agendaInput.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { AddAgenda(); e.Handled = true; } };
            var agendaHead = Heading("agenda", 16); agendaHead.Margin = new Thickness(0, 14, 0, 0);
            RenderCalendar(); RenderAgenda();
            return Card(new StackPanel { Width = 330, Children = { head, calGrid, agendaHead, agendaList, input } }); // lebar tetap: muat "September 2026"
        }

        void RenderCalendar()
        {
            calTitle.Text = calMonth.ToString("MMMM yyyy", ID);
            calGrid.Children.Clear();
            var names = new UniformGrid7();
            foreach (var n in (L.En ? new[] { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" } : new[] { "SEN", "SEL", "RAB", "KAM", "JUM", "SAB", "MIN" }))
                names.Children.Add(new TextBlock { Text = n, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = S.TextDim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
            calGrid.Children.Add(names);
            var days = new UniformGrid7();
            var agendaDays = new HashSet<string>(data.Agenda.Select(a => a.Date));
            DateTime start = calMonth.AddDays(-MondayOffset(calMonth));
            for (int i = 0; i < 42; i++)
            {
                var d = start.AddDays(i);
                bool inMonth = d.Month == calMonth.Month, today = d == DateTime.Today, sel = d == selectedDay;
                var num = new TextBlock { Text = d.Day.ToString(), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, FontWeight = today ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = today ? Brushes.White : S.Text, Opacity = inMonth ? 1 : 0.35 };
                var dot = new Ellipse { Width = 4, Height = 4, Fill = today ? Brushes.White : S.Accent, Visibility = agendaDays.Contains(DayKey(d)) ? Visibility.Visible : Visibility.Hidden, Margin = new Thickness(0, 1, 0, 0) };
                var cell = new Border { Height = 30, Width = 30, CornerRadius = new CornerRadius(15), Margin = new Thickness(1), Cursor = Cursors.Hand,
                    Background = today ? S.Accent : Brushes.Transparent, BorderBrush = sel && !today ? S.Accent : Brushes.Transparent, BorderThickness = new Thickness(2),
                    Child = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { num, dot } } };
                var day = d;
                cell.MouseLeftButtonUp += delegate { selectedDay = day; if (day.Month != calMonth.Month) calMonth = new DateTime(day.Year, day.Month, 1); RenderCalendar(); RenderAgenda(); agendaInput.Focus(); };
                System.Windows.Automation.AutomationProperties.SetName(cell, day.ToString("dddd d MMMM", ID));
                days.Children.Add(cell);
            }
            calGrid.Children.Add(days);
        }

        /// Hari pertama di grid kalender Senin-pertama.
        public static int MondayOffset(DateTime firstOfMonth) { return ((int)firstOfMonth.DayOfWeek + 6) % 7; }

        static readonly Regex timeRx = new Regex(@"^(\d{1,2})[:.](\d{2})\s+(.+)$");

        /// "09:30 rapat tim" -> jam 09:30, teks "rapat tim"; tanpa jam -> seharian.
        public static AgendaItem ParseAgenda(DateTime day, string text)
        {
            var m = timeRx.Match(text.Trim());
            if (m.Success && int.Parse(m.Groups[1].Value) < 24 && int.Parse(m.Groups[2].Value) < 60)
                return new AgendaItem { Date = DayKey(day), Time = int.Parse(m.Groups[1].Value).ToString("00") + ":" + m.Groups[2].Value, Text = m.Groups[3].Value.Trim() };
            return new AgendaItem { Date = DayKey(day), Time = null, Text = text.Trim() };
        }

        void AddAgenda()
        {
            if (agendaInput.Text.Trim().Length == 0) return;
            data.Agenda.Add(ParseAgenda(selectedDay, agendaInput.Text));
            agendaInput.Text = "";
            RenderCalendar(); RenderAgenda(); Changed();
        }

        void RenderAgenda()
        {
            agendaHint.Text = L.S("agenda ", "agenda for ") + DayLabel(selectedDay).ToLower() + L.S(", mis. 09:00 rapat", ", e.g. 09:00 meeting");
            agendaList.Children.Clear();
            string from = DayKey(DateTime.Today);
            var items = data.Agenda.Where(a => string.CompareOrdinal(a.Date, from) >= 0)
                .OrderBy(a => a.Date).ThenBy(a => a.Time ?? "").Take(8).ToList();
            if (items.Count == 0) agendaList.Children.Add(Small(L.S("Belum ada agenda. Pilih tanggal lalu ketik di bawah.", "No agenda yet. Pick a date and type below.")));
            string lastDate = null;
            foreach (var item in items)
            {
                var it = item;
                if (it.Date != lastDate)
                {
                    var lbl = Small(DayLabel(DateTime.ParseExact(it.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture)).ToUpper());
                    lbl.FontSize = 10; lbl.FontWeight = FontWeights.Bold; lbl.Margin = new Thickness(0, 6, 0, 2);
                    agendaList.Children.Add(lbl);
                    lastDate = it.Date;
                }
                var tag = new Border { Background = S.Pill, CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = it.Time ?? L.S("SEHARIAN", "ALL DAY"), FontSize = 10, FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, Foreground = S.PillText } };
                var row = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(0, 2, 0, 2) };
                var x = RemoveButton(row, delegate { data.Agenda.Remove(it); RenderCalendar(); RenderAgenda(); Changed(); });
                DockPanel.SetDock(x, Dock.Right); DockPanel.SetDock(tag, Dock.Left);
                row.Children.Add(x); row.Children.Add(tag);
                row.Children.Add(new TextBlock { Text = it.Text, Foreground = S.Text, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                agendaList.Children.Add(row);
            }
        }

        static string DayLabel(DateTime d)
        {
            if (d == DateTime.Today) return L.S("Hari ini", "Today");
            if (d == DateTime.Today.AddDays(1)) return L.S("Besok", "Tomorrow");
            return d.ToString("dddd, d MMM", ID);
        }

        // ---------- siklus hidup ----------
        void OnSourceInit(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            N.AddExStyle(hwnd, N.WS_EX_TOOLWINDOW);
            HwndSource.FromHwnd(hwnd).AddHook(WndProc);
            WinEvents.ForegroundChanged += RaiseOverDesktop;
            Stats.Cpu();
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += delegate { Tick(); };
            timer.Start();
            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            saveTimer.Tick += delegate { saveTimer.Stop(); SaveNow(); };
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += delegate(object o, Microsoft.Win32.UserPreferenceChangedEventArgs a)
            {
                if (a.Category == Microsoft.Win32.UserPreferenceCategory.Desktop && !S.Cozy) Dispatcher.BeginInvoke(new Action(Shell.Restart)); // wallpaper diganti
            };
            Tick();
            StickAboveDesktop();
        }

        void Changed() { saveTimer.Stop(); saveTimer.Start(); }

        void SaveNow()
        {
            try { data.Save(); }
            catch (Exception ex) { Shell.Log("Simpan papan gagal: " + ex.Message); }
        }

        /// Papan boleh aktif (untuk mengetik) tapi z-order-nya tetap tepat di atas desktop, tidak naik menutupi jendela.
        IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            const int WM_WINDOWPOSCHANGING = 0x46;
            if (msg == WM_WINDOWPOSCHANGING)
            {
                int flagsOff = IntPtr.Size * 2 + 16;
                int flags = System.Runtime.InteropServices.Marshal.ReadInt32(l, flagsOff);
                if ((flags & 0x0004 /*SWP_NOZORDER*/) == 0)
                {
                    IntPtr desk = N.FindWindow("Progman", null);
                    IntPtr above = desk == IntPtr.Zero ? IntPtr.Zero : N.GetWindow(desk, 3 /*GW_HWNDPREV*/);
                    if (above == hwnd) System.Runtime.InteropServices.Marshal.WriteInt32(l, flagsOff, flags | 0x0004);
                    else if (above != IntPtr.Zero) System.Runtime.InteropServices.Marshal.WriteIntPtr(l, IntPtr.Size, above);
                }
            }
            return IntPtr.Zero;
        }

        bool Covered()
        {
            IntPtr fg = N.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == hwnd || N.IsIconic(fg)) return false;
            string cls = N.ClassOf(fg);
            return cls != "Progman" && cls != "WorkerW";
        }

        void StickAboveDesktop()
        {
            IntPtr desk = N.FindWindow("Progman", null);
            if (desk == IntPtr.Zero) return;
            IntPtr above = N.GetWindow(desk, 3 /*GW_HWNDPREV*/);
            if (above == hwnd) return;
            N.SetWindowPos(hwnd, above, 0, 0, 0, 0, N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
        }

        void RaiseOverDesktop()
        {
            StickAboveDesktop();
            // Windows menaikkan/menurunkan desktop sesaat setelah fokus pindah (Win+D dan sebaliknya)
            foreach (var ms in new[] { 60, 200, 500 })
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
                t.Tick += delegate { t.Stop(); StickAboveDesktop(); };
                t.Start();
            }
            if (!Covered()) { tick = 0; Tick(); }
        }

        void Tick()
        {
            StickAboveDesktop(); // animasi Win+D bisa lebih lama dari pengecekan ulang setelah fokus pindah
            if (tick > 0 && Covered()) { tick++; return; }
            if (cpu != null)
            {
                cpu.Set(Stats.Cpu()); ram.Set(Stats.Ram());
                bool ch; int b = Stats.Battery(out ch);
                bat.Set(b < 0 ? 0 : b);
                bat.Label.Text = ch ? "BAT " + (char)0x26A1 : "BAT";
                if (tick % 30 == 0) ssd.Set(Stats.Disk());
            }
            if (DateTime.Today != shownDay && calGrid != null) { shownDay = DateTime.Today; RenderCalendar(); RenderAgenda(); } // ganti hari
            tick++;
        }

        public void PlaceTopLeft(double topOffset)
        {
            var wa = SystemParameters.WorkArea;
            Left = wa.Left; Top = wa.Top; Width = wa.Width; Height = wa.Height;
        }
    }

    /// Grid 7 kolom untuk kalender.
    class UniformGrid7 : System.Windows.Controls.Primitives.UniformGrid
    {
        public UniformGrid7() { Columns = 7; }
    }
}
