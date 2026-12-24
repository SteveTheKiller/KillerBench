using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Infrastructure;
using KillerBench.Engine.Windows.Primitives;

internal static class WindowsMtuDispatchChecks
{
    // Windows keeps no stored entry for an adapter that nobody ever changed, and Set-NetIPInterface can't make one. netsh does.
    // Every check here answers for both commands itself, or it would change this computer's network.
    private const string Commands = "function Get-NetIPInterface { param($InterfaceAlias,$AddressFamily,$ErrorAction) " +
        "if($InterfaceAlias -cne 'Ethernet 2'){throw 'Wrong interface'}; [pscustomobject]@{InterfaceIndex=12} };" +
        "function Set-NetIPInterface { param($InterfaceAlias,$AddressFamily,$NlMtuBytes,$PolicyStore,$ErrorAction) " +
        "if($PolicyStore -ne 'ActiveStore'){throw 'NO_STORED_ENTRY'}; throw 'ACTIVE_WRITE_FAILED' };";
    private static readonly ToolResult Number = new(0, "12", "", false), Ok = new(0, "Ok.", "", false), Set = new(0, "Set", "", false);

    internal static async Task RunAsync()
    {
        string[] stored = [];
        var result = await new WindowsInterfaceMtuSetAction((script, token, arguments) => WindowsNetAdapterPrimitives.RunAsync(Commands + script, token, arguments),
            (arguments, _) => { stored = arguments; return Task.FromResult(Ok); }).ExecuteAsync(Target(), TimeSpan.FromSeconds(10), null, CancellationToken.None);
        if (!stored.SequenceEqual(["interface", "ipv6", "set", "subinterface", "12", "mtu=1500", "store=persistent"]))
            throw new Exception("The stored MTU was written with: " + string.Join(" ", stored) + ", raw=" + result.Raw + result.Error);
        if (!result.Dispatched || result.Succeeded || !result.Raw.Contains("PersistentStore: completed.") || !result.Raw.Contains("ACTIVE_WRITE_FAILED"))
            throw new Exception("A partial MTU mutation was reported as never dispatched: dispatched=" + result.Dispatched + ", succeeded=" + result.Succeeded + ", raw=" + result.Raw);
        Console.WriteLine("PASS: MTU first-write success and second-write failure remain dispatched and uncertain.");

        foreach (var found in new[] { new ToolResult(1, "", "Exact interface not found.", false), new ToolResult(0, "", "", false), new ToolResult(0, "Ethernet", "", false) })
        {
            var (missing, calls) = await RunAsync(found, Ok, Set);
            if (missing.Dispatched || missing.Succeeded || calls != 1) throw new Exception("An interface without a number was changed: " + missing.Raw);
        }

        using (var stopped = new CancellationTokenSource())
        {
            var (canceled, calls) = await RunAsync(Number, Ok, Set, stopped, 2);
            if (!canceled.Dispatched || canceled.Succeeded || calls != 2 || !canceled.Raw.Contains("PersistentStore: completed.") || canceled.Raw.Contains("ActiveStore: dispatch"))
                throw new Exception("Cancellation after the persistent MTU write lost phase evidence or dispatched the next write.");
        }

        foreach (var failure in new ToolResult?[] { null, new(-1, "", "", false) { TimedOut = true }, new(0, "Set", "", true), new(1, "", "write failed", false) })
        {
            bool timedOut = failure is { TimedOut: true };
            var (second, calls) = await RunAsync(Number, Ok, failure);
            if (!second.Dispatched || second.Succeeded || calls != 3 || !second.Raw.Contains("PersistentStore: completed.") || !second.Raw.Contains("ActiveStore: dispatch requested;") || second.TimedOut != timedOut)
                throw new Exception("The second MTU write lost dispatch uncertainty or phase evidence after " + failure);
            var (first, before) = await RunAsync(Number, failure, Set);
            if (!first.Dispatched || first.Succeeded || before != 2 || first.Raw.Contains("completed.") || first.TimedOut != timedOut)
                throw new Exception("The first MTU write lost dispatch uncertainty or went on after " + failure);
        }

        var (succeeded, all) = await RunAsync(Number, Ok, Set);
        if (!succeeded.Dispatched || !succeeded.Succeeded || all != 3 || !succeeded.Raw.Contains("ActiveStore: completed.")) throw new Exception("Successful MTU phases were not preserved.");
        using (var stopped = new CancellationTokenSource())
        {
            stopped.Cancel();
            var (canceled, _) = await RunAsync(Number, Ok, Set, stopped);
            if (canceled.Dispatched || canceled.Succeeded) throw new Exception("Pre-canceled MTU action dispatched a write.");
        }
        Console.WriteLine("PASS: MTU cancellation, timeout, truncation, failure, success, and pre-dispatch refusal retain truthful phase state.");
    }

    // Reads the number, writes the stored value, writes the active one. An answer that is missing means that the command was interrupted.
    private static async Task<(ActionResult Result, int Calls)> RunAsync(ToolResult number, ToolResult? persistent, ToolResult? active, CancellationTokenSource? stop = null, int stopAfter = 0)
    {
        int calls = 0;
        Task<ToolResult> Answer(ToolResult? answer)
        {
            if (++calls == stopAfter) stop?.Cancel();
            return answer is null ? Task.FromException<ToolResult>(new OperationCanceledException()) : Task.FromResult(answer);
        }
        Task<ToolResult> Script(string script, CancellationToken token, string[] arguments)
        {
            if (!arguments.SequenceEqual(calls == 0 ? ["Ethernet 2", "IPv6"] : new[] { "Ethernet 2", "IPv6", "1500" })) throw new Exception("MTU phase changed target or order.");
            return Answer(calls == 0 ? number : active);
        }
        var result = await new WindowsInterfaceMtuSetAction(Script, (_, _) => Answer(persistent)).ExecuteAsync(Target(), TimeSpan.FromSeconds(10), null, stop?.Token ?? CancellationToken.None);
        return (result, calls);
    }

    private static Dictionary<string, string> Target() => new() { ["name"] = "Ethernet 2", ["family"] = "IPv6", ["mtu"] = "1500" };
}
