namespace KillerBench.Engine.Linux;

/// <summary>Moves a sign-in file aside that belongs to someone else, mostly to root. The folder is the person's own, so they may do that, and the next sign-in makes a new file.</summary>
internal static class SignInRepair
{
    private const uint KindOfFile = 0xF000, RegularFile = 0x8000;
    private static readonly string[] Files = [".Xauthority", ".ICEauthority"];

    internal static readonly LinuxRepair MoveAside = new("system.sign-in-files-aside", "system.sign-in-files", "Move a blocking sign-in file aside",
        "Renames the file, so that the next sign-in makes a new one. Until then, open windows may refuse to start new programs.",
        "the old name is free. Whether the desktop starts shows at the next sign-in", TestedSystems.Debian13 | TestedSystems.Ubuntu2604 | TestedSystems.Ubuntu2404 | TestedSystems.Fedora44 | TestedSystems.Leap16,
        // An older file that was moved aside before keeps its content under a number.
        new(LookAsync, (system, file) => new("mv", "--no-target-directory", "--backup=numbered", "--", system.Home + "/" + file, system.Home + "/" + Old(file)), ProofAsync))
    {
        Choice = new("file", "The name of the sign-in file", @"\.(X|ICE)authority"),
        Undo = (_, file) => "mv ~/" + Old(file) + " ~/" + file,
        Personal = true,
        InContainers = true
    };

    private static string Old(string file) => file + ".killerbench-old";

    private static Task<PrimitiveResult> LookAsync(ILinuxSystem system, CancellationToken token)
    {
        ProbeChoice[] blocked = [.. Files.Where(file => IsBlocked(system, file)).Select(file => new ProbeChoice(file, "~/" + file) { Detail = (Phrase)$"It belongs to another account." })];
        return Task.FromResult(blocked.Length == 0 ? Evidence.Good($"No sign-in file belongs to another account.") : Evidence.Fixable($"These belong to another account: {List(blocked.Select(file => file.Label))}.", blocked));
    }

    private static Task<PrimitiveResult> ProofAsync(ILinuxSystem system, string file, CancellationToken token) =>
        Task.FromResult(IsBlocked(system, file) ? Evidence.Bad($"{Exact("~/" + file)} still belongs to another account.") : Evidence.Good($"The name {Exact("~/" + file)} is free for the next sign-in."));

    private static bool IsBlocked(ILinuxSystem system, string file) =>
        system.LinkTarget(system.Home + "/" + file) is null && system.Facts(system.Home + "/" + file) is { } about && (about.Mode & KindOfFile) == RegularFile && about.Owner != system.UserId;
}
