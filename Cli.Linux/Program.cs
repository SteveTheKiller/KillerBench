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
// The width is read for every line, because the window can change its size meanwhile. A file or another program has none, and its lines stay whole.
TextWriter output = new TerminalWriter(Console.Out, LinuxSystem.OutputColumns), error = new TerminalWriter(Console.Error, LinuxSystem.ErrorColumns);
return await LinuxCommands.RunAsync(args, system, new RepairHands(system, new HelperClient(system), RepairHands.FolderOf(system)), output, error, stop.Token);
