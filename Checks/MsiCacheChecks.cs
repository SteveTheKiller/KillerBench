using KillerBench.Engine;

internal static class MsiCacheChecks
{
    public static void Run()
    {
        static ToolResult Evidence(string products, bool complete = true, int advertised = 0) => new(0,
            "{\"complete\":" + complete.ToString().ToLowerInvariant() + ",\"advertised\":" + advertised + ",\"products\":[" + products + "]}", "", false);
        const string product = "{\"productCode\":\"{11111111-2222-3333-4444-555555555555}\",\"name\":\"Fixture App\",\"context\":\"Machine\",\"complete\":true,\"packageConfigured\":true,\"packageFile\":\"abc123.msi\",\"packageVisible\":true,\"issue\":null}";
        // One result counts the products and holds the whole list. Only a product that needs a look gets a result of its own, and that one doesn't repeat the list.
        WorkflowCheck Finding(string row)
        {
            var evidence = Evidence(row);
            var checks = MsiCacheDiagnostics.Interpret(evidence);
            Require(checks.Count == 2 && checks[0].Name == "MSI cached packages" && checks[0].State == CheckState.Information && ReferenceEquals(checks[0].Evidence, evidence) &&
                checks[1].Name.StartsWith("MSI cache: ", StringComparison.Ordinal) && checks[1].Evidence is null, "One summary with the list, then the product that needs a look");
            return checks[1];
        }
        var visible = MsiCacheDiagnostics.Interpret(Evidence(product, advertised: 4)).Single();
        Require(visible.State == CheckState.Information && visible.Repair is null && visible.Detail.Contains("1 installed product") && visible.Detail.Contains("1 with") &&
            visible.Detail.Contains("4 more are only advertised"), "Visible cache registrations are counted, and advertised products apart from them: " + visible.Detail);
        var missing = Finding(product.Replace("\"packageVisible\":true", "\"packageVisible\":false"));
        Require(missing.State == CheckState.Attention && missing.Detail.Contains("not visible") && missing.Detail.Contains("abc123.msi"), "Missing cached package requests source review");
        var unconfigured = Finding(product.Replace("\"packageConfigured\":true,\"packageFile\":\"abc123.msi\",\"packageVisible\":true", "\"packageConfigured\":false,\"packageFile\":null,\"packageVisible\":null"));
        Require(unconfigured.State == CheckState.Attention && unconfigured.Detail.Contains("without a cached LocalPackage"),
            "Missing LocalPackage registration requests source review");
        var partial = Finding(product.Replace("\"name\":\"Fixture App\",\"context\":\"Machine\",\"complete\":true,\"packageConfigured\":true,\"packageFile\":\"abc123.msi\",\"packageVisible\":true,\"issue\":null",
            "\"name\":\"\",\"context\":\"Machine\",\"complete\":false,\"packageConfigured\":false,\"packageFile\":null,\"packageVisible\":null,\"issue\":\"COMException\""));
        Require(partial.State == CheckState.Unknown && partial.Detail.Contains("COMException"), "Unavailable per-product properties remain unknown");
        Require(MsiCacheDiagnostics.Interpret(Evidence("")).Single().State == CheckState.Information, "Empty complete inventory remains informational");
        foreach (var invalid in new[]
        {
            MsiCacheDiagnostics.Interpret(Evidence(product, false)),
            MsiCacheDiagnostics.Interpret(Evidence(product, advertised: -1)),
            MsiCacheDiagnostics.Interpret(Evidence(product + "," + product)),
            MsiCacheDiagnostics.Interpret(Evidence(product.Replace("abc123.msi", "C:\\\\Windows\\\\Installer\\\\abc123.msi"))),
            MsiCacheDiagnostics.Interpret(Evidence(product.Replace("\"context\":\"Machine\"", "\"context\":\"Future\""))),
            MsiCacheDiagnostics.Interpret(new ToolResult(1, "", "denied", false))
        }) Require(invalid.Single().State == CheckState.Unknown && invalid.Single().Repair is null, "Malformed, capped or failed cache evidence remains unknown");

        // The question itself, asked of this computer's Windows Installer. It only reads, and an ordinary account gets an answer.
        var here = MsiCacheDiagnostics.CheckAsync().GetAwaiter().GetResult();
        Require(here[0].State == CheckState.Information && here[0].Evidence is { ExitCode: 0, Error: "" }, "Windows Installer answers without administrator rights: " +
            here[0].Detail + " " + here[0].Evidence?.Error);
        Console.WriteLine("PASS: bounded Windows Installer cache visibility, missing source evidence and privacy boundaries; no package changes.");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
}
