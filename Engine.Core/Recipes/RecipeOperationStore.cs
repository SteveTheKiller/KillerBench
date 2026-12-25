using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KillerBench.Engine.Core.Recipes;

/// <summary>Exact resolved action identity. Parameter values are hashed rather than retained, except a target the recipe names.</summary>
public sealed record RecipeOperationIdentity(string RecipeId, int RecipeVersion, string Machine, string TargetHash)
{
    /// <summary>The one thing being repaired, when the recipe names it. Null blocks the whole recipe and leaves the saved text as it always was.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Target { get; init; }

    // Conservatively block the recipe, or its named target, across desired values until the earlier attempt is resolved.
    public string Key => Digest(JsonSerializer.Serialize(new RecipeKeyText(RecipeId, Machine) { Target = Target }, RecipeRecordJson.Default.RecipeKeyText));

    public static RecipeOperationIdentity FromResolvedRecipe(RecipeDefinition recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var action = recipe.Action ?? throw new ArgumentException("An action is required.", nameof(recipe));
        string target = JsonSerializer.Serialize(new RecipeTargetText(action.Primitive, [.. action.Parameters.OrderBy(pair => pair.Key, StringComparer.Ordinal)]),
            RecipeRecordJson.Default.RecipeTargetText);
        return new(recipe.Id, recipe.Version, Environment.MachineName, Digest(target)) { Target = NamedTarget(recipe.TargetParameter, action) };
    }

    // A target that can't be read must never widen or narrow the block silently.
    private static string? NamedTarget(string? parameter, ActionSpec action) => parameter is null ? null
        : action.Parameters.TryGetValue(parameter, out string? value) && !string.IsNullOrWhiteSpace(value) ? value
        : throw new ArgumentException("The action has no value for its target parameter '" + parameter + "'.", nameof(parameter));

    private static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

public interface IRecipeOperationLease : IDisposable
{
    /// <summary>Closes only an attempt proven not dispatched or successfully verified while this lease is held.</summary>
    Task CompleteAsync(CancellationToken token = default);
    /// <summary>Records that the dispatched action reported success but needs a restart, and the boot it ran in.
    /// Only a record written this way can later be verified after a newer boot.</summary>
    Task RecordRestartRequiredAsync(string? bootIdentity, IReadOnlyDictionary<string, string> recoveryParameters, CancellationToken token = default);
}

/// <summary>Exclusive hold on a pending restart-required record. Completing it archives the record.</summary>
public interface IRecipeRestartRecovery : IDisposable
{
    string RestartRequiredBootIdentity { get; }
    /// <summary>When the attempt was started, or null when the store can't tell.</summary>
    DateTimeOffset? PreparedUtc => null;
    IReadOnlyDictionary<string, string> RecoveryParameters { get; }
    Task CompleteAsync(CancellationToken token = default);
}

public interface IRecipeOperationStore
{
    /// <summary>Atomically prepares an attempt. Null means another attempt is active or unresolved.</summary>
    Task<IRecipeOperationLease?> TryBeginAsync(RecipeOperationIdentity identity, CancellationToken token = default);
    /// <summary>Read-only inspection. A pending result never authorizes retry or clears recovery state.</summary>
    Task<bool> IsPendingAsync(RecipeOperationIdentity identity, CancellationToken token = default);
    /// <summary>Exclusively opens a well-formed pending restart-required record. Null when there is none, another holder has it,
    /// or the record is uncertain or damaged; those stay pending for operation-specific review.</summary>
    Task<IRecipeRestartRecovery?> TryOpenRestartRecoveryAsync(RecipeOperationIdentity identity, CancellationToken token = default);
}

/// <summary>Explicitly selected non-durable barrier for fixtures. Process exit loses its recovery state.</summary>
public sealed class MemoryRecipeOperationStore : IRecipeOperationStore
{
    private sealed record Pending(RecipeOperationIdentity Identity, string? RestartRequiredBootIdentity)
    {
        public IReadOnlyDictionary<string, string> RecoveryParameters { get; init; } = new Dictionary<string, string>();
    }
    private readonly ConcurrentDictionary<string, Pending> pending = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> held = new(StringComparer.Ordinal);

    public Task<IRecipeOperationLease?> TryBeginAsync(RecipeOperationIdentity identity, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult<IRecipeOperationLease?>(pending.TryAdd(identity.Key, new(identity, null)) ? new Lease(this, identity.Key) : null);
    }

    public Task<bool> IsPendingAsync(RecipeOperationIdentity identity, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(pending.ContainsKey(identity.Key));
    }

    public Task<IRecipeRestartRecovery?> TryOpenRestartRecoveryAsync(RecipeOperationIdentity identity, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!pending.TryGetValue(identity.Key, out var record) || record.Identity != identity || string.IsNullOrWhiteSpace(record.RestartRequiredBootIdentity) || !held.TryAdd(identity.Key, 0))
            return Task.FromResult<IRecipeRestartRecovery?>(null);
        return Task.FromResult<IRecipeRestartRecovery?>(new Recovery(this, identity.Key, record.RestartRequiredBootIdentity, record.RecoveryParameters));
    }

    private sealed class Lease(MemoryRecipeOperationStore owner, string key) : IRecipeOperationLease
    {
        private int closed;
        public Task CompleteAsync(CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (Interlocked.Exchange(ref closed, 1) != 0) throw new InvalidOperationException("The operation lease is already closed.");
            owner.pending.TryRemove(key, out _);
            return Task.CompletedTask;
        }
        public Task RecordRestartRequiredAsync(string? bootIdentity, IReadOnlyDictionary<string, string> recoveryParameters, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (Volatile.Read(ref closed) != 0) throw new InvalidOperationException("The operation lease is already closed.");
            owner.pending[key] = owner.pending[key] with { RestartRequiredBootIdentity = bootIdentity, RecoveryParameters = new Dictionary<string, string>(recoveryParameters) };
            return Task.CompletedTask;
        }
        public void Dispose() => Interlocked.Exchange(ref closed, 1);
    }

    private sealed class Recovery(MemoryRecipeOperationStore owner, string key, string boot, IReadOnlyDictionary<string, string> parameters) : IRecipeRestartRecovery
    {
        private int closed;
        public string RestartRequiredBootIdentity => boot;
        public IReadOnlyDictionary<string, string> RecoveryParameters => parameters;
        public Task CompleteAsync(CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (Volatile.Read(ref closed) != 0) throw new InvalidOperationException("The recovery hold is already closed.");
            owner.pending.TryRemove(key, out _);
            return Task.CompletedTask;
        }
        public void Dispose()
        {
            if (Interlocked.Exchange(ref closed, 1) == 0) owner.held.TryRemove(key, out _);
        }
    }
}

/// <summary>Same-user durable barrier across journals and processes. Uncertain records require operation-specific recovery review.</summary>
public sealed class FileRecipeOperationStore(string directory) : IRecipeOperationStore
{
    private const string PendingSuffix = ".pending.json";
    private const int MaximumRecordBytes = 16_384;
    private readonly string root = Path.GetFullPath(directory);

    /// <summary>Puts a new record on the disk. The checks replace it to play a full disk.</summary>
    internal Func<FileStream, byte[], CancellationToken, Task> WriteRecord { get; init; } = async (stream, bytes, token) =>
    {
        await stream.WriteAsync(bytes, token).ConfigureAwait(false);
        await stream.FlushAsync(token).ConfigureAwait(false);
        stream.Flush(true);
    };

    public static FileRecipeOperationStore ForCurrentUser()
    {
        // Without DoNotVerify a missing folder comes back as an empty text, and the records would land wherever the program was started.
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        if (!Path.IsPathFullyQualified(local)) throw new InvalidOperationException("This account has no folder for app data, so a repair could not be recorded.");
        return new(Path.Combine(local, "KillerBench", "RecipeOperations"));
    }

    /// <summary>Every repair that was started and never confirmed, damaged records first, then the oldest. Read-only.</summary>
    public IReadOnlyList<OpenRepair> ListOpen()
    {
        try
        {
            return [.. Directory.EnumerateFiles(root, "*" + PendingSuffix).Select(path => Path.GetFileName(path)[..^PendingSuffix.Length]).Where(IsId)
                .Select(ReadOpen).OfType<OpenRepair>().OrderBy(repair => repair.StartedUtc).ThenBy(repair => repair.Id, StringComparer.Ordinal)];
        }
        catch (DirectoryNotFoundException) { return []; }
    }

    /// <summary>Closes a record a person has looked at. The record is kept under another name and nothing is repaired.</summary>
    public CloseRepairOutcome CloseReviewed(OpenRepair reviewed)
    {
        ArgumentNullException.ThrowIfNull(reviewed);
        if (!IsId(reviewed.Id)) throw new ArgumentException("That is not the name of a repair record.", nameof(reviewed));
        string pending = Path.Combine(root, reviewed.Id + PendingSuffix);
        if (!File.Exists(pending)) return CloseRepairOutcome.Changed;
        FileStream gate;
        try { gate = new FileStream(Path.Combine(root, reviewed.Id + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return CloseRepairOutcome.InUse; }
        using (gate)
        {
            try { if (ReadRecord(pending).Fingerprint != reviewed.Fingerprint) return CloseRepairOutcome.Changed; }
            catch (FileNotFoundException) { return CloseRepairOutcome.Changed; }
            File.Move(pending, pending + "." + Guid.NewGuid().ToString("N") + ".reviewed");
            return CloseRepairOutcome.Closed;
        }
    }

    private static bool IsId(string name) => name.Length == 64 && name.All(char.IsAsciiHexDigitUpper);

    // Null when the record was closed while the list was being read.
    private OpenRepair? ReadOpen(string id)
    {
        try
        {
            var (fingerprint, content) = ReadRecord(Path.Combine(root, id + PendingSuffix));
            return Describe(id, content) with { Fingerprint = fingerprint, InUse = IsHeld(id) };
        }
        catch (FileNotFoundException) { return null; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return new(id, OpenRepairState.Unreadable) { InUse = IsHeld(id) }; }
    }

    private static OpenRepair Describe(string id, byte[]? content)
    {
        try
        {
            if (content is not null && JsonSerializer.Deserialize(content, RecipeRecordJson.Default.RestartRecipeRecord) is { Schema: 1 or 2, Identity: { } identity } record && identity.Key == id)
                return new(id, record.Schema == 2 && !string.IsNullOrWhiteSpace(record.RestartRequiredBootIdentity) ? OpenRepairState.WaitsForRestart : OpenRepairState.NotConfirmed)
                { Identity = identity, StartedUtc = record.PreparedUtc };
        }
        catch (JsonException) { }
        return new(id, OpenRepairState.Unreadable);
    }

    // The fingerprint always covers the whole file. The content is null when the file is too large to be a record.
    private static (string Fingerprint, byte[]? Content) ReadRecord(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > MaximumRecordBytes) return (Convert.ToHexString(SHA256.HashData(stream)), null);
        byte[] content = new byte[stream.Length];
        stream.ReadExactly(content);
        return (Convert.ToHexString(SHA256.HashData(content)), content);
    }

    // Read sharing is what fails against a holder on Windows and on Linux alike. A lock that can't be read counts as held.
    private bool IsHeld(string id)
    {
        try
        {
            using var gate = new FileStream(Path.Combine(root, id + ".lock"), FileMode.Open, FileAccess.Read, FileShare.Read);
            return false;
        }
        catch (FileNotFoundException) { return false; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return true; }
    }

    // The records name programs and services of this account, so on Linux only this account may look inside.
    private void CreateRoot()
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(root);
        else Directory.CreateDirectory(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    public async Task<IRecipeOperationLease?> TryBeginAsync(RecipeOperationIdentity identity, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        token.ThrowIfCancellationRequested();
        CreateRoot();
        string pending = Path.Combine(root, identity.Key + ".pending.json");
        FileStream gate;
        try { gate = new FileStream(Path.Combine(root, identity.Key + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
        bool created = false;
        try
        {
            if (File.Exists(pending)) { gate.Dispose(); return null; }
            var prepared = DateTimeOffset.UtcNow;
            await using var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.Asynchronous | FileOptions.WriteThrough);
            created = true;
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new PreparedRecipeRecord(1, identity, prepared), RecipeRecordJson.Default.PreparedRecipeRecord);
            await WriteRecord(stream, bytes, token).ConfigureAwait(false);
            return new Lease(gate, pending, identity, prepared);
        }
        catch
        {
            // Nothing has started, so what was written of the record must not block the next try. The first error is the one that counts.
            if (created) try { File.Delete(pending); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            gate.Dispose();
            throw;
        }
    }

    public async Task<IRecipeRestartRecovery?> TryOpenRestartRecoveryAsync(RecipeOperationIdentity identity, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        token.ThrowIfCancellationRequested();
        string pending = Path.Combine(root, identity.Key + ".pending.json");
        if (!File.Exists(pending)) return null;
        FileStream gate;
        try { gate = new FileStream(Path.Combine(root, identity.Key + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
        try
        {
            var info = new FileInfo(pending);
            if (!info.Exists || info.Length is <= 0 or > 16_384) { gate.Dispose(); return null; }
            using var document = JsonDocument.Parse(await File.ReadAllBytesAsync(pending, token).ConfigureAwait(false));
            var record = document.RootElement;
            // Anything other than a complete restart record for this exact identity stays pending.
            if (record.ValueKind != JsonValueKind.Object || !record.TryGetProperty("Schema", out var schema) || schema.ValueKind != JsonValueKind.Number || schema.GetInt32() != 2 ||
                !record.TryGetProperty("Identity", out var stored) || stored.Deserialize(RecipeRecordJson.Default.RecipeOperationIdentity) is not { } storedIdentity || storedIdentity != identity ||
                !record.TryGetProperty("RestartRequiredBootIdentity", out var bootValue) || bootValue.ValueKind != JsonValueKind.String ||
                bootValue.GetString() is not { Length: <= 256 } boot || string.IsNullOrWhiteSpace(boot))
            { gate.Dispose(); return null; }
            var parameters = record.TryGetProperty("RecoveryParameters", out var data)
                ? data.Deserialize(RecipeRecordJson.Default.DictionaryStringString) : new Dictionary<string, string>();
            if (parameters is null || parameters.Count > 32 || parameters.Any(pair => pair.Key.Length > 64 || pair.Value is null || pair.Value.Length > 256))
            { gate.Dispose(); return null; }
            DateTimeOffset? prepared = record.TryGetProperty("PreparedUtc", out var started) && started.ValueKind == JsonValueKind.String && started.TryGetDateTimeOffset(out var at) ? at : null;
            return new Recovery(gate, pending, boot, prepared, parameters);
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
        { gate.Dispose(); return null; }
    }

    private sealed class Recovery(FileStream gate, string pending, string boot, DateTimeOffset? prepared, IReadOnlyDictionary<string, string> parameters) : IRecipeRestartRecovery
    {
        private int closed;
        public string RestartRequiredBootIdentity => boot;
        public DateTimeOffset? PreparedUtc => prepared;
        public IReadOnlyDictionary<string, string> RecoveryParameters => parameters;
        public Task CompleteAsync(CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (Volatile.Read(ref closed) != 0) throw new InvalidOperationException("The recovery hold is already closed.");
            File.Move(pending, pending + "." + Guid.NewGuid().ToString("N") + ".restart-verified");
            return Task.CompletedTask;
        }
        public void Dispose() { Interlocked.Exchange(ref closed, 1); gate.Dispose(); }
    }

    public Task<bool> IsPendingAsync(RecipeOperationIdentity identity, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        token.ThrowIfCancellationRequested();
        // Attribute reads expose access errors instead of interpreting them as an absent record.
        try
        {
            _ = File.GetAttributes(Path.Combine(root, identity.Key + ".pending.json"));
            return Task.FromResult(true);
        }
        catch (FileNotFoundException) { return Task.FromResult(false); }
        catch (DirectoryNotFoundException) { return Task.FromResult(false); }
    }

    private sealed class Lease(FileStream gate, string pending, RecipeOperationIdentity identity, DateTimeOffset prepared) : IRecipeOperationLease
    {
        private int closed;
        public Task CompleteAsync(CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (Interlocked.Exchange(ref closed, 1) != 0) throw new InvalidOperationException("The operation lease is already closed.");
            File.Move(pending, pending + "." + Guid.NewGuid().ToString("N") + ".completed");
            return Task.CompletedTask;
        }
        public async Task RecordRestartRequiredAsync(string? bootIdentity, IReadOnlyDictionary<string, string> recoveryParameters, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (Volatile.Read(ref closed) != 0) throw new InvalidOperationException("The operation lease is already closed.");
            string staged = pending + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new RestartRecipeRecord(2, identity, prepared, bootIdentity, recoveryParameters), RecipeRecordJson.Default.RestartRecipeRecord);
                await stream.WriteAsync(bytes, token).ConfigureAwait(false);
                stream.Flush(true);
            }
            File.Move(staged, pending, overwrite: true);
        }
        public void Dispose() { Interlocked.Exchange(ref closed, 1); gate.Dispose(); }
    }
}
