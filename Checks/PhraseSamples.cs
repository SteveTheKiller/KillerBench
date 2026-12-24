using KillerBench.Engine.Core.Texts;
using static KillerBench.Engine.Core.Texts.Wording;

/// <summary>Sentences in every shape that the engines use. Nobody calls them: TextListChecks reads them from the compiled code.</summary>
internal static class PhraseSamples
{
    internal static Phrase Nested(string name, long number, bool more) => $"First {Exact(name)} {{x}} {(more ? (Phrase)$"inner {number} of {Exact(name)}" : (Phrase)$"nothing")} end {number}.";
    internal static Phrase Counts(int number, string name) => Plural(number, $"One file in {(Phrase)$"folder {Exact(name)}"}.", $"{number} files in {(Phrase)$"folder {Exact(name)}"}.");
    internal static async Task<Phrase> LaterAsync(Task<string> name) => $"It waited for {Exact(await name)} and {(Phrase)$"then {Exact(await name)}"}.";
    internal static Func<string, Phrase> Inside() => name => Sentences($"Hello {Exact(name)}.", $"Bye.");
    internal static string Lost(string name) => $"Lost {Exact(name)}";
}
