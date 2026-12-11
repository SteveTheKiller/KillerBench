using System.Windows.Controls;

namespace KillerBench.Shell;

// The area page lists its checks on the left (CheckRows). The highlighted one is the check Start check
// runs; its name, options and consent fill the pane on the right (CheckDetailPane), which is always open,
// so what is selected and what will run are never hidden inside a collapsed box.
public partial class MainWindow
{
    private void OnCheckRowSelected(object sender, SelectionChangedEventArgs e)
    {
        // A different check starts at the top of its options, not wherever the last one was scrolled.
        if (e.AddedItems.Count > 0) ToolScroll?.ScrollToTop();
    }
}
