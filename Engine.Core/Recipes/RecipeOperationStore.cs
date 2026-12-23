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
    private readonly string root = Path.GetFullPath(directory);

    public static FileRecipeOperationStore ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "RecipeOperations"));

    public async Task<IRecipeOperationLease?> TryBeginAsync(RecipeOperationIdentity identity, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(root);
        string pending = Path.Combine(root, identity.Key + ".pending.json");
        FileStream gate;
        try { gate = new FileStream(Path.Combine(root, identity.Key + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
        try
        {
            if (File.Exists(pending)) { gate.Dispose(); return null; }
            var prepared = DateTimeOffset.UtcNow;
            await using var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.Asynchronous | FileOptions.WriteThrough);
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new PreparedRecipeRecord(1, identity, prepared), RecipeRecordJson.Default.PreparedRecipeRecord);
            await stream.WriteAsync(bytes, token).ConfigureAwait(false);
            await stream.FlushAsync(token).ConfigureAwait(false);
            stream.Flush(true);
            return new Lease(gate, pending, identity, prepared);
        }
        catch { gate.Dispose(); throw; }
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
            return new Recovery(gate, pending, boot, parameters);
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
        { gate.Dispose(); return null; }
    }

    private sealed class Recovery(FileStream gate, string pending, string boot, IReadOnlyDictionary<string, string> parameters) : IRecipeRestartRecovery
    {
        private int closed;
        public string RestartRequiredBootIdentity => boot;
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
