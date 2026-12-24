// The sidebar's tabs for a screen reader. Shell/SidebarTabs.cs says the same to Windows' UI Automation.
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using KillerBench.Controls;

namespace KillerBench.Shell;

/// <summary>A sidebar tab that is a button: a screen reader hears whether its page is open.</summary>
public sealed class SidebarTabButton : Avalonia.Controls.Button
{
    private bool reported;

    protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Button);

    internal void ReportOpen()
    {
        bool open = SideTabFace.GetIsOpen(this);
        if (open == reported) return;
        reported = open;
        ControlAutomationPeer.FromElement(this)?.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !open, open);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(SidebarTabButton owner) : ButtonAutomationPeer(owner), ISelectionItemProvider
    {
        public bool IsSelected => SideTabFace.GetIsOpen(Owner);
        public ISelectionProvider? SelectionContainer => null;
        public void Select() => Invoke();
        public void AddToSelection() => Select();
        public void RemoveFromSelection() => throw new InvalidOperationException("One sidebar tab is always open.");
    }
}

/// <summary>The areas between Home and History. The open one is the area whose page is showing, not the one the list last had selected.</summary>
public sealed class SidebarAreaList : Avalonia.Controls.ListBox
{
    internal event Action? AreaChosen;

    protected override Type StyleKeyOverride => typeof(Avalonia.Controls.ListBox);

    protected override Avalonia.Controls.Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) => new Area(this);

    private sealed class Area(SidebarAreaList list) : ListBoxItem
    {
        internal SidebarAreaList List => list;
        protected override Type StyleKeyOverride => typeof(ListBoxItem);
        protected override AutomationPeer OnCreateAutomationPeer() => new AreaPeer(this);
    }

    private sealed class AreaPeer(Area owner) : ListItemAutomationPeer(owner), ISelectionItemProvider
    {
        bool ISelectionItemProvider.IsSelected => SideTabFace.GetIsOpen(Owner);
        void ISelectionItemProvider.Select()
        {
            var list = ((Area)Owner).List;
            list.SelectedIndex = list.IndexFromContainer((Area)Owner);
            list.AreaChosen?.Invoke();
        }
        void ISelectionItemProvider.AddToSelection() => ((ISelectionItemProvider)this).Select();
        void ISelectionItemProvider.RemoveFromSelection() => throw new InvalidOperationException("One sidebar tab is always open.");
    }
}
