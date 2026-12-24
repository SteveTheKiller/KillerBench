using KillerBench.Engine.Core.Checks;

/// <summary>The list of areas and tools that the Windows window reads.</summary>
internal static class WindowsBenchChecks
{
    // The tab order in the window. Pictures, guides and the map on Home name the areas this way too.
    private static readonly string[] Areas = ["Diagnostics", "Repair", "Updates", "Devices", "Network", "Apps", "Maintenance", "Onboarding", "Security", "BitLocker", "Privacy", "Storage"];

    internal static void Run()
    {
        var list = WindowsBench.List;
        Require(list.Areas.Select(area => area.Id).SequenceEqual(Areas), "The areas keep their names and their order: " + string.Join(", ", list.Areas.Select(area => area.Id)));
        // BenchList itself refuses a tool that stands in two areas.
        foreach (var tool in WorkflowCatalog.All)
            Require(list.Find(tool.Key)?.Title == tool.Title, tool.Title + " is in an area.");
        // Start check shows this text first, so a check without one never started.
        string[] silent = [.. WorkflowCatalog.All.Where(tool => !HasPreview(tool.Kind)).Select(tool => tool.Title)];
        Require(silent.Length == 0, "Every check says what it will do: " + string.Join(", ", silent));
        foreach (var area in list.Areas)
            Require(WindowsBench.Workflows(area) is [var first, ..] && first.Key == area.Tools[0].Id, "The first tool of " + area.Id + " is a check, because it stands for the area.");
        Console.WriteLine("PASS: every Windows tool stands in one area, and the areas keep their order.");
    }

    private static bool HasPreview(WorkflowKind kind)
    {
        try { return Workflows.Preview(kind).Length > 0; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
