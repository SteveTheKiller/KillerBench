/// <summary>Everything that tests the Linux side. Both check programs run this one list.</summary>
internal static class LinuxEngineChecks
{
    internal static async Task RunAsync(string scratch)
    {
        PhraseChecks.Run();
        await LinuxSystemChecks.RunAsync(scratch);
        await LinuxPackageChecks.RunAsync();
        await LinuxServiceChecks.RunAsync();
        await LinuxStorageChecks.RunAsync();
        await LinuxNetworkChecks.RunAsync();
        await LinuxDeviceChecks.RunAsync();
        await LinuxHealthChecks.RunAsync();
        await LinuxAccountChecks.RunAsync();
        await LinuxSymptomChecks.RunAsync();
        LinuxSavedReportChecks.Run(scratch);
        await LinuxSavedLogChecks.RunAsync(scratch);
        await LinuxRepairChecks.RunAsync();
        await LinuxServiceRepairChecks.RunAsync(scratch);
        await LinuxNetworkRepairChecks.RunAsync(scratch);
        await LinuxDeviceRepairChecks.RunAsync(scratch);
        await LinuxSpaceRepairChecks.RunAsync(scratch);
        await LinuxPackageRepairChecks.RunAsync(scratch);
        await LinuxRpmRepairChecks.RunAsync(scratch);
        await LinuxStartupRepairChecks.RunAsync(scratch);
        await LinuxPersonalRepairChecks.RunAsync(scratch);
        await LinuxHelperChecks.RunAsync(scratch);
        await LinuxCommandChecks.RunAsync(scratch);
        HardwareListChecks.Run();
        await LinuxMakerChecks.RunAsync(scratch);
        await LinuxTerminalChecks.RunAsync();
        await LinuxRepairCommandChecks.RunAsync(scratch);
    }
}
