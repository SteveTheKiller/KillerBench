using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using KillerBench.Services;

/// <summary>The update helper's own launch, in Windows PowerShell with two variables whose names differ only by case, such as HTTP_PROXY and
/// http_proxy. Windows allows that, but .NET Framework's list of a new process's variables doesn't.</summary>
internal static class UpdateVariableChecks
{
    internal static void Run(string scratch)
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetFullPath(scratch), "update-variables-" + Guid.NewGuid().ToString("N"))).FullName;
        try { Launch(folder); }
        finally
        {
            // The app's own console closes a moment after it wrote its file.
            for (int wait = 0; wait < 50 && Directory.Exists(folder); wait++)
                try { Directory.Delete(folder, true); } catch (IOException) { Thread.Sleep(100); }
        }
    }

    private static void Launch(string folder)
    {
        string app = Path.Combine(folder, "app.cmd"), script = Path.Combine(folder, "helper.ps1"), opened = Path.Combine(folder, "opened"), said = Path.Combine(folder, "said");
        File.WriteAllText(app, "@set > \"" + opened + "-unfinished\"\r\n@move \"" + opened + "-unfinished\" \"" + opened + "\" > nul\r\n");
        File.WriteAllText(script, "try {\r\n" + UpdateImagePublication.Guard + "\r\n$env:KillerOriginalPSModulePath = 'the user''s'\r\n$env:PSModulePath = 'the helper''s'\r\n"
            + "[KillerUpdateGuard]::Launch('" + app.Replace("'", "''") + "', '', $false)\r\n"
            + "[IO.File]::WriteAllText('" + said.Replace("'", "''") + "', $env:PSModulePath + '|' + $env:KillerOriginalPSModulePath)\r\n"
            + "} catch { [IO.File]::WriteAllText('" + said.Replace("'", "''") + "', $_.Exception.ToString()) }\r\n", new System.Text.UTF8Encoding(true));

        var variables = Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>().Select(pair => pair.Key + "=" + pair.Value)
            .Where(pair => !pair.StartsWith("PSModulePath=", StringComparison.OrdinalIgnoreCase))
            .Concat(["KILLER_CASE=upper", "killer_case=lower"]).Order(StringComparer.OrdinalIgnoreCase);
        Start("\"" + Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe") + "\" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\"",
            string.Join('\0', variables) + "\0\0");

        string answer = File.Exists(said) ? File.ReadAllText(said) : "nothing";
        Require(answer == "the helper's|the user's", "The helper opens the app and keeps its own variables. It said: " + answer);
        for (int wait = 0; wait < 100 && !File.Exists(opened); wait++) Thread.Sleep(100);
        string[] got = File.Exists(opened) ? File.ReadAllLines(opened) : [];
        // A shell such as Git Bash writes PSModulePath in capitals, and Windows takes that for the same name.
        Require(got.Contains("PSModulePath=the user's", StringComparer.OrdinalIgnoreCase), "The app gets the user's PSModulePath back.");
        foreach (string wanted in new[] { "KILLER_CASE=upper", "killer_case=lower" }) Require(got.Contains(wanted), "The app gets " + wanted);
        Require(!got.Any(line => line.StartsWith("KillerOriginalPSModulePath=", StringComparison.OrdinalIgnoreCase)), "The helper's own variable stays with the helper.");
        Console.WriteLine("PASS: the update helper opens the app with the user's variables, also when two of their names differ only by case.");
    }

    private static void Start(string command, string variables)
    {
        var how = new Startup { Size = Marshal.SizeOf<Startup>() };
        IntPtr block = Marshal.StringToHGlobalUni(variables);
        try
        {
            // Unicode variables, no window.
            if (!CreateProcess(null, new System.Text.StringBuilder(command), IntPtr.Zero, IntPtr.Zero, false, 0x08000400, block, null, ref how, out var started)) throw new Win32Exception();
            uint waited = WaitForSingleObject(started.Process, 60_000);
            CloseHandle(started.Thread);
            CloseHandle(started.Process);
            Require(waited == 0, "The helper finishes within a minute.");
        }
        finally { Marshal.FreeHGlobal(block); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Startup
    {
        public int Size; public IntPtr Reserved, Desktop, Title; public int X, Y, Width, Height, Columns, Rows, Fill, Flags; public short Show, More; public IntPtr MoreData, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Started { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

    [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcess(string? application, System.Text.StringBuilder command, IntPtr processRights, IntPtr threadRights, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint how, IntPtr variables, string? folder, ref Startup startup, out Started started);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
