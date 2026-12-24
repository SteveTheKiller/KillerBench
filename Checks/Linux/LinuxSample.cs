using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>Runs one check on a recorded computer, the way the scan does.</summary>
internal static class LinuxSample
{
    internal static async Task<CheckResult> CheckAsync(RecordedLinux computer, string id) =>
        await LinuxScan.CheckAsync(LinuxChecks.Find(id) ?? throw new Exception("There is no check named " + id + "."), computer, CancellationToken.None);

    internal static void Is(CheckResult result, CheckStatus status, params string[] says)
    {
        Require(result.Status == status, result.Id + " should be " + status + " and is " + result.Status + ": " + result.Detail);
        foreach (string text in says) Require(result.Detail.Contains(text, StringComparison.Ordinal), result.Id + " should say '" + text + "' and says: " + result.Detail);
    }

    /// <summary>What to do next ends with this command, ready to copy.</summary>
    internal static void Says(CheckResult result, string command) =>
        Require(result.Next?.EndsWith(": " + command, StringComparison.Ordinal) == true, result.Id + " should end with '" + command + "' and ends with: " + result.Next);

    internal static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
