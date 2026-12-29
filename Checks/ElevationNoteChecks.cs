using System.Text.Json;
using KillerBench.Engine;
using KillerBench.Engine.Backup;
using KillerBench.Engine.Evidence;
using KillerBench.Engine.Workflows;

// A check that Windows only answers for administrators says so, and no other result does.
internal static class ElevationNoteChecks
{
    internal static async Task RunAsync()
    {
        var refused = new WorkflowCheck("Fixture", CheckState.Unknown, "Collection failed.", Evidence: new(1, "", "Zugriff verweigert", false));

        var noted = refused.WithElevationNote(isAdministrator: false);
        Require(noted is { RequiresElevation: true, State: CheckState.Unknown } &&
            noted.Detail == "This check needs administrator rights. Run KillerBench as administrator and check again. Collection failed." &&
            ReferenceEquals(noted.Evidence, refused.Evidence), "a refused check says that it needs administrator rights and keeps its evidence");
        Require(JsonSerializer.Serialize(noted, Capture.JsonOptions).Contains("\"requiresElevation\": true", StringComparison.Ordinal),
            "the field is in the JSON");

        // Everything here has another reason, or none at all.
        foreach (var (other, isAdministrator, why) in new[]
        {
            (refused, true, "KillerBench already runs as administrator"),
            (refused with { State = CheckState.Information, Evidence = new(0, "{}", "", false) }, false, "Windows answered"),
            (refused with { Evidence = new(0, "not json", "", false) }, false, "the answer couldn't be read"),
            (refused with { Evidence = new(1, "", "", false) { TimedOut = true } }, false, "the tool was too slow"),
            (refused with { Evidence = new(-1, "", "File not found", false) }, false, "the tool never started"),
            (refused with { Evidence = new(1, "", "    + CategoryInfo          : ObjectNotFound: (HKEY_LOCAL_MACHINE:String) [Get-ChildItem], ItemNotFoundException", false) }, false,
                "what the check looks for doesn't exist here"),
            (refused with { Evidence = null }, false, "there is no evidence")
        })
        {
            var same = other.WithElevationNote(isAdministrator);
            Require(same == other && !JsonSerializer.Serialize(same, Capture.JsonOptions).Contains("requiresElevation", StringComparison.Ordinal),
                "nothing is added when " + why);
        }

        // Commands that print a list of their own instead of results say it too.
        var denied = new ToolResult(1, "", "Zugriff verweigert", false);
        var list = ElevationNote.Answer(new { Packages = Array.Empty<string>(), Complete = false, Evidence = denied, Note = "Nothing changed." }, denied, isAdministrator: false);
        Require((bool?)list["requiresElevation"] == true && (string?)list["note"] == ElevationNote.Sentence + " Nothing changed." && (bool?)list["complete"] == false,
            "a refused list says that it needs administrator rights");
        foreach (var (evidence, isAdministrator) in new[] { (denied, true), (new ToolResult(0, "{}", "", false), false) })
            Require(ElevationNote.Answer(new { Note = "Nothing changed." }, evidence, isAdministrator).ToJsonString() == "{\"note\":\"Nothing changed.\"}",
                "a list stays as it is when rights aren't what it lacks");

        // Through a real check, with only Windows' answer replaced.
        var shadow = await ShadowStorageDiagnostics.CheckAsync((_, _) => Task.FromResult(new ToolResult(1, "", "HRESULT 0x80041014", false)));
        Require(shadow.State == CheckState.Unknown && shadow.RequiresElevation == !WindowsState.IsAdministrator(),
            "the shadow storage check says whether administrator rights are missing");

        Console.WriteLine("PASS: checks that need administrator rights say so, and results with another reason don't.");
    }

    private static void Require(bool condition, string what)
    {
        if (!condition) throw new Exception("Elevation note: " + what + ".");
    }
}
