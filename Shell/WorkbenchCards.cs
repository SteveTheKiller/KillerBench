using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using KillerFamily.Controls;
using KillerBench.Controls;

namespace KillerBench.Shell;

// The Session sources and Knowledge pack buttons open KillerUI tile cards (CardBuilder) with related
// tiles on their own row, built each time they open so every tile shows its current state and its
// shortcut. None of these tiles runs a diagnostic or a repair. Both are small cards, so they stay as
// they are and have no pencil.
public partial class MainWindow
{
    private bool openCaptureEnabled = true;
    private bool saveCaptureEnabled;

    /// <summary>Whether Open capture can run now: its tile, Ctrl+Shift+O, and the Overview and History buttons.</summary>
    internal bool OpenCaptureEnabled
    {
        get => openCaptureEnabled;
        set { openCaptureEnabled = value; CommandManager.InvalidateRequerySuggested(); }
    }

    /// <summary>Whether Save capture can run now: its tile and Ctrl+S.</summary>
    internal bool SaveCaptureEnabled
    {
        get => saveCaptureEnabled;
        set { saveCaptureEnabled = value; CommandManager.InvalidateRequerySuggested(); }
    }

    private static string? TileKeys(string labelKey) =>
        ShortcutKeys(labelKey);

    private CardTile WorkbenchTile(string glyph, string labelKey, Action run, bool enabled = true, string? captionKey = null)
    {
        string? keys = TileKeys(labelKey);
        string label = LocalizedText.Get(labelKey);
        return new CardTile(glyph, LocalizedText.Get(captionKey ?? labelKey), keys, run, Enabled: enabled)
        { Hint = CardBuilder.Tip(label, keys), Id = labelKey };
    }

    /// <summary>The Session sources card, two rows of two: open and save a capture, then a saved workflow and
    /// the sample.</summary>
    internal ContextMenu BuildSessionSourcesCard()
    {
        var card = CardBuilder.Menu(300);
        string title = LocalizedText.Get("Str_Session_Sources");
        card.Items.Add(CardBuilder.Header(title));
        RoutedEventArgs Args() => new(Button.ClickEvent, this);
        var capture = new[]
        {
            WorkbenchTile("\ue8e5", "Str_OpenCapture", () => OnOpenCapture(this, Args()), OpenCaptureEnabled),
            WorkbenchTile("\ue74e", "Str_SaveCapture", () => OnSaveCapture(this, Args()), SaveCaptureEnabled),
        };
        var session = new[]
        {
            WorkbenchTile("\ue81c", "Str_Advanced_OpenWorkflow", () => OnOpenWorkflowJournal(this, Args()), readCancellation is null),
            WorkbenchTile("\ue8a5", "Str_Session_LoadSample", () => OnSample(this, Args()), readCancellation is null),
        };
        card.Items.Add(CardBuilder.Slot(CardBuilder.TileGroups(card, title, new[] { capture, session }), new Thickness(0)));
        return card;
    }

    /// <summary>The Knowledge pack card: look up a code, search the text, compare two revisions. One row of three,
    /// so it stays a fixed card like every small card.</summary>
    internal ContextMenu BuildKnowledgeCard()
    {
        var card = CardBuilder.Menu(300);
        string title = LocalizedText.Get("Str_Knowledge_PackHeader");
        card.Items.Add(CardBuilder.Header(title));
        RoutedEventArgs Args() => new(Button.ClickEvent, this);
        bool idle = readCancellation is null;
        var pack = new[]
        {
            WorkbenchTile("\ue82d", "Str_Knowledge_Lookup", () => OnKnowledgeLookup(KnowledgeSearchMode.Code, Args()), idle, "Str_Knowledge_LookupTile"),
            WorkbenchTile("\ue721", "Str_Knowledge_Search", () => OnKnowledgeLookup(KnowledgeSearchMode.Text, Args()), idle, "Str_Knowledge_SearchTile"),
            WorkbenchTile("\ue8ab", "Str_Knowledge_Compare", () => OnKnowledgeCompare(this, Args()), idle, "Str_Knowledge_CompareTile"),
        };
        card.Items.Add(CardBuilder.Slot(CardBuilder.TileGroups(card, title, new[] { pack }), new Thickness(0)));
        return card;
    }

    /// <summary>The tile on a workbench card whose action is labelKey, for the desktop checks.</summary>
    internal static Button FindCardTile(ContextMenu card, string labelKey)
    {
        string hint = LocalizedText.Get(labelKey);
        return Descendants(card).OfType<Button>().First(button =>
            button.ToolTip is string tip && (tip == hint || tip.StartsWith(hint + " (", StringComparison.Ordinal)));

        static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            yield return root;
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
                foreach (var d in Descendants(child)) yield return d;
        }
    }

    private void OnSessionSourcesMenu(object sender, RoutedEventArgs e) => OpenWorkbenchCard((FrameworkElement)sender, BuildSessionSourcesCard());

    private void OnKnowledgeMenu(object sender, RoutedEventArgs e) => OpenWorkbenchCard((FrameworkElement)sender, BuildKnowledgeCard());

    private static void OpenWorkbenchCard(FrameworkElement button, ContextMenu card)
    {
        card.PlacementTarget = button;
        card.Placement = PlacementMode.Bottom;
        card.Opened += (_, _) =>
        {
            if (Keyboard.FocusedElement is not DependencyObject focus || !card.IsAncestorOf(focus))
                card.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        };
        card.IsOpen = true;
    }

    private enum KnowledgeSearchMode { Code, Text }
}
