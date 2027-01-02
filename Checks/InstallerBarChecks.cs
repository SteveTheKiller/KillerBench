using System.Xml.Linq;

/// <summary>Inside a shadow, every frame of setup's progress bar blurs the whole window again. Without a graphics card that keeps the
/// processor busy for the whole install, and a hidden bar that keeps moving goes on after it.</summary>
internal static class InstallerBarChecks
{
    internal static int Run()
    {
        var wizard = XDocument.Load(CheckSource.Find("Packaging/KillerLauncher/InstallerWizard.xaml"));
        var endless = wizard.Descendants().Single(e => e.Name.LocalName == "Storyboard" && (string?)e.Attribute("RepeatBehavior") == "Forever");
        var failures = new List<string>();
        if (endless.Ancestors().Any(e => e.Elements().Any(part => part.Name.LocalName.EndsWith(".Effect", StringComparison.Ordinal))))
            failures.Add("The progress bar stands inside something with a shadow.");
        var trigger = endless.Ancestors().First(e => e.Name.LocalName.EndsWith("Trigger", StringComparison.Ordinal));
        if ((string?)trigger.Attribute("Property") != "IsVisible" || (string?)trigger.Attribute("Value") != "True")
            failures.Add("The progress bar moves while it is hidden.");
        if (!trigger.Descendants().Any(e => e.Name.LocalName == "StopStoryboard")) failures.Add("The progress bar doesn't stop when it is hidden again.");
        if (failures.Count > 0) throw new InvalidOperationException("FAILED:" + Environment.NewLine + string.Join(Environment.NewLine, failures));
        Console.WriteLine("PASS: setup's progress bar stands in no shadow and only moves while it shows.");
        return 0;
    }
}
