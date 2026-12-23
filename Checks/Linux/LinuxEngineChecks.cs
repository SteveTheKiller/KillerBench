/// <summary>Everything that tests the Linux side. Both check programs run this one list.</summary>
internal static class LinuxEngineChecks
{
    internal static async Task RunAsync(string scratch)
    {
        await LinuxSystemChecks.RunAsync(scratch);
        await LinuxServiceChecks.RunAsync();
        await LinuxCommandChecks.RunAsync();
    }
}
