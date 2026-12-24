// A panel that also draws, as a WPF Panel with an OnRender does. Avalonia seals a panel's own drawing, so a layer under the children does it.
// A recorded picture as the background would be shorter, but recording loses every rounded corner.
namespace KillerBench.Controls;

public abstract class DrawnPanel : Avalonia.Controls.Panel
{
    private readonly Layer layer;

    protected DrawnPanel()
    {
        layer = new(this) { ZIndex = -1, IsHitTestVisible = false };
        // Behind the last child in the list, so the children keep the places Panel gives them. ZIndex puts it below them.
        VisualChildren.Add(layer);
        // It isn't a child in the list, so it doesn't inherit the reading direction. Without it the children would turn around and the picture wouldn't.
        layer.Bind(FlowDirectionProperty, this.GetObservable(FlowDirectionProperty));
    }

    protected Avalonia.Controls.Controls InternalChildren => Children;
    protected double ActualWidth => Bounds.Width;
    protected double ActualHeight => Bounds.Height;
    protected virtual void OnRender(DrawingContext dc) { }
    protected new void InvalidateVisual() => layer.InvalidateVisual();

    protected override void ArrangeCore(Rect finalRect)
    {
        base.ArrangeCore(finalRect);
        layer.Measure(Bounds.Size);
        layer.Arrange(new Rect(Bounds.Size));
    }

    private sealed class Layer(DrawnPanel owner) : Avalonia.Controls.Control
    {
        public override void Render(Avalonia.Media.DrawingContext context) => owner.OnRender(context);
    }
}
