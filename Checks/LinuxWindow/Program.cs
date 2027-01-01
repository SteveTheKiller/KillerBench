using System.Diagnostics;

// Checks of the Linux window. Without arguments all of them run, and --only NAME runs one.
(string Name, Func<RealWindow, Task> Run)[] checks =
[
    ("scan", ScanChecks.RunAsync),
    ("saved", SavedChecks.RunAsync),
    ("log", LogChecks.RunAsync),
    ("search", SearchChecks.RunAsync),
    ("fill", FillChecks.RunAsync),
    ("colors", ColorChecks.RunAsync),
    ("repair", RepairChecks.RunAsync),
    ("deeper", RepairChecks.RunDeeperAsync),
    ("language", LanguageChecks.RunAsync),
    ("shell", ShellChecks.RunAsync),
    ("wheel", WheelChecks.RunAsync),
    ("frame", FrameChecks.RunAsync),
    ("title-row", TitleRowChecks.RunAsync),
    ("page-size", PageSizeChecks.RunAsync),
    ("place", PlaceChecks.RunAsync),
    ("dialog-size", DialogSizeChecks.RunAsync),
    ("settings-title", SettingsTitleChecks.RunAsync),
    ("low-menu", LowMenuChecks.RunAsync),
    ("language-row", LanguageRowChecks.RunAsync),
    ("exposure", ExposureThemeChecks.RunAsync),
    ("bruised", BruisedThemeChecks.RunAsync),
    ("classic-side", ClassicSideChecks.RunAsync),
    ("leaning-tabs", LeaningTabsChecks.RunAsync),
    ("site-picture", SitePicture.RunAsync),
    ("update", UpdateChecks.RunAsync),
    ("menu-entry", MenuEntryChecks.RunAsync),
];
if (args is ["--only", var only])
{
    if (checks.FirstOrDefault(check => check.Name == only) is not { Run: { } run }) { Console.Error.WriteLine("There is no check with that name. There are: " + string.Join(", ", checks.Select(check => check.Name))); return 2; }
    try { await RealWindow.Run(run); Console.WriteLine("PASS: " + only); return 0; }
    catch (Exception error) { Console.Error.WriteLine("FAIL: " + only + "\n" + error); return 1; }
}
// Each one gets a window of its own, so what one of them scans or repairs can't change what the next one sees.
string program = Environment.ProcessPath ?? throw new InvalidOperationException("This program doesn't know its own path.");
string[] start = Path.GetFileNameWithoutExtension(program) == "dotnet" ? [Environment.GetCommandLineArgs()[0]] : [];
int failed = 0;
foreach (var (name, _) in checks)
{
    using var one = Process.Start(new ProcessStartInfo(program, [.. start, "--only", name])) ?? throw new InvalidOperationException("The check " + name + " didn't start.");
    await one.WaitForExitAsync();
    if (one.ExitCode != 0) failed++;
}
return failed == 0 ? 0 : 1;
