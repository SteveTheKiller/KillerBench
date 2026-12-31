using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KillerBench.Services;

namespace KillerBench.Shell;

public partial class MainWindow
{
    // One menu for each button, for as long as the window lives, so that a second click closes it (FlyoutPlacement). The handler
    // that opens it on a right click comes after that, so it can't stand in the XAML.
    private void InitializeRailMenus()
    {
        languageMenu.Template = ThemeFlyout.Template;
        languageMenu.ItemContainerStyle = (Style)FindResource("PanelMenuItem");
        LangButton.ContextMenu = languageMenu;
        Controls.FlyoutPlacement.CloseOnSecondClick(languageMenu, LangButton);
        Controls.FlyoutPlacement.CloseOnSecondClick(ThemeFlyout, ThemeButton);
        LangButton.ContextMenuOpening += RailMenu_Opening;
        ThemeButton.ContextMenuOpening += RailMenu_Opening;
        // In a low window they scroll. They open at the top, or further down where the row in use would be out of sight.
        foreach (var menu in new[] { ThemeFlyout, languageMenu })
        {
            menu.Opened += (_, _) =>
            {
                Below<ScrollViewer>(menu).FirstOrDefault()?.ScrollToTop();
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => Below<RadioButton>(menu).FirstOrDefault(row => row.IsChecked == true)?.BringIntoView());
            };
            // The room under the last row is 7 px, with 98SE's thicker edges a little more. No bar for that alone.
            menu.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) =>
            {
                if (Below<ScrollViewer>(menu).FirstOrDefault() is { } area)
                    area.VerticalScrollBarVisibility = area.ExtentHeight - area.ViewportHeight > 10 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden;
            }));
#if !WINDOWS
            // WPF scrolls to a row the arrow keys reach. Not for a click, which would lose the row under the mouse.
            menu.AddHandler(Avalonia.Input.InputElement.GotFocusEvent, (_, e) =>
            {
                if (e.NavigationMethod != Avalonia.Input.NavigationMethod.Pointer && e.Source is FrameworkElement row and not MenuItem) row.BringIntoView();
            }, handledEventsToo: true);
#endif
        }
    }
    private static IEnumerable<T> Below<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) yield return found;
            foreach (var deeper in Below<T>(child)) yield return deeper;
        }
    }
    private void RailMenu_Opening(object sender, ContextMenuEventArgs e)
    {
        e.Handled = true;
        if (sender == LangButton) OnLanguages(sender, new RoutedEventArgs());
        else OnThemes(sender, new RoutedEventArgs());
    }

    private bool syncingTheme;
    private readonly ContextMenu languageMenu = new();
    private static readonly (Locale Loc, string Name, string Code)[] Languages =
        [
            (Locale.EnUS, "English",     "en-US"),
            (Locale.Ar,   "العربية",     "ar"),
            (Locale.Bn,   "বাংলা",        "bn"),
            (Locale.CsCZ,  "Čeština",     "cs-CZ"),
            (Locale.De,   "Deutsch",     "de-DE"),
            (Locale.Es,   "Español",     "es"),
            (Locale.FaIR, "فارسی",       "fa-IR"),
            (Locale.Fr,   "Français",    "fr-FR"),
            (Locale.HeIL, "עברית",       "he-IL"),
            (Locale.HiIN, "हिन्दी",        "hi-IN"),
            (Locale.HuHU, "Magyar",       "hu-HU"),
            (Locale.IdID, "Bahasa Indonesia", "id-ID"),
            (Locale.ItIT,  "Italiano",     "it-IT"),
            (Locale.JaJP,  "日本語",       "ja-JP"),
            (Locale.KkKZ, "Қазақша",     "kk-KZ"),
            (Locale.KoKR, "한국어",       "ko-KR"),
            (Locale.NbNO, "Norsk bokmål",       "nb-NO"),
            (Locale.NlNL, "Nederlands",    "nl-NL"),
            (Locale.PlPL, "Polski",       "pl-PL"),
            (Locale.PtBR, "Português (Brasil)",      "pt-BR"),
            (Locale.RuRU, "Русский",      "ru-RU"),
            (Locale.SlSI, "Slovenščina",   "sl-SI"),
            (Locale.SvSE, "Svenska",       "sv-SE"),
            (Locale.ThTH, "ไทย",           "th-TH"),
            (Locale.TrTR, "Türkçe",      "tr-TR"),
            (Locale.UkUA, "Українська",  "uk-UA"),
            (Locale.UrPK, "اردو",        "ur-PK"),
            (Locale.ViVN, "Tiếng Việt",  "vi-VN"),
            (Locale.ZhCN, "中文 (简体)",  "zh-CN"),
            (Locale.ZhTW, "中文 (繁體)",  "zh-TW"),
        ];

    private void OnThemes(object sender, RoutedEventArgs e)
    {
        if (ThemeFlyout.IsOpen) { ThemeFlyout.IsOpen = false; return; }
        syncingTheme = true;
        foreach (RadioButton radio in ThemeSubmenu.Children.OfType<RadioButton>())
            radio.IsChecked = Enum.TryParse<Theme>(radio.Tag as string, out var theme) && theme == ThemeManager.Current;
        syncingTheme = false;
        FilmGrainCheck.IsChecked = FilmGrain.Enabled;
        FilmGrainCheck.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Resource("Str_Theme_FilmGrain"), "Alt+Shift+G");
        KillerIconsCheck.IsChecked = KillerIcons.Enabled;
        KillerIconsCheck.ToolTip = Resource(KillerIcons.TipKey);
        UpdateAccentStrip(false);
        OpenFamilyMenu(ThemeFlyout, ThemeButton);
    }
    // Film Grain on or off for every surface (Services/FilmGrain.cs).
    private void OnFilmGrain(object sender, RoutedEventArgs e) => FilmGrain.Set(FilmGrainCheck.IsChecked == true);
    // Alt+Shift+G: Film Grain on or off, kept in step with the theme menu's check box.
    private void ToggleFilmGrain()
    {
        FilmGrain.Set(!FilmGrain.Enabled);
        FilmGrainCheck.IsChecked = FilmGrain.Enabled;
    }
    // The Killer icons for files and folders in the file picker, or the system's own (Icons/KillerIcons.cs).
    private void OnKillerIcons(object sender, RoutedEventArgs e) => KillerIcons.Set(KillerIconsCheck.IsChecked == true);
    private void OnThemeSelected(object sender, RoutedEventArgs e)
    {
        if (syncingTheme || sender is not RadioButton { Tag: string name } || !Enum.TryParse<Theme>(name, out var theme)) return;
        CrossFade(() => ThemeManager.Apply(theme));
        UpdateAccentStrip(true);
    }
    /// <summary>Changes the window's look and fades the old one into the new one.</summary>
    private void CrossFade(Action change)
    {
        void Change()
        {
            change();
            // Trash Polka draws a new accent's ink on worker threads. The picture of the new look waits for it.
            Controls.ThemeMotif.FinishComposes();
        }
        if (Content is FrameworkElement page) Controls.ThemeTransition.CrossFade(page, Change);
        else Change();
    }
    private void UpdateAccentStrip(bool animate)
    {
        if (AccentStripHost is null) return;
        bool show = ThemeManager.SupportsAccents(ThemeManager.Current);
        // 7 gap from the divider, the 26px pill and its 2px right margin, with no slack, so the
        // pill's right edge lands 8px inside the card.
        double target = show ? 35 : 0;
        if (animate) AnimateWidth(AccentStripHost, target); else { AccentStripHost.BeginAnimation(WidthProperty, null); AccentStripHost.Width = target; }
        if (!show) return;
        string family = ThemeLabel(ThemeManager.Current);
        var palette = new ResourceDictionary { Source = new Uri($"pack://application:,,,/KillerBench;component/Themes/{family}.xaml") };
        Accent[] order = [Accent.Red, Accent.Orange, Accent.Yellow, Accent.Green, Accent.Teal, Accent.Blue, Accent.Purple, Accent.Magenta];
        Controls.CutFace[] dots = [AccentStripDot0, AccentStripDot1, AccentStripDot2, AccentStripDot3, AccentStripDot4, AccentStripDot5, AccentStripDot6, AccentStripDot7];
        for (int i = 0; i < dots.Length; i++)
        {
            var accent = order[i];
            // The accent a family bakes into its base palette has no overlay of its own. Trash Polka's swatches are its
            // overlays' SelectionBg: Blood, Ember, Ochre, Moss, Teal, Cobalt, Violet and Rose.
            var colors = accent.ToString() == ThemeAccentRules.BakedAccent(family) ? palette : new ResourceDictionary { Source = new Uri($"pack://application:,,,/KillerBench;component/Themes/Accents/{family}/{accent}.xaml") };
            dots[i].Tag = accent;
            dots[i].SetResourceReference(FrameworkElement.ToolTipProperty, "Str_Accent_" + accent);
            // Each pill shows its accent the way a selection does (KillerNotes): the palette's own
            // SelectionBg gradient. 98SE keeps its flat Win98 swatches.
            dots[i].Background = ThemeManager.Current == Services.Theme.SE98
                ? (accent == Accent.Yellow
                    ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EAD900"))
                    : colors["PrimaryBrush"] as Brush)
                : colors["SelectionBg"] as Brush;
            if (dots[i].RenderTransform is not ScaleTransform)
            {
                dots[i].RenderTransformOrigin = GradientPoint.At(0.5, 0.5);
                dots[i].RenderTransform = new ScaleTransform();
                dots[i].MouseEnter += (_, _) => RingAccentStrip();
                dots[i].MouseLeave += (_, _) => RingAccentStrip();
            }
            dots[i].Focusable = true;
            dots[i].KeyDown -= OnAccentKey;
            dots[i].KeyDown += OnAccentKey;
        }
        RingAccentStrip();
    }

    // The ring marks the chosen accent and follows the mouse, and the pill under the mouse grows
    // a little (KillerNotes). Its edges are raised like every other piece's, inside the ring (AccentStripPiece). 98SE stays flat.
    private void RingAccentStrip()
    {
        var ring = (Brush)FindResource("TextBrush");
        var chosen = ThemeManager.AccentChoiceFor(ThemeManager.Current);
        Controls.CutFace[] dots = [AccentStripDot0, AccentStripDot1, AccentStripDot2, AccentStripDot3, AccentStripDot4, AccentStripDot5, AccentStripDot6, AccentStripDot7];
        foreach (var dot in dots)
        {
            dot.BorderBrush = dot.IsMouseOver || (dot.Tag is Accent accent && accent == chosen) ? ring : Brushes.Transparent;
            bool pop = dot.IsMouseOver && ThemeManager.Current != Services.Theme.SE98;
            if (dot.RenderTransform is ScaleTransform scale)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                    new DoubleAnimation(pop ? 1.06 : 1, Controls.Anim.Length(Controls.Anim.HoverMs)));
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                    new DoubleAnimation(pop ? 1.03 : 1, Controls.Anim.Length(Controls.Anim.HoverMs)));
            }
        }
    }
    private void OnAccentKey(object? sender, KeyEventArgs e)
    {
        if ((e.Key is Key.Enter or Key.Space) && sender is Controls.CutFace { Tag: Accent accent })
        { CrossFade(() => ThemeManager.ApplyAccent(ThemeManager.Current, accent)); UpdateAccentStrip(false); e.Handled = true; }
    }
    private void OnAccentSelected(object sender, MouseButtonEventArgs e)
    {
        if (sender is Controls.CutFace { Tag: Accent accent })
        { CrossFade(() => ThemeManager.ApplyAccent(ThemeManager.Current, accent)); UpdateAccentStrip(false); e.Handled = true; }
    }
    // Theme and language are the big rail menus, so they open in the page's corner beside the
    // sidebar whatever button opens them (FlyoutPlacement). ContentPane holds the sidebar too,
    // so FlyoutCorner stands for the page.
    private void OpenFamilyMenu(ContextMenu menu, Button anchor)
    {
        Controls.FlyoutPlacement.UsePane(FlyoutCorner);
        Controls.FlyoutPlacement.Attach(menu, null);
        menu.IsOpen = true;
    }
    private void OnLanguages(object sender, RoutedEventArgs e)
    {
        if (languageMenu.IsOpen) { languageMenu.IsOpen = false; return; }
        languageMenu.Items.Clear();
        languageMenu.FlowDirection = LayoutDirection.Current;
        // KillerUI's language menu: each hover row sits 8px from the card's outer edge, and the
        // divider sits 8px from the hover boxes on both sides.
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(15, 7, 5, 7) };
        // 226 = the old 200 plus the 18px flag and its 8px gap, so long names keep their room.
        var left = new StackPanel { Width = 226 };
        var right = new StackPanel { Width = 226 };
        var divider = new Border
        {
            Width = 1,
            Margin = new Thickness(6, 8, 16, 8),
            Opacity = 0.18,
            IsHitTestVisible = false,
            OpacityMask = new LinearGradientBrush
            {
                StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(0, 1),
                GradientStops =
                {
                    new GradientStop(Colors.Transparent, 0),
                    new GradientStop(Colors.Black, 0.15),
                    new GradientStop(Colors.Black, 0.85),
                    new GradientStop(Colors.Transparent, 1),
                },
            },
        };
        divider.SetResourceReference(Border.BackgroundProperty, "TextBrush");
        panel.Children.Add(left);
        panel.Children.Add(divider);
        panel.Children.Add(right);
        int split = (Languages.Length + 1) / 2;
        int index = 0;
        foreach (var (locale, name, code) in Languages)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var flag = KillerBench.Controls.LanguageFlags.Badge(locale);
            flag.Margin = new Thickness(0, 0, 8, 0);
            grid.Children.Add(flag);
            // The row's own font (UiFont already falls back for other scripts), so the ring centers on the capitals.
            var nameBlock = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center };
            // Each name reads in its own language's direction, so the Brazilian Portuguese name keeps
            // its parentheses in a right-to-left menu and the Arabic name keeps its order in a left-to-right one.
            nameBlock.FlowDirection = LayoutDirection.For(new System.Globalization.CultureInfo(code));
            Grid.SetColumn(nameBlock, 1);
            grid.Children.Add(nameBlock);
            var codeBlock = new TextBlock { Text = code, Margin = new Thickness(12,0,0,0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            codeBlock.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            Grid.SetColumn(codeBlock, 2);
            grid.Children.Add(codeBlock);
            var radio = new RadioButton { Style = (Style)FindResource("ThemeRadio"), GroupName = "LangGroup", Content = grid, Tag = locale, IsChecked = LocaleManager.Current == locale };
            radio.Checked += (_, _) =>
            {
                var before = LayoutDirection.Current;
                LocaleManager.Apply(locale);
                RefreshLanguage();
                Report(Controls.LocalizedText.Format("Str_Language_Changed", name));
                // The family rule: the menu stays open after a pick, so languages can be compared without reopening
                // it. The window turns with the language, but the open menu is a popup of its own that keeps its old
                // direction and corner, so a pick across reading directions turns it and places it again on the
                // rail's new side, still open. It is never closed and reopened for this: reopened under the click
                // that picked, it came back on screen with IsOpen already false, so nothing could close it.
                if (LayoutDirection.Current != before && languageMenu.IsOpen)
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
                    {
                        if (!languageMenu.IsOpen) return;   // closed meanwhile (Esc, a click away): leave it closed
                        languageMenu.FlowDirection = LayoutDirection.Current;
                        Controls.FlyoutPlacement.UsePane(FlyoutCorner);
                        Controls.FlyoutPlacement.Attach(languageMenu, null);
                        // A popup works out its place again whenever an offset changes.
                        languageMenu.HorizontalOffset = 1;
                        languageMenu.HorizontalOffset = 0;
                    });
            };
            (index++ < split ? left : right).Children.Add(radio);
        }
        // The rows' 8px gap is for between rows; under the last one it would double the bottom edge.
        foreach (var column in new[] { left, right })
            if (column.Children.Count > 0 && column.Children[^1] is FrameworkElement last)
                last.Margin = new Thickness(last.Margin.Left, last.Margin.Top, last.Margin.Right, 0);
        languageMenu.Items.Add(panel);
        OpenFamilyMenu(languageMenu, LangButton);
    }
}
