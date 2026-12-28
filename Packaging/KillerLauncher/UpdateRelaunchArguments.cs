using System;
using System.Collections.Generic;
using System.Linq;

namespace KillerLauncher
{
    /// <summary>
    /// The argument an updating KillerBench adds to the installer command so the installer starts the
    /// new copy when it is done. KillerPDF's file, without its document to reopen, which KillerBench
    /// doesn't have.
    /// </summary>
    internal static class UpdateRelaunchArguments
    {
        internal const string Relaunch = "/relaunch";

        internal static bool Requested(IEnumerable<string> args) =>
            args.Any(a => string.Equals(a, Relaunch, StringComparison.OrdinalIgnoreCase));
    }
}
