namespace KillerBench.Engine.Linux;

/// <summary>
/// Sends each request to where it belongs. What is the person's own is repaired right here, without a password and with its record
/// in their own folder. Everything else goes to the helper, which works as root.
/// </summary>
public sealed class RepairHands(ILinuxSystem system, IHelper helper, string folder) : IHelper
{
    public static Phrase NotForRoot => $"This is about your own files and programs, not those of root. Run it without sudo.";

    public static string FolderOf(ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return system.Home + "/.local/share/KillerBench/Repairs";
    }

    /// <summary>The person's own repairs that nothing has confirmed. Nobody has to enter a password to see them.</summary>
    public IReadOnlyList<RecordAnswer> Own() => system.IsRoot ? [] : new HelperTasks(system, folder).Open();

    /// <summary>True when the password is asked for before anyone can see what this repair would do.</summary>
    public bool AsksToLook(LinuxRepair repair)
    {
        ArgumentNullException.ThrowIfNull(repair);
        return !system.IsRoot && LinuxRepairs.IsOffered(repair, system) && LinuxRepairs.OnlyRootLooks(repair, system);
    }

    /// <summary>True when the repair itself asks for the password.</summary>
    public bool AsksToRepair(LinuxRepair repair)
    {
        ArgumentNullException.ThrowIfNull(repair);
        return !system.IsRoot && !repair.Personal;
    }

    public HelperAnswer? Missing() => helper.Missing() is { } missing ? WithInstall(missing) : null;

    // A copy from a folder or an AppImage has no helper, and this is how a person gets it.
    private HelperAnswer WithInstall(HelperAnswer answer) => answer.Kind == HelperEnd.NotInstalled ? answer with { Install = HelperPlace.InstallCommand(system) } : answer;

    /// <summary>True when the system's own repairs may have left open records, which only root can read. Until the first repair, their folder isn't there.</summary>
    public bool MayHaveSystemRecords() => system.Exists(HelperPlace.Records);

    /// <summary>The command that takes the repair back. It is asked for before the repair. Null when there is no way back or none is needed.</summary>
    public string? Undo(LinuxRepair repair, IReadOnlyDictionary<string, string> options)
    {
        ArgumentNullException.ThrowIfNull(repair);
        ArgumentNullException.ThrowIfNull(options);
        return repair.Undo?.Invoke(system, repair.Choice is { } choice ? options.GetValueOrDefault(choice.Option, "") : "");
    }

    /// <summary>How to do it without KillerBench. A look says it too, so this is for a repair that couldn't be looked at.</summary>
    public string? Yourself(LinuxRepair repair, IReadOnlyDictionary<string, string> options)
    {
        ArgumentNullException.ThrowIfNull(repair);
        ArgumentNullException.ThrowIfNull(options);
        return LinuxRepairs.Yourself(repair, system, options);
    }

    /// <summary>Looks what a repair would do. Only where root is needed for that, and the repair is offered at all, a password is asked for.</summary>
    public async Task<HelperAnswer> PreviewAsync(LinuxRepair repair, Dictionary<string, string> options, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(repair);
        ArgumentNullException.ThrowIfNull(options);
        if (AsksToLook(repair))
            return WithInstall(await helper.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Preview) { Repair = repair.Id, Options = options.Count > 0 ? options : null }, null, token).ConfigureAwait(false));
        return new(HelperEnd.Answered) { Reply = new(HelperReplyKind.Preview) { Preview = await RepairPreview.LookAsync(repair.Id, options, system, token).ConfigureAwait(false) } };
    }

    public async Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply>? progress = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        bool own = request.Task switch
        {
            HelperTask.Repair => LinuxRepairs.Find(request.Repair ?? "") is { Personal: true },
            HelperTask.Review or HelperTask.Close => Own().Any(record => record.Id == request.Record),
            _ => false
        };
        if (!own) return WithInstall(await helper.AskAsync(request, progress, token).ConfigureAwait(false));
        token.ThrowIfCancellationRequested();
        // From here on it goes to its end. Half a repair without its proof would be worse than a few more seconds.
        using var stop = token.Register(() => progress?.Report(new(HelperReplyKind.Progress) { Text = (Phrase)$"The repair has started, so KillerBench finishes it first." }));
        return new(HelperEnd.Answered) { Reply = await new HelperTasks(system, folder).RunAsync(request, progress ?? new Nobody(), CancellationToken.None).ConfigureAwait(false) };
    }

    private sealed class Nobody : IProgress<HelperReply> { public void Report(HelperReply value) { } }
}
