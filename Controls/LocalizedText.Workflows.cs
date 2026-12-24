using System.Globalization;
using System.Windows;
using System.Windows.Data;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Workflows;

namespace KillerBench.Controls;

public static partial class LocalizedText
{
    public static string Workflow(WorkflowKind kind) =>
        Application.Current?.TryFindResource("Str_Workflow_" + kind) as string
        ?? WorkflowCatalog.All.Single(workflow => workflow.Kind == kind).Title;
}

/// <summary>Shows a workflow picker entry in the selected language, and a repair of an area by its name.</summary>
public sealed class WorkflowTitleConverter : IValueConverter
{
    public static WorkflowTitleConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value switch { WorkflowDefinition workflow => LocalizedText.Workflow(workflow.Kind), BenchTool tool => tool.Title, _ => value?.ToString() ?? "" };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
