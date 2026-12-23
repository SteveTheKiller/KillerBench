namespace KillerBench.Engine;

/// <summary>Features whose engine code is complete but which are still turned off. Every public entry point checks these.</summary>
public static class ReleaseFeatures
{
    /// <summary>Third-party application updates stay off until the provider lifetime lease (review finding E001) lands.</summary>
    public static bool ThirdPartyUpdates { get; } = false;

    public const string ThirdPartyUpdatesNotice = "Third-party application updates are not available yet. Windows updates are available now.";
}
