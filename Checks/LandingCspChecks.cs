using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// The landing site's script policy allows no arbitrary inline script. Every inline script on every page must match
/// a sha256 source in _headers, so editing one without updating its hash fails here instead of breaking the live page.
/// </summary>
internal static class LandingCspChecks
{
    internal static void Run()
    {
        string site = Path.Combine(RepositoryRoot(), "bench-landing");
        string? policy = File.ReadAllLines(Path.Combine(site, "_headers"))
            .Select(line => line.Trim())
            .FirstOrDefault(line => line.StartsWith("Content-Security-Policy:", StringComparison.Ordinal));
        if (policy is null) throw new Exception("bench-landing/_headers has no Content-Security-Policy.");
        string scriptSource = policy.Split(';').Select(part => part.Trim())
            .FirstOrDefault(part => part.StartsWith("script-src ", StringComparison.Ordinal))
            ?? throw new Exception("The landing policy has no script-src.");
        if (scriptSource.Contains("'unsafe-inline'", StringComparison.Ordinal) || scriptSource.Contains("'unsafe-eval'", StringComparison.Ordinal))
            throw new Exception("The landing script-src still allows unsafe inline or eval script.");
        var inline = new Regex(@"<script(?![^>]*\bsrc=)[^>]*>(.*?)</script>", RegexOptions.Singleline);
        foreach (string page in Directory.EnumerateFiles(site, "*.html", SearchOption.AllDirectories))
            foreach (Match match in inline.Matches(File.ReadAllText(page)))
            {
                string hash = "'sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(match.Groups[1].Value))) + "'";
                if (!scriptSource.Contains(hash, StringComparison.Ordinal))
                    throw new Exception("An inline script in " + Path.GetRelativePath(site, page) + " is not allowed by the landing policy. Add " + hash + " to script-src in bench-landing/_headers.");
            }
        Console.WriteLine("PASS: landing inline scripts are allowed by hash only.");
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "KillerBench.slnx"))) return folder.FullName;
        throw new Exception("The KillerBench repository root was not found above the checks.");
    }
}
