namespace KillerBench.Engine.Core.Primitives;

/// <summary>How full one disk is, in bytes.</summary>
public sealed record DiskRoom(string Name, ulong Used, ulong Total)
{
    /// <summary>True when the check calls it full. Being out of room for more files counts too, so the two numbers alone don't tell.</summary>
    public bool IsFull { get; init; }
}
