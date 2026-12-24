// The title bar's search box on Linux.
using System.Windows.Input;
using KillerBench.Services;
using KillerFamily.Compat;

namespace KillerBench.Shell;

/// <summary>One thing the search found. Name is its group.</summary>
public sealed record SearchDestination(string Name, string Title, string Detail, string ArtId);

public partial class MainWindow
{
    private void InitializeTitleSearch()
    {
        BindAction(WorkbenchCommands.SearchWorkspace, "Str_Search_All", TitleSearchBox, (_, _) => { TitleSearchBox.Focus(); TitleSearchBox.SelectAll(); });
        InitializeCaption();
    }

    private void OnTitleSearchChanged(object? sender, TextChangedEventArgs e) =>
        TitleSearchHint.Visibility = string.IsNullOrEmpty(TitleSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;

    private void QueueTitleSearch() { }
    private void OnTitleSearchFocus(object sender, RoutedEventArgs e) => QueueTitleSearch();
    private void OnTitleSearchKey(object sender, KeyEventArgs e) { }
    private void OnTitleSearchResultKey(object sender, KeyEventArgs e) { }
    private void OnTitleSearchResultClick(object sender, MouseButtonEventArgs e) { }
    private void CloseTitleSearch() => TitleSearchPopup.IsOpen = false;
}
