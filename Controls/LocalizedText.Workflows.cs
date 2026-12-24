using System.Windows;
using KillerBench.Engine.Workflows;

namespace KillerBench.Controls;

public static partial class LocalizedText
{
    public static string Workflow(WorkflowKind kind) =>
        Application.Current?.TryFindResource("Str_Workflow_" + kind) as string
        ?? WorkflowCatalog.All.Single(workflow => workflow.Kind == kind).Title;
}
