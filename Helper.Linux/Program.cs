using KillerBench.Engine.Linux;

if (!OperatingSystem.IsLinux())
{
    Console.Error.WriteLine("This is a part of KillerBench for Linux.");
    return 2;
}
using var awake = args is ["job"] ? SleepLock.Take() : null;
return await HelperProgram.RunAsync(args, new LinuxSystem(), Console.OpenStandardInput(), Console.Out, HelperPlace.Records, HelperJob.RunAsync);
