using System.Globalization;

namespace KillerBench.Engine.Windows;

/// <summary>
/// What problems and single repairs run with: the packs, the problems, the probes and actions, the lists a person picks from, where open
/// repairs and the journal are kept, and who KillerBench runs as. The window asks for the one of this computer. A check puts its own in,
/// so nothing it does can reach a real service.
/// </summary>
public sealed record RecipeDesk(IReadOnlyList<RecipePack> Packs, SymptomCatalog Problems, PrimitiveLibrary Library, PrimitiveLibrary Lists,
    FileRecipeOperationStore Store, Func<string, IRecipeJournal> OpenJournal, Func<bool> Elevated, Func<bool> OtherAccount)
{
    /// <summary>Uses the same open repairs and the same folder for journals as the command line.</summary>
    public static RecipeDesk ForThisComputer() => new(WindowsPacks.All(), WindowsSymptomCatalog.Build(), WindowsPrimitiveLibrary.Create(), WindowsRepairLists.Create(),
        FileRecipeOperationStore.ForCurrentUser(), NewJournal, WindowsState.IsAdministrator, RunsAsAnotherAccount);

    // When it can't be told who is signed in, it has to be taken for somebody else.
    private static bool RunsAsAnotherAccount()
    {
        try { return SignedInUser.Current.DifferentAccount; }
        catch (InvalidOperationException) { return true; }
    }

    public RecipeDefinition? Recipe(string id) => Packs.SelectMany(pack => pack.Recipes).FirstOrDefault(recipe => recipe.Id == id);

    private static FileRecipeJournal NewJournal(string kind) => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "Triage",
        kind + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8] + ".jsonl"));
}
