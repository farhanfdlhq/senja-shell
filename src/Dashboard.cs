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
    [DataContract] class TodoItem { [DataMember] public string Text; [DataMember] public bool Done; [DataMember] public string DoneDate; }
    [DataContract] class StickyItem { [DataMember] public string Text; [DataMember] public int Color; }
    [DataContract] class AgendaItem { [DataMember] public string Date; [DataMember] public string Time; [DataMember] public string Text; }

    [DataContract]
    class BoardData
    {
        [DataMember] public List<TodoItem> Todos;
        [DataMember] public List<StickyItem> Stickies;
        [DataMember] public List<AgendaItem> Agenda;
        [DataMember] public Dictionary<string, string> Journal;
        [DataMember] public Dictionary<string, int> FocusSessions;
        [DataMember] public Dictionary<string, int> FocusMinutes;

        static string FilePath { get { return System.IO.Path.Combine(Shell.Dir, "board.json"); } }
        static readonly DataContractJsonSerializer json = new DataContractJsonSerializer(typeof(BoardData));

        /// Serializer JSON tidak menjalankan initializer: isi koleksi yang belum ada.
        public BoardData Fix()
        {
            if (Todos == null) Todos = new List<TodoItem>();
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
            try { return Deserialize(File.ReadAllText(FilePath)); }
            catch (Exception ex)
            {
                // file rusak disimpan, bukan ditimpa, supaya isinya masih bisa diselamatkan
                string bad = FilePath + ".rusak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                try { File.Move(FilePath, bad); } catch { }
                Shell.Log("board.json rusak, dipindah ke " + bad + ": " + ex.Message);
                return new BoardData().Fix();
            }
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
        public FontFamily TitleFont;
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
                    Sticky = new[] { T.B(0xFFFFE27A), T.B(0xFFFFB7C9), T.B(0xFFBFE3C0), T.B(0xFFB9D7F2) }
                };
            }
            return new Skin
            {
                Cozy = false, Bg = Wallpaper(), CardBg = T.B(0x2E1A1736), CardBorder = T.CardStroke, Text = T.TextMain, TextDim = T.TextDim,
                Title = T.TextMain, Accent = T.Accent, Pill = T.B(0x33FFFFFF), PillText = T.TextMain, Track = T.Track,
                TitleFont = T.UI, TitleStyle = FontStyles.Normal, Radius = 18, BorderW = 1,
                Sticky = new[] { T.B(0xCCFFE27A), T.B(0xCCFFB7C9), T.B(0xCCBFE3C0), T.B(0xCCB9D7F2) }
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
    /// Papan layar penuh di lapisan desktop: di bawah semua jendela, tapi bisa diklik dan diketik.
    class Dashboard : Window
    {
        static readonly CultureInfo ID = new CultureInfo("id-ID");
        readonly Skin S = Skin.Make(Config.BoardTheme == "cozy");
        readonly BoardData data = BoardData.Load();

        IntPtr hwnd;
        DispatcherTimer timer, saveTimer;
        int tick;

        StackPanel apps, rail, todoList, stickyWrap, calGrid, agendaList;
        TextBlock time, date, todoCount, calTitle, focusTime, focusCount, progSessions, progMinutes, progTasks;
        TextBox todoInput, agendaInput, journalBox;
        TextBlock agendaHint;
        Border[] modeChips;
        TextBlock playGlyph;
        StackPanel focusDots;
        Bar cpu, ram, bat, ssd;
        DateTime calMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), selectedDay = DateTime.Today;

        // timer fokus
        static readonly int[] modeMinutes = { 25, 5, 15 };
        static readonly string[] modeNames = { "fokus", "rehat", "rehat+" };
        int mode;
        TimeSpan remaining = TimeSpan.FromMinutes(25);
        DateTime? endsAt;

        class Bar
        {
            public TextBlock Label, Value; public Border Fill; public double Width;
            public void Set(int pct) { pct = Math.Max(0, Math.Min(100, pct)); Value.Text = pct + "%"; Fill.Width = Math.Max(6, Width * pct / 100.0); }
        }

        static bool On(string w) { return Config.Widgets.Contains(w); }
        static string DayKey(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        public Dashboard()
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = false;
            Title = "Senja Dashboard"; UseLayoutRounding = true; Background = S.Bg; Foreground = S.Text; FontFamily = T.UI;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Parse(S.Cozy ? Theme.CozyXaml : Theme.Xaml));

            var cols = new Grid { Margin = new Thickness(12, 14, 20, 112) };
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

            if (On("files")) { var r = BuildRail(); cols.Children.Add(r); }
            var c1 = Column(cols, 1); var c2 = Column(cols, 2); var c3 = Column(cols, 3);

            if (On("clock")) c1.Children.Add(BuildClock());
            if (On("system")) c1.Children.Add(BuildSystem());
            if (On("todo")) c1.Children.Add(BuildTodo());
            if (On("progress")) c1.Children.Add(BuildProgress());
            if (On("sticky")) c2.Children.Add(BuildStickies());
            if (On("apps")) c2.Children.Add(BuildApps0());
            if (On("journal")) c2.Children.Add(BuildJournal());
            if (S.Cozy) c2.Children.Add(BuildSunsetWindow());
            if (On("calendar")) c3.Children.Add(BuildCalendar());
            if (On("focus")) c3.Children.Add(BuildFocus());

            Content = cols;
            SourceInitialized += OnSourceInit;
            Closed += delegate { SaveNow(); };
        }

        StackPanel Column(Grid cols, int col)
        {
            var sp = new StackPanel { Margin = new Thickness(10, 0, 10, 0) };
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = sp, Focusable = false };
            Grid.SetColumn(sv, col); cols.Children.Add(sv);
            return sp;
        }

        // ---------- komponen ----------
        FrameworkElement Card(UIElement content, Brush bg = null, double pad = 16)
        {
            var b = new Border { Child = content, Padding = new Thickness(pad), CornerRadius = new CornerRadius(S.Radius),
                Background = bg ?? S.CardBg, BorderBrush = S.CardBorder, BorderThickness = new Thickness(S.BorderW) };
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

        Border Chip(string text, Action click, bool filled = false)
        {
            var b = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 5, 12, 6), Cursor = Cursors.Hand,
                Background = filled ? S.Accent : Brushes.Transparent, BorderBrush = S.Cozy ? S.CardBorder : S.CardBorder, BorderThickness = new Thickness(S.Cozy ? 2 : 1),
                Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = filled ? Brushes.White : S.Text } };
            b.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { click(); e.Handled = true; };
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            return b;
        }

        Border GlyphButton(int glyph, string name, Action click, double size = 32)
        {
            var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Cursor = Cursors.Hand, Background = S.Cozy ? S.CardBg : T.B(0x22FFFFFF),
                BorderBrush = S.CardBorder, BorderThickness = new Thickness(S.Cozy ? 2 : 1),
                Child = new TextBlock { Text = ((char)glyph).ToString(), FontFamily = T.Icons, FontSize = size * 0.38, Foreground = S.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            b.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { click(); e.Handled = true; };
            b.ToolTip = T.Tip(name);
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            return b;
        }

        /// Tombol hapus kecil yang muncul saat baris disorot.
        Border RemoveButton(FrameworkElement row, Action remove)
        {
            var x = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Visibility = Visibility.Hidden, Cursor = Cursors.Hand,
                Child = new TextBlock { Text = ((char)0xE711).ToString(), FontFamily = T.Icons, FontSize = 9, Foreground = S.TextDim, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            x.ToolTip = T.Tip("Hapus");
            System.Windows.Automation.AutomationProperties.SetName(x, "Hapus");
            row.MouseEnter += delegate { x.Visibility = Visibility.Visible; };
            row.MouseLeave += delegate { x.Visibility = Visibility.Hidden; };
            x.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { remove(); e.Handled = true; };
            return x;
        }

        FrameworkElement Input(TextBox tb, string placeholder, out TextBlock hint)
        {
            var g = new Grid();
            g.Children.Add(tb);
            var ph = new TextBlock { Text = placeholder, Foreground = S.TextDim, IsHitTestVisible = false, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
            tb.TextChanged += delegate { ph.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            if (tb.Text.Length > 0) ph.Visibility = Visibility.Collapsed; // isi tersimpan sudah ada saat papan dibuka
            System.Windows.Automation.AutomationProperties.SetName(tb, placeholder);
            g.Children.Add(ph);
            hint = ph;
            return g;
        }

        // ---------- jam ----------
        FrameworkElement BuildClock()
        {
            time = new TextBlock(); date = new TextBlock();
            if (S.Cozy)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 20) };
                date.FontFamily = S.TitleFont; date.FontWeight = FontWeights.Bold; date.FontSize = 16; date.Foreground = S.Text;
                time.FontFamily = new FontFamily("Consolas"); time.FontWeight = FontWeights.Bold; time.FontSize = 20; time.Foreground = S.PillText;
                row.Children.Add(new Border { Child = date, Background = S.CardBg, BorderBrush = S.CardBorder, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(18), Padding = new Thickness(16, 7, 16, 8), Margin = new Thickness(0, 0, 10, 0) });
                row.Children.Add(new Border { Child = time, Background = S.Pill, CornerRadius = new CornerRadius(18), Padding = new Thickness(16, 6, 16, 7) });
                return row;
            }
            time.FontFamily = T.UIVar; time.FontSize = 58; time.FontWeight = FontWeights.Light; time.Foreground = S.Text; time.Margin = new Thickness(-2, -8, 0, -4);
            date.FontSize = 15; date.FontWeight = FontWeights.Medium; date.Foreground = S.TextDim;
            return Card(new StackPanel { Children = { time, date } });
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
            const double barW = 150;
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(barW) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var b = new Bar { Width = barW };
            b.Label = Small(label); b.Label.FontWeight = FontWeights.SemiBold;
            var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = S.Track, VerticalAlignment = VerticalAlignment.Center };
            b.Fill = new Border { Height = 6, Width = 6, CornerRadius = new CornerRadius(3), Background = S.Accent, HorizontalAlignment = HorizontalAlignment.Left };
            var tg = new Grid(); tg.Children.Add(track); tg.Children.Add(b.Fill);
            b.Value = Small("0%", S.Text); b.Value.HorizontalAlignment = HorizontalAlignment.Right; b.Value.FontWeight = FontWeights.SemiBold;
            Grid.SetColumn(tg, 1); Grid.SetColumn(b.Value, 2);
            g.Children.Add(b.Label); g.Children.Add(tg); g.Children.Add(b.Value);
            parent.Children.Add(g);
            return b;
        }

        // ---------- to-do ----------
        FrameworkElement BuildTodo()
        {
            todoList = new StackPanel { Margin = new Thickness(0, 10, 0, 10) };
            todoCount = Small("");
            todoInput = new TextBox();
            TextBlock h;
            var input = Input(todoInput, "tambah tugas...", out h);
            todoInput.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { AddTodo(); e.Handled = true; } };
            var add = GlyphButton(0xE710, "Tambah tugas", AddTodo, 34);
            add.Margin = new Thickness(8, 0, 0, 0);
            var row = new DockPanel();
            DockPanel.SetDock(add, Dock.Right); row.Children.Add(add); row.Children.Add(input);
            RenderTodos();
            return Card(new StackPanel { Children = { Heading("to-do hari ini"), todoCount, todoList, row } });
        }

        void AddTodo()
        {
            string t = todoInput.Text.Trim();
            if (t.Length == 0) return;
            data.Todos.Add(new TodoItem { Text = t });
            todoInput.Text = "";
            RenderTodos(); Changed();
        }

        void RenderTodos()
        {
            todoList.Children.Clear();
            foreach (var item in data.Todos.ToList())
            {
                var it = item;
                var cb = new CheckBox { IsChecked = it.Done, Content = new TextBlock { Text = it.Text, TextWrapping = TextWrapping.Wrap, Foreground = S.Text,
                    TextDecorations = it.Done ? TextDecorations.Strikethrough : null, Opacity = it.Done ? 0.6 : 1 }, Foreground = S.Text, Margin = new Thickness(0, 4, 0, 4) };
                cb.Click += delegate
                {
                    it.Done = cb.IsChecked == true;
                    it.DoneDate = it.Done ? DayKey(DateTime.Today) : null;
                    RenderTodos(); RenderProgress(); Changed();
                };
                var row = new DockPanel { Background = Brushes.Transparent };
                var x = RemoveButton(row, delegate { data.Todos.Remove(it); RenderTodos(); RenderProgress(); Changed(); });
                DockPanel.SetDock(x, Dock.Right); row.Children.Add(x); row.Children.Add(cb);
                todoList.Children.Add(row);
            }
            int done = data.Todos.Count(t => t.Done);
            todoCount.Text = data.Todos.Count == 0 ? "belum ada tugas" : done + " dari " + data.Todos.Count + " selesai";
        }

        // ---------- sticky note ----------
        FrameworkElement BuildStickies()
        {
            stickyWrap = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var add = Chip("+ sticky", delegate { data.Stickies.Add(new StickyItem { Text = "", Color = data.Stickies.Count % S.Sticky.Length }); RenderStickies(true); Changed(); });
            DockPanel.SetDock(add, Dock.Right); head.Children.Add(add);
            head.Children.Add(Heading("catatan"));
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
                var tb = new TextBox { Text = it.Text, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Foreground = T.B(0xFF3B2414), FontSize = 13, Style = null, Template = PlainTextBoxTemplate(), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
                System.Windows.Automation.AutomationProperties.SetName(tb, "Catatan " + (i + 1));
                tb.TextChanged += delegate { it.Text = tb.Text; Changed(); };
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
            if (data.Stickies.Count == 0) stickyWrap.Children.Add(Small("Klik + sticky untuk menempel catatan."));
            stickyWrap.Children.Add(wrap);
            if (focusLast && last != null) Dispatcher.BeginInvoke(new Action(delegate { last.Focus(); }), DispatcherPriority.Input);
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

        // ---------- pintasan ----------
        FrameworkElement BuildApps0()
        {
            apps = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            BuildApps();
            return Card(apps, null, 10);
        }

        public void BuildApps()
        {
            if (apps == null) return;
            apps.Children.Clear();
            foreach (var p in Shell.Pins.Take(9))
            {
                var pin = p;
                var img = new Image { Width = 26, Height = 26, Source = AppInfo.Icon(pin.IconPath) ?? AppInfo.Icon(pin.Target) };
                var holder = new Border { Child = img, Padding = new Thickness(5), CornerRadius = new CornerRadius(9), Background = Brushes.Transparent, Cursor = Cursors.Hand };
                holder.MouseEnter += delegate { holder.Background = T.B(0x22000000); };
                holder.MouseLeave += delegate { holder.Background = Brushes.Transparent; };
                holder.MouseLeftButtonUp += delegate { pin.Launch(); };
                holder.ToolTip = T.Tip(pin.Name);
                apps.Children.Add(holder);
            }
        }

        // ---------- jurnal ----------
        FrameworkElement BuildJournal()
        {
            string key = DayKey(DateTime.Today);
            string text;
            data.Journal.TryGetValue(key, out text);
            journalBox = new TextBox { Text = text ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalContentAlignment = VerticalAlignment.Top };
            journalBox.TextChanged += delegate
            {
                if (journalBox.Text.Trim().Length == 0) data.Journal.Remove(DayKey(DateTime.Today)); else data.Journal[DayKey(DateTime.Today)] = journalBox.Text;
                Changed();
            };
            TextBlock h;
            var input = Input(journalBox, "hari ini aku...", out h);
            h.VerticalAlignment = VerticalAlignment.Top; h.Margin = new Thickness(12, 8, 0, 0);
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var d = Small(DateTime.Today.ToString("d MMMM", ID)); DockPanel.SetDock(d, Dock.Right); head.Children.Add(d);
            head.Children.Add(Heading("jurnal"));
            return Card(new StackPanel { Children = { head, input } });
        }

        // ---------- dekorasi tema cozy: jendela senja ----------
        FrameworkElement BuildSunsetWindow()
        {
            var sky = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(108, 92, 190), 0));
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(232, 120, 140), 0.5));
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(255, 190, 110), 0.62));
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(46, 84, 150), 0.63));
            sky.GradientStops.Add(new GradientStop(Color.FromRgb(30, 60, 120), 1));
            var scene = new Grid { Width = 150, Height = 170 };
            scene.Children.Add(new Border { Background = sky, CornerRadius = new CornerRadius(75, 75, 16, 16) });
            scene.Children.Add(new Ellipse { Width = 46, Height = 46, Fill = T.B(0xFFFFE0A0), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 62, 0, 0),
                Clip = new RectangleGeometry(new Rect(0, 0, 46, 24)) });
            foreach (var y in new[] { 116.0, 132, 148 })
                scene.Children.Add(new Rectangle { Height = 2.5, Width = y == 132 ? 44 : 70, Fill = T.B(0x66FFFFFF), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(y == 132 ? 40 : -30, y, 0, 0), RadiusX = 1, RadiusY = 1 });
            var frame = new Border { Child = scene, BorderBrush = T.B(0xFF7BA05B), BorderThickness = new Thickness(8), CornerRadius = new CornerRadius(82, 82, 22, 22), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 16) };
            return frame;
        }

        // ---------- kalender + agenda ----------
        FrameworkElement BuildCalendar()
        {
            calTitle = Heading("", 22);
            var prev = GlyphButton(0xE76B, "Bulan sebelumnya", delegate { calMonth = calMonth.AddMonths(-1); RenderCalendar(); }, 28);
            var next = GlyphButton(0xE76C, "Bulan berikutnya", delegate { calMonth = calMonth.AddMonths(1); RenderCalendar(); }, 28);
            next.Margin = new Thickness(6, 0, 0, 0);
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(next, Dock.Right); DockPanel.SetDock(prev, Dock.Right);
            head.Children.Add(next); head.Children.Add(prev); head.Children.Add(calTitle);

            calGrid = new StackPanel();
            agendaList = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            agendaInput = new TextBox();
            var input = Input(agendaInput, "", out agendaHint);
            agendaInput.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { AddAgenda(); e.Handled = true; } };
            var agendaHead = Heading("agenda", 16); agendaHead.Margin = new Thickness(0, 14, 0, 0);
            RenderCalendar(); RenderAgenda();
            return Card(new StackPanel { Children = { head, calGrid, agendaHead, agendaList, input } });
        }

        void RenderCalendar()
        {
            calTitle.Text = calMonth.ToString("MMMM yyyy", ID);
            calGrid.Children.Clear();
            var names = new UniformGrid7();
            foreach (var n in new[] { "SEN", "SEL", "RAB", "KAM", "JUM", "SAB", "MIN" })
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
                var cell = new Border { Height = 30, CornerRadius = new CornerRadius(15), Margin = new Thickness(1), Cursor = Cursors.Hand,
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
            agendaHint.Text = "tambah agenda " + DayLabel(selectedDay).ToLower() + "  (mis. 09:00 rapat)";
            agendaList.Children.Clear();
            string from = DayKey(DateTime.Today);
            var items = data.Agenda.Where(a => string.CompareOrdinal(a.Date, from) >= 0)
                .OrderBy(a => a.Date).ThenBy(a => a.Time ?? "").Take(8).ToList();
            if (items.Count == 0) agendaList.Children.Add(Small("Belum ada agenda. Pilih tanggal lalu ketik di bawah."));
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
                    Child = new TextBlock { Text = it.Time ?? "SEHARIAN", FontSize = 10, FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, Foreground = S.PillText } };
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
            if (d == DateTime.Today) return "Hari ini";
            if (d == DateTime.Today.AddDays(1)) return "Besok";
            return d.ToString("dddd, d MMM", ID);
        }

        // ---------- timer fokus ----------
        FrameworkElement BuildFocus()
        {
            var chips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
            modeChips = new Border[3];
            for (int i = 0; i < 3; i++)
            {
                int m = i;
                modeChips[i] = Chip(modeNames[i] + " " + modeMinutes[i], delegate { SetMode(m); });
                modeChips[i].Margin = new Thickness(0, 0, 8, 0);
                chips.Children.Add(modeChips[i]);
            }
            focusTime = new TextBlock { FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, FontSize = 42, HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = S.Cozy ? T.B(0xFF3B2414) : S.Text };
            var screen = new Border { Child = focusTime, Background = S.Cozy ? T.B(0xFFF3E6B8) : T.B(0x22FFFFFF), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 4, 10, 6),
                BorderBrush = S.CardBorder, BorderThickness = new Thickness(S.Cozy ? 2 : 0) };
            var reset = GlyphButton(0xE72C, "Ulang", delegate { SetMode(mode); }, 40);
            var play = GlyphButton(0xE768, "Mulai / jeda", TogglePlay, 44);
            playGlyph = (TextBlock)play.Child;
            play.Background = S.Accent; playGlyph.Foreground = Brushes.White;
            var skip = GlyphButton(0xE893, "Lewati", delegate { Finish(false); }, 40);
            play.Margin = new Thickness(12, 0, 12, 0);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 6), Children = { reset, play, skip } };
            focusCount = Small("");
            focusDots = new StackPanel { Orientation = Orientation.Horizontal };
            var foot = new DockPanel();
            DockPanel.SetDock(focusDots, Dock.Right); foot.Children.Add(focusDots); foot.Children.Add(focusCount);
            SetMode(0);
            var title = Heading("fokus");
            if (S.Cozy) title.Foreground = T.B(0xFFFFF1DD); // judul tomat tidak terbaca di kartu tomat
            var body = new StackPanel { Children = { title, chips, screen, buttons, foot } };
            return Card(body, S.Cozy ? T.B(0xFFE0674B) : null);
        }

        void SetMode(int m)
        {
            mode = m; endsAt = null;
            remaining = TimeSpan.FromMinutes(modeMinutes[m]);
            for (int i = 0; i < 3; i++)
            {
                modeChips[i].Background = i == m ? (S.Cozy ? S.CardBg : S.Accent) : Brushes.Transparent;
                ((TextBlock)modeChips[i].Child).Foreground = S.Cozy ? S.Text : (i == m ? Brushes.White : S.Text);
            }
            RenderFocus();
        }

        void TogglePlay()
        {
            if (endsAt == null) endsAt = DateTime.Now + remaining;
            else { remaining = endsAt.Value - DateTime.Now; endsAt = null; }
            RenderFocus();
        }

        /// Sesi selesai (completed=true) atau dilewati: catat fokus, lalu pindah mode berikutnya.
        void Finish(bool completed)
        {
            if (completed && mode == 0)
            {
                string k = DayKey(DateTime.Today);
                data.FocusSessions[k] = Sessions() + 1;
                int mins; data.FocusMinutes.TryGetValue(k, out mins);
                data.FocusMinutes[k] = mins + modeMinutes[0];
                Changed();
            }
            if (completed)
            {
                System.Media.SystemSounds.Exclamation.Play();
                Toast.Show(mode == 0 ? "Sesi fokus selesai. Waktunya rehat." : "Rehat selesai. Siap fokus lagi?");
            }
            int next = mode == 0 ? (Sessions() > 0 && Sessions() % 4 == 0 ? 2 : 1) : 0;
            SetMode(next);
            RenderProgress();
        }

        int Sessions() { int s; data.FocusSessions.TryGetValue(DayKey(DateTime.Today), out s); return s; }

        void RenderFocus()
        {
            if (focusTime == null) return;
            var left = endsAt == null ? remaining : endsAt.Value - DateTime.Now;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            focusTime.Text = ((int)left.TotalMinutes).ToString("00") + ":" + left.Seconds.ToString("00");
            playGlyph.Text = ((char)(endsAt == null ? 0xE768 : 0xE769)).ToString();
            int s = Sessions();
            focusCount.Text = s + " sesi hari ini";
            focusCount.Foreground = S.Cozy ? T.B(0xFFFFF1DD) : S.TextDim;
            focusDots.Children.Clear();
            for (int i = 0; i < 4; i++)
                focusDots.Children.Add(new Ellipse { Width = 10, Height = 10, Margin = new Thickness(3, 0, 0, 0), Stroke = S.Cozy ? T.B(0xFFFFF1DD) : S.Text, StrokeThickness = 1.5,
                    Fill = i < s % 4 || (s > 0 && s % 4 == 0) ? (S.Cozy ? T.B(0xFFFFF1DD) : S.Text) : Brushes.Transparent });
        }

        // ---------- progres ----------
        FrameworkElement BuildProgress()
        {
            progSessions = new TextBlock(); progMinutes = new TextBlock(); progTasks = new TextBlock();
            var list = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (var pair in new[] { Tuple.Create(0xE916, progSessions), Tuple.Create(0xE823, progMinutes), Tuple.Create(0xE73E, progTasks) })
            {
                pair.Item2.FontSize = 14; pair.Item2.FontWeight = FontWeights.SemiBold; pair.Item2.Foreground = S.Text; pair.Item2.VerticalAlignment = VerticalAlignment.Center;
                list.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3), Children = {
                    new TextBlock { Text = ((char)pair.Item1).ToString(), FontFamily = T.Icons, FontSize = 13, Foreground = S.Accent, Width = 24, VerticalAlignment = VerticalAlignment.Center }, pair.Item2 } });
            }
            RenderProgress();
            return Card(new StackPanel { Children = { Heading("progres"), list } }, S.Cozy ? T.B(0xFF9CC7E8) : null);
        }

        void RenderProgress()
        {
            if (progSessions == null) return;
            int mins; data.FocusMinutes.TryGetValue(DayKey(DateTime.Today), out mins);
            progSessions.Text = Sessions() + " sesi fokus";
            progMinutes.Text = mins + " menit";
            progTasks.Text = data.Todos.Count(t => t.Done && t.DoneDate == DayKey(DateTime.Today)) + " tugas beres";
        }

        // ---------- panel file (isi Desktop) ----------
        FrameworkElement BuildRail()
        {
            rail = new StackPanel();
            RenderRail();
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = rail, Width = 84, Focusable = false };
            var b = new Border { Child = sv, Background = S.Cozy ? T.B(0xFF4A2F17) : T.B(0x33000000), CornerRadius = new CornerRadius(14), Padding = new Thickness(4, 8, 4, 8), Margin = new Thickness(0, 0, 8, 0) };
            Grid.SetColumn(b, 0);
            return b;
        }

        void RenderRail()
        {
            if (rail == null) return;
            rail.Children.Clear();
            var label = new TextBlock { Text = "files", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = S.Cozy ? T.B(0xFFFFE7B8) : T.TextDim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
            rail.Children.Add(label);
            var dirs = new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) };
            var entries = new List<string>();
            foreach (var d in dirs.Where(Directory.Exists))
            {
                try
                {
                    entries.AddRange(Directory.GetFileSystemEntries(d).Where(p =>
                    {
                        var a = File.GetAttributes(p);
                        return (a & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !p.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase);
                    }));
                }
                catch (Exception ex) { Shell.Log("Isi desktop: " + ex.Message); }
            }
            foreach (var path in entries.OrderBy(p => Directory.Exists(p) ? 0 : 1).ThenBy(p => System.IO.Path.GetFileName(p)).Take(200))
            {
                var p = path;
                string name = Directory.Exists(p) ? System.IO.Path.GetFileName(p) : System.IO.Path.GetFileNameWithoutExtension(p);
                var tile = new StackPanel { Width = 74, Margin = new Thickness(0, 3, 0, 3), Background = Brushes.Transparent, Cursor = Cursors.Hand };
                tile.Children.Add(new Image { Width = 30, Height = 30, Source = AppInfo.Icon(p), HorizontalAlignment = HorizontalAlignment.Center });
                tile.Children.Add(new TextBlock { Text = name, FontSize = 10, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxHeight = 28, TextTrimming = TextTrimming.CharacterEllipsis,
                    Foreground = S.Cozy ? T.B(0xFFFFF1DD) : T.TextMain, Margin = new Thickness(2, 2, 2, 0) });
                tile.ToolTip = T.Tip(name);
                tile.MouseLeftButtonUp += delegate
                {
                    try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); }
                    catch (Exception ex) { Shell.Log("Buka file desktop: " + ex.Message); }
                };
                System.Windows.Automation.AutomationProperties.SetName(tile, name);
                rail.Children.Add(tile);
            }
            if (entries.Count == 0) rail.Children.Add(new TextBlock { Text = "Desktop kosong", FontSize = 10, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = T.TextDim });
        }

        // ---------- siklus hidup ----------
        void OnSourceInit(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            N.AddExStyle(hwnd, N.WS_EX_TOOLWINDOW);
            HwndSource.FromHwnd(hwnd).AddHook(WndProc);
            WinEvents.ForegroundChanged += RaiseOverDesktop;
            Stats.Cpu();
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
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
            if (!Covered()) { tick = 0; Tick(); RenderRail(); }
        }

        void Tick()
        {
            StickAboveDesktop(); // animasi Win+D bisa lebih lama dari pengecekan ulang setelah fokus pindah
            if (endsAt != null)
            {
                if (DateTime.Now >= endsAt.Value) Finish(true); else RenderFocus();
            }
            if (tick > 0 && Covered()) { tick++; return; }
            var now = DateTime.Now;
            if (time != null)
            {
                time.Text = now.ToString("HH\\:mm", ID);
                date.Text = now.ToString(S.Cozy ? "dddd, d MMMM" : "dddd, d MMMM", ID);
            }
            if (cpu != null && tick % 2 == 0)
            {
                cpu.Set(Stats.Cpu()); ram.Set(Stats.Ram());
                bool ch; int b = Stats.Battery(out ch);
                bat.Set(b < 0 ? 0 : b);
                bat.Label.Text = ch ? "BAT " + (char)0x26A1 : "BAT";
                if (tick % 60 == 0) ssd.Set(Stats.Disk());
            }
            if (now.Hour == 0 && now.Minute == 0 && now.Second < 2) { RenderTodos0(); RenderProgress(); RenderAgenda0(); RenderCalendar0(); } // ganti hari
            tick++;
        }

        void RenderTodos0() { if (todoList != null) RenderTodos(); }
        void RenderAgenda0() { if (agendaList != null) RenderAgenda(); }
        void RenderCalendar0() { if (calGrid != null) RenderCalendar(); }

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

    /// Notifikasi kecil di kanan atas yang hilang sendiri.
    static class Toast
    {
        public static void Show(string text)
        {
            var w = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false, ShowActivated = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = new Border { Background = T.TipBg, BorderBrush = T.CardStroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 14, 18, 14),
                    Child = new StackPanel { Orientation = Orientation.Horizontal, Children = {
                        new TextBlock { Text = ((char)0xE916).ToString(), FontFamily = T.Icons, FontSize = 18, Foreground = T.Pink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) },
                        new TextBlock { Text = text, Foreground = T.TextMain, FontSize = 14, VerticalAlignment = VerticalAlignment.Center } } } }
            };
            w.Loaded += delegate
            {
                var wa = SystemParameters.WorkArea;
                w.Left = wa.Right - w.ActualWidth - 20; w.Top = wa.Top + 16;
                N.AddExStyle(new WindowInteropHelper(w).Handle, N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE);
            };
            w.MouseLeftButtonUp += delegate { w.Close(); };
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
            t.Tick += delegate { t.Stop(); w.Close(); };
            w.Show(); t.Start();
        }
    }
}
