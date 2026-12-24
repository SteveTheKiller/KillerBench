namespace KillerBench.Engine.Core.Checks;

/// <summary>One thing that can be opened and run. Its name stays the same in every language and version.</summary>
public sealed record BenchTool(string Id, string Title)
{
    /// <summary>What it is for, in one sentence.</summary>
    public string About { get; init; } = "";
    /// <summary>What it looks at, one by one. Empty where the sentence above says it all.</summary>
    public IReadOnlyList<ToolDetail> Looks { get; init; } = [];
    /// <summary>What a person can change with it beside its repairs.</summary>
    public IReadOnlyList<ToolDetail> Changes { get; init; } = [];
}

/// <summary>One thing that a check looks at or that can be changed with it, and what that means.</summary>
public sealed record ToolDetail(string Name, string About);

/// <summary>One part of the computer with its tools, in the order in which they are shown. The first one stands for the area.</summary>
public sealed record BenchArea(string Id, IReadOnlyList<BenchTool> Tools);

/// <summary>Everything a window offers, sorted into areas. Each system fills its own list, and every window reads it the same way.</summary>
public sealed class BenchList
{
    private readonly Dictionary<string, (BenchArea Area, BenchTool Tool)> tools = new(StringComparer.Ordinal);

    public BenchList(IReadOnlyList<BenchArea> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var area in areas)
        {
            if (!names.Add(area.Id)) throw new ArgumentException("There are two areas named " + area.Id + ".", nameof(areas));
            if (area.Tools.Count == 0) throw new ArgumentException("The area " + area.Id + " has no tools.", nameof(areas));
            foreach (var tool in area.Tools)
                if (!tools.TryAdd(tool.Id, (area, tool))) throw new ArgumentException("The tool " + tool.Id + " is on the list twice.", nameof(areas));
        }
        Areas = areas;
    }

    public IReadOnlyList<BenchArea> Areas { get; }

    public BenchTool? Find(string tool) => tools.TryGetValue(tool, out var found) ? found.Tool : null;

    public BenchArea AreaOf(string tool) => tools.TryGetValue(tool, out var found) ? found.Area : throw new ArgumentException("There is no tool named " + tool + ".", nameof(tool));
}
