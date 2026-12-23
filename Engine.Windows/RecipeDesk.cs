using System.Globalization;

namespace KillerBench.Engine.Windows;

/// <summary>
/// What problems and single repairs run with: the packs, the problems, the probes and actions, and where open repairs and the journal
/// are kept. The window asks for the one of this computer. A check puts its own in, so nothing it does can reach a real service.
/// </summary>
public sealed record RecipeDesk(IReadOnlyList<RecipePack> Packs, SymptomCatalog Problems, PrimitiveLibrary Library, FileRecipeOperationStore Store, Func<string, IRecipeJournal> OpenJournal)
{
    /// <summary>Uses the same open repairs and the same folder for journals as the command line.</summary>
    public static RecipeDesk ForThisComputer() => new(WindowsPacks.All(), WindowsSymptomCatalog.Build(), WindowsPrimitiveLibrary.Create(), FileRecipeOperationStore.ForCurrentUser(), NewJournal);

    public RecipeDefinition? Recipe(string id) => Packs.SelectMany(pack => pack.Recipes).FirstOrDefault(recipe => recipe.Id == id);

    private static FileRecipeJournal NewJournal(string kind) => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "Triage",
        kind + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8] + ".jsonl"));
}
