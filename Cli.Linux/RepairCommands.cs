using System.IO;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

namespace KillerBench.Cli.Linux;

/// <summary>Everything that needs root. As on Windows, a repair only shows what it would do until "--execute" stands behind it.</summary>
internal sealed class RepairCommands(ILinuxSystem system, RepairHands hands, TextWriter output, TextWriter error, CancellationToken token)
{
    private const string Program = "killerbench-cli ";
    // More names than this make a command that nobody wants to copy.
    private const int MostNamed = 3;
    private bool rootLooked;

    public int List()
    {
        var offered = LinuxRepairs.All.Where(repair => LinuxRepairs.IsOffered(repair, system)).ToArray();
        if (offered.Length == 0) output.WriteLine("KillerBench's repairs weren't tried on this system, so it offers none. The checks show the commands.");
        foreach (var repair in offered) output.WriteLine(repair.Id.PadRight(28) + repair.Title);
        return 0;
    }

    public async Task<int> RepairAsync(string id, string[] rest)
    {
        if (LinuxRepairs.Find(id) is not { } repair) throw new UsageException("There is no repair named '" + id + "'. See: " + Program + "repair list");
        if (repair.Personal && system.IsRoot) throw new UsageException(RepairHands.NotForRoot);
        var (options, execute) = Given(rest);
        var known = LinuxRepairs.Pack(system).Recipes.Single(recipe => recipe.Id == id).Options.Select(option => option.Name).ToArray();
        if (options.Keys.Except(known, StringComparer.Ordinal).FirstOrDefault() is { } unknown) throw new UsageException("This repair has no option named '" + unknown + "'.");

        var looked = await hands.PreviewAsync(repair, options, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (looked.Reply?.Preview is not { } preview) return Unanswered(looked);
        output.WriteLine(repair.Title);
        output.WriteLine("  Found: " + preview.Detail);
        if (preview.Outcome == RecipeRunOutcome.Clear) { output.WriteLine("There is nothing to repair."); return 0; }
        if (preview.Choices is { } choices && repair.Choice is { } choice)
        {
            foreach (var item in choices) output.WriteLine("    " + item.Value.PadRight(28) + "  " + (item.Detail ?? (item.Label == item.Value ? "" : item.Label)));
            output.WriteLine((execute ? "Nothing was changed. " : "") + "Choose one with: " + Program + "repair " + id + " --option " + choice.Option + "=NAME");
            return execute ? 3 : 0;
        }
        if (preview.Confirmation is null)
        {
            if (preview.Next is not null) output.WriteLine("  Next: " + preview.Next);
            output.WriteLine("KillerBench doesn't repair this here. Nothing was changed.");
            return 3;
        }
        output.WriteLine("  What it does: " + repair.Effects + (repair.Personal ? " It needs no password." : ""));
        foreach (var item in preview.Changes ?? []) output.WriteLine("    " + item.Label.PadRight(40) + "  " + item.Detail);
        output.WriteLine("  It counts as repaired when " + repair.Scope + ".");
        if (repair.Undo?.Invoke(system, repair.Choice is { } picked ? options[picked.Option] : "") is { } undo) output.WriteLine("  Take it back with: " + undo);
        if (!execute) { output.WriteLine("Nothing was changed. Repair it with: " + Program + string.Join(' ', ["repair", id, .. options.Select(option => "--option " + ShellText.Quote(option.Key + "=" + option.Value)), "--execute"])); return 0; }

        var answer = await hands.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Repair) { Repair = id, Options = options.Count > 0 ? options : null, Confirmed = preview.Confirmation }, new Said(error), token).ConfigureAwait(false);
        if (answer.Reply?.Repair is not { } done)
        {
            if (answer.Kind is HelperEnd.GoesOn or HelperEnd.Lost) error.WriteLine(answer.Explain() + " See: " + Program + "review");
            return answer.Kind switch { HelperEnd.GoesOn => 130, HelperEnd.Lost => 3, _ => Unanswered(answer) };
        }
        output.WriteLine((done.Outcome == RecipeRunOutcome.Repaired ? "Repaired. " : "") + done.Detail);
        if (done.Uncertain) output.WriteLine("Look at it again with: " + Program + "review");
        return done.Outcome switch { RecipeRunOutcome.Repaired or RecipeRunOutcome.Clear => 0, RecipeRunOutcome.RestartRequired => 4, _ => 3 };
    }

    public async Task<int> ReviewAsync(string[] rest)
    {
        if (rest.Length == 0) return await RecordsAsync().ConfigureAwait(false);
        if (rest is not ([_] or [_, "--close", _]) || rest.Where((_, at) => at != 1).Any(name => name.Length != 64 || !name.All(char.IsAsciiHexDigitUpper))) throw new UsageException("The names of the open repairs come from: " + Program + "review");
        bool close = rest.Length == 3;
        var answer = await hands.AskAsync(new(HelperRequest.CurrentVersion, close ? HelperTask.Close : HelperTask.Review) { Record = rest[0], Fingerprint = close ? rest[2] : null }, null, token).ConfigureAwait(false);
        if (answer.Reply is { Closed: { } closed })
        {
            output.WriteLine(closed switch
            {
                CloseRepairOutcome.Closed => "The record is closed. The repair can run again.",
                CloseRepairOutcome.InUse => "The repair is still running, so its record stays open.",
                _ => "The record isn't the one you looked at any more, so it stays open. Look at it again with: " + Program + "review " + rest[0]
            });
            return closed == CloseRepairOutcome.Closed ? 0 : 3;
        }
        if (answer.Reply is not { Kind: HelperReplyKind.Review } review) return Unanswered(answer);
        output.WriteLine(review.Text);
        if (review.Records is not [{ } open]) { output.WriteLine("The repair is confirmed, and its record is closed."); return 0; }
        output.WriteLine("The record stays open until you close it. Afterwards the same repair can run again:");
        output.WriteLine("  " + Program + "review " + open.Id + " --close " + open.Fingerprint);
        return 3;
    }

    /// <summary>Asks root for the answers that this account can't get, and puts both together.</summary>
    public async Task<ScanResult> DeeperAsync(ScanResult own)
    {
        string[] names = [.. own.Checks.Select(check => check.Id).Where(DeeperLook.Needs)];
        if (system.IsRoot || names.Length == 0) return own;
        var answer = await hands.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Deeper) { Checks = names }, null, token).ConfigureAwait(false);
        if (answer.Reply?.Scan is not { } root)
        {
            if (answer.Kind == HelperEnd.Dismissed) { error.WriteLine("No password was entered. These are the answers without it."); return own; }
            // What the system said may end without a period, so this gets a line of its own.
            error.WriteLine(answer.Reply?.Text ?? answer.Explain());
            error.WriteLine("These are the answers without root.");
            return own;
        }
        rootLooked = true;
        return own with { Elapsed = own.Elapsed + root.Elapsed, Checks = [.. own.Checks.Select(check => root.Checks.FirstOrDefault(deeper => deeper.Id == check.Id) is { } deeper ? DeeperLook.Merge(check, deeper) : check)] };
    }

    /// <summary>What can come next: the full answers with the password, and the repairs for what was found.</summary>
    public void Offer(ScanResult result)
    {
        string[] closed = [.. result.Checks.Where(check => check.Status == CheckStatus.Incomplete && DeeperLook.Needs(check.Id)).Select(check => check.Id)];
        if (closed.Length > 0 && !rootLooked && !system.IsRoot)
            output.WriteLine("KillerBench may see more with your password. It asks for it with: " + Program + (closed.Length > MostNamed ? "scan" : "check " + string.Join(' ', closed)) + " --deeper");
        foreach (string id in result.Checks.SelectMany(check => check.Repairs).Distinct(StringComparer.Ordinal))
            output.WriteLine("KillerBench can repair this: " + LinuxRepairs.Find(id)?.Title + ". Look at it with: " + Program + "repair " + id);
    }

    private async Task<int> RecordsAsync()
    {
        // The person's own ones come first, because they need no password.
        var own = hands.Own();
        List(own);
        var answer = await hands.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Records), null, token).ConfigureAwait(false);
        if (answer.Reply?.Records is { } others)
        {
            List(others);
            if (own.Count + others.Count == 0) output.WriteLine("No repair is open.");
            return own.Count + others.Count == 0 ? 0 : 3;
        }
        int unanswered = Unanswered(answer);
        if (own.Count == 0) return unanswered;
        error.WriteLine("Whether repairs of the system are open shows only with the password.");
        return 3;
    }

    private void List(IReadOnlyList<RecordAnswer> records)
    {
        if (records.Count > 0) output.WriteLine("These repairs were started, and nothing has confirmed them:");
        foreach (var record in records)
        {
            output.WriteLine("  " + (record.Repair is null ? "A damaged record" : LinuxRepairs.Find(record.Repair)?.Title ?? record.Repair) + (record.Target is null ? "" : ": " + record.Target) + (record.StartedUtc is { } started ? FormattableString.Invariant($", started {started:yyyy-MM-dd HH:mm} UTC") : "") +
                (record.InUse ? ", still running" : record.State == OpenRepairState.WaitsForRestart ? ", waits for a restart" : ""));
            output.WriteLine("    " + Program + "review " + record.Id);
        }
    }

    private int Unanswered(HelperAnswer answer)
    {
        error.WriteLine(answer.Reply?.Text ?? answer.Explain());
        return answer.Kind == HelperEnd.Dismissed ? 130 : 1;
    }

    private static (Dictionary<string, string> Options, bool Execute) Given(string[] rest)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        bool execute = false;
        for (int i = 0; i < rest.Length; i++)
        {
            if (rest[i] == "--execute") execute = true;
            else if (rest[i] == "--option" && i + 1 < rest.Length && rest[i + 1].Split('=', 2) is [{ Length: > 0 } name, var value]) { options[name] = value; i++; }
            else throw new UsageException("Usage: " + Program + "repair ID [--option NAME=VALUE]... [--execute]");
        }
        return (options, execute);
    }

    private sealed class Said(TextWriter error) : IProgress<HelperReply>
    {
        public void Report(HelperReply value) { if (value.Text is not null) error.WriteLine(value.Text); }
    }
}
