using KillerBench.Engine;
using KillerBench.Engine.Audio;

// Audio devices that Windows doesn't have, or that go away while they are read. No real sound hardware is needed:
// the fakes below stand in for the answers of Windows' own audio interface.
internal static class MissingAudioEndpointChecks
{
    private const int NotFound = unchecked((int)0x80070490);
    private const int AccessDenied = unchecked((int)0x80070005);
    private const int InvalidPointer = unchecked((int)0x80004003);

    internal static void Run()
    {
        if (!OperatingSystem.IsWindows()) return;

        // Windows says it has no microphone, or says all is well and hands out nothing.
        foreach (int answer in new[] { NotFound, 0 })
        {
            var checks = Describe(new FakeEnumerator((flow, _) =>
                flow == DefaultAudioEndpoints.DataFlow.Render ? (0, new FakeDevice("speakers", AccessDenied)) : (answer, null)));
            if (!checks.Any(check => check.Name == "Default audio output" && check.Detail.Contains("speakers", StringComparison.Ordinal)) ||
                !checks.Any(check => check.Name == "Default audio input" && check.State == CheckState.Unknown &&
                    check.Detail.Contains("Console, Multimedia, Communications", StringComparison.Ordinal)))
                throw new Exception($"A missing default microphone (0x{answer:X8}) was not reported beside the speakers: " + Text(checks));
        }

        // Only one role has no device.
        var oneRole = Describe(new FakeEnumerator((flow, role) =>
            role == DefaultAudioEndpoints.NativeRole.Communications && flow == DefaultAudioEndpoints.DataFlow.Capture
                ? (0, null) : (0, new FakeDevice(flow.ToString(), InvalidPointer))));
        if (!oneRole.Any(check => check.State == CheckState.Unknown && check.Detail.Contains("identity for: Communications.", StringComparison.Ordinal)) ||
            !oneRole.Any(check => check.Detail.Contains("Roles: Console, Multimedia. Endpoint ID: Capture", StringComparison.Ordinal)))
            throw new Exception("One role without a microphone hid the other roles: " + Text(oneRole));

        // Windows refuses the whole question. That is an incomplete answer, not a missing device and not a crash.
        foreach (int refusal in new[] { AccessDenied, InvalidPointer })
        {
            var refused = Describe(new FakeEnumerator((_, _) => (refusal, null)));
            if (refused.Count != 1 || refused[0].State != CheckState.Unknown ||
                !refused[0].Detail.Contains("inspection was incomplete", StringComparison.Ordinal))
                throw new Exception($"A refused audio question (0x{refusal:X8}) was not reported as incomplete: " + Text(refused));
        }

        Console.WriteLine("PASS: missing default audio devices by role, empty answers, and refused audio questions.");
    }

    private static IReadOnlyList<WorkflowCheck> Describe(FakeEnumerator enumerator) =>
        DefaultAudioEndpoints.Describe(DefaultAudioEndpoints.Read(enumerator));

    private static string Text(IEnumerable<WorkflowCheck> checks) =>
        string.Join(" | ", checks.Select(check => check.Name + ": " + check.State + ": " + check.Detail));

    private sealed class FakeEnumerator(Func<DefaultAudioEndpoints.DataFlow, DefaultAudioEndpoints.NativeRole, (int Result, FakeDevice? Device)> answer)
        : DefaultAudioEndpoints.IMMDeviceEnumerator
    {
        public int GetDefaultAudioEndpoint(DefaultAudioEndpoints.DataFlow dataFlow, DefaultAudioEndpoints.NativeRole role,
            out DefaultAudioEndpoints.IMMDevice endpoint)
        {
            var (result, device) = answer(dataFlow, role);
            endpoint = device!;
            return result;
        }
        public int EnumAudioEndpoints(DefaultAudioEndpoints.DataFlow dataFlow, uint stateMask, out IntPtr devices) => throw new NotSupportedException();
        public int GetDevice(string id, out DefaultAudioEndpoints.IMMDevice device) => throw new NotSupportedException();
        public int RegisterEndpointNotificationCallback(IntPtr client) => throw new NotSupportedException();
        public int UnregisterEndpointNotificationCallback(IntPtr client) => throw new NotSupportedException();
    }

    // A device with a name and a state that hands out neither properties nor its format and volume.
    private sealed class FakeDevice(string name, int activation) : DefaultAudioEndpoints.IMMDevice
    {
        public int Activate(ref Guid interfaceId, uint context, IntPtr activationParameters, out IntPtr instance)
        {
            instance = IntPtr.Zero;
            return activation;
        }
        public int OpenPropertyStore(uint access, out DefaultAudioEndpoints.IPropertyStore properties)
        {
            properties = null!;
            return 0;
        }
        public int GetId(out string id) { id = name; return 0; }
        public int GetState(out uint state) { state = 1; return 0; }
    }
}
