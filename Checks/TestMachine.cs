using System;
using System.IO;

/// <summary>Whether this is a machine kept for tests. A few checks change Windows or a disk, so they refuse everywhere else.
/// Such a machine says so itself, with a file that a person puts there by hand. No check ever makes it.</summary>
internal static class TestMachine
{
    internal const string Refusal = "Refused, because this isn't a machine kept for tests. Nothing was changed.";

    private static bool unmarked;

    internal static string Marker => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "killer-test-machine")
        : "/etc/killer-test-machine";

    /// <summary>The first line of every check that needs such a machine. What else a check asks for comes after it.</summary>
    internal static void Require()
    {
        if (unmarked || !File.Exists(Marker)) throw new InvalidOperationException(Refusal);
    }

    /// <summary>Acts as if the file weren't there. The other way around isn't possible.</summary>
    internal static void WithoutMarker(Action action)
    {
        unmarked = true;
        try { action(); }
        finally { unmarked = false; }
    }
}
