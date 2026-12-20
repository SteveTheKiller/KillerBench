using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using KillerBench.Controls;

namespace KillerBench.Shell;

/// <summary>Home or History in the sidebar: a button that tells a screen reader whether its tab is open.</summary>
public sealed class SidebarTabButton : Button
{
    private bool reported;

    /// <summary>Tells a listening screen reader when the tab opens or closes.</summary>
    internal void ReportOpen()
    {
        bool open = SideTabFace.GetIsOpen(this);
        if (open == reported) return;
        reported = open;
        if (UIElementAutomationPeer.FromElement(this) is not { } peer) return;
        peer.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !open, open);
        if (open) peer.RaiseAutomationEvent(AutomationEvents.SelectionItemPatternOnElementSelected);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(SidebarTabButton owner) : ButtonAutomationPeer(owner), ISelectionItemProvider
    {
        public override object GetPattern(PatternInterface pattern) =>
            pattern == PatternInterface.SelectionItem ? this : base.GetPattern(pattern);

        public bool IsSelected => SideTabFace.GetIsOpen(Owner);
        public IRawElementProviderSimple? SelectionContainer => null;
        public void Select() => ((IInvokeProvider)base.GetPattern(PatternInterface.Invoke)).Invoke();
        public void AddToSelection() => Select();
        public void RemoveFromSelection() => throw new InvalidOperationException("One sidebar tab is always open.");
    }
}

/// <summary>
/// The sidebar's areas. The list keeps its current area while Home or History shows, so its own selection would tell a
/// screen reader that an area is open when none is. Here an area counts as selected only while its tab is open.
/// </summary>
public sealed class SidebarAreaList : ListBox
{
    /// <summary>A screen reader chose an area, which opens its page as a click does.</summary>
    internal event Action? AreaChosen;

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(SidebarAreaList owner) : ListBoxAutomationPeer(owner), ISelectionProvider
    {
        protected override ItemAutomationPeer CreateItemAutomationPeer(object item) => new AreaPeer(item, this);

        public bool CanSelectMultiple => false;
        public bool IsSelectionRequired => false;
        public IRawElementProviderSimple[] GetSelection() =>
            [.. (GetChildren() ?? []).OfType<AreaPeer>().Where(area => area.IsSelected).Select(ProviderFromPeer)];
    }

    private sealed class AreaPeer(object item, Peer list) : ListBoxItemAutomationPeer(item, list), ISelectionItemProvider
    {
        private SidebarAreaList List => (SidebarAreaList)ItemsControlAutomationPeer.Owner;

        public bool IsSelected => List.ItemContainerGenerator.ContainerFromItem(Item) is { } tab && SideTabFace.GetIsOpen(tab);
        public IRawElementProviderSimple SelectionContainer => ProviderFromPeer(ItemsControlAutomationPeer);
        public void Select()
        {
            if (!IsEnabled()) throw new ElementNotEnabledException();
            List.SelectedItem = Item;
            List.AreaChosen?.Invoke();
        }
        public void AddToSelection() => Select();
        public void RemoveFromSelection() => throw new InvalidOperationException("One sidebar tab is always open.");
    }
}
