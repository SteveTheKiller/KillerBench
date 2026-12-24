using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using KillerBench.Engine.Core.Texts;

/// <summary>
/// Every sentence with values that an engine can say, read from its compiled code. A phrase is always built the same way: its two lengths, then its
/// pieces in their order. The two lengths tell when it is whole, also when another phrase stands inside it.
/// </summary>
internal static class PhrasePatterns
{
    /// <param name="Holes">What goes into {0}, {1} and so on: a name, a number, a sentence or a list.</param>
    internal sealed record Pattern(string English, string? One, IReadOnlyList<string> Holes, string Where);

    /// <param name="Lost">Phrases that became plain text at once, where nothing finds them again. Each one is a mistake.</param>
    /// <param name="Kept">Texts of several words that are written as an Exact, so they stay English on purpose.</param>
    internal sealed record Reading(IReadOnlyList<Pattern> Patterns, IReadOnlyList<string> Lost, IReadOnlyList<string> Kept);

    private sealed class Piece(int letters, int holes, int start)
    {
        private readonly System.Text.StringBuilder pattern = new();
        private int lettersLeft = letters;
        public List<string> Holes { get; } = [];
        public int Start => start;
        public int End { get; set; } = -1;
        public string? One { get; set; }
        public bool IsPartOfPlural { get; set; }
        public bool Whole => lettersLeft == 0 && Holes.Count == holes;
        public string Pattern => pattern.ToString();
        public void Add(string text) { pattern.Append(text.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal)); lettersLeft -= text.Length; }
        public void AddHole(string kind) { pattern.Append('{').Append(Holes.Count).Append('}'); Holes.Add(kind); }
    }

    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => field.GetValue(null)).OfType<OpCode>().ToDictionary(code => code.Value);
    private const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    internal static Reading In(Assembly assembly)
    {
        var patterns = new List<Pattern>();
        var lost = new List<string>();
        var kept = new List<string>();
        foreach (var type in assembly.GetTypes().Where(type => type.Namespace != typeof(Phrase).Namespace))
            foreach (var method in type.GetMethods(Own).Cast<MethodBase>().Concat(type.GetConstructors(Own)))
                if (method.GetMethodBody()?.GetILAsByteArray() is { } code) Read(method, code, patterns, lost, kept);
        return new(patterns, lost, kept);
    }

    private static void Read(MethodBase method, byte[] code, List<Pattern> patterns, List<string> lost, List<string> kept)
    {
        string where = NameOf(method);
        var open = new Stack<Piece>();
        var whole = new List<Piece>();
        (int before, int last) = (0, 0);
        string text = "";
        bool textIsLast = false;
        for (int at = 0; at < code.Length;)
        {
            int start = at;
            short value = code[at++];
            if (value == 0xFE) value = (short)(0xFE00 | code[at++]);
            var op = Codes[value];
            int operand = at;
            at += op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(code, at),
                _ => 4
            };
            if (Constant(op, code, operand) is { } number) (before, last) = (last, number);
            bool textWasLast = textIsLast;
            textIsLast = op == OpCodes.Ldstr;
            if (textIsLast) text = method.Module.ResolveString(BitConverter.ToInt32(code, operand));
            if (op != OpCodes.Newobj && op != OpCodes.Call && op != OpCodes.Callvirt) continue;
            if (Called(method, BitConverter.ToInt32(code, operand)) is not { } called) continue;

            if (called.DeclaringType == typeof(Phrase))
            {
                if (called.IsConstructor) open.Push(new(before, last, start));
                else if (called.Name == nameof(Phrase.AppendLiteral)) open.Peek().Add(textWasLast ? text : throw new InvalidOperationException("The text of a phrase isn't written in the code of " + where + "."));
                else if (called.Name == nameof(Phrase.AppendFormatted)) open.Peek().AddHole(KindOf(called.GetParameters()[0].ParameterType));
                while (open.TryPeek(out var top) && top.Whole) { top.End = start; whole.Add(open.Pop()); }
            }
            else if (called.DeclaringType == typeof(Wording) && called.Name == nameof(Wording.Plural))
            {
                var many = whole[^1];
                var one = whole.Last(piece => piece.End < many.Start);
                many.One = one.Pattern;
                one.IsPartOfPlural = true;
            }
            else if (called.DeclaringType == typeof(Wording) && called.Name == nameof(Wording.Exact) && textWasLast && text.Contains(' ', StringComparison.Ordinal)) kept.Add(where + ": " + text);
            else if (called.DeclaringType == typeof(DefaultInterpolatedStringHandler) && called is MethodInfo { IsGenericMethod: true } plain && plain.GetGenericArguments() is [var given] && (given == typeof(Phrase) || given == typeof(Exact)))
                lost.Add(where);
        }
        if (open.Count > 0) throw new InvalidOperationException("The code of " + where + " has a phrase that never gets whole.");
        patterns.AddRange(whole.Where(piece => !piece.IsPartOfPlural).OrderBy(piece => piece.Start).Select(piece => new Pattern(piece.Pattern, piece.One, piece.Holes, where)));
    }

    private static int? Constant(OpCode op, byte[] code, int operand) =>
        op == OpCodes.Ldc_I4 ? BitConverter.ToInt32(code, operand)
        : op == OpCodes.Ldc_I4_S ? (sbyte)code[operand]
        : op.Value >= OpCodes.Ldc_I4_0.Value && op.Value <= OpCodes.Ldc_I4_8.Value ? op.Value - OpCodes.Ldc_I4_0.Value
        : null;

    private static MethodBase? Called(MethodBase method, int token)
    {
        var ofType = method.DeclaringType is { IsGenericType: true } type ? type.GetGenericArguments() : null;
        try { return method.Module.ResolveMethod(token, ofType, method is MethodInfo { IsGenericMethod: true } generic ? generic.GetGenericArguments() : null); }
        catch (ArgumentException) { return null; }
    }

    private static string KindOf(Type type) => type == typeof(Exact) ? "name" : type == typeof(Phrase) ? "sentence" : type == typeof(IReadOnlyList<Phrase>) ? "list" : "number";

    // A lambda and an async method live in types with made-up names, so the first real one is named.
    private static string NameOf(MethodBase method)
    {
        var type = method.DeclaringType;
        while (type is { DeclaringType: { } outer } && type.Name.Contains('<', StringComparison.Ordinal)) type = outer;
        return type?.Name + "." + method.Name;
    }
}
