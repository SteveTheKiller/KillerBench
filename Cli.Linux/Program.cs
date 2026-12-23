using KillerBench.Cli.Linux;
using KillerBench.Engine.Linux;

if (!OperatingSystem.IsLinux())
{
    Console.Error.WriteLine("This is the Linux command line of KillerBench. It needs Linux.");
    return 2;
}
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, pressed) => { pressed.Cancel = true; stop.Cancel(); };
var system = new LinuxSystem();
return await LinuxCommands.RunAsync(args, system, new RepairHands(system, new HelperClient(system), RepairHands.FolderOf(system)), Console.Out, Console.Error, stop.Token);
