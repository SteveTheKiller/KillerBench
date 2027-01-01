using System.Globalization;
using System.Text;
using System.Text.Json;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Texts;
using static KillerBench.Engine.Core.Texts.Wording;

namespace KillerBench.Engine.Workflows;

public enum WorkflowReportScope { Diagnostics, DiagnosticsAndRepairs }

public static class WorkflowReportExport
{
    internal sealed record Palette(string Key, string Label, string Background, string Surface, string Pane,
        string Accent, string Text, string Muted, string Border)
    {
        /// <summary>The words, the quiet words and the accent for what lies on the page itself, where it is light and the panels are dark.</summary>
        internal (string Text, string Muted, string Accent)? OnPage { get; init; }
        internal string Css => "--bg:" + Background + ";--surface:" + Surface + ";--pane:" + Pane + ";--accent:" + Accent + ";--text:" + Text + ";--muted:" + Muted + ";--border:" + Border +
            (OnPage is { } on ? ";--on-text:" + on.Text + ";--on-muted:" + on.Muted + ";--on-accent:" + on.Accent : "");
    }

    // The top and the foot of a report lie on the page, and everything else in a panel. Paper is white, so there the dark words are right in both.
    private const string OnPageCss = "html body{color:var(--on-text,var(--text))}html .panel{color:var(--text)}html .brand b,html .footer a{color:var(--on-accent,var(--accent))}" +
        "html .sub,html .top .muted,html .switchlabel,html .footer{color:var(--on-muted,var(--muted))}html .switch button.active{outline-color:var(--on-text,var(--text))}" +
        "@media print{html body,html .panel{color:#111}html .metric,html .item,html table,html th{background:#fff}html .sub,html .muted,html .top .muted,html .footer{color:#555}" +
        "html .brand b,html .panel h2,html .metric strong,html summary,html .footer a{color:var(--on-accent,#111)}}\n";

    internal static readonly Palette[] Palettes =
    [
        new("dark", "Dark", "#1c1c1c", "#333333", "#3a3a3a", "#e8962c", "#e0e0e0", "#a0a0a0", "#2e2e2e"),
        new("light", "Light", "#dcdcdc", "#f0f0f0", "#c8c8c8", "#1b5e20", "#1a1a1a", "#555555", "#b0b0b0"),
        new("black", "Black", "#000000", "#0d0d0d", "#161616", "#00ff66", "#ffffff", "#cccccc", "#2a2a2a"),
        new("se98", "98SE", "#c0c0c0", "#c0c0c0", "#ffffff", "#000080", "#000000", "#404040", "#808080"),
        new("trashpolka", "Trash Polka", "#000000", "#333333", "#3a3a3a", "#FF5A63", "#f2f2f2", "#bdbdbd", "#555555"),
        new("exposure", "Exposure", "#150d0a", "#261812", "#1d120e", "#f26727", "#f6ead8", "#c9b698", "#42291f"),
        new("bruised", "Bruised", "#240c0d", "#2c1012", "#4c2328", "#e8485a", "#fffde8", "#f8c99e", "#723838"),
        new("mourning", "Mourning", "#69607c", "#46444c", "#5f5c66", "#ffddd2", "#ffffff", "#f3f0f8", "#7e7494"),
        new("delirium", "Delirium", "linear-gradient(90deg,#641d25,#2f2853)", "#3e3c50", "#343344", "#dd8500", "#f4f4f0", "#d7d7cf", "#5c527d"),
        new("sepulchre", "Sepulchre", "linear-gradient(90deg,#25282b,#2c5458)", "#454039", "#3a352f", "#4faaa8", "#f4f4f0", "#d7d7cf", "#4d3d2b"),
        new("decay", "Decay", "linear-gradient(90deg,#3b3f46,#50564b)", "#514e48", "#403f3b", "#8fa88d", "#f2f4f3", "#d8cfb5", "#5c554c")
    ];

    /// <summary>A theme in which a color is more than the accent: the page has it too. <paramref name="First"/> is the color it opens in.</summary>
    internal sealed record ColoredTheme(string Theme, string First, (string Color, Palette Look)[] Looks);

    // The colors are the app's own.
    internal static readonly ColoredTheme[] InColors =
    [
        new("bruised", "red",
        [
            ("red", Own("bruised")),
            ("orange", new("bruised", "Bruised", "#310e00", "#421600", "#642500", "#f7873f", "#fffde8", "#f8c99e", "#8c3700")),
            ("yellow", new("bruised", "Bruised", "#211a00", "#2e2500", "#483a00", "#f3d83f", "#fffde8", "#f0dc78", "#665300")),
            ("green", new("bruised", "Bruised", "#002115", "#002e1c", "#00462d", "#3fbf6f", "#fffde8", "#e0d49a", "#1a6444")),
            ("teal", new("bruised", "Bruised", "#001e1f", "#002a2c", "#004143", "#35baba", "#fffde8", "#e0d49a", "#006366")),
            ("blue", new("bruised", "Bruised", "#001a28", "#00263a", "#003a5a", "#3aa0d8", "#fffde8", "#e0d49a", "#2c5a86")),
            ("purple", new("bruised", "Bruised", "#200f31", "#2d1744", "#452566", "#b267f5", "#fffde8", "#e0d49a", "#66408f")),
            ("magenta", new("bruised", "Bruised", "#2d091f", "#3e0f2c", "#5e1844", "#ed58a9", "#fffde8", "#f8c99e", "#863265"))
        ]),
        new("mourning", "purple",
        [
            Mourning("red", "#d197a1", "#463d3f", "#5e5455", "#b0f2f2", "#f8eff0", "#8c656c", "#2a181b", "#372427", "#003e3e"),
            Mourning("orange", "#dba682", "#453e3a", "#5d544f", "#b2dffe", "#f7f0ec", "#886955", "#291a10", "#36261c", "#004365"),
            Mourning("yellow", "#dbcd88", "#413f38", "#58564e", "#dec2fd", "#f3f2ea", "#77704f", "#221e0d", "#2e2a19", "#663f8b"),
            Mourning("green", "#9cb999", "#3b413b", "#525851", "#f7bbf0", "#eef4ed", "#5e765b", "#162214", "#222e20", "#642560"),
            Mourning("teal", "#99cec2", "#38413f", "#4e5856", "#ffbdb6", "#ebf4f2", "#4c776f", "#0c231f", "#182f2b", "#842f28"),
            Mourning("blue", "#9ec5e1", "#3a4046", "#50575d", "#ffbad0", "#ecf3f8", "#54738a", "#10202b", "#1c2c38", "#802848"),
            ("purple", Own("mourning")),
            Mourning("magenta", "#c89ec3", "#443d43", "#5c545b", "#aef5c6", "#f6eff5", "#836780", "#261925", "#332531", "#004424")
        ]),
        new("delirium", "red",
        [
            ("red", Own("delirium")),
            Delirium("orange", "#6e3a0c", "#182c52", "#343e50", "#2b3546", "#35d3c6", "#4a5b78"),
            Delirium("yellow", "#73510a", "#47234f", "#443b4a", "#3b3241", "#8ccdff", "#715777"),
            Delirium("green", "#0e4b31", "#522d16", "#35433d", "#2c3a34", "#ff8269", "#7c5f4e"),
            ("teal", new("delirium", "Delirium", "linear-gradient(90deg,#563343,#365b58)", "#3f4947", "#343b3d", "#ffb199", "#f2f4f3", "#d8cfb5", "#394742")),
            Delirium("blue", "#17326f", "#561430", "#41384f", "#382f45", "#ff93c4", "#7f4d5e"),
            Delirium("purple", "#5e1764", "#004a4c", "#314548", "#293c3f", "#ead900", "#096366"),
            Delirium("magenta", "#6e144c", "#40430f", "#404335", "#373a2c", "#c6f135", "#6e7250")
        ]),
        new("sepulchre", "teal",
        [
            Sepulchre("red", "#713a39", "#ec7c7a"), Sepulchre("orange", "#783900", "#f57b00"), Sepulchre("yellow", "#5f4900", "#e2c200"), Sepulchre("green", "#355538", "#62ad6c"),
            ("teal", Own("sepulchre")), Sepulchre("blue", "#334e71", "#6b9fe4"), Sepulchre("purple", "#53436e", "#ac8de2"), Sepulchre("magenta", "#683c56", "#de7db7")
        ])
    ];
    private static Palette Own(string theme) => Palettes.Single(one => one.Key == theme);
    private static (string, Palette) Mourning(string color, string page, string surface, string pane, string accent, string muted, string line, string onText, string onMuted, string onAccent) =>
        (color, new("mourning", "Mourning", page, surface, pane, accent, "#ffffff", muted, line) { OnPage = (onText, onMuted, onAccent) });
    private static (string, Palette) Delirium(string color, string from, string to, string surface, string pane, string accent, string line) =>
        (color, Own("delirium") with { Background = "linear-gradient(90deg," + from + "," + to + ")", Surface = surface, Pane = pane, Accent = accent, Border = line });
    private static (string, Palette) Sepulchre(string color, string window, string accent) =>
        (color, Own("sepulchre") with { Background = "linear-gradient(90deg,#25282b," + window + ")", Accent = accent });

    /// <summary>What a report looks like: its theme, its accent, and the classes the page starts with.</summary>
    internal sealed record ReportLook(string Theme, string Accent)
    {
        private ColoredTheme? Colors => InColors.FirstOrDefault(one => one.Theme == Theme);
        internal string Class => "theme-" + Theme + (Colors is null ? "" : " " + Theme + "-" + Accent);
        internal Palette Palette => Colors?.Looks.Single(one => one.Color == Accent).Look ?? Own(Theme);
        /// <summary>The color each of <see cref="InColors"/> starts in on the page, as a script object, and the accent the other themes start with.</summary>
        internal string FirstColors => "{" + string.Join(',', InColors.Select(one => one.Theme + ":'" + (one.Theme == Theme ? Accent : one.First) + "'")) + "}";
        internal string FirstAccent => Colors is null ? Accent : "orange";
    }

    // Themes of their own once, and now colors of Bruised and Delirium.
    private static readonly (string Name, string Theme, string Color)[] OldThemes =
        [("blood", "bruised", "red"), ("greed", "bruised", "green"), ("cyanotic", "bruised", "blue"), ("malaise", "delirium", "teal"), ("ectoplasm", "delirium", "purple")];

    /// <summary>The theme and the accent somebody named. A name in <see cref="OldThemes"/> says both.</summary>
    internal static ReportLook Look(string? theme, string? accent)
    {
        var (_, now, old) = OldThemes.FirstOrDefault(one => one.Name == theme?.Trim().ToLowerInvariant());
        string key = now ?? NormalizeTheme(theme), said = NormalizeAccent(accent);
        return new(key, old ?? (string.IsNullOrWhiteSpace(accent) && InColors.FirstOrDefault(one => one.Theme == key) is { } own ? own.First : said));
    }

    internal static string ThemeCss => string.Concat(Palettes.Select(one => "html.theme-" + one.Key + "{" + one.Css + "}\n")) +
        string.Concat(InColors.SelectMany(theme => theme.Looks.Select(one => "html.theme-" + theme.Theme + "." + theme.Theme + "-" + one.Color + "{" + one.Look.Css + "}\n"))) + OnPageCss;

    internal static readonly (string Name, string Color)[] Accents =
        [("Red", "#DD504B"), ("Orange", "#E8962C"), ("Green", "#1EA54C"), ("Teal", "#1FB8A8"), ("Blue", "#50AEE8"), ("Purple", "#B982E3"), ("Yellow", "#EAD900"), ("Magenta", "#FF6CD1")];

    /// <summary>Publishes a finished report. Without <paramref name="overwrite"/> the final rename fails
    /// on anything that appeared since preflight, so a competing file is never truncated.</summary>
    public static async Task PublishAsync(string path, string content, bool overwrite)
    {
        string full = Path.GetFullPath(path);
        string temporary = full + ".creating-" + Guid.NewGuid().ToString("N");
        try
        {
            await File.WriteAllTextAsync(temporary, content).ConfigureAwait(false);
            File.Move(temporary, full, overwrite);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    // What a page and a text file both say.
    private static Phrase RecordedNotice => $"This report comes from a saved record. Everything in it is what was written down at that time, and nothing was checked again now.";
    private static Phrase Covers => $"This report covers only what was chosen for this check. When nothing was found here, that doesn't prove that the whole computer is healthy. Something from the past doesn't prove that it's still wrong now, and by itself it's no reason to repair anything.";
    private static Phrase NoProblem => $"The finished checks found no problem. Look at what couldn't be checked before you call the computer healthy.";
    private static Phrase NoRepair => $"No repair was run.";
    private static Phrase RestartThenCheck => $"At least one thing that was done only takes full effect once Windows restarts. Check again after that, before you count on the repair.";
    private static Phrase StartHere => $"Start here";
    private static Phrase ScopeHeading => $"What this report covers";
    private static Phrase RecordHeading => $"Recorded history";
    private static Phrase AreaHeading => $"Results by area";
    private static Phrase ProblemHeading => $"Problems and things to look at";
    private static Phrase ActionHeading => $"Actions and results";
    private static Phrase CheckHeading => $"Completed checks";
    private static Phrase RestartHeading => $"Restart required";
    private static Phrase Repaired(bool imported) => imported ? (Phrase)$"Recorded as repaired" : (Phrase)$"Repaired and verified";
    private static Phrase RepairedBadge(bool imported) => imported ? (Phrase)$"Recorded repair" : (Phrase)$"Repair verified";
    private static Phrase Computer(WorkflowResult result) => $"Computer: {Exact(result.Machine)}";
    private static Phrase Checked(WorkflowResult result, WorkflowReportWords words) => $"Check: {Exact(words.Check(result.Kind))}";
    private static Phrase Started(WorkflowResult result) => $"Started: {Exact(result.StartedUtc.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture))}";
    private static Phrase From(string file) => $"Source: {Exact(file)}";
    private static Phrase Footer => $"Made on this computer by {Exact("KillerBench")}. Nothing was sent.";

    private static IEnumerable<RecipeResult> RecipeOnly(WorkflowResult result) => result.Recipes
        .Where(r => r.Repair is null && r.EffectiveOutcome != RecipeOutcome.Clear &&
            !result.Checks.Any(check => check.Detail == r.Detail))
        .OrderBy(recipe => ReviewPriority(recipe.EffectiveOutcome)).ThenBy(recipe => recipe.RecipeId, StringComparer.Ordinal);

    public static string BuildHtml(WorkflowResult result, WorkflowReportScope scope, string themeKey = "dark", string? accentKey = null,
        string? importedFrom = null, WorkflowReportWords? words = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new Page(words ?? WorkflowReportWords.English).Write(result, scope, Look(themeKey, accentKey), importedFrom);
    }

    private sealed class Page(WorkflowReportWords words)
    {
        private readonly StringBuilder sb = new();
        // An answer that is there in English only keeps its own direction.
        private readonly string text = "<div class='text'" + words.Language.Auto + ">";

        private string Say(Phrase sentence) => words.Language.Html(sentence);
        private static string E(string? said) => ReportLanguage.Encode(said);
        private void Heading(Phrase heading, bool notice = false) => sb.Append("<section class='panel").Append(notice ? " notice" : "").Append("'><h2>").Append(Say(heading)).AppendLine("</h2>");
        private void Section(Phrase heading, params string[] paragraphs)
        {
            Heading(heading, notice: true);
            foreach (string paragraph in paragraphs) sb.Append("<p").Append(words.Language.Auto).Append('>').Append(paragraph).AppendLine("</p>");
            End();
        }
        private void End() => sb.AppendLine("</section>");

        public string Write(WorkflowResult result, WorkflowReportScope scope, ReportLook look, string? importedFrom)
        {
            var summary = result.Summary;
            var verdicts = result.Checks.Where(IsReadinessVerdict).ToArray();
            var fixedChecks = result.Checks.Where(check => VerifiedBeforeState(result, check)).ToArray();
            var detailedChecks = result.Checks.Where(check => !IsReadinessVerdict(check)).Except(fixedChecks).ToArray();
            var problemChecks = detailedChecks.Where(c => c.EffectiveState is CheckState.Repairable or CheckState.Attention or CheckState.Unknown)
                .OrderBy(check => ReviewPriority(check.EffectiveState)).ThenBy(check => check.Name, StringComparer.Ordinal).ToArray();
            var otherChecks = detailedChecks.Except(problemChecks).ToArray();
            string title = E(words.Title(scope));
            sb.Append("<!DOCTYPE html><html ").Append(words.Language.Attributes).Append(" class='").Append(look.Class).AppendLine("'><head><meta charset='utf-8'/><meta name='viewport' content='width=device-width,initial-scale=1'/>");
            sb.Append("<title>KillerBench: ").Append(title).AppendLine("</title><style>");
            sb.Append(ThemeCss);
            sb.AppendLine("*{box-sizing:border-box}body{margin:0;padding:24px;background:var(--bg);color:var(--text);font:14px/1.5 'Segoe UI',sans-serif}.wrap{max-width:1120px;margin:auto}.top{display:flex;justify-content:space-between;gap:24px;align-items:flex-start}.brand{font:700 30px Consolas,monospace}.brand b{color:var(--accent)}h1{font:600 23px Consolas,monospace;margin:20px 0 4px}.sub,.muted{color:var(--muted)}.switchers{display:grid;gap:8px}.switchrow{display:flex;align-items:center;justify-content:flex-end;gap:9px}.switchlabel{color:var(--muted);font:10px Consolas,monospace;text-transform:uppercase}.switch{display:flex;flex-wrap:wrap;gap:7px;justify-content:flex-end}.switch button{width:19px;height:19px;border-radius:50%;border:2px solid var(--border);padding:0;cursor:pointer}.switch button.active{outline:2px solid var(--text);outline-offset:2px}.panel{margin-top:16px;padding:17px;border:1px solid var(--border);background-color:var(--pane);background-image:radial-gradient(rgba(255,255,255,.035) .65px,transparent .75px);background-size:3px 3px;box-shadow:0 10px 28px rgba(0,0,0,.35)}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(135px,1fr));gap:10px}.metric{padding:12px;background:var(--surface);border:1px solid var(--border)}.metric strong{display:block;font:700 25px Consolas,monospace;color:var(--accent);overflow-wrap:anywhere}h2{font:600 18px Consolas,monospace;color:var(--accent);margin:0 0 12px}.item{background:var(--surface);border:1px solid var(--border);padding:14px;margin:10px 0}.item.verdict{border-color:var(--accent);box-shadow:inset 0 0 24px color-mix(in srgb,var(--accent) 12%,transparent)}.item h3{margin:0 0 7px;font:600 16px Consolas,monospace}.label{font:700 10px Consolas,monospace;text-transform:uppercase;letter-spacing:.6px;color:var(--muted);margin-top:9px}.text{white-space:pre-wrap;overflow-wrap:anywhere}.badge{display:inline-block;padding:3px 8px;background:var(--accent);color:#111;font:700 11px Consolas,monospace}details{margin:8px 0}summary{cursor:pointer;color:var(--accent)}code{font:12px Consolas,monospace}.notice{border-color:var(--accent)}.footer{margin:18px 0;color:var(--muted);font-size:11px}.footer a{color:var(--accent)}@media(max-width:650px){body{padding:12px}.top{display:block}.switchrow{justify-content:flex-start;margin-top:10px}}@media print{body{padding:0;background:#fff;color:#111}.switchers{display:none}.panel,.item,.metric{box-shadow:none;break-inside:avoid}.panel{background:#fff;border-color:#aaa}.muted,.sub,.label{color:#555}}</style></head><body><main class='wrap'>");
            string themeLabel = Say($"Theme"), accentLabel = Say($"Accent");
            sb.Append("<div class='top'><div><div class='brand'>Killer<b>Bench</b></div><h1>").Append(title).Append("</h1><div class='sub'>").Append(Say($"What was found, what was done, and whether it worked"))
                .Append("</div></div><div class='switchers'><div class='switchrow'><span class='switchlabel'>").Append(themeLabel).Append("</span><div class='switch' id='themes' aria-label='").Append(themeLabel)
                .Append("'></div></div><div class='switchrow' id='accentrow'><span class='switchlabel'>").Append(accentLabel).Append("</span><div class='switch' id='accents' aria-label='").Append(accentLabel).AppendLine("'></div></div></div></div>");
            sb.Append("<section class='panel'><div class='grid'>");
            bool imported = importedFrom is not null;
            Metric(imported ? (Phrase)$"Recorded status" : (Phrase)$"Status", words.Status(result.Status));
            Metric($"Problems", problemChecks.Length.ToString(CultureInfo.InvariantCulture));
            Metric(imported ? (Phrase)$"Recorded repairs" : (Phrase)$"Verified repairs", summary.VerifiedRepairs.ToString(CultureInfo.InvariantCulture));
            Metric($"Incomplete", summary.Incomplete.ToString(CultureInfo.InvariantCulture));
            sb.Append("</div><p>").AppendJoin("<br/>", Say(Computer(result)), Say(Checked(result, words)), Say(Started(result))).AppendLine("</p></section>");
            if (importedFrom is not null) Section(RecordHeading, Say(RecordedNotice), Say(From(importedFrom)));
            Section(StartHere, E(words.Next(WorkflowReport.NextAction(result))));
            if (words.Language.Note is { } note) Section(ScopeHeading, Say(Covers), E(note));
            else Section(ScopeHeading, Say(Covers));
            if (verdicts.Length > 0)
            {
                Heading(AreaHeading);
                foreach (var verdict in verdicts) Card(verdict.Name, words.State(verdict.EffectiveState), $"Result", verdict.Detail, verdict: true);
                End();
            }
            Heading(ProblemHeading);
            if (problemChecks.Length == 0) sb.Append("<p>").Append(Say(NoProblem)).AppendLine("</p>");
            foreach (var check in problemChecks) CheckCard(check);
            End();
            if (fixedChecks.Length > 0)
            {
                Heading(Repaired(imported));
                foreach (var check in fixedChecks) Card(check.Name, words.Language.Say(RepairedBadge(imported)), $"Found before the repair", check.Detail);
                End();
            }
            if (scope == WorkflowReportScope.DiagnosticsAndRepairs)
            {
                Heading(ActionHeading);
                if (result.Actions.Count == 0 && result.Repairs.Count == 0) sb.Append("<p>").Append(Say(NoRepair)).AppendLine("</p>");
                foreach (var action in result.Actions) Card(action.Name, words.Status(action.Status), $"Result", action.Detail, $"Next", words.Next(action.NextAction));
                foreach (var repair in result.Repairs) RepairCard(repair);
                foreach (var recipe in RecipeOnly(result)) Card(words.Repair(recipe.RecipeId), words.Outcome(recipe), $"Result", recipe.Detail);
                End();
            }
            Heading(CheckHeading);
            if (otherChecks.Length == 0) sb.Append("<p>").Append(Say($"No other check was finished.")).AppendLine("</p>");
            foreach (var check in otherChecks) CheckCard(check);
            End();
            if (result.RequiresRestart) Section(RestartHeading, Say(RestartThenCheck));
            sb.Append("<p class='footer'>").Append(Say(Footer).Replace("KillerBench", "<a href='https://killerbench.net/'>KillerBench</a>", StringComparison.Ordinal)).AppendLine("</p></main><script>");
            string themes = JsonSerializer.Serialize(Palettes.Select(p => new[] { p.Key, ReportLanguage.Plain(words.Theme(p.Label)), DotColor(p) }));
            string accents = JsonSerializer.Serialize(Accents.Select(one => new[] { one.Name.ToLowerInvariant(), one.Color, ReportLanguage.Plain(words.Accent(one.Name)) }));
            sb.Append("var T=").Append(themes).Append(";var A=").Append(accents).Append(";var host=document.getElementById('themes'),ahost=document.getElementById('accents'),custom={dark:1,light:1,black:1,se98:1,trashpolka:1,bruised:1,mourning:1,delirium:1,sepulchre:1},now='',own=").Append(look.FirstColors).Append(",")
                // The name of an older report's theme says a theme and its color. It stays saved until something is picked here.
                .Append("old=null;function read(k){try{return localStorage.getItem(k)}catch(e){return null}}function keep(k,v){if(!old)try{localStorage.setItem(k,v)}catch(e){}}function picked(){var c=old;old=null;if(c){keep('kbReportTheme',c[0]);keep(slot(c[0]),c[1])}}")
                .Append("function named(k){return A.filter(function(x){return x[0]===k})[0]}function slot(t){return 'kbReport'+(own[t]?t.charAt(0).toUpperCase()+t.slice(1):'Accent')}")
                .Append("function setAccent(k){var colored=own[now],a=named(k)||named(colored||'orange'),root=document.documentElement;if(colored)root.className='theme-'+now+' '+now+'-'+a[0];if(colored||now==='trashpolka'&&a[0]==='red')root.style.removeProperty('--accent');else root.style.setProperty('--accent',a[1]);keep(slot(now),a[0]);Array.prototype.forEach.call(ahost.children,function(b){b.className=b.dataset.key===a[0]?'active':''})}")
                .Append("function setTheme(k){now=k;document.documentElement.className='theme-'+k;document.getElementById('accentrow').style.display=custom[k]?'flex':'none';if(custom[k])setAccent(old&&old[0]===k&&old[1]||read(slot(k))||own[k]||'").Append(look.FirstAccent)
                .Append("');else document.documentElement.style.removeProperty('--accent');keep('kbReportTheme',k);Array.prototype.forEach.call(host.children,function(b){b.className=b.dataset.key===k?'active':''})}T.forEach(function(t){var b=document.createElement('button');b.title=t[1];b.dataset.key=t[0];b.style.background=t[2];b.onclick=function(){picked();setTheme(t[0])};host.appendChild(b)});A.forEach(function(a){var b=document.createElement('button');b.title=a[2];b.dataset.key=a[0];b.style.background=a[1];b.onclick=function(){picked();setAccent(a[0])};ahost.appendChild(b)});")
                .Append("var saved=read('kbReportTheme');old={").Append(string.Join(',', OldThemes.Select(one => one.Name + ":['" + one.Theme + "','" + one.Color + "']"))).Append("}[saved]||null;if(old)saved=old[0];setTheme(T.some(function(t){return t[0]===saved})?saved:'").Append(look.Theme).AppendLine("');</script></body></html>");
            return sb.ToString();
        }

        private void Metric(Phrase label, string value) => sb.Append("<div class='metric'><strong>").Append(E(value)).Append("</strong>").Append(Say(label)).Append("</div>");

        private void Open(string name, string state, bool verdict = false) => sb.Append("<article class='item").Append(verdict ? " verdict" : "").Append("'><h3").Append(words.Language.Auto).Append('>').Append(E(name)).Append("</h3><span class='badge'>").Append(E(state)).Append("</span>");
        private void Part(Phrase label, string said) => sb.Append("<div class='label'>").Append(Say(label)).Append("</div>").Append(text).Append(E(said)).Append("</div>");

        private void Card(string name, string state, Phrase label, string detail, Phrase? nextLabel = null, string? next = null, bool verdict = false)
        {
            Open(words.Row(name), state, verdict);
            Part(label, words.Answer(detail));
            if (nextLabel is not null && next is not null) Part(nextLabel, next);
            sb.AppendLine("</article>");
        }

        private void CheckCard(WorkflowCheck check) =>
            Card(check.Name, words.State(check.EffectiveState), $"What was found", check.Detail, $"What you can do", words.Language.Say(Advice(check)));

        private void RepairCard(RepairResult repair)
        {
            Open(words.Language.Say(Repairs.Plan(repair.Kind).Title), words.Status(repair.Status));
            Part($"Steps", words.Language.Say(StepsStarted(repair)));
            foreach (var step in repair.Steps)
                sb.Append("<details open><summary>").Append(Say(StepLabel(step))).Append("</summary><div class='text'><code dir='ltr'>")
                    .Append(E(Command(step))).Append("</code><br/>").Append(Say(Describe(step))).Append("</div></details>");
            Part($"Result", words.Language.Say(Repairs.IsVerified(repair) ? (Phrase)$"The check afterward confirmed that it worked."
                : repair.RequiresRestart ? (Phrase)$"Windows has to restart. Check again after that."
                : (Phrase)$"It isn't confirmed that it worked. Look at the result before you do anything else."));
            sb.AppendLine("</article>");
        }
    }

    public static string BuildText(WorkflowResult result, WorkflowReportScope scope, string? importedFrom = null, WorkflowReportWords? words = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        var said = words ?? WorkflowReportWords.English;
        var language = said.Language;
        bool imported = importedFrom is not null;
        var sb = new StringBuilder();
        sb.AppendLine(language.Loud("KillerBench: " + said.Title(scope)));
        if (importedFrom is not null) sb.AppendLine(Heading(RecordHeading)).AppendLine(language.Text(RecordedNotice)).AppendLine(language.Text(From(importedFrom))).AppendLine();
        string status = said.Status(result.Status);
        sb.AppendLine(language.Text(imported ? (Phrase)$"Recorded status: {Exact(status)}" : (Phrase)$"Status: {Exact(status)}")).AppendLine(language.Text(Computer(result)))
            .AppendLine(language.Text(Checked(result, said))).AppendLine(language.Text(Started(result)));
        sb.AppendLine().AppendLine(Heading(StartHere)).AppendLine(ReportLanguage.Plain(said.Next(WorkflowReport.NextAction(result))));
        sb.AppendLine().AppendLine(Heading(ScopeHeading)).AppendLine(language.Text(Covers));
        if (language.Note is { } note) sb.AppendLine(ReportLanguage.Plain(note));
        var verdicts = result.Checks.Where(IsReadinessVerdict).ToArray();
        if (verdicts.Length > 0)
        {
            sb.AppendLine().AppendLine(Heading(AreaHeading));
            foreach (var verdict in verdicts) Row(verdict.Name, said.State(verdict.EffectiveState)).AppendLine(ReportLanguage.Plain(said.Answer(verdict.Detail)));
        }
        sb.AppendLine().AppendLine(Heading(ProblemHeading));
        var fixedChecks = result.Checks.Where(check => VerifiedBeforeState(result, check)).ToArray();
        var detailedChecks = result.Checks.Where(check => !IsReadinessVerdict(check)).Except(fixedChecks).ToArray();
        var problems = detailedChecks.Where(c => c.EffectiveState is CheckState.Repairable or CheckState.Attention or CheckState.Unknown)
            .OrderBy(check => ReviewPriority(check.EffectiveState)).ThenBy(check => check.Name, StringComparer.Ordinal).ToArray();
        if (problems.Length == 0) sb.AppendLine(language.Text(NoProblem));
        foreach (var check in problems) Check(check);
        if (fixedChecks.Length > 0)
        {
            sb.AppendLine().AppendLine(Heading(Repaired(imported)));
            foreach (var check in fixedChecks)
                Row(check.Name, language.Say(RepairedBadge(imported))).AppendLine(language.Text($"Found before the repair: {Exact(said.Answer(check.Detail))}"));
        }
        if (scope == WorkflowReportScope.DiagnosticsAndRepairs)
        {
            sb.AppendLine().AppendLine(Heading(ActionHeading));
            if (result.Actions.Count == 0 && result.Repairs.Count == 0) sb.AppendLine(language.Text(NoRepair));
            foreach (var action in result.Actions)
                sb.AppendLine().AppendLine(ReportLanguage.Plain(said.Row(action.Name))).AppendLine(Result(said.Status(action.Status)))
                    .AppendLine(ReportLanguage.Plain(said.Answer(action.Detail))).AppendLine(language.Text($"Next: {Exact(said.Next(action.NextAction))}"));
            foreach (var repair in result.Repairs)
            {
                sb.AppendLine().AppendLine(ReportLanguage.Plain(language.Say(Repairs.Plan(repair.Kind).Title))).AppendLine(Result(said.Status(repair.Status)));
                foreach (var step in repair.Steps)
                    sb.AppendLine(language.Text($"{StepLabel(step)}: {Exact(Command(step))}")).AppendLine(Result(language.Say(Describe(step))));
            }
            foreach (var recipe in RecipeOnly(result))
                sb.AppendLine().AppendLine(ReportLanguage.Plain(said.Repair(recipe.RecipeId))).AppendLine(Result(said.Outcome(recipe)))
                    .AppendLine(ReportLanguage.Plain(said.Answer(recipe.Detail)));
        }
        sb.AppendLine().AppendLine(Heading(CheckHeading));
        foreach (var check in detailedChecks.Except(problems)) Check(check);
        if (result.RequiresRestart) sb.AppendLine().AppendLine(Heading(RestartHeading)).AppendLine(language.Text(RestartThenCheck));
        sb.AppendLine().AppendLine(language.Text(Footer));
        return sb.ToString();

        string Heading(Phrase heading) => language.Loud(language.Text(heading));
        string Result(string how) => language.Text($"Result: {Exact(how)}");
        StringBuilder Row(string name, string state) => sb.AppendLine().AppendLine(ReportLanguage.Plain(said.Row(name) + " [" + state + "]"));
        void Check(WorkflowCheck check) => Row(check.Name, said.State(check.EffectiveState)).AppendLine(ReportLanguage.Plain(said.Answer(check.Detail)))
            .AppendLine(language.Text($"What you can do: {Exact(language.Say(Advice(check)))}"));
    }

    public static string NormalizeTheme(string? value)
    {
        string key = string.IsNullOrWhiteSpace(value) ? "dark" : value.Trim().ToLowerInvariant();
        if (key == "retro98") key = "se98";
        return Palettes.Any(p => p.Key == key) ? key : throw new ArgumentException("Unknown report theme.", nameof(value));
    }

    public static string NormalizeAccent(string? value)
    {
        string key = string.IsNullOrWhiteSpace(value) ? "orange" : value.Trim().ToLowerInvariant();
        return Accents.Any(accent => accent.Name.Equals(key, StringComparison.OrdinalIgnoreCase)) ? key : throw new ArgumentException("Unknown report accent.", nameof(value));
    }

    private static Phrase Advice(WorkflowCheck check) => check.Repair is { } repair ? Phrase.From(Repairs.Plan(repair).Effects)
        : (Phrase)$"Look at what was found, and at what the check couldn't see. No repair was chosen for it.";

    // Same rule WorkflowSummary uses to count a verified repair, so the report's problem count and its summary agree.
    private static bool VerifiedBeforeState(WorkflowResult result, WorkflowCheck check) => result.Recipes.Any(recipe =>
        !recipe.ExecutionUncertain && recipe.EffectiveOutcome == RecipeOutcome.Repaired && recipe.Repair is not null &&
        recipe.Check?.Repair == recipe.Repair.Kind && Repairs.IsVerified(recipe.Repair) && (Equals(recipe.Check, check) || recipe.RecipeId == check.Name));
    private static bool IsReadinessVerdict(WorkflowCheck check) => check.Repair is null && check.Name.EndsWith(" readiness verdict", StringComparison.Ordinal);
    private static int ReviewPriority(CheckState state) => state switch
    {
        CheckState.Repairable => 0,
        CheckState.Attention => 1,
        CheckState.Unknown => 2,
        _ => 3
    };
    private static int ReviewPriority(RecipeOutcome outcome) => outcome switch
    {
        RecipeOutcome.RepairAvailable => 0,
        RecipeOutcome.RestartRequired => 1,
        RecipeOutcome.Repaired => 2,
        RecipeOutcome.Unknown => 3,
        RecipeOutcome.Blocked => 4,
        RecipeOutcome.Canceled => 5,
        _ => 6
    };

    private static Phrase StepsStarted(RepairResult repair) => $"Steps started: {repair.Steps.Count(step => step.CommandDispatched)} of {repair.Steps.Count}.";
    private static Phrase StepLabel(RepairStepResult step) => !step.CommandDispatched ? (Phrase)$"Step that wasn't started" : step.Step.Verification ? (Phrase)$"Check afterward" : (Phrase)$"Step";
    private static string Command(RepairStepResult step) => step.Step.Tool + " " + string.Join(' ', step.Step.Arguments);
    private static Phrase Describe(RepairStepResult step) => step.CommandDispatched ? Describe(step.Result)
        : (Phrase)$"Windows never got this command, because something had changed right before or the step was left out.";
    private static Phrase Describe(ToolResult result) => result.TimedOut ? (Phrase)$"It took too long. What it said last is from before that, and how it is now isn't known."
        : result.Truncated ? (Phrase)$"It finished with exit code {result.ExitCode}. Its answer isn't complete."
        : !string.IsNullOrWhiteSpace(result.Error) ? (Phrase)$"Exit code {result.ExitCode}: {Exact(result.Error.Trim())}"
        : (Phrase)$"It finished with exit code {result.ExitCode}.";

    // Trash Polka and Exposure are black as well, so their own color tells them from Black.
    internal static string DotColor(Palette palette) => palette.Key is "trashpolka" or "exposure" ? palette.Accent
        : palette.Background.StartsWith("linear", StringComparison.Ordinal) ? palette.Background.Split('#')[1][..6].Insert(0, "#") : palette.Background;
}
