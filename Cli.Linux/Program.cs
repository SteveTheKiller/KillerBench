using KillerBench.Cli.Linux;
using KillerBench.Engine.Linux;

if (!OperatingSystem.IsLinux())
{
    Console.Error.WriteLine("This is the Linux command line of KillerBench. It needs Linux.");
    return 2;
}
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, pressed) => { pressed.Cancel = true; stop.Cancel(); };
return await LinuxCommands.RunAsync(args, new LinuxSystem(), Console.Out, Console.Error, stop.Token);
