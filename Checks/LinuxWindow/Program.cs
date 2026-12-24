// Checks of the Linux window. Without arguments all of them run, and --only NAME runs one.
(string Name, Func<RealWindow, Task> Run)[] checks =
[
    ("scan", ScanChecks.RunAsync),
    ("search", SearchChecks.RunAsync),
    ("fill", FillChecks.RunAsync),
    ("colors", ColorChecks.RunAsync),
    ("repair", RepairChecks.RunAsync),
    ("deeper", RepairChecks.RunDeeperAsync),
    ("language", LanguageChecks.RunAsync),
    ("shell", ShellChecks.RunAsync),
    ("update", UpdateChecks.RunAsync),
    ("menu-entry", MenuEntryChecks.RunAsync),
];
var chosen = args is ["--only", var only] ? checks.Where(check => check.Name == only).ToArray() : checks;
if (chosen.Length == 0) { Console.Error.WriteLine("There is no check with that name. There are: " + string.Join(", ", checks.Select(check => check.Name))); return 2; }
foreach (var (name, run) in chosen)
{
    try { await RealWindow.Run(run); Console.WriteLine("PASS: " + name); }
    catch (Exception error) { Console.Error.WriteLine("FAIL: " + name + "\n" + error); return 1; }
}
return 0;
