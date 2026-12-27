using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
#if NET48 || WINDOWS
using BorderBase = System.Windows.Controls.Border;
#else
using BorderBase = KillerFamily.Compat.DrawnBorder;   // Avalonia seals its own Border's drawing
#endif

namespace KillerBench.Controls
{
    /// <summary>
    /// 98SE's tab above a page, as Windows 98 draws its property sheets: raised, white along the left and the top, #808080
    /// and black down the right, the two top corners cut. It is KillerScan's drawing (its Shell/RetroTabs.cs) as a control
    /// for a tab template. A closed tab stands two lines lower than the open one and ends where the page begins. The open
    /// one is two lines wider than its place on each side, lies over its neighbors, and covers the page's two raised edge
    /// lines, so it runs into the page. The bottom strip's tabs are TabSurfaceBorder's (RetroBottomEdges).
    /// </summary>
    /// <remarks>
    /// Put it first in the template over the tab's whole place, from the open tab's top down to two lines into the page,
    /// with the icon and the title over it, and raise the open tab's Panel.ZIndex. The strip needs TitleTabs.ClassicOverhang
    /// free at both ends. Everything is drawn on whole pixels in the page's own lines, whatever the display's scale and the
    /// app size, so <see cref="Page"/> has to be the element whose top edge the tab runs into.
    /// </remarks>
    public sealed class RetroTabFace : BorderBase
    {
        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
            nameof(IsOpen), typeof(bool), typeof(RetroTabFace), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>This tab's page is the one that shows.</summary>
        public bool IsOpen { get => GetValue(IsOpenProperty) is true; set => SetValue(IsOpenProperty, value); }

        public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
            nameof(Page), typeof(FrameworkElement), typeof(RetroTabFace), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>The page under the strip. Without one it starts two lines above the tab's foot.</summary>
        public FrameworkElement? Page { get => GetValue(PageProperty) as FrameworkElement; set => SetValue(PageProperty, value); }

        // Where the tab stands on the screen, in pixels: its corner, one of its units, and the page's top edge.
        private (double X, double Y, double Unit, double PageTop) _at = (0, 0, 1, double.NaN);

        public RetroTabFace()
        {
            IsHitTestVisible = false;
            // The strip moves with the window's width and the page with the app size, without the tab being laid out again.
            Loaded += (_, _) => { LayoutUpdated -= OnLayoutUpdated; LayoutUpdated += OnLayoutUpdated; Place(); };
            Unloaded += (_, _) => LayoutUpdated -= OnLayoutUpdated;
        }

        private void OnLayoutUpdated(object? sender, EventArgs e) => Place();

        private void Place()
        {
            var at = _at;
            try
            {
                if (PresentationSource.FromVisual(this) is not { RootVisual: { } root }) return;
                double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
                GeneralTransform toRoot = TransformToVisual(root);
                Point corner = toRoot.Transform(new Point(0, 0)), across = toRoot.Transform(new Point(1, 0));
                // From right to left the tab is mirrored, and its left edge is the one on the right.
                double way = across.X < corner.X ? -1 : 1, top = double.NaN;
                if (Page is { } page && PresentationSource.FromVisual(page) != null)
                    top = Math.Round(page.TransformToAncestor(root).Transform(new Point(0, 0)).Y * dpi, 3);
                at = (Math.Round(corner.X * dpi * way, 3), Math.Round(corner.Y * dpi, 3), Math.Round((across.X - corner.X) * way * dpi, 5), top);
            }
            catch (InvalidOperationException) { return; }   // not in the same tree yet
            if (at.Equals(_at) || !(at.Unit > 0)) return;
            _at = at;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            DrawingContext dc = drawingContext;
            var (x, y, unit, pageTop) = _at;
            // One of the page's edge lines, in pixels.
            double line = Math.Max(1, Math.Round(unit));
            bool open = IsOpen;
            double left = Math.Round(x) - (open ? 2 * line : 0), right = Math.Round(x + RenderSize.Width * unit) + (open ? 2 * line : 0);
            double page = double.IsNaN(pageTop) ? Math.Round(y + RenderSize.Height * unit) - 2 * line : Math.Round(pageTop);
            double top = Math.Round(y) + (open ? 0 : 2 * line), foot = open ? page + 2 * line : page;
            if (right - left < 6 * line || page - top < 3 * line) return;
#if NET48 || WINDOWS
            // Snapping would move an edge that is on a whole pixel already by as much as the tab's own edge is off one.
            dc.PushGuidelineSet(NoGuides);
#endif
            void Px(Brush? b, double l, double t, double r, double e)
            {
                if (b != null && r > l && e > t) dc.DrawRectangle(b, null, new Rect((l - x) / unit, (t - y) / unit, (r - l) / unit, (e - t) / unit));
            }
            Brush? face = Find(open ? "ContentPaneBrush" : "TabInactiveBrush"), light = Find("BevelLightBrush"), inner = Find("BevelInnerLightBrush");
            Brush? shadow = Find("BevelDarkBrush"), dark = Find("BevelOuterDarkBrush");

            // The top row loses two pixels at each end and the row under it one, so the strip shows outside the diagonal.
            Px(face, left + 2 * line, top, right - 2 * line, top + line);
            Px(face, left + line, top + line, right - line, top + 2 * line);
            Px(face, left, top + 2 * line, right, foot);

            Px(light, left + 2 * line, top, right - 2 * line, top + line);              // top, outer
            Px(light, left + line, top + line, left + 2 * line, top + 2 * line);        // left corner
            Px(inner, left + 2 * line, top + line, right - 2 * line, top + 2 * line);   // top, inner
            Px(dark, right - 2 * line, top + line, right - line, top + 2 * line);       // right corner
            Px(light, left, top + 2 * line, left + line, foot);                         // left, outer
            Px(inner, left + line, top + 2 * line, left + 2 * line, foot);              // left, inner
            if (!open)
            {
                Px(shadow, right - 2 * line, top + 2 * line, right - line, foot);       // right, inner
                Px(dark, right - line, top + 2 * line, right, foot);                    // right, outer
            }
            else
            {
                // The right edge meets the page's two top lines on a stairstep, outer to outer and inner to inner.
                Px(dark, right - line, top + 2 * line, right, page);                    // right, outer
                Px(shadow, right - 2 * line, top + 2 * line, right - line, page + line);// right, inner
                Px(light, right - line, page, right, page + line);                      // page top, outer
                Px(inner, right - 2 * line, page + line, right, page + 2 * line);       // page top, inner
            }
#if NET48 || WINDOWS
            dc.Pop();
#endif
        }

        private Brush? Find(string key) => TryFindResource(key) as Brush;

#if NET48 || WINDOWS
        private static readonly GuidelineSet NoGuides = (GuidelineSet)new GuidelineSet().GetAsFrozen();
#endif
    }
}
