using System.IO;
using System.Text;
using KillerBench.Engine.Core.Texts;
using static KillerBench.Engine.Core.Texts.Wording;

/// <summary>Sentences that keep their pattern and their values, so that a window can show them in another language.</summary>
internal static class PhraseChecks
{
    internal static void Run()
    {
        KeepTheirEnglish();
        CanBeTranslated();
        ReadsFromRightToLeft();
        CountInEveryLanguage();
        GoThroughJson();
        Console.WriteLine("PASS: a sentence keeps its English text, its pattern and its values, and is said in another language with the right plural.");
    }

    private static void KeepTheirEnglish()
    {
        Phrase memory = $"{Exact("3 GB")} of {Exact("16 GB")} memory can be used, and no program was ended.";
        Same(memory.English, "3 GB of 16 GB memory can be used, and no program was ended.");
        Same(memory.Pattern, "{0} of {1} memory can be used, and no program was ended.");
        Phrase numbers = $"{1234567} files, {-5L} left, {0.25:0.0} percent, {12UL} disks";
        Same(numbers.English, "1234567 files, -5 left, 0.3 percent, 12 disks");
        Phrase braces = $"Write {{this}} into {Exact("a{0}b")}.";
        Same(braces.English, "Write {this} into a{0}b.");
        Same(braces.Pattern, "Write {{this}} into {0}.");
        Phrase list = $"These don't fit: {List(["one", "two"])}. And: {List((Phrase[])[$"disk {Exact("sda")}", $"the log"])}.";
        Same(list.English, "These don't fit: one, two. And: disk sda, the log.");
        Phrase both = Sentences(memory, null, $"Look again.");
        Same(both.English, "3 GB of 16 GB memory can be used, and no program was ended. Look again.");

        // Where a string is wanted it is one, and from that string the way back is known.
        string text = memory;
        Same(text, memory.English);
        Require(ReferenceEquals(Phrase.From(text), memory), "The phrase of a sentence is found by its text");
        Same(Phrase.From("Something that nobody wrote as a phrase").English, "Something that nobody wrote as a phrase");
        Same(Phrase.From("A text with {braces}").Pattern, "A text with {{braces}}");
    }

    private static void CanBeTranslated()
    {
        var german = Book("de-DE",
            ("{0} of {1} memory can be used.", "\"Von {1} Speicher sind {0} frei.\""),
            ("The disk is full.", "\"Der Datenträger ist voll.\""),
            ("disk {0}", "\"Datenträger {0}\""),
            ("Errors: {0}.", "\"Fehler: {0}.\""),
            ("{0} and {1} more", "\"{0} und {1} weitere\""),
            ("This couldn't be checked: {0}", "\"Das ließ sich nicht prüfen: {0}\""),
            ("{0} GB", "\"{0} GB\""),
            ("1.5", "\"1,5\""));
        string english = (Phrase)$"{(Phrase)$"{3.9:0.0} GB"} of {(Phrase)$"{16} GB"} memory can be used.";
        Same(english, "3.9 GB of 16 GB memory can be used.");
        Same(german.Say(english), "Von 16 GB Speicher sind 3,9 GB frei.");
        Same(german.Say("The disk is full."), "Der Datenträger ist voll.");
        Phrase[] disks = [$"disk {Exact("sda")}", $"disk {Exact("sdb")}"];
        Same(german.Say((Phrase)$"Errors: {(Phrase)$"{List(disks)} and {3} more"}."), "Fehler: Datenträger sda, Datenträger sdb und 3 weitere.");
        // What a tool or the system said stays as it is, inside a sentence that is translated.
        Same(german.Say((Phrase)$"This couldn't be checked: {Phrase.From("apt: lock is held")}"), "Das ließ sich nicht prüfen: apt: lock is held");
        // A sentence without a translation stays English as a whole.
        Same(german.Say((Phrase)$"Nobody translated this about {(Phrase)$"disk {Exact("sda")}"}."), "Nobody translated this about disk sda.");
        Same(german.Say((Phrase)$"The disk is full."), "Der Datenträger ist voll.");
        Same(german.Say(Sentences($"The disk is full.", $"Errors: {Exact("5")}.")), "Der Datenträger ist voll. Fehler: 5.");
        // A name that looks like a pattern is still a name.
        Same(german.Say((Phrase)$"Errors: {Exact("{1} {{x}}")}."), "Fehler: {1} {{x}}.");

        var japanese = Book("ja-JP", ("{0}, {1}", "\"{0}、{1}\""), ("{0} {1}", "\"{0}{1}\""), ("The disk is full.", "\"ディスクがいっぱいです。\""), ("Errors: {0}.", "\"エラー: {0}。\""));
        Same(japanese.Say(Sentences($"The disk is full.", $"Errors: {List(["a", "b", "c"])}.")), "ディスクがいっぱいです。エラー: a、b、c。");
    }

    // In a sentence that reads from right to left, a command would show its parts in the wrong order, and an English sentence its period in front.
    // A period behind a name or a number at the end would stand on its right on Linux, where the sentence comes from.
    private static void ReadsFromRightToLeft()
    {
        var arabic = Book("ar", ("Errors: {0}.", "\"أخطاء: {0}.\""), ("Room: {0}", "\"مساحة: {0}\""));
        Same(arabic.Say((Phrase)$"Errors: {Exact("sudo apt update && ls -l /")}."), "أخطاء: \u200Esudo apt update && ls -l /\u200E.\u200F");
        Same(arabic.Say((Phrase)$"Errors: {List(["/", "/home"])}."), "أخطاء: \u200E/\u200E, \u200E/home\u200E.\u200F");
        Same(arabic.Say((Phrase)$"Errors: {5}."), "أخطاء: 5.\u200F");
        Same(arabic.Say((Phrase)$"Room: {12}"), "مساحة: 12");
        Same(arabic.Say("Nobody translated this (yet)."), "\u200ENobody translated this (yet).\u200E");
        Same(arabic.Say((Phrase)$"Errors: {Exact("ملف")}."), "أخطاء: ملف.");
        // WPF gives the end of a bracket the direction of the sentence, so "SSD (TRIM)" would lose it to the other side.
        var brackets = Book("ar", ("Cleans.", "\"ينظف أقراص SSD (TRIM).\""), ("Reports.", "\"يقول Windows (1077) ذلك\""), ("Error {0}.", "\"خطأ Windows ({0}).\""), ("Chip.", "\"شريحة الأمان (TPM) جاهزة\""), ("Both.", "\"اتصال VPN (أو جدار)\""));
        Same(brackets.Say("Cleans."), "ينظف أقراص SSD (TRIM)\u200E.\u200F");
        Same(brackets.Say("Reports."), "يقول Windows (1077)\u200E ذلك");
        Same(brackets.Say((Phrase)$"Error {Exact("0x5")}."), "خطأ Windows (\u200E0x5\u200E)\u200E.\u200F");
        Same(brackets.Say("Chip."), "شريحة الأمان (TPM) جاهزة");
        Same(brackets.Say("Both."), "اتصال VPN (أو جدار)");
        Same(arabic.Say("مترجم من قبل."), "مترجم من قبل.");
        Same(arabic.Say(""), "");
        Same(Book("de-DE").Say("Nobody translated this."), "Nobody translated this.");
    }

    private static void CountInEveryLanguage()
    {
        static Phrase Days(int days) => Plural(days, $"{1} day", $"{days} days");
        Same(Days(1), "1 day");
        Same(Days(3), "3 days");
        var polish = Book("pl-PL", ("{0} days", """{"one":"{0} dzień","few":"{0} dni","many":"{0} dni!"}"""));
        Same(string.Join("|", new[] { 1, 2, 5, 12, 22, 25 }.Select(days => polish.Say(Days(days)))), "1 dzień|2 dni|5 dni!|12 dni!|22 dni|25 dni!");
        var arabic = Book("ar", ("{0} days", """{"one":"one","two":"two","few":"few {0}","many":"many {0}","other":"other {0}"}"""));
        Same(string.Join("|", new[] { 1, 2, 3, 11, 100, 0 }.Select(days => arabic.Say(Days(days)))), "one|two|few 3|many 11|other 100|other 0");
        // One form is enough where a language has only one, and for a sentence that says it without counting.
        Same(Book("ja-JP", ("{0} days", "\"{0} 日\"")).Say(Days(1)), "1 日");
        // The number that counts is the one that was named, whatever else stands in the sentence.
        Phrase files = Plural(1, $"One of {40} files of {Exact("vim")} is damaged.", $"{1} of {40} files of {Exact("vim")} are damaged.");
        Same(files, "One of 40 files of vim is damaged.");
        Same(Book("de-DE", ("{0} of {1} files of {2} are damaged.", """{"one":"Eine von {1} Dateien von {2} ist beschädigt.","other":"{0} von {1} Dateien von {2} sind beschädigt."}""")).Say(files), "Eine von 40 Dateien von vim ist beschädigt.");
        foreach (var (language, expected) in new[] { ("de-DE", "other one other other other"), ("fr-FR", "one one other other other"), ("cs-CZ", "other one few other other"), ("ru-RU", "many one few many one"), ("sl-SI", "other one two other one"), ("he-IL", "other one two other other"), ("ko-KR", "other other other other other"), ("nl-NL", "other one other other other"), ("th-TH", "other other other other other") })
            Same(string.Join(' ', new long[] { 0, 1, 2, 5, 101 }.Select(number => PluralForm.Of(language, number))), expected);
    }

    // The helper runs as root and only knows English. It says how its sentences are made, and the window says them in its language.
    private static void GoThroughJson()
    {
        Phrase said = Sentences(Plural(2, $"{1} disk is full: {List([$"disk {Exact("sda")}"])}.", $"{2} disks are full: {List((Phrase[])[$"disk {Exact("\"sda\"")}", $"disk {Exact("sdb")}"])}."), $"{1.5:0.0} percent is free.");
        var read = PhraseJson.Read(PhraseJson.Write(said)) ?? throw new Exception("A phrase comes out of its JSON.");
        Same(read.English, said.English);
        var german = Book("de-DE", ("{0} disks are full: {1}.", """{"one":"{0} Datenträger ist voll: {1}.","other":"{0} Datenträger sind voll: {1}."}"""), ("disk {0}", "\"Datenträger {0}\""), ("{0} percent is free.", "\"{0} Prozent sind frei.\""), ("1.5", "\"1,5\""));
        Same(read.In(german), "2 Datenträger sind voll: Datenträger \"sda\", Datenträger sdb. 1,5 Prozent sind frei.");
        foreach (string broken in new[] { "[]", "{}", "[\"a {0}\"]", "[\"a {1}\",3]", "[3]", "\"text\"", "[\"{\"]", "[\"a\"] b", "what?", "" })
        {
            Require(PhraseJson.Read(broken) is null, "A phrase that isn't whole is refused: " + broken);
        }
    }

    internal static PhraseBook Book(string language, params (string Pattern, string Json)[] entries)
    {
        string json = "{" + string.Join(",", entries.Select(entry => "\"" + PhraseBook.Key(entry.Pattern) + "\":" + entry.Json)) + "}";
        return PhraseBook.Read(language, new MemoryStream(Encoding.UTF8.GetBytes(json)));
    }

    private static void Same(string actual, string expected) => Require(actual == expected, "Expected \"" + expected + "\" and got \"" + actual + "\"");
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
}
