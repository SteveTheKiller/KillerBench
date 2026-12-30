// The title bar's search on Linux: areas, checks, repairs, problems in a person's words, and this session's reports. Shell/TitleSearch.cs does this for Windows.
using System.Globalization;
using System.Windows.Input;
using Avalonia.Controls.Templates;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;
using KillerBench.Controls;
using KillerBench.Services;
using KillerFamily.Compat;

namespace KillerBench.Shell;

/// <summary>One row of what the search found. Lists have no groups here, so a group's name is a row too, which can't be chosen.</summary>
public sealed record SearchDestination(string Title, string Detail = "", string ArtId = "")
{
    internal ToolCategory? Area { get; init; }
    internal BenchTool? Check { get; init; }
    internal LinuxRepair? Repair { get; init; }
    internal Symptom? Problem { get; init; }
    internal PageReport? Report { get; init; }
    internal bool IsHeading => Area is null && Check is null && Repair is null && Problem is null && Report is null;
}

public partial class MainWindow
{
    private const int MostHits = 12;
    private readonly DispatcherTimer titleSearchDelay = new() { Interval = TimeSpan.FromMilliseconds(160) };

    private bool CanSearchWorkspace => Idle && AboutOverlay.Visibility != Visibility.Visible && ShortcutsOverlay.Visibility != Visibility.Visible && WhatsNewOverlay.Visibility != Visibility.Visible;

    private void InitializeTitleSearch()
    {
        // WPF counts the shadow's margin as part of a card's place and a box's padding twice. Avalonia does neither.
        TitleSearchPopup.HorizontalOffset = TitleSearchPopup.VerticalOffset = 0;
        TitleSearchBox.Padding = new Thickness(24, 0, 8, 0);
        TitleSearchBox.Resources["CompactInputPadding"] = new Thickness(24, -1.5, 8, 0);   // 98SE's boxes take this instead of their padding. Lower, and a y is cut off at 150%
        TitleSearchHint.Margin = new Thickness(26, 0, 8, 0);   // 98SE's font stands in the middle of its line here, and too low on Windows
        titleSearchDelay.Tick += (_, _) => { titleSearchDelay.Stop(); SearchWorkspace(); };
        BindAction(WorkbenchCommands.SearchWorkspace, "Str_Search_All", TitleSearchBox, (_, _) => { TitleSearchBox.Focus(); TitleSearchBox.SelectAll(); QueueTitleSearch(); });
        if (TitleSearchResults.ItemTemplate is { } row)
            TitleSearchResults.ItemTemplate = new FuncDataTemplate<SearchDestination>((found, _) => found is { IsHeading: true } ? SearchHeading(found.Title) : row.Build(found));
        TitleSearchResults.ContainerPrepared += (_, e) =>
        {
            bool heading = TitleSearchResults.Items[e.Index] is SearchDestination { IsHeading: true };
            // The arrow keys and the mouse pass over a heading.
            e.Container.Focusable = e.Container.IsHitTestVisible = !heading;
            if (heading && e.Container is ListBoxItem plain) plain.Padding = new Thickness(0);
            else e.Container.ClearValue(Avalonia.Controls.Primitives.TemplatedControl.PaddingProperty);
        };
        Deactivated += (_, _) => CloseTitleSearch();
        AboutOverlay.IsVisibleChanged += (_, _) => { if (AboutOverlay.IsVisible) CloseTitleSearch(); };
        ShortcutsOverlay.IsVisibleChanged += (_, _) => { if (ShortcutsOverlay.IsVisible) CloseTitleSearch(); };
        InitializeCaption();
    }

    private static TextBlock SearchHeading(string group)
    {
        var heading = Heading(group, 12);
        heading.Margin = new Thickness(6, 10, 6, 4);
        // The list is no page: its groups have the accent's own color and no marker stroke, as on Windows.
        KillerFamily.Theming.Marker.SetEnabled(heading, false);
        heading.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryBrush");
        return heading;
    }

    private void OnTitleSearchChanged(object? sender, TextChangedEventArgs e)
    {
        TitleSearchHint.Visibility = string.IsNullOrEmpty(TitleSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        QueueTitleSearch();
    }

    private void OnTitleSearchFocus(object sender, RoutedEventArgs e) => QueueTitleSearch();

    private void QueueTitleSearch()
    {
        titleSearchDelay.Stop();
        TitleSearchResults.ItemsSource = null;
        if (!CanSearchWorkspace || string.IsNullOrWhiteSpace(TitleSearchBox.Text)) { TitleSearchPopup.IsOpen = false; return; }
        titleSearchDelay.Start();
    }

    private void SearchWorkspace()
    {
        string words = TitleSearchBox.Text?.Trim() ?? "";
        if (!CanSearchWorkspace || words.Length == 0) return;
        bool Matches(string text) => ReportLanguage.Plain(text).Contains(words,StringComparison.CurrentCultureIgnoreCase);
        // What the engine calls something is found by its English name too.
        bool Named(string english) => Matches(english) || Matches(LocalizedText.Of(english));
        var rows = new List<SearchDestination>();
        bool more = false;
        Add("Str_Search_Areas", ToolCategories.Where(area => Matches(area.Title) || Matches(area.Description)).Select(area => new SearchDestination(area.Title, area.Description, area.Id) { Area = area }));
        Add("Str_Shell_Tools", ToolCategories.SelectMany(area => area.Tools.Where(check => Named(check.Title)), (area, check) => new SearchDestination(LocalizedText.Of(check.Title), area.Title, area.Id) { Check = check })
            .Concat(ToolCategories.SelectMany(area => RepairsIn(area).Where(repair => Named(repair.Title)), (area, repair) => new SearchDestination(LocalizedText.Of(repair.Title), area.Title, area.Id) { Repair = repair })));
        Add("Str_Search_Problems", LinuxSymptoms.Catalog.Search(words, MostHits + 1, LocalizedText.Of).Select(problem => new SearchDestination(LocalizedText.Of(problem.Title), LocalizedText.Of(problem.Description), AreaOf(LinuxSymptoms.Checks(problem.Id)[0]).Id) { Problem = problem }));
        Add("Str_Text_Evidence", Enumerable.Reverse(session).Where(report => Matches(report.Title) || Matches(report.Raw) || report.Scan.Checks.Any(row => Named(row.Title) || Named(row.Detail) || Named(row.Next ?? "")))
            .Select(report => new SearchDestination(report.Title, report.Scan.StartedUtc.ToLocalTime().ToString("t", CultureInfo.CurrentCulture) + ", " + Words(report).Headline, "Diagnostics") { Report = report }));
        TitleSearchResults.ItemsSource = rows;
        TitleSearchStatus.Text = rows.Count == 0 ? LocalizedText.Get("Str_Search_NoMatches") : more ? LocalizedText.Format("Str_Search_Limit", MostHits) : "";
        TitleSearchPopup.IsOpen = true;

        void Add(string group, IEnumerable<SearchDestination> found)
        {
            SearchDestination[] hits = [.. found.Take(MostHits + 1)];
            if (hits.Length == 0) return;
            more |= hits.Length > MostHits;
            rows.Add(new(LocalizedText.Get(group)));
            rows.AddRange(hits.Take(MostHits));
        }
    }

    private void OpenSearchDestination(SearchDestination? chosen)
    {
        if (!CanSearchWorkspace || chosen is null or { IsHeading: true }) return;
        string words = TitleSearchBox.Text?.Trim() ?? "";
        CloseTitleSearch();
        if (chosen.Area is { } area)
        {
            WorkspaceNavigation.SelectedIndex = 0;
            SystemAreas.SelectedItem = area;
            ShowAreaEvidence();
            ReviewAreaButton.Focus();
        }
        else if (chosen.Report is { } report)
        {
            WorkspaceNavigation.SelectedIndex = 2;
            // The raw output is English. Words of another language stand in the report itself.
            bool raw = report.Raw.Contains(words, StringComparison.CurrentCultureIgnoreCase);
            SearchBox.Text = raw ? words : "";
            ShowReport(report, raw);
            if (raw) EvidenceBox.Focus();
        }
        else
        {
            ShowToolsWorkspace();
            if (chosen.Problem is { } problem) OpenProblem(problem);
            else if (chosen.Repair is { } repair) OpenRepair(repair);
            else if (chosen.Check is { } check) OpenCheck(check);
            // Coming back lands on the page. Its last report is one button away there.
            SetOutputOpen(false);
            MainGo.Focus();
        }
    }

    private void OnTitleSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { CloseTitleSearch(); OverviewButton.Focus(); e.Handled = true; return; }
        if (e.Key is not (Key.Down or Key.Enter) || TitleSearchResults.ItemCount < 2) return;
        e.Handled = true;
        // The first row is a heading.
        TitleSearchResults.SelectedIndex = 1;
        if (e.Key == Key.Enter) OpenSearchDestination(TitleSearchResults.SelectedItem as SearchDestination);
        else TitleSearchResults.ContainerFromIndex(1)?.Focus();
    }

    private void OnTitleSearchResultKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { OpenSearchDestination(TitleSearchResults.SelectedItem as SearchDestination); e.Handled = true; }
        else if (e.Key == Key.Escape) { TitleSearchBox.Focus(); CloseTitleSearch(); e.Handled = true; }
    }

    private void OnTitleSearchResultClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || ItemsControl.ContainerFromElement(TitleSearchResults, source)?.DataContext is not SearchDestination chosen) return;
        OpenSearchDestination(chosen);
        e.Handled = true;
    }

    private void CloseTitleSearch()
    {
        TitleSearchPopup.IsOpen = false;
        // A list that closes gives the box its focus back, and that asks for a new search.
        titleSearchDelay.Stop();
    }
}
