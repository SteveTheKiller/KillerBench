using System.Globalization;
using System.Net;
using System.Text;

namespace KillerBench.Engine.Validation;

public static class NativeValidationReport
{
    public static string BuildHtml(NativeValidationCoverage coverage, string themeKey = "dark", string? accentKey = null)
    {
        ArgumentNullException.ThrowIfNull(coverage);
        var look = WorkflowReportExport.Look(themeKey, accentKey);
        var records = coverage.LatestRecords.ToDictionary(record => record.ScenarioId, StringComparer.Ordinal);
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='en' class='" + look.Class + "'><head><meta charset='utf-8'/><meta name='viewport' content='width=device-width,initial-scale=1'/><title>KillerBench Native Validation Coverage</title><style>");
        sb.Append(WorkflowReportExport.ThemeCss);
        sb.AppendLine("*{box-sizing:border-box}body{margin:0;padding:24px;background:var(--bg);color:var(--text);font:14px/1.45 'Segoe UI',sans-serif}.wrap{max-width:1280px;margin:auto}.top{display:flex;justify-content:space-between;gap:20px}.brand,h1,h2,.metric strong,.status{font-family:Consolas,monospace}.brand{font-size:30px;font-weight:700}.brand b,h2{color:var(--accent)}h1{font-size:23px;margin:16px 0 3px}.muted{color:var(--muted)}.panel{margin-top:16px;padding:16px;border:1px solid var(--border);background-color:var(--pane);background-image:radial-gradient(rgba(255,255,255,.035) .65px,transparent .75px);background-size:3px 3px;box-shadow:0 10px 28px rgba(0,0,0,.35)}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(130px,1fr));gap:9px}.metric{padding:11px;background:var(--surface);border:1px solid var(--border)}.metric strong{display:block;font-size:24px;color:var(--accent)}.tools{display:flex;gap:8px;flex-wrap:wrap}.tools input,.tools select{min-height:36px;padding:6px 9px;background:var(--surface);color:var(--text);border:1px solid var(--border)}.tools input{flex:1;min-width:220px}table{width:100%;border-collapse:collapse;background:var(--surface)}th,td{text-align:left;padding:8px;border-bottom:1px solid var(--border);vertical-align:top}th{position:sticky;top:0;background:var(--pane);color:var(--accent);font:12px Consolas,monospace}.status{font-weight:700}.Passed{color:#62d884}.Failed{color:#ff6b6b}.Blocked{color:#ffc15a}.Inconclusive,.Missing{color:var(--muted)}.switchers{display:grid;gap:8px}.switch{display:flex;flex-wrap:wrap;gap:7px;justify-content:flex-end}.switch button{width:19px;height:19px;border-radius:50%;border:2px solid var(--border);padding:0;cursor:pointer}.switch button.active{outline:2px solid var(--text);outline-offset:2px}.switchlabel{color:var(--muted);font:10px Consolas,monospace;text-transform:uppercase}.switchrow{display:flex;gap:8px;align-items:center;justify-content:flex-end}.footer{margin:18px 0;color:var(--muted);font-size:11px}@media(max-width:700px){body{padding:10px}.top{display:block}.switchrow{justify-content:flex-start;margin-top:8px}th:nth-child(3),td:nth-child(3){display:none}}@media print{body{padding:0;background:#fff;color:#111}.switchers,.tools{display:none}.panel{box-shadow:none;background:#fff;border-color:#aaa}th{position:static;color:#111}}</style></head><body><main class='wrap'>");
        sb.AppendLine("<header class='top'><div><div class='brand'>Killer<b>Bench</b></div><h1>Native validation coverage</h1><div class='muted'>Current installed recipe versions only</div></div><div class='switchers'><div class='switchrow'><span class='switchlabel'>Theme</span><div class='switch' id='themes'></div></div><div class='switchrow' id='accentrow'><span class='switchlabel'>Accent</span><div class='switch' id='accents'></div></div></div></header>");
        sb.Append("<section class='panel grid'>");
        Metric(sb, "Recipes", coverage.InstalledRecipes); Metric(sb, "Scenarios", coverage.InstalledScenarios);
        Metric(sb, "Passed", coverage.PassedScenarios); Metric(sb, "Failed", coverage.FailedScenarios);
        Metric(sb, "Blocked", coverage.BlockedScenarios); Metric(sb, "Inconclusive", coverage.InconclusiveScenarios);
        Metric(sb, "Missing", coverage.MissingScenarioIds.Count); sb.AppendLine("</section>");
        sb.AppendLine("<section class='panel'><h2>Coverage boundary</h2><p>This report records only submitted evidence that matches the currently installed recipe and scenario versions. Missing evidence is not a pass. A recorded pass proves only that scenario and its stated artifact set.</p></section>");
        sb.AppendLine("<section class='panel'><div class='tools'><input id='search' type='search' placeholder='Filter recipes or scenarios'/><select id='status'><option value=''>All statuses</option><option>Passed</option><option>Failed</option><option>Blocked</option><option>Inconclusive</option><option>Missing</option></select></div><table><thead><tr><th>Recipe</th><th>Scenario</th><th>Expected outcome</th><th>Status</th><th>Recorded</th></tr></thead><tbody id='rows'>");
        foreach (var plan in NativeValidationCatalog.All)
            foreach (var scenario in plan.Scenarios)
            {
                records.TryGetValue(scenario.Id, out var record);
                string status = record?.Outcome.ToString() ?? "Missing";
                sb.Append("<tr data-status='").Append(status).Append("'><td>").Append(E(plan.Title)).Append("<div class='muted'>").Append(E(plan.RecipeId)).Append(" v").Append(plan.RecipeVersion)
                    .Append("</div></td><td>").Append(E(scenario.Title)).Append("<div class='muted'>").Append(E(scenario.Id)).Append("</div></td><td>").Append(E(scenario.ExpectedOutcome))
                    .Append("</td><td class='status ").Append(status).Append("'>").Append(status).Append("</td><td>").Append(record is null ? string.Empty : E(record.RecordedUtc.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture))).AppendLine("</td></tr>");
            }
        sb.AppendLine("</tbody></table></section><p class='footer'>Generated locally by KillerBench. No validation data was uploaded.</p></main><script>");
        sb.Append("var T=").Append('[').Append(string.Join(',', WorkflowReportExport.Palettes.Select(p => "['" + p.Key + "','" + p.Label + "','" + WorkflowReportExport.DotColor(p) + "']"))).AppendLine("];var A=[" + string.Join(',', WorkflowReportExport.Accents.Select(one => "['" + one.Name.ToLowerInvariant() + "','" + one.Color + "']")) + "];var th=document.getElementById('themes'),ah=document.getElementById('accents'),custom={dark:1,light:1,black:1,se98:1,trashpolka:1,bruised:1,mourning:1,delirium:1,sepulchre:1},now='',own=" + look.FirstColors + ";function accent(k){var root=document.documentElement,a=A.find(function(x){return x[0]===k})||A[1];if(own[now]){root.className='theme-'+now+' '+now+'-'+a[0];root.style.removeProperty('--accent')}else root.style.setProperty('--accent',a[1]);Array.from(ah.children).forEach(function(b){b.className=b.dataset.key===a[0]?'active':''})}function theme(k){now=k;document.documentElement.className='theme-'+k;document.getElementById('accentrow').style.display=custom[k]?'flex':'none';if(custom[k])accent(own[k]||'" + look.FirstAccent + "');else document.documentElement.style.removeProperty('--accent');Array.from(th.children).forEach(function(b){b.className=b.dataset.key===k?'active':''})}T.forEach(function(t){var b=document.createElement('button');b.title=t[1];b.dataset.key=t[0];b.style.background=t[2];b.onclick=function(){theme(t[0])};th.appendChild(b)});A.forEach(function(a){var b=document.createElement('button');b.title=a[0];b.dataset.key=a[0];b.style.background=a[1];b.onclick=function(){accent(a[0])};ah.appendChild(b)});theme('" + look.Theme + "');var q=document.getElementById('search'),s=document.getElementById('status');function filter(){var text=q.value.toLowerCase(),status=s.value;Array.from(document.querySelectorAll('#rows tr')).forEach(function(r){r.hidden=(status&&r.dataset.status!==status)||(text&&!r.textContent.toLowerCase().includes(text))})}q.oninput=filter;s.onchange=filter;</script></body></html>");
        return sb.ToString();
    }

    public static string BuildText(NativeValidationCoverage coverage)
    {
        ArgumentNullException.ThrowIfNull(coverage);
        var records = coverage.LatestRecords.ToDictionary(record => record.ScenarioId, StringComparer.Ordinal);
        var sb = new StringBuilder("KILLERBENCH NATIVE VALIDATION COVERAGE\n\n");
        sb.AppendLine("Installed recipes: " + coverage.InstalledRecipes).AppendLine("Installed scenarios: " + coverage.InstalledScenarios)
            .AppendLine("Passed: " + coverage.PassedScenarios).AppendLine("Failed: " + coverage.FailedScenarios)
            .AppendLine("Blocked: " + coverage.BlockedScenarios).AppendLine("Inconclusive: " + coverage.InconclusiveScenarios)
            .AppendLine("Missing: " + coverage.MissingScenarioIds.Count)
            .AppendLine().AppendLine("Missing evidence is not a pass. A recorded pass proves only that scenario and its stated artifact set.");
        foreach (var plan in NativeValidationCatalog.All)
            foreach (var scenario in plan.Scenarios)
            {
                records.TryGetValue(scenario.Id, out var record);
                sb.AppendLine().Append(plan.RecipeId).Append(" / ").Append(scenario.Id).Append(" [").Append(record?.Outcome.ToString() ?? "Missing").AppendLine("]")
                    .AppendLine(scenario.ExpectedOutcome);
                if (record is not null) sb.AppendLine("Recorded: " + record.RecordedUtc.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
            }
        sb.AppendLine().AppendLine("Generated locally by KillerBench. No validation data was uploaded.");
        return sb.ToString();
    }

    public static string BuildText(IReadOnlyList<RepairCapability> capabilities)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        var text = new StringBuilder("KILLERBENCH NATIVE CAPABILITY COVERAGE\n\n");
        text.AppendLine("Capabilities: " + capabilities.Count).AppendLine("Implementations: " + capabilities.Sum(item => item.Implementations.Count))
            .AppendLine("Lab verified capabilities: " + capabilities.Count(item => item.Status == NativeCapabilityStatus.LabVerified))
            .AppendLine("Legacy, declarative and explicit entry points share this inventory. Missing, stale, failed or incomplete evidence is not a pass.");
        foreach (var capability in capabilities)
        {
            text.AppendLine().AppendLine(capability.Id + ": " + capability.Label);
            foreach (var implementation in capability.Implementations)
                text.AppendLine(implementation.Key + " v" + implementation.Version + ": " + implementation.Label)
                    .AppendLine("Definition SHA-256: " + implementation.DefinitionSha256)
                    .AppendLine("Implementation SHA-256: " + implementation.ImplementationSha256)
                    .AppendLine("Scope: " + implementation.VerificationScope)
                    .AppendLine("Required scenarios: " + string.Join(", ", implementation.Scenarios.Select(item => item.Id)))
                    .AppendLine("Retained records: " + string.Join(", ", implementation.EvidenceReferences));
        }
        return text.ToString();
    }

    public static string BuildHtml(IReadOnlyList<RepairCapability> capabilities, string themeKey = "dark", string? accentKey = null)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        var look = WorkflowReportExport.Look(themeKey, accentKey);
        var palette = look.Palette;
        string accentColor = WorkflowReportExport.Accents.Single(one => one.Name.Equals(look.Accent, StringComparison.OrdinalIgnoreCase)).Color;
        var text = new StringBuilder("<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>KillerBench native capability coverage</title><style>");
        text.Append("body{margin:24px;background:").Append(palette.Background).Append(";color:").Append(palette.Text)
            .Append(";font:14px/1.5 'Segoe UI',sans-serif}main{max-width:1280px;margin:auto}h1,h2{font-family:Consolas,monospace}section{padding:16px;margin:16px 0;border:1px solid ")
            .Append(palette.Border).Append(";background:").Append(palette.Pane).Append("}pre{white-space:pre-wrap;overflow-wrap:anywhere}p{overflow-wrap:anywhere}")
            .Append("h1,h2{color:").Append(look.Theme is "dark" or "light" or "black" or "se98" ? accentColor : palette.Accent).Append("}")
            .Append("</style></head><body data-theme='").Append(E(look.Theme)).Append("' data-accent='").Append(E(look.Accent))
            .Append("'><main><h1>KillerBench native capability coverage</h1><p>Legacy, declarative and explicit repair entry points share this inventory. Missing, stale, failed or incomplete evidence is not a pass. A lab label proves only the listed scenarios for the exact implementation hashes.</p>");
        foreach (var capability in capabilities)
        {
            text.Append("<section><h2>").Append(E(capability.Title)).Append("</h2><p>").Append(E(capability.Id)).Append(": ").Append(E(capability.Label)).Append("</p>");
            foreach (var implementation in capability.Implementations)
                text.Append("<h3>").Append(E(implementation.Key)).Append(" v").Append(implementation.Version).Append("</h3><p>").Append(E(implementation.Label))
                    .Append("</p><p>Scope: ").Append(E(implementation.VerificationScope)).Append("</p><p>Definition SHA-256: ").Append(E(implementation.DefinitionSha256))
                    .Append("<br>Implementation SHA-256: ").Append(E(implementation.ImplementationSha256)).Append("</p><details><summary>Required scenarios and retained records</summary><pre>")
                    .Append(E(string.Join("\n", implementation.Scenarios.Select(item => item.Id)))).Append("</pre><p>")
                    .Append(E(string.Join(", ", implementation.EvidenceReferences))).Append("</p></details>");
            text.Append("</section>");
        }
        return text.Append("</main></body></html>").ToString();
    }

    private static void Metric(StringBuilder sb, string label, int value) => sb.Append("<div class='metric'><strong>").Append(value).Append("</strong>").Append(E(label)).Append("</div>");
    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);}
