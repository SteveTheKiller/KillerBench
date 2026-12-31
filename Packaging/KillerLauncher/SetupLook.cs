#nullable enable
#if NET48 || WINDOWS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KillerFamily.Setup
{
    /// <summary>
    /// The look of the apps for a setup window, which carries nothing else of the kit. This one file goes into the folder of an app's
    /// setup program (Packaging/KillerLauncher). Shapes, sizes, times and strokes are the kit's own (CutFace.cs, MarkerStroke.cs), and
    /// tests/SetupLook compares the two. Every color comes from the setup window.
    ///
    /// <para>A button, field, dropdown or check box takes a SetupPiece in place of the Border in its template. It sees by itself
    /// whether the pointer is on its control, whether it is pressed, checked, focused or can't be used:</para>
    /// <code>
    /// &lt;ControlTemplate TargetType="Button"&gt;
    ///   &lt;Grid&gt;
    ///     &lt;look:SetupPiece Background="{TemplateBinding Background}" Over="#4d4d4d" Down="#2f2f2f" Focus="#ead900" Grain="{DynamicResource Grain}"/&gt;
    ///     &lt;ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="Center" VerticalAlignment="Center"/&gt;
    ///   &lt;/Grid&gt;
    /// &lt;/ControlTemplate&gt;
    ///
    /// Main button: the same with Main="True".
    /// Field:     &lt;look:SetupPiece Lifts="False" Background="#292929" BorderBrush="#505050" BorderThickness="1" LineOver="#707070" Focus="#ead900"/&gt;
    /// Check box: &lt;look:SetupPiece Lifts="False" Width="13" Height="13" Background="#292929" BorderBrush="#777777" BorderThickness="1" Checked="#ead900"/&gt;
    /// </code>
    /// <para>The template has no trigger that fades the control: the piece fades all of it by half while it can't be used, and puts the
    /// film grain on itself. The words' color in each state stays with the template.</para>
    /// <para>In a Windows contrast theme it is a plain square with a line in the words' color, and it doesn't move. Nothing is animated
    /// while animations are turned off in Windows.</para>
    /// </summary>
    public sealed class SetupPiece : Border
    {
        public SetupPiece()
        {
            Loaded += (_, _) =>
            {
                Watch();
                SystemParameters.StaticPropertyChanged -= OnWindowsChanged;
                SystemParameters.StaticPropertyChanged += OnWindowsChanged;
                Refresh();
            };
            Unloaded += (_, _) => SystemParameters.StaticPropertyChanged -= OnWindowsChanged;
            IsEnabledChanged += (_, _) => Refresh();
        }

        private void OnWindowsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SystemParameters.HighContrast)) Refresh();
        }

        // ---- what a template says ------------------------------------------------------------------------------------

        private static DependencyProperty Paint(string name) =>
            DependencyProperty.Register(name, typeof(Brush), typeof(SetupPiece), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>The fill under the pointer.</summary>
        public static readonly DependencyProperty OverProperty = Paint(nameof(Over));
        public Brush? Over { get => (Brush?)GetValue(OverProperty); set => SetValue(OverProperty, value); }

        /// <summary>The fill while it is pressed, and of a dropdown while its list is open.</summary>
        public static readonly DependencyProperty DownProperty = Paint(nameof(Down));
        public Brush? Down { get => (Brush?)GetValue(DownProperty); set => SetValue(DownProperty, value); }

        /// <summary>The fill of a check box that is checked. Its line has the same color.</summary>
        public static readonly DependencyProperty CheckedProperty = Paint(nameof(Checked));
        public Brush? Checked { get => (Brush?)GetValue(CheckedProperty); set => SetValue(CheckedProperty, value); }

        /// <summary>The line of a field under the pointer.</summary>
        public static readonly DependencyProperty LineOverProperty = Paint(nameof(LineOver));
        public Brush? LineOver { get => (Brush?)GetValue(LineOverProperty); set => SetValue(LineOverProperty, value); }

        /// <summary>A field's line while it is being typed in, and a button's while the keyboard is on it. A window whose focus
        /// frame comes from AccessibleControls.cs leaves this out on its buttons.</summary>
        public static readonly DependencyProperty FocusProperty = Paint(nameof(Focus));
        public new Brush? Focus { get => (Brush?)GetValue(FocusProperty); set => SetValue(FocusProperty, value); }

        /// <summary>The main button of its page, in the window's own color: it has its raised edges at rest too. Every other piece has them
        /// while it is up.</summary>
        public static readonly DependencyProperty MainProperty = DependencyProperty.Register(
            nameof(Main), typeof(bool), typeof(SetupPiece), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public bool Main { get => (bool)GetValue(MainProperty); set => SetValue(MainProperty, value); }

        /// <summary>The window's film grain and its strength, for a piece that can't be used.</summary>
        public static readonly DependencyProperty GrainProperty = Paint(nameof(Grain));
        public Brush? Grain { get => (Brush?)GetValue(GrainProperty); set => SetValue(GrainProperty, value); }
        public static readonly DependencyProperty GrainStrengthProperty = DependencyProperty.Register(
            nameof(GrainStrength), typeof(double), typeof(SetupPiece), new FrameworkPropertyMetadata(0.24, FrameworkPropertyMetadataOptions.AffectsRender));
        public double GrainStrength { get => (double)GetValue(GrainStrengthProperty); set => SetValue(GrainStrengthProperty, value); }

        /// <summary>A button goes up by a pixel under the pointer. A field and a check box stay where they are.</summary>
        public static readonly DependencyProperty LiftsProperty = DependencyProperty.Register(
            nameof(Lifts), typeof(bool), typeof(SetupPiece), new PropertyMetadata(true, (d, _) => ((SetupPiece)d).Refresh()));
        public bool Lifts { get => (bool)GetValue(LiftsProperty); set => SetValue(LiftsProperty, value); }

        /// <summary>Which of the five cuts it has. Without one it goes by the control's name, as in the apps.</summary>
        public static readonly DependencyProperty CutProperty = DependencyProperty.Register(
            nameof(Cut), typeof(int), typeof(SetupPiece), new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));
        public int Cut { get => (int)GetValue(CutProperty); set => SetValue(CutProperty, value); }

        // ---- what its control does -----------------------------------------------------------------------------------

        private static DependencyProperty State(string name) =>
            DependencyProperty.Register(name, typeof(bool), typeof(SetupPiece), new PropertyMetadata(false, (d, _) => ((SetupPiece)d).Refresh()));

        private static readonly DependencyProperty HotProperty = State("Hot"), PressedProperty = State("Pressed"), OnProperty = State("On"),
            TypedInProperty = State("TypedIn");
        private bool Is(DependencyProperty state) => (bool)GetValue(state);
        private DependencyObject? _watched;

        private void Watch()
        {
            if (TemplatedParent is not Control owner || ReferenceEquals(owner, _watched)) return;
            _watched = owner;
            void Follow(DependencyProperty state, string of) => SetBinding(state, new Binding(of) { Source = owner, Mode = BindingMode.OneWay, TargetNullValue = false });
            Follow(HotProperty, nameof(IsMouseOver));
            Follow(TypedInProperty, nameof(IsKeyboardFocusWithin));
            if (owner is ToggleButton) Follow(OnProperty, nameof(ToggleButton.IsChecked));
            if (owner is ButtonBase) Follow(PressedProperty, nameof(ButtonBase.IsPressed));
            else if (owner is ComboBox) Follow(PressedProperty, nameof(ComboBox.IsDropDownOpen));
        }

        private static bool Contrast => SystemParameters.HighContrast;

        private void Refresh()
        {
            InvalidateVisual();
            Move();
            if (Root is not { } root) return;
            if (!IsEnabled && !Contrast) root.Opacity = Faded;
            else root.ClearValue(OpacityProperty);
        }
        internal const double Faded = 0.5;

        // What its control's template holds, all of it.
        private UIElement? Root => TemplatedParent is Control control && VisualTreeHelper.GetChildrenCount(control) > 0 ? VisualTreeHelper.GetChild(control, 0) as UIElement : null;

        private Brush? Fill => Is(OnProperty) && Shows(Checked) ? Checked : Is(PressedProperty) && Shows(Down) ? Down : Is(HotProperty) && Shows(Over) ? Over : Background;

        private Brush? Line
        {
            get
            {
                bool keyboard = !(TemplatedParent is ButtonBase) || InputManagerIsKeyboard;
                if (Is(TypedInProperty) && Shows(Focus) && keyboard) return Focus;
                if (Is(OnProperty) && Shows(Checked)) return Checked;
                return Is(HotProperty) && Shows(LineOver) ? LineOver : BorderThickness.Top > 0 ? BorderBrush : null;
            }
        }
        // A click gives a button the focus too, and that shows no line.
        private static bool InputManagerIsKeyboard => System.Windows.Input.InputManager.Current?.MostRecentInputDevice is System.Windows.Input.KeyboardDevice;

        private static bool Shows(Brush? brush) => brush is not null && brush is not SolidColorBrush { Color: { A: 0 } };
        private static Brush Frozen(Color color) { var brush = new SolidColorBrush(color); brush.Freeze(); return brush; }

        // ---- the shape (CutFace.cs) ----------------------------------------------------------------------------------

        // How far each corner stands inside the largest piece: x and y of the top left, top right, bottom right, bottom left.
        private static readonly double[][] Cuts =
        {
            new double[] { 0, 2, 4, 0, 0, 3, 3, 0 }, new double[] { 3, 0, 0, 3, 3, 0, 0, 2 }, new double[] { 0, 0, 2, 3, 0, 0, 4, 2 },
            new double[] { 4, 3, 0, 0, 2, 2, 0, 0 }, new double[] { 0, 3, 2, 0, 4, 0, 2, 3 },
        };

        // Half of that on a button with a word, and less the smaller the button: (its width, its share).
        private static readonly (double Wide, double Share)[] Shares = { (20, 0.175), (26, 0.25), (34, 0.3), (52, 0.375), (90, 0.5) };

        private static double Share(double wide, double high)
        {
            wide = Math.Min(wide, high * 3);   // a low one counts as a small one
            if (wide <= Shares[0].Wide) return Shares[0].Share;
            for (int i = 1; i < Shares.Length; i++)
                if (wide <= Shares[i].Wide)
                    return Shares[i - 1].Share + (Shares[i].Share - Shares[i - 1].Share) * (wide - Shares[i - 1].Wide) / (Shares[i].Wide - Shares[i - 1].Wide);
            return Shares[Shares.Length - 1].Share;
        }

        /// <summary>The four corners of a cut piece over a box of this size, clockwise from the top left. Each edge touches the box
        /// at one end and is past it at the other.</summary>
        internal static Point[] Corners(int cut, double w, double h)
        {
            double[] c = Cuts[(cut % Cuts.Length + Cuts.Length) % Cuts.Length];
            double k = Share(w, h), top = Math.Max(c[1], c[3]), bottom = Math.Max(c[5], c[7]), right = Math.Max(c[2], c[4]), left = Math.Max(c[0], c[6]);
            return new[]
            {
                new Point((c[0] - left) * k, (c[1] - top) * k), new Point(w + (right - c[2]) * k, (c[3] - top) * k),
                new Point(w + (right - c[4]) * k, h + (bottom - c[5]) * k), new Point((c[6] - left) * k, h + (bottom - c[7]) * k),
            };
        }

        private int CutNow()
        {
            if (Cut >= 0) return Cut;
            string name = (TemplatedParent as FrameworkElement)?.Name ?? "";
            if (name.Length > 0) return name.Aggregate(0, (sum, letter) => (sum * 31 + letter) & 0xFFFFFF);
            var own = TemplatedParent as UIElement ?? this;
            return VisualTreeHelper.GetParent(own) is Panel panel ? Math.Max(0, panel.Children.IndexOf(own)) : 0;
        }

        // The corners moved inward, so a line as thick as twice that lies inside the piece.
        private static Point[] Inside(Point[] corners, double by)
        {
            var moved = new Point[4];
            for (int i = 0; i < 4; i++)
            {
                Vector before = corners[i] - corners[(i + 3) % 4], after = corners[(i + 1) % 4] - corners[i];
                before /= before.Length;
                after /= after.Length;
                Vector one = new Vector(-before.Y, before.X), other = new Vector(-after.Y, after.X);
                moved[i] = corners[i] + (one + other) / (1 + one.X * other.X + one.Y * other.Y) * by;
            }
            return moved;
        }

        private static Geometry Shape(params Point[] corners)
        {
            var shape = new StreamGeometry();
            using (var pen = shape.Open())
            {
                pen.BeginFigure(corners[0], true, true);
                foreach (Point point in corners.Skip(1)) pen.LineTo(point, true, false);
            }
            shape.Freeze();
            return shape;
        }

        // ---- drawing -------------------------------------------------------------------------------------------------

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height, scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            if (w <= 0 || h <= 0) return;
            double hair = scale > 0 ? Math.Max(1, Math.Round(scale)) / scale : 1;
            Brush? fill = Fill, line = Line;
            if (Contrast)
            {
                var plain = new Rect(hair / 2, hair / 2, Math.Max(0, w - hair), Math.Max(0, h - hair));
                dc.DrawRectangle(fill ?? Brushes.Transparent, new Pen(TextElement.GetForeground(this), hair), plain);
                return;
            }
            double up = Raised;
            // What can be clicked is the box, where it is while the button is down.
            if (Background is not null) dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, up, w, h));
            Point[] corners = Corners(CutNow(), w, h);
            Geometry piece = Shape(corners);
            if (Shows(fill)) dc.DrawGeometry(fill, null, piece);
            if (Shows(fill) && !IsEnabled && Grain is { } grain)
            {
                dc.PushOpacity(GrainStrength);
                dc.DrawGeometry(grain, null, piece);
                dc.Pop();
            }
            if (Shows(line))
            {
                double thick = hair * Math.Max(1, BorderThickness.Top);
                dc.DrawGeometry(null, new Pen(line, thick) { LineJoin = PenLineJoin.Miter }, Shape(Inside(corners, thick / 2)));
                if (!ReferenceEquals(line, fill)) corners = Inside(corners, thick);
            }
            if (Shows(fill) && IsEnabled && !Is(PressedProperty)) Edges(dc, corners, hair, fill, Main ? 1 : (double)GetValue(UpProperty));
        }

        // The raised edges (CutTab.DrawEdges): light at the top and the left as it is seen, dark at the bottom and the right.
        private void Edges(DrawingContext dc, Point[] corners, double deep, Brush? fill, double strength)
        {
            if (strength <= 0) return;
            Point[] inner = Inside(corners, deep);
            bool mirrored = FlowDirection == FlowDirection.RightToLeft, pale = Lightness(fill) > 60;
            Point[] Band(params int[] along) => along.Select(i => corners[i]).Concat(along.Reverse().Select(i => inner[i])).ToArray();
            void Draw(Point[] band, Color color, double part) =>
                dc.DrawGeometry(Frozen(Color.FromArgb((byte)Math.Round(255 * part * Math.Min(1, strength)), color.R, color.G, color.B)), null, Shape(band));
            Draw(mirrored ? Band(0, 1, 2) : Band(3, 0, 1), Colors.White, pale ? 0.70 : 0.38);
            Draw(mirrored ? Band(2, 3, 0) : Band(1, 2, 3), Colors.Black, pale ? 0.40 : 0.55);
        }

        // How light a fill is, from 0 to 100 (ColorContrast.Lightness), halfway down a gradient.
        private static double Lightness(Brush? fill)
        {
            Color a, b;
            if (fill is GradientBrush { GradientStops: { Count: > 0 } stops }) (a, b) = (stops[0].Color, stops[stops.Count - 1].Color);
            else a = b = (fill as SolidColorBrush)?.Color ?? Colors.Black;
            static double Part(double one, double other) { double v = Math.Round((one + other) / 2) / 255; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
            double y = 0.2126 * Part(a.R, b.R) + 0.7152 * Part(a.G, b.G) + 0.0722 * Part(a.B, b.B);
            return y > 216.0 / 24389 ? 116 * Math.Pow(y, 1.0 / 3) - 16 : y * 24389 / 27;
        }

        /// <summary>Past the box there is only paper, so a click there is for whatever lies beside the button.</summary>
        protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters) =>
            Background is not null && new Rect(0, Raised, RenderSize.Width, RenderSize.Height).Contains(hitTestParameters.HitPoint)
                ? new PointHitTestResult(this, hitTestParameters.HitPoint) : null;

        // WPF trims a drawing to the room its parent gave it, and the corners reach past that.
        protected override Geometry? GetLayoutClip(Size layoutSlotSize) => Contrast ? base.GetLayoutClip(layoutSlotSize) : null;

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            Place();
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            Place();
        }

        // ---- the lift (CutFace.cs, Anim.cs) --------------------------------------------------------------------------

        internal const int LiftMs = 90, LowerMs = 130;

        // How much of the lift the button has, from 0 to 1.
        private static readonly DependencyProperty UpProperty = DependencyProperty.Register(
            "Up", typeof(double), typeof(SetupPiece), new PropertyMetadata(0.0, (d, _) => ((SetupPiece)d).Place()));
        private TranslateTransform? _shift;
        private double _to;

        /// <summary>How far it is up now, in units. All the way is one whole pixel, or as many as fit in one unit.</summary>
        internal double Raised
        {
            get
            {
                double part = (double)GetValue(UpProperty), scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
                return part <= 0 ? 0 : part * (scale > 0 ? Math.Max(1, Math.Floor(scale)) / scale : 1);
            }
        }

        private void Move()
        {
            double to = Lifts && IsEnabled && !Contrast && Is(HotProperty) && !Is(PressedProperty) ? 1 : 0;
            if (_to == to) return;
            _to = to;
            if (IsLoaded && SystemParameters.ClientAreaAnimation && !Contrast)
            {
                // A press goes down as fast as the button came up. It is slower when the pointer leaves.
                var length = TimeSpan.FromMilliseconds(to > 0 || Is(PressedProperty) ? LiftMs : LowerMs);
                BeginAnimation(UpProperty, new DoubleAnimation(to, length) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                return;
            }
            BeginAnimation(UpProperty, null);
            SetValue(UpProperty, to);
        }

        // Everything in the button goes up with its piece.
        private void Place()
        {
            InvalidateVisual();
            double up = Raised;
            if (_shift is null)
            {
                if (up == 0 || Root is not { } root) return;
                root.RenderTransform = _shift = new TranslateTransform();
            }
            _shift.Y = -up;
        }
    }

    /// <summary>
    /// The marker stroke behind a heading or the app's name (Marker.cs). The window says its color and that of the letters on it:
    /// <code>
    /// &lt;TextBlock x:Name="Heading" FontSize="18" look:SetupStroke.Ink="#ead900" look:SetupStroke.Letters="#101010"/&gt;
    /// &lt;TextBlock look:SetupStroke.Ink="#ead900" look:SetupStroke.Letters="#101010"&gt;&lt;Run Text="Killer"/&gt;&lt;Run Text="Bench" look:SetupStroke.Word="True"/&gt;&lt;/TextBlock&gt;
    /// </code>
    /// An app's name gets the same stroke as in the app. The words don't move. In a Windows contrast theme there is no stroke, and the
    /// words have the color they have without one.
    /// </summary>
    public static class SetupStroke
    {
        public static readonly DependencyProperty InkProperty = DependencyProperty.RegisterAttached(
            "Ink", typeof(Brush), typeof(SetupStroke), new PropertyMetadata(null, OnInk));
        public static Brush? GetInk(DependencyObject text) => (Brush?)text.GetValue(InkProperty);
        public static void SetInk(DependencyObject text, Brush? value) => text.SetValue(InkProperty, value);

        public static readonly DependencyProperty LettersProperty = DependencyProperty.RegisterAttached(
            "Letters", typeof(Brush), typeof(SetupStroke), new PropertyMetadata(null, (d, _) => Update(d as TextBlock)));
        public static Brush? GetLetters(DependencyObject text) => (Brush?)text.GetValue(LettersProperty);
        public static void SetLetters(DependencyObject text, Brush? value) => text.SetValue(LettersProperty, value);

        /// <summary>On the run of an app's name that the stroke stands behind.</summary>
        public static readonly DependencyProperty WordProperty = DependencyProperty.RegisterAttached(
            "Word", typeof(bool), typeof(SetupStroke), new PropertyMetadata(false));
        public static bool GetWord(DependencyObject run) => (bool)run.GetValue(WordProperty);
        public static void SetWord(DependencyObject run, bool value) => run.SetValue(WordProperty, value);

        // The words, watched so that new ones get their own stroke.
        private static readonly DependencyProperty WordsProperty = DependencyProperty.RegisterAttached(
            "Words", typeof(string), typeof(SetupStroke), new PropertyMetadata(null, (d, _) => Update(d as TextBlock)));
        private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
            "State", typeof(Stroke), typeof(SetupStroke), new PropertyMetadata(null));

        private sealed class Stroke
        {
            internal Thickness Room;
            internal string Drawn = "";
            internal bool Busy;
            internal DependencyObject? Lettered;
        }

        private static void OnInk(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not TextBlock text) return;
            if (text.GetValue(StateProperty) is null)
            {
                text.SetValue(StateProperty, new Stroke());
                void Again(object? sender, System.ComponentModel.PropertyChangedEventArgs change) { if (change.PropertyName == nameof(SystemParameters.HighContrast)) Update(text); }
                text.Loaded += (_, _) => { SystemParameters.StaticPropertyChanged -= Again; SystemParameters.StaticPropertyChanged += Again; Update(text); };
                text.Unloaded += (_, _) => SystemParameters.StaticPropertyChanged -= Again;
                text.SizeChanged += (_, _) => Update(text);
                text.SetBinding(WordsProperty, new Binding(nameof(TextBlock.Text)) { RelativeSource = RelativeSource.Self });
            }
            Update(text);
        }

        private static void Update(TextBlock? text)
        {
            if (text?.GetValue(StateProperty) is not Stroke stroke || stroke.Busy) return;
            stroke.Busy = true;
            try
            {
                if (SystemParameters.HighContrast || GetInk(text) is not { } ink) Clear(text, stroke);
                else if (text.IsLoaded && text.ActualWidth > 0) Draw(text, stroke, ink);
            }
            finally { stroke.Busy = false; }
        }

        private static void Clear(TextBlock text, Stroke stroke)
        {
            stroke.Drawn = "";
            stroke.Room = default;
            text.ClearValue(TextBlock.BackgroundProperty);
            // The window's own values come back; SetCurrentValue never replaced them.
            text.InvalidateProperty(FrameworkElement.MarginProperty);
            text.InvalidateProperty(TextBlock.PaddingProperty);
            stroke.Lettered?.InvalidateProperty(TextElement.ForegroundProperty);
            stroke.Lettered = null;
        }

        private static void Draw(TextBlock text, Stroke stroke, Brush ink)
        {
            var word = Runs(text.Inlines).FirstOrDefault(GetWord);
            double size = word?.FontSize ?? text.FontSize;
            // A wordmark reads from the left everywhere, and a right-to-left box counts from its right edge.
            bool turned = word != null && text.FlowDirection == FlowDirection.RightToLeft;
            double past = Math.Ceiling(SetupInk.WordPast(size));
            Thickness room;
            if (word == null)
            {
                var (left, edge, right) = SetupInk.HeadingReach(size);
                room = new Thickness(left, edge, right, edge);
            }
            else
            {
                double edge = SetupInk.Reach(size * 0.95, SetupInk.Fray(size)).Edge;
                room = new Thickness(turned ? past : 0, edge, turned ? 0 : past, edge);
            }
            if (stroke.Room != room)
            {
                // Room for the stroke inside the text's own box, taken back from the space around it, so no word moves.
                Clear(text, stroke);
                Thickness margin = text.Margin, padding = text.Padding;
                text.SetCurrentValue(FrameworkElement.MarginProperty, new Thickness(margin.Left - room.Left, margin.Top - room.Top, margin.Right - room.Right, margin.Bottom - room.Bottom));
                text.SetCurrentValue(TextBlock.PaddingProperty, new Thickness(padding.Left + room.Left, padding.Top + room.Top, padding.Right + room.Right, padding.Bottom + room.Bottom));
                stroke.Room = room;
                text.UpdateLayout();
            }
            if (GetLetters(text) is { } letters)
            {
                DependencyObject on = word ?? (DependencyObject)text;
                if (!ReferenceEquals(on.GetValue(TextElement.ForegroundProperty), letters)) on.SetCurrentValue(TextElement.ForegroundProperty, letters);
                stroke.Lettered = on;
            }
            var lines = Lines(text, word, size);
            string words = word == null ? text.Text : Name(text);
            string drawn = words + "|" + ink + "|" + text.RenderSize + "|" + string.Join("|", lines);
            if (lines.Count == 0 || drawn == stroke.Drawn) return;
            stroke.Drawn = drawn;
            var pieces = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var pen = pieces.Open())
                for (int i = 0; i < lines.Count; i++)
                {
                    Rect line = lines[i];
                    string key = i == 0 ? words : words + " " + i;
                    double x = turned ? line.Right : line.X - room.Left, way = turned ? -1 : 1, y = line.Y - room.Top, high = line.Height + room.Top + room.Bottom;
                    foreach (double[] p in word == null ? SetupInk.Behind(line.Width + room.Left + room.Right, high, key) : SetupInk.Wordmark(line.Width, high, size, key))
                    {
                        pen.BeginFigure(new Point(x + way * p[0], y + p[1]), true, true);
                        for (int k = 2; k < p.Length; k += 2) pen.LineTo(new Point(x + way * p[k], y + p[k + 1]), false, false);
                    }
                }
            var all = new Rect(text.RenderSize);
            var drawing = new DrawingGroup();
            // The clear face keeps the drawing the size of the text, so nothing is stretched or moved.
            drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(all)));
            drawing.Children.Add(new GeometryDrawing(ink, null, pieces));
            var brush = new DrawingBrush(drawing) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = all, ViewportUnits = BrushMappingMode.Absolute, Viewport = all };
            if (brush.CanFreeze) brush.Freeze();
            text.Background = brush;
        }

        // The app's name up to the end of its marked word, so its stroke is the app's own.
        private static string Name(TextBlock text)
        {
            string name = "";
            foreach (var run in Runs(text.Inlines))
            {
                name += run.Text;
                if (GetWord(run)) break;
            }
            return name;
        }

        private static IEnumerable<Run> Runs(InlineCollection inlines)
        {
            foreach (var inline in inlines)
            {
                if (inline is Run run) yield return run;
                else if (inline is Span span) foreach (var inner in Runs(span.Inlines)) yield return inner;
            }
        }

        // Where the words stand, one box a line, as high as a line of the interface font at that size.
        private static List<Rect> Lines(TextBlock text, Run? word, double size)
        {
            var lines = new List<Rect>();
            if (word != null)
            {
                Rect start = word.ContentStart.GetCharacterRect(LogicalDirection.Forward);
                if (start.IsEmpty) return lines;
                var letters = new FormattedText(word.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(word.FontFamily, word.FontStyle, word.FontWeight, word.FontStretch), word.FontSize, Brushes.Black, VisualTreeHelper.GetDpi(text).PixelsPerDip);
                double tall = Math.Min(start.Height, size * 0.85), wide = letters.WidthIncludingTrailingWhitespace;
                lines.Add(new Rect(text.FlowDirection == FlowDirection.RightToLeft ? start.X - wide : start.X, start.Y + (start.Height - tall) / 2, wide, tall));
                return lines;
            }
            foreach (var run in Runs(text.Inlines))
                for (int i = 0; i < run.Text.Length; i++)
                {
                    if (char.IsWhiteSpace(run.Text[i])) continue;
                    Rect a = run.ContentStart.GetPositionAtOffset(i).GetCharacterRect(LogicalDirection.Forward);
                    Rect b = run.ContentStart.GetPositionAtOffset(i + 1).GetCharacterRect(LogicalDirection.Backward);
                    if (a.IsEmpty || b.IsEmpty) continue;
                    a.Union(b);
                    double high = Math.Min(a.Height, size * 1.3);
                    a = new Rect(a.X, a.Y + (a.Height - high) / 2, a.Width, high);
                    if (lines.Count > 0 && Math.Abs(lines[lines.Count - 1].Y - a.Y) < high / 2) lines[lines.Count - 1] = Rect.Union(lines[lines.Count - 1], a);
                    else lines.Add(a);
                }
            double right = text.RenderSize.Width - text.Padding.Right;
            return lines.Select(l => new Rect(l.X, l.Y, Math.Max(1, Math.Min(l.Right, right) - l.X), l.Height)).ToList();
        }
    }

    /// <summary>The stroke's outline, the same numbers as MarkerStroke.cs.</summary>
    internal static class SetupInk
    {
        internal static double Fray(double fontSize) => Within((fontSize - 13) / 7, 0, 1);
        private static double Within(double value, double least, double most) => Math.Max(least, Math.Min(most, value));

        internal static (double Left, double Edge, double Right) Reach(double lineHeight, double fray)
        {
            double h = lineHeight + 4;
            return (Math.Round(4 + h * (.3 + .13 * fray)), Math.Round(1 + h * .07), Math.Round((5 + h * (.5 + .3 * fray)) * 1.15));
        }
        internal static (double Left, double Edge, double Right) HeadingReach(double fontSize) => (7 * fontSize / 13, 3, 8 * fontSize / 13);

        private static uint Hash(string s) { uint h = 2166136261; foreach (char c in s) h = unchecked((h ^ c) * 16777619); return h; }

        private static Func<double> Random(uint start)
        {
            uint q = start;
            return () => { unchecked { q += 0x6D2B79F5; uint t = (q ^ q >> 15) * (1 | q); t = t + (t ^ t >> 7) * (61 | t) ^ t; return (t ^ t >> 14) / 4294967296.0; } };
        }

        private static double[] Look(string key)
        {
            var r = Random(Hash(key));
            double rough = r(), left = rough < .35 ? 1 + .2 * r() : .6 + .4 * r(), right = rough < .35 ? .55 + .15 * r() : .8 + .35 * r();
            return new[] { left, right, .7 + .3 * r(), .7 + .3 * r(), Math.Floor(r() * 6), Math.Floor(r() * 6), (r() < .5 ? -1 : 1) * (.25 + .75 * r()), Math.Floor(r() * 4), Math.Floor(r() * 4) };
        }

        private const double TitleSize = 22.52;
        internal static double WordBack(double size) => size * .38;
        internal static double WordPast(double size) => size * .4;

        internal static List<double[]> Wordmark(double wide, double high, double size, string key)
        {
            double k = size / TitleSize, back = WordBack(TitleSize);
            var shapes = Shapes(wide / k + back + WordPast(TitleSize), high / k, key, .2, back);
            foreach (double[] p in shapes)
                for (int i = 0; i < p.Length; i += 2) { p[i] = (p[i] - back) * k; p[i + 1] *= k; }
            return shapes;
        }

        internal static List<double[]> Behind(double w, double h, string key) => Shapes(w, h, key, 0, 0);

        // A stroke behind a word of a name (back is above 0), or behind a heading.
        private static List<double[]> Shapes(double w, double h, string key, double fray, double back)
        {
            double[] v = Look(key);
            var r = Random(Hash("ends " + key));
            double U(double a, double b) => a + (b - a) * r();
            var shapes = new List<double[]>();
            bool stray = h >= 18, word = back > 0;
            double top = stray ? Math.Max(1.6, h * (.095 + .035 * fray)) : .6, tilt = v[6] * Math.Min(h * .1, w * .02);
            double left = word ? back : 7, right = word ? WordPast(TitleSize) - 1.5 : 8;
            void Add(params double[] p)
            {
                for (int i = 0; i < p.Length; i += 2) p[i + 1] = Within(p[i + 1] + tilt * (.5 - p[i] / w), 0, h);
                shapes.Add(p);
            }

            // The body, solid behind the words.
            double x0 = left, x1 = w - right;
            int n = Math.Max(3, (int)((x1 - x0) / 18));
            var body = new List<double>();
            for (int i = 0; i <= n; i++) { body.Add(x0 + (x1 - x0) * i / n); body.Add(top + (i == 0 || i == n ? 0 : U(-.6, .4))); }
            for (int i = n; i >= 0; i--) { body.Add(x0 + (x1 - x0) * i / n); body.Add(h - top + (i == 0 || i == n ? 0 : U(-.4, .6))); }
            Add(body.ToArray());

            double Round(double x) => Math.Floor(x + .5);
            double most = Math.Min(9 + Round(2 * fray), Math.Max(5, Round((h - 2 * top) / 2.1)));
            for (int a = 0; a < 2; a++)
            {
                int m = (int)Math.Max(4, Round(most * v[2 + a])), shape = (int)v[4 + a];
                double step = (h - 2 * top) / m, root = a == 1 ? x1 : x0, sign = a == 1 ? 1 : -1;
                double longest = a == 1 ? right : left;
                if (!word) longest /= shape == 5 ? 1.2 : 1.05;
                int odd = r() < .5 ? 0 : 1, lone = (int)(r() * m);
                for (int i = 0; i < m; i++)
                {
                    double t = (double)i / (m - 1), c = Math.Abs(2 * t - 1);
                    double e = shape switch { 0 => U(.2, 1), 1 => 1.05 - .65 * t, 2 => .4 + .65 * t, 3 => 1.05 - .6 * c, 4 => .45 + .6 * c, _ => i == lone ? 1.2 : U(.25, .6) };
                    if (shape is > 0 and < 5) e *= i % 2 == odd ? U(.4, .6) : U(.85, 1.05);
                    if (i == 0 || i == m - 1) e = Math.Min(e, .85);
                    if (word) e = shape == 5 && i != lone ? U(.35, .8) : Within(e, .3, 1);
                    // The left end is drawn the other way round, so both ends turn like the body and overlaps never cut a hole.
                    double y = top + step * (i + .5), tip = root + sign * longest * e, half = step * .53 * sign, end = step * (.3 - .05 * fray) * sign, neck = root + sign * longest * Math.Min(.12, e * .5);
                    if (word && a == 0)
                    {
                        // Every other strand is only a tooth of the ink's edge. The rest are thin from the start, with clear gaps.
                        if (shape == 5 ? i != lone && i % 2 == odd : i % 2 == odd) { Add(root + 1, y + step * .5, root - 1.2, y, root + 1, y - step * .5); continue; }
                        Add(root + 1, y + step * .5, root - 1.4, y + .55, tip, y + .3, tip, y - .3, root - 1.4, y - .55, root + 1, y - step * .5);
                        continue;
                    }
                    Add(root - sign, y - half, neck, y - half, tip - sign, y - end, tip, y, tip - sign, y + end, neck, y + half, root - sign, y + half);
                }
            }

            // Thin streaks beside the upper and lower edge.
            if (stray)
                for (int below = 0; below < 2; below++)
                    for (int k = 0; k < (int)v[7 + below]; k++)
                    {
                        double a = U(x0, x0 + (x1 - x0) * .7), b = Math.Min(x1, a + (x1 - x0) * U(.15, .5)), t = .9;
                        double y = k % 2 == 0 ? top - .5 : .1;
                        if (below == 1) y = h - y - t;
                        Add(a, y + t / 2, a + 3, y, b - 3, y, b, y + t / 2, b - 3, y + t, a + 3, y + t);
                    }
            return shapes;
        }
    }
}
#endif
