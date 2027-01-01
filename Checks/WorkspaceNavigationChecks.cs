using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.IO;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;

internal static class WorkspaceNavigationChecks
{
    internal static int Run()
    {
        IsolatedDesktop.Verify();
        Preferences.FilePath = Path.Combine(Path.GetTempPath(), "toolbar-settings-" + Guid.NewGuid().ToString("N") + ".json");
        Preferences.Load();
        Preferences.Set("ToolbarIconSize", "Large");
        Preferences.Set("ToolbarLabels", "Under");
        Preferences.Save();
        Preferences.Load();
        var application = new Application();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.Initialize();

        var window = new MainWindow { ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.Show();
            Settle(window);

            Require(window.FindName("SidebarButton") is null,
                "The utility rail has no obsolete sidebar chevron.");
            var navigation = Find<ListBox>(window, "WorkspaceNavigation");
            var destinations = navigation.Items.OfType<ListBoxItem>().ToArray();
            // The sidebar replaced the title-bar tabs; the hidden list stays as the page model it drives.
            Require(!navigation.IsVisible && navigation.IsEnabled, "The title-bar tabs are gone and the page model stays enabled.");
            Require(navigation.Items.Count == 3 && destinations.Select(item => item.Tag as string)
                .SequenceEqual(new[] { "Overview", "Tools", "History" }) &&
                window.FindName("InvestigatePage") is null && window.FindName("InvestigationAreas") is null,
                "The page model keeps Overview, Tools and History in order, and the Investigate page is gone.");
            var sidebarPanel = Find<FrameworkElement>(window, "LeftPanel");
            var homeRow = Find<Button>(window, "SidebarHome");
            var historyRow = Find<Button>(window, "SidebarHistory");
            var areaRows = Find<ListBox>(window, "CategoryList");
            Require(sidebarPanel.IsVisible && homeRow.IsVisible && historyRow.IsVisible && areaRows.IsVisible &&
                    homeRow.TranslatePoint(new Point(), window).Y < areaRows.TranslatePoint(new Point(), window).Y &&
                    areaRows.TranslatePoint(new Point(0, areaRows.ActualHeight), window).Y <= historyRow.TranslatePoint(new Point(), window).Y + 1,
                "One sidebar lists Home, then every area, then History.");
            Require(Find<ItemsControl>(window, "SymptomChips").Items.Count == 6,
                "Home keeps the six symptoms for search and shortcuts; the machine parts are their buttons.");
            VerifyToolbar(window);
            var titleSearch = Find<TextBox>(window, "TitleSearchBox");
            titleSearch.Text = "network";
            DateTime searchDeadline = DateTime.UtcNow.AddSeconds(4);
            while (window.FindName("TitleSearchResults") is not ListBox { Items.Count: > 0 } && DateTime.UtcNow < searchDeadline)
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var searchResults = Find<ListBox>(window, "TitleSearchResults");
            Require(searchResults.Items.Count > 0, "Typing in title search finds diagnostic areas and tools.");
            titleSearch.Clear();
            var map = Find<ListBox>(window, "SystemAreas");
            var mapItem = (FrameworkElement)map.ItemContainerGenerator.ContainerFromIndex(0);
            Require(mapItem is { ActualWidth: >= 24, ActualHeight: >= 24 } && mapItem.ToolTip is not null,
                "Each hardware part on the map is a real click target with a name on hover. Size: " + mapItem.RenderSize);
            if (SystemParameters.WorkArea.Height >= 780)
                Require(Find<ScrollViewer>(window, "OverviewScroll").ScrollableHeight < 1,
                    "The initial window fits the entire map on a work area that supports its default height. Overflow: " + Find<ScrollViewer>(window, "OverviewScroll").ScrollableHeight);
            window.Width = 1280;
            window.Height = 1000;
            Settle(window);
            var mapPane = Find<FrameworkElement>(window, "OverviewPage");
            // Home: the machine sits on the pane's floor with the monitor flush with the tower's base, and the gauge,
            // status, symptoms and actions fill the space above the monitor. Nothing sits in a band of its own.
            var chips = Find<FrameworkElement>(window, "SymptomChips");
            var spot = Find<FrameworkElement>(window, "OverviewHeroSpot");
            var gauge = Find<FrameworkElement>(window, "OverviewGaugeSpot");
            var actions = Find<FrameworkElement>(window, "OverviewMapActions");
            var drawn = FindVisual<KillerBench.Controls.MachineMapPanel>(map)!;
            Require(chips.IsDescendantOf(spot) && gauge.IsDescendantOf(spot) && actions.IsDescendantOf(spot), "The gauge, question and actions sit together at the top of Home.");
            var scroll = Find<ScrollViewer>(window, "OverviewScroll");
            // Home opens at 100%: nothing between the question and the page scales it, so the text is its real size.
            for (DependencyObject? up = chips; up is not null && up != mapPane; up = System.Windows.Media.VisualTreeHelper.GetParent(up))
                Require(up is not Viewbox { StretchDirection: not StretchDirection.UpOnly }, "No Viewbox shrinks the Home question; it may only grow.");
            var question = Find<TextBlock>(window, "SymptomQuestion");
            Rect asked = question.TransformToVisual(window).TransformBounds(new Rect(question.RenderSize));
            Require(question.IsVisible && asked.Height >= question.FontSize, "The question renders at full size. Height " + asked.Height);
            // The machine parts are the problem buttons: five parts name their problem on hover, with no separate card row.
            Require(!Find<ItemsControl>(window, "SymptomChips").IsVisible, "Home has no separate card row; the machine parts are the buttons.");
            int labelled = 0;
            foreach (var part in map.Items)
                if (map.ItemContainerGenerator.ContainerFromItem(part) is ListBoxItem { ToolTip: string tip } && tip.Contains('\n')) labelled++;
            Require(labelled == 5, "Five machine parts name their problem on hover. Labelled: " + labelled);
            // The header is a row across the whole pane, directly above the machine; the monitor stands level with the tower.
            Rect block = spot.TransformToVisual(drawn).TransformBounds(new Rect(spot.RenderSize));
            Rect screen = drawn.ScreenRect, tower = drawn.TowerRect;
            Require(block.Bottom <= Math.Min(screen.Top, tower.Top) && Math.Min(screen.Top, tower.Top) - block.Bottom <= 40 && block.Width >= map.ActualWidth - 2,
                "The header spans the pane just above the machine. Header " + block + ", screen " + screen + ", tower " + tower);
            Require(Math.Abs(screen.Top - tower.Top) <= 40 * tower.Height / 424,
                "The monitor stands level with the tower, leaving no strip above it. Screen top " + screen.Top + ", tower top " + tower.Top);
            Require(map.ActualWidth - (tower.Right - screen.Left) <= 60 || tower.Top <= 4,
                "The machine stays as big as the pane allows. Machine " + (tower.Right - screen.Left) + " in " + map.RenderSize);
            double mapBottom = map.TranslatePoint(new Point(0, map.ActualHeight), scroll).Y;
            Require(scroll.ScrollableHeight < 1 && scroll.ActualHeight - mapBottom <= 24 && map.ActualHeight - tower.Bottom <= 8,
                "The machine stands on the pane's floor with no empty band under it. Tower bottom " + tower.Bottom + " of " + map.ActualHeight);
            Require(Find<TextBlock>(window, "SymptomHint").IsVisible && !Find<TextBlock>(window, "OverviewDetail").IsVisible && !Find<TextBlock>(window, "OverviewHeadline").IsVisible,
                "Before any check, Home shows the question and one hint line, never the hint twice.");
            // At any size the header wraps inside its row, never clips, and the header plus machine fill the pane with no band.
            foreach (var (sizeWidth, sizeHeight) in new[] { (1025d, 560d), (1280d, 1000d), (1600d, 1000d) })
            {
                window.Width = sizeWidth;
                window.Height = sizeHeight;
                Settle(window);
                var heroText = Find<FrameworkElement>(window, "OverviewHero");
                Rect heroBox = heroText.TransformToVisual(spot).TransformBounds(new Rect(heroText.RenderSize));
                Require(heroBox.Left >= -1 && heroBox.Right <= spot.ActualWidth + 1 && heroBox.Top >= -1 && heroBox.Bottom <= spot.ActualHeight + 1,
                    $"At {sizeWidth}x{sizeHeight} the header fits its row. Header {heroBox}, row {spot.RenderSize}");
                Require(spot.ActualHeight - heroBox.Height <= 24 || spot.ActualWidth - heroBox.Width <= 24,
                    $"At {sizeWidth}x{sizeHeight} the header fills its row in one direction. Header {heroBox}, row {spot.RenderSize}");
                double floor = drawn.TransformToVisual(scroll).Transform(new Point(0, drawn.TowerRect.Bottom)).Y;
                Require(scroll.ScrollableHeight < 1 && scroll.ViewportHeight - floor <= 24,
                    $"At {sizeWidth}x{sizeHeight} the machine stands on the pane's floor. Floor {floor} of {scroll.ViewportHeight}");
            }
            window.Width = 1025;
            window.Height = 780;
            Settle(window);
            {
                Preferences.Set("AppScale", "1.5");
                // A first launch has no place to open at, and an earlier window here has saved one.
                ThemeManager.SetSetting("WindowPlacement", "");
                var enlarged = new MainWindow { ShowActivated = false, ShowInTaskbar = false };
                try
                {
                    double preferredHeight = enlarged.Height;
                    Require(preferredHeight >= enlarged.MinHeight, $"Saved 150% scale asks for a window of {enlarged.Width:0}x{preferredHeight:0}.");
                    enlarged.Show();
                    Settle(enlarged);
                    if (SystemParameters.WorkArea.Height >= preferredHeight)
                        Require(Find<ScrollViewer>(enlarged, "OverviewScroll").ScrollableHeight < 1,
                            $"First launch fits the map at saved 150% scale when the work area permits it. {Find<ScrollViewer>(enlarged, "OverviewScroll").ScrollableHeight:0.#} are left to scroll in {enlarged.ActualWidth:0}x{enlarged.ActualHeight:0}, asked for {preferredHeight:0}.");
                }
                finally { enlarged.Close(); Preferences.Set("AppScale", "1"); }
            }

            var overview = Find<FrameworkElement>(window, "OverviewPage");
            var options = Find<FrameworkElement>(window, "ConsoleBank");
            var categories = Find<FrameworkElement>(window, "LeftPanel");
            var evidence = Find<FrameworkElement>(window, "TerminalPanel");
            var categoryItems = Find<ListBox>(window, "CategoryList");
            Require(navigation.SelectedItem == destinations[0] && overview.IsVisible && categories.IsVisible &&
                    !evidence.IsVisible && !options.IsVisible && SideTabFace.GetIsOpen(homeRow) && categoryItems.Tag is null,
                "Startup opens Home beside the sidebar, with Home the only open tab.");
            Require(((Border)overview).CornerRadius == default, "A page has square corners.");

            var secondCategory = (FrameworkElement)categoryItems.ItemContainerGenerator.ContainerFromIndex(1);
            categoryItems.SelectedIndex = 1;
            categoryItems.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent, Source = secondCategory });
            Settle(window);
            Require(navigation.SelectedItem == destinations[1] && options.IsVisible && !overview.IsVisible &&
                    Equals(categoryItems.Tag, "active") && SideTabFace.GetIsOpen(secondCategory) &&
                    !SideTabFace.GetIsOpen(homeRow) && !SideTabFace.GetIsOpen(historyRow),
                "Clicking an area in the sidebar opens its page and only that area's tab.");
            var firstCategory = (FrameworkElement)categoryItems.ItemContainerGenerator.ContainerFromIndex(0);
            Require(secondCategory.TranslatePoint(new Point(), window).Y > firstCategory.TranslatePoint(new Point(), window).Y &&
                    categories.TranslatePoint(new Point(categories.ActualWidth, 0), window).X <= options.TranslatePoint(new Point(), window).X + 1,
                "Areas run down the sidebar to the left of the area page.");

            homeRow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(navigation.SelectedItem == destinations[0] && overview.IsVisible && !evidence.IsVisible && !options.IsVisible &&
                    SideTabFace.GetIsOpen(homeRow) && !SideTabFace.GetIsOpen(secondCategory),
                "Home in the sidebar restores the Home page alone, with no evidence beside it.");

            var areas = Find<ListBox>(window, "SystemAreas");
            Require(areas.Items.Count == 12, "The system map exposes every existing tool category.");
            var machine = VisualElements(areas).OfType<KillerBench.Controls.MachineMapPanel>().SingleOrDefault();
            Require(machine is not null && machine.ScreenRect.Width > 0 && machine.TowerRect.Width > 0,
                "The Overview map draws the machine itself, a screen and a tower, instead of a plain grid of buttons.");
            Rect PartBounds(int index)
            {
                var part = (FrameworkElement)areas.ItemContainerGenerator.ContainerFromIndex(index);
                return part.TransformToAncestor(machine!).TransformBounds(new Rect(part.RenderSize));
            }
            bool Inside(Rect outer, Rect inner) => outer.Contains(inner.TopLeft) && outer.Contains(inner.BottomRight);
            Require(Inside(machine!.ScreenRect, PartBounds(0)) && Inside(machine.TowerRect, PartBounds(11)) &&
                    Inside(machine.TowerRect, PartBounds(9)) && Inside(machine.ScreenRect, PartBounds(5)),
                "Software areas light up on the screen and hardware areas sit in the tower bays. Diagnostics: " + PartBounds(0) +
                ", Storage: " + PartBounds(11) + ", screen: " + machine.ScreenRect + ", tower: " + machine.TowerRect);
            var partRects = Enumerable.Range(0, areas.Items.Count).Select(PartBounds).ToList();
            Require(partRects.All(rect => rect.Width >= 24 && rect.Height >= 24) &&
                    !partRects.SelectMany((a, i) => partRects.Skip(i + 1), (a, b) => Rect.Intersect(a, b)).Any(overlap => !overlap.IsEmpty && overlap.Width * overlap.Height > 4),
                "Every hardware part is a separate click target of at least 24 pixels, and no two parts overlap.");
            areas.SelectedIndex = 11;
            Settle(window);
            var detail = Find<TextBlock>(window, "AreaTitle");
            var state = Find<TextBlock>(window, "AreaState");
            Require(detail.Text == "Storage" && state.Text == "Not checked" && evidence.IsVisible && !overview.IsVisible &&
                    Find<Button>(window, "OutputBackButton").IsVisible,
                "Choosing Storage swaps its details in over the map with a way back, without inventing health.");
            Require(!Find<FrameworkElement>(window, "OutputViewButtons").IsVisible && !Find<TextBlock>(window, "EvidenceTitle").IsVisible,
                "The area summary replaces generic evidence chrome and disabled report tabs.");
            Find<Button>(window, "ReviewAreaButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(options.IsVisible && Find<TextBlock>(window, "CategoryTitle").Text == "Storage" &&
                    Find<CheckBox>(window, "MainAutoRepair").IsChecked == false,
                "Review opens the selected category with automatic repair off and starts no diagnostic.");

            historyRow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(navigation.SelectedItem == destinations[2] && SideTabFace.GetIsOpen(historyRow) && !SideTabFace.GetIsOpen(homeRow),
                "History in the sidebar opens History and only that tab.");
            var clock = Find<AreaIllustration>(window, "HistoryArt");
            Require(clock.Id == "History" && System.Windows.Media.VisualTreeHelper.GetDrawing(clock) is { Bounds.IsEmpty: false },
                "History has a clock beside its heading, like its tab in the sidebar.");
            // An open activity log takes the bottom of the window: the tabs end above it, and the app buttons stay put.
            var rail = Find<FrameworkElement>(window, "SidebarRail");
            double railTop = rail.TranslatePoint(new Point(), window).Y;
            var activity = Find<FrameworkElement>(window, "ActivityPanel");
            Find<Button>(window, "ActivityButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            double tabsEnd = historyRow.TranslatePoint(new Point(0, historyRow.ActualHeight), window).Y;
            var historyPage = Find<FrameworkElement>(window, "HistoryPage");
            Require(historyPage.TranslatePoint(new Point(0, historyPage.ActualHeight), window).Y - tabsEnd >= 8 + ((CornerRadius)window.FindResource("PanelCornerRadius")).BottomLeft,
                "History's tab leaves room for its curve above the page's rounded bottom corner.");
            Require(activity.IsVisible && tabsEnd <= activity.TranslatePoint(new Point(), window).Y &&
                    Math.Abs(rail.TranslatePoint(new Point(), window).Y - railTop) < 1,
                $"The tabs end above the open activity log. Tabs end {tabsEnd}, log {activity.TranslatePoint(new Point(), window).Y}, app buttons {rail.TranslatePoint(new Point(), window).Y} from {railTop}");
            Find<Button>(window, "ActivityButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(Find<FrameworkElement>(window, "HistoryPage").IsVisible &&
                    Find<Button>(window, "OpenSavedWorkflowButton").IsVisible &&
                    Find<ListBox>(window, "SessionHistory").Items.Count == 0,
                "History exposes the existing saved workflow action and an honest empty session.");
            Require(Find<Button>(window, "HistoryOpenCaptureButton").ToolTip is TextBlock captureHint &&
                    captureHint.Inlines.OfType<System.Windows.Documents.Run>().Any(run => run.Text.Contains("Ctrl+Shift+O", StringComparison.Ordinal)),
                "History's Open capture action advertises its existing keyboard shortcut.");

            Require(!window.InputBindings.OfType<KeyBinding>().Any(item => item.Key == Key.D4 && item.Modifiers == ModifierKeys.Control),
                "Ctrl+4 is free now that the Investigate page is gone.");
            for (int index = 0; index < 3; index++)
            {
                Key key = (Key)((int)Key.D1 + index);
                var binding = window.InputBindings.OfType<KeyBinding>().SingleOrDefault(item =>
                    item.Key == key && item.Modifiers == ModifierKeys.Control);
                Require(binding?.Command is RoutedCommand, $"Ctrl+{index + 1} has an app navigation command.");
                ((RoutedCommand)binding!.Command).Execute(null, window);
                Settle(window);
                Require(navigation.SelectedIndex == index, $"Ctrl+{index + 1} selects its advertised page.");
            }
            navigation.SelectedIndex = 0;
            Settle(window);
            // One pane: no divider, and the page or the swapped-in output takes the whole content width.
            var content = Find<FrameworkElement>(window, "ContentPane");
            double pageWidth = content.ActualWidth - categories.ActualWidth - 8;
            Require(!Find<GridSplitter>(window, "OutputDivider").IsVisible && overview.ActualWidth > pageWidth - 40,
                "The Overview fills the area beside the sidebar alone, with no side-by-side divider.");
            areas.SelectedIndex = 0;
            Settle(window);
            Require(!Find<GridSplitter>(window, "OutputDivider").IsVisible && evidence.ActualWidth > pageWidth - 40 && !overview.IsVisible,
                "Area details take the whole content width when they swap in.");
            Find<Button>(window, "OutputBackButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(overview.IsVisible && !evidence.IsVisible, "Back returns to the map.");
            // Problem parts run their check on click; a plain part that is still selected reopens its details.
            int devicesIndex = areas.Items.Cast<object>().ToList().FindIndex(item => item.ToString() == "Devices");
            areas.SelectedIndex = devicesIndex;
            Settle(window);
            Find<Button>(window, "OutputBackButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            areas.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent, Source = areas.ItemContainerGenerator.ContainerFromIndex(devicesIndex) });
            Settle(window);
            Require(evidence.IsVisible && detail.Text == "Devices", "Clicking the area that is still selected opens its details again. Shown: " + detail.Text);

            navigation.SelectedIndex = 1;
            ImportFixture(window, "workspace-evidence.log", "Synthetic fixture. No machine evidence was collected.\n");
            ImportFixture(window, "workspace-other.log", "Second synthetic fixture. No machine evidence was collected.\n");

            navigation.SelectedIndex = 0;
            areas.SelectedIndex = 0;
            areas.SelectedIndex = 11;
            Settle(window);
            Require(detail.Text == "Storage" && state.Text == "Not checked" &&
                    Find<FrameworkElement>(window, "AreaEvidencePanel").IsVisible,
                "An unchecked area keeps its own scope after other evidence is imported.");
            var export = Find<Button>(window, "ExportReportButton");
            Require(!Find<FrameworkElement>(window, "OutputViewButtons").IsEnabled && !export.IsEnabled &&
                    !Find<TextBox>(window, "SearchBox").IsEnabled &&
                    !WorkbenchCommands.ExportReport.CanExecute(null, window),
                "An unchecked area cannot reveal, search or export previously selected evidence.");

            navigation.SelectedIndex = 2;
            var history = Find<ListBox>(window, "SessionHistory");
            Settle(window);
            Require(history.Items.Count == 2 && history.Items[0].ToString() == "workspace-evidence.log" &&
                    history.Items[1].ToString() == "workspace-other.log",
                "Session history identifies imported evidence by readable filenames.");
            history.SelectedIndex = 0;
            Settle(window);
            var evidenceTitle = Find<TextBlock>(window, "EvidenceTitle");
            Require(Find<FrameworkElement>(window, "ReportPane").IsVisible &&
                    !Find<FrameworkElement>(window, "AreaEvidencePanel").IsVisible &&
                    evidenceTitle.Text == "workspace-evidence.log" && export.IsEnabled,
                "Selecting a session entry restores the actual imported report.");

            navigation.SelectedIndex = 1;
            Find<ListBox>(window, "SourcesList").SelectedIndex = 1;
            Settle(window);
            Require(evidenceTitle.Text == "workspace-other.log", "Tools can show the other retained report.");
            navigation.SelectedIndex = 2;
            Settle(window);
            Require(history.SelectedIndex == 0 && evidenceTitle.Text == "workspace-evidence.log" &&
                    Find<FrameworkElement>(window, "HistoryPage").IsVisible && !evidence.IsVisible,
                "Returning to History lands on the list with its row and report still loaded.");
            history.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent, Source = history.ItemContainerGenerator.ContainerFromIndex(0) });
            Settle(window);
            var openRow = (ListBoxItem)history.ItemContainerGenerator.ContainerFromIndex(0);
            var rowDetail = (FrameworkElement)openRow.Template.FindName("HistoryDetail", openRow);
            var closedRow = history.Items.Count > 1 ? (ListBoxItem)history.ItemContainerGenerator.ContainerFromIndex(1) : null;
            Require(!evidence.IsVisible && rowDetail.IsVisible &&
                    (closedRow is null || !((FrameworkElement)closedRow.Template.FindName("HistoryDetail", closedRow)).IsVisible),
                "Clicking the selected History row opens it in place and leaves the other rows closed.");
            ((Button)openRow.Template.FindName("HistoryFullReport", openRow)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(evidence.IsVisible && Find<FrameworkElement>(window, "ReportPane").IsVisible && evidenceTitle.Text == "workspace-evidence.log",
                "The open History row's Full report button swaps its report in.");

            navigation.SelectedIndex = 1;
            ImportFixture(window, "workspace-new.log", "Third synthetic fixture. No machine evidence was collected.\n");
            Settle(window);
            Require(evidenceTitle.Text == "workspace-new.log",
                "A fresh import in Tools remains selected when another entry is selected in History.");

            VerifyGroupedSearch(window);
            VerifyRecordedAreaSummary(window);
            VerifyRail(window);

            Console.WriteLine("PASS: workspace navigation and system-area review preserve explicit unchecked evidence and repair consent.");
            return 0;
        }
        finally
        {
            window.Close();
            application.Shutdown();
        }
    }

    // The app buttons at the foot of the sidebar have three sizes. They stay whole and apart in each, and a stack without room scrolls.
    private static void VerifyRail(MainWindow window)
    {
        var sidebar = Find<FrameworkElement>(window, "LeftPanel");
        var scroll = Find<ScrollViewer>(window, "RailScroll");
        var areas = Find<ListBox>(window, "CategoryList");
        var buttons = Find<StackPanel>(window, "RailButtons").Children.OfType<Button>().ToList();
        Rect Box(FrameworkElement part) => part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
        void Pick(string size)
        {
            KillerBench.Shell.MainWindow.FindCardTile(window.FindName("SidebarRail") is FrameworkElement { ContextMenu: { } card } ? card : throw new Exception("The app buttons have no card."), "Str_Rail_" + size)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(RailSizes.Current.ToString() == size, $"The tile {size} picks that size, not {RailSizes.Current}.");
        }
        // Small is 24 around the Killer icons, whose smallest size is 20. In 98SE it is 20 (RailSizes).
        double small = ThemeManager.Current == Theme.SE98 ? 20 : 24;
        string?[] icons = ThemeManager.Current == Theme.SE98 ? [null, null, null, null, null] : ["terminal", "help", "language", "palette", "settings"];
        var drawn = buttons.Select(button => BenchWindow.Find<KillerFamily.Controls.CutIcon>(button).Single().Drawn).ToList();
        Require(drawn.SequenceEqual(icons), "The app buttons show their icons: " + string.Join(", ", drawn.Select(name => name ?? "a glyph")));
        void Sizes(string where, double tall, Action<string, double> also)
        {
            window.MinHeight = Math.Min(window.MinHeight, tall);
            window.Height = tall;
            foreach (var (size, wide) in new[] { ("Small", small), ("Large", 36.0), ("Medium", 28.0) })
            {
                Pick(size);
                string now = $"{size}, {where}";
                Require(buttons.All(button => button.ActualWidth == wide && button.ActualHeight == wide), $"{now}: every app button is {wide} wide and high.");
                bool stacked = sidebar.ActualWidth < 100;
                for (int index = 1; index < buttons.Count; index++)
                {
                    Rect one = Box(buttons[index - 1]), next = Box(buttons[index]);
                    Require((stacked ? next.Top - one.Bottom : next.Left - one.Right) >= 3.9, $"{now}: the app buttons don't stand closer than 4. {one} and {next}");
                }
                double page = Box(sidebar).Right - 9;
                Require(buttons.All(button => Box(button).Left >= 0 && Box(button).Right <= page + 1.1), $"{now}: the app buttons end before the page. They end at {buttons.Max(button => Box(button).Right)}, the sidebar's room at {page}.");
                Require(Box(Find<FrameworkElement>(window, "SidebarHistory")).Bottom <= Box(scroll).Top + 4, $"{now}: the app buttons stand under History's tab.");
                also(now, wide);
            }
        }
        double width = window.Width, height = window.Height, least = window.MinHeight;
        window.Width = 940;
        Sizes("in a row", 660, (now, _) => Require(scroll.ScrollableWidth < 0.5 && scroll.ScrollableHeight < 0.5 && scroll.OpacityMask is null, now + ": a row shows every button."));
        Require(sidebar.ActualWidth == 175, $"Medium leaves the sidebar as wide as it was: {sidebar.ActualWidth}");
        window.Width = 820;
        Sizes("in a stack", 700, (now, _) => Require(scroll.ScrollableHeight < 0.5 && scroll.OpacityMask is null, now + ": a stack with room shows every button."));
        // At 125% the gaps are rounded to whole pixels, and together they can be a little longer than the stack was given.
        System.Windows.Media.VisualTreeHelper.SetRootDpi(window, new DpiScale(1.25, 1.25));
        foreach (double tall in new[] { 690.0, 700, 710 })
            Sizes($"in a stack at 125%, {tall} high", tall, (now, _) => Require(scroll.OpacityMask is null, $"{now}: a stack with room doesn't fade. It goes on for {scroll.ScrollableHeight}."));
        System.Windows.Media.VisualTreeHelper.SetRootDpi(window, new DpiScale(1, 1));
        Sizes("in a stack without room", 390, (now, wide) =>
        {
            Require(areas.ActualHeight >= 4 * 32 - 1, $"{now}: four areas stay in sight. They have {areas.ActualHeight}.");
            if (wide != 36) return;
            Require(scroll.ScrollableHeight > 10 && scroll.OpacityMask is System.Windows.Media.LinearGradientBrush { GradientStops: [{ Color.A: 255 }, _, _, { Color.A: 0 }] },
                $"{now}: the stack scrolls and fades at its foot only. It goes on for {scroll.ScrollableHeight}.");
            scroll.ScrollToEnd();
            Settle(window);
            Require(scroll.OpacityMask is System.Windows.Media.LinearGradientBrush { GradientStops: [{ Color.A: 0 }, _, _, { Color.A: 255 }] } &&
                    Box(buttons[^1]).Bottom <= Box(scroll).Bottom - 3,
                now + ": at its end it fades at its head only, and App Settings is whole.");
            scroll.ScrollToHome();
        });
        Require(Preferences.Get("RailSize") == "Medium", "The size is kept in the settings: " + Preferences.Get("RailSize"));
        window.MinHeight = least;
        (window.Width, window.Height) = (width, height);
        Settle(window);
    }

    // The appearance menu now styles the sidebar: "No text" is icons only, the other modes keep names beside icons.
    private static void VerifyToolbar(MainWindow window)
    {
        var sidebar = Find<FrameworkElement>(window, "LeftPanel");
        var homeText = Find<FrameworkElement>(window, "SidebarHomeText");
        // At 100% the bar is the theme's height and the room over and under the app's name, which 98SE and contrast themes don't have.
        double Bar() => (double)window.FindResource("TitleBarHeight") + (ThemeManager.Current == Theme.SE98 || SystemParameters.HighContrast ? 0
            : KillerFamily.Windowing.TitleBarSize.Above + KillerFamily.Windowing.TitleBarSize.Below);
        Require(sidebar.ActualWidth >= 140 && homeText.IsVisible &&
                Find<FrameworkElement>(window, "CaptionBar").ActualHeight == Bar(),
            $"The sidebar defaults to icons beside names, under a single caption row. Sidebar {sidebar.ActualWidth}, name shown {homeText.IsVisible}, caption {Find<FrameworkElement>(window, "CaptionBar").ActualHeight} of {Bar()}");
        // Home, the areas and History stand one under the other, so their names begin on one line.
        double Left(FrameworkElement name) => name.TranslatePoint(new Point(), sidebar).X;
        var area = BenchWindow.Find<TextBlock>(sidebar).First(text => text.Name == "CategoryText");
        Require(Left(homeText) == Left(area) && Left(Find<FrameworkElement>(window, "SidebarHistoryText")) == Left(area),
            $"The names in the sidebar begin on one line. Home {Left(homeText)}, the areas {Left(area)}, History {Left(Find<FrameworkElement>(window, "SidebarHistoryText"))}");
        var menu = (ContextMenu)window.FindName("ToolbarMenu");
        Require(ReferenceEquals(sidebar.ContextMenu, menu), "Right-clicking the sidebar opens its appearance menu.");
        // The appearance menu is a KillerUI tile card; each tile is found by its label resource.
        string KeyOf(string name) => name switch
        {
            "Small icons" => "Str_Toolbar_SmallIcons", "Large icons" => "Str_Toolbar_LargeIcons",
            "No text" => "Str_Toolbar_TextNone", "Text beside icons" => "Str_Toolbar_TextBeside",
            "Text under icons" => "Str_Toolbar_TextUnder", _ => "Str_Toolbar_TextOnly",
        };
        Button Option(string name) => KillerBench.Shell.MainWindow.FindCardTile(menu, KeyOf(name));
        void Select(string name)
        {
            Option(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(Find<FrameworkElement>(window, "CaptionBar").ActualHeight == Bar(),
                "Every supported appearance mode preserves a single caption row.");
        }
        Select("Small icons");
        Select("Text beside icons");
        Require(sidebar.ActualWidth >= 140 && homeText.IsVisible, "Text beside icons shows the full sidebar.");
        Require(!Option("Large icons").IsEnabled && !Option("Text under icons").IsEnabled,
            "The appearance card dims large icons and text underneath.");
        Select("Text only");
        Require(!Option("Small icons").IsEnabled && sidebar.ActualWidth >= 140, "Text-only mode keeps names and disables icon sizing.");
        Select("No text");
        Require(sidebar.ActualWidth <= 56 &&!homeText.IsVisible, "No text collapses the sidebar to icons only.");
        Select("Text beside icons");
        for (int index = 0; index < 6; index++)
        {
            var key = (Key)((int)Key.D1 + index);
            Require(window.InputBindings.OfType<KeyBinding>().Count(binding => binding.Key == key &&
                    binding.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) == (index is 1 or 4 ? 0 : 1),
                "Only supported single-row appearance options have keyboard bindings.");
        }
        WorkbenchCommands.ToolbarSmallIcons.Execute(null, window);
        WorkbenchCommands.ToolbarTextBeside.Execute(null, window);
        string saved = Preferences.FilePath;
        string empty = Path.Combine(Path.GetTempPath(), "empty-toolbar-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(empty, "{}");
        Preferences.FilePath = empty;
        Preferences.Load();
        Preferences.FilePath = saved;
        Preferences.Load();
        var reopened = new MainWindow { ShowActivated = false, ShowInTaskbar = false };
        try
        {
            reopened.Show();
            Settle(reopened);
            Require(Find<FrameworkElement>(reopened, "LeftPanel").ActualWidth >= 140 && Find<FrameworkElement>(reopened, "SidebarHomeText").IsVisible,
                "Reloaded settings restore the sidebar appearance in a new window.");
        }
        finally { reopened.Close(); }
        WorkbenchCommands.ToolbarTextBeside.Execute(null, window);
        Require(SideTabFace.GetIsOpen(Find<Button>(window, "SidebarHome")),"Sidebar restyling preserves the active page mark.");
    }

    private static void VerifyGroupedSearch(MainWindow window)
    {
        ImportFixture(window, "search-network.log", "Unrelated first line\nNetwork fixture connection dropped\nUnrelated last line\n");
        var input = Find<TextBox>(window, "TitleSearchBox");
        var results = Find<ListBox>(window, "TitleSearchResults");
        var navigation = Find<ListBox>(window, "WorkspaceNavigation");
        var popup = (System.Windows.Controls.Primitives.Popup)window.FindName("TitleSearchPopup");
        void Search(string query)
        {
            input.Text = query;
            DateTime deadline = DateTime.UtcNow.AddSeconds(4);
            while ((!popup.IsOpen || results.ItemsSource is null) && DateTime.UtcNow < deadline)
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Require(popup.IsOpen && results.ItemsSource is not null, "Search settles within its bounded deadline.");
        }
        void Enter(UIElement target) => target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(target), 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        object FromGroup(string name) => ((System.ComponentModel.ICollectionView)results.ItemsSource).Groups!
            .Cast<System.Windows.Data.CollectionViewGroup>().Single(group => Equals(group.Name, name)).Items[0];

        Search("network");
        Require(((System.ComponentModel.ICollectionView)results.ItemsSource).Groups!
            .Cast<System.Windows.Data.CollectionViewGroup>().Select(group => group.Name.ToString())
            .SequenceEqual(new[] { "Diagnostic areas", "Tools", "Problems", "Results" }),
            "One query groups matching diagnostic areas, tools, problems and loaded evidence.");
        results.SelectedItem = FromGroup("Diagnostic areas");
        Enter(results);
        Settle(window);
        Require(navigation.SelectedIndex == 0 && Find<TextBlock>(window, "AreaTitle").Text == "Network" &&
                !Find<Button>(window, "CancelButton").IsEnabled && !popup.IsOpen,
            "An area search result opens its evidence context without starting work.");
        Search("network ");
        results.SelectedItem = FromGroup("Tools");
        Enter(results);
        Settle(window);
        Require(navigation.SelectedIndex == 1 && Find<ComboBox>(window, "CategoryWorkflow").SelectedItem!.ToString()!
                .Contains("Network", StringComparison.OrdinalIgnoreCase) &&
                Find<CheckBox>(window, "MainAutoRepair").IsChecked == false && !Find<Button>(window, "CancelButton").IsEnabled,
            "A tool search result opens the workflow for review with repair consent off.");
        Search(" network");
        results.SelectedItem = FromGroup("Results");
        Enter(results);
        Settle(window);
        string visible = Find<TextBox>(window, "EvidenceBox").Text;
        Require(navigation.SelectedIndex == 2 && Find<TextBlock>(window, "EvidenceTitle").Text == "search-network.log" &&
                visible.Contains("2  Network fixture", StringComparison.Ordinal) && !visible.Contains("Unrelated", StringComparison.Ordinal) &&
                Find<FrameworkElement>(window, "ConsolePane").IsVisible,
            "An evidence result opens the matching source with original line numbers and the query applied.");
        Search("zz_no_matching_killerbench_fixture_zz");
        Require(results.Items.Count == 0 && Find<TextBlock>(window, "TitleSearchStatus").Text == "No matches",
            "An empty search reports no matches rather than stale results.");
        input.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(input), 0, Key.Escape)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Require(!popup.IsOpen, "Escape dismisses search without changing the selected evidence.");
        // The words still stand in the box. A new language, as from its menu, doesn't bring the list back over the page.
        typeof(MainWindow).GetMethod("RefreshLanguage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(window, null);
        for (DateTime end = DateTime.UtcNow.AddMilliseconds(600); DateTime.UtcNow < end;) window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Require(!popup.IsOpen, "A search that was closed stays closed when the language changes.");
        window.Activate();
        WorkbenchCommands.SearchWorkspace.Execute(null, window);
        Require(input.IsKeyboardFocusWithin, "Ctrl+K focuses the global search field.");
        input.Clear();
    }

    private static void VerifyRecordedAreaSummary(MainWindow window)
    {
        var navigation = Find<ListBox>(window, "WorkspaceNavigation");
        typeof(KillerBench.App).GetProperty("DemoMode")!.SetValue(null, true);
        try
        {
            navigation.SelectedIndex = 1;
            Find<ListBox>(window, "CategoryList").SelectedIndex = 11;
            Find<CheckBox>(window, "MainAutoRepair").IsChecked = false;
            typeof(KillerBench.App).GetProperty("ScreenshotMode")!.SetValue(null, true);
            Find<Button>(window, "MainGo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (Find<Button>(window, "CancelButton").IsEnabled && DateTime.UtcNow < deadline)
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Require(!Find<Button>(window, "CancelButton").IsEnabled, "The explicitly synthetic storage run finishes within its deadline.");
            typeof(KillerBench.App).GetProperty("ScreenshotMode")!.SetValue(null, false);
            navigation.SelectedIndex = 0;
            Find<ListBox>(window, "SystemAreas").SelectedIndex = 11;
            Settle(window);
            var chart = Find<Grid>(window, "AreaCoverageChart");
            var cards = Find<StackPanel>(window, "AreaReviewCards");
            string[] values = chart.Children.OfType<StackPanel>().Select(stack => stack.Children.OfType<TextBlock>().First().Text).ToArray();
            Require(chart.IsVisible && values.SequenceEqual(new[] { "8", "1", "1" }) && cards.Children.Count == 2 &&
                Find<TextBlock>(window, "AreaState").Text.Contains("Demo", StringComparison.OrdinalIgnoreCase),
                "The storage summary charts eight checks that ran, one review item and one unknown check, never counting the unknown as review too. Values: " + string.Join(",", values));
            Require(Find<TextBlock>(window, "OverviewPercent").Text == "88%" &&
                Find<WrapPanel>(window, "OverviewChips").Children.Count == 3,
                "The Overview gauge shows the same storage result as 88% checked with review, unknown and fine chips. Gauge: " +
                Find<TextBlock>(window, "OverviewPercent").Text);
            Require(VisualElements(cards).OfType<TextBlock>().Any(text => text.Text.Contains("11.8 GB", StringComparison.Ordinal)) &&
                    VisualElements(cards).OfType<TextBlock>().Any(text => text.Text.Contains("no healthy verdict", StringComparison.Ordinal)),
                "Review cards retain the actual storage finding and unavailable-health boundary.");
            var stateChart = Find<Grid>(window, "AreaStateChart");
            double[] weights = stateChart.ColumnDefinitions.Select(column => column.Width.Value).ToArray();
            string stateName = System.Windows.Automation.AutomationProperties.GetName(stateChart);
            Require(stateChart.IsVisible && weights.SequenceEqual(new double[] { 1, 1, 7 }) &&
                    stateChart.Children.Count == 3 && stateName.Contains('7') && stateName.Contains('1'),
                "The storage state bar splits the same score into one review, one unknown and seven fine segments and names those counts. Weights: " +
                string.Join(",", weights) + " Name: " + stateName);
            var metricChart = Find<StackPanel>(window, "AreaMetricChart");
            string[] metricNames = metricChart.Children.OfType<FrameworkElement>()
                .Select(row => System.Windows.Automation.AutomationProperties.GetName(row)).ToArray();
            Require(metricChart.IsVisible && metricNames.Length == 2 &&
                    metricNames[0].StartsWith("C:", StringComparison.Ordinal) && !metricNames[0].Contains("::", StringComparison.Ordinal) &&
                    metricNames[0].Contains("476", StringComparison.Ordinal) &&
                    metricNames[1].StartsWith("D:", StringComparison.Ordinal) && metricNames[1].Contains("931", StringComparison.Ordinal),
                "The storage summary draws one used-space bar per measured volume from typed metrics. Rows: " + string.Join(" | ", metricNames));
            Find<Button>(window, "AreaFullReportButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(Find<FrameworkElement>(window, "ReportPane").IsVisible && !Find<FrameworkElement>(window, "AreaEvidencePanel").IsVisible,
                "Full report opens the existing detailed report from the selected area.");
            WorkbenchCommands.Overview.Execute(null, window);
            Require(Find<FrameworkElement>(window, "AreaEvidencePanel").IsVisible,
                "Returning to the current Overview restores its summary even when its tab was already selected.");
            Find<Button>(window, "AreaRawEvidenceButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(Find<FrameworkElement>(window, "ConsolePane").IsVisible && Find<TextBox>(window, "EvidenceBox").Text.Contains("11.8 GB", StringComparison.Ordinal),
                "Raw output opens evidence for this area rather than an earlier imported source.");
            WorkbenchCommands.Overview.Execute(null, window);
            Find<ListBox>(window, "SystemAreas").SelectedIndex = 4;
            Require(!chart.IsVisible && !stateChart.IsVisible && !metricChart.IsVisible && !Find<FrameworkElement>(window, "AreaDetailActions").IsVisible &&
                    Find<TextBlock>(window, "AreaState").Text == "Not checked" && !WorkbenchCommands.ExportReport.CanExecute(null, window),
                "An unrun area clears previous metrics, report actions and export eligibility.");
        }
        finally
        {
            typeof(KillerBench.App).GetProperty("ScreenshotMode")!.SetValue(null, false);
            typeof(KillerBench.App).GetProperty("DemoMode")!.SetValue(null, false);
        }
    }

    private static T Find<T>(Window window, string name) where T : FrameworkElement =>
        window.FindName(name) as T ?? throw new InvalidOperationException($"The window must expose {name} as a {typeof(T).Name}.");

    private static void ImportFixture(Window window, string fileName, string contents)
    {
        string path = Path.Combine(Path.GetTempPath(), fileName);
        File.WriteAllText(path, contents);
        Find<TextBox>(window, "PathBox").Text = path;
        var open = Find<Button>(window, "OpenButton");
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);
        while (!open.IsEnabled && DateTime.UtcNow < deadline)
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Require(open.IsEnabled, "The evidence import finishes within its deadline.");
    }

    private static void Settle(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static IEnumerable<FrameworkElement> VisualElements(DependencyObject parent)
    {
        for (int index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, index);
            if (child is FrameworkElement element) yield return element;
            foreach (var descendant in VisualElements(child)) yield return descendant;
        }
    }

    private static T? FindVisual<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            if (FindVisual<T>(child) is { } found) return found;
        }
        return null;
    }
}
