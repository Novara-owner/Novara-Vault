using System.Collections.Concurrent;
using Novara.Models;
using Novara.Services;
using Novara.Sync.Server.Policy;
using Novara.Sync.Server.Security;
using Novara.Sync.Server.Storage;

namespace Novara.Sync.Server;


public sealed class SyncResult<T>
{
    public bool Success { get; private init; }
    public SyncErrorCode Error { get; private init; }
    public string Message { get; private init; } = "";
    public long? CurrentVersion { get; private init; }
    public T? Value { get; private init; }






    public long? LimitBytes { get; private init; }


    public long? UsedBytes { get; private init; }

    public static SyncResult<T> Ok(T value) => new() { Success = true, Value = value };

    public static SyncResult<T> Fail(SyncErrorCode error, string message, long? currentVersion = null)
        => new() { Success = false, Error = error, Message = message, CurrentVersion = currentVersion };


    public static SyncResult<T> FailSized(SyncErrorCode error, string message, long limitBytes, long? usedBytes = null,
        long? currentVersion = null)
        => new()
        {
            Success = false,
            Error = error,
            Message = message,
            CurrentVersion = currentVersion,
            LimitBytes = limitBytes,
            UsedBytes = usedBytes,
        };
}







public sealed record NewSpaceCredentials(string SpaceId, string EnrollmentSecret);


public sealed record NewDeviceCredentials(string DeviceId, string DeviceToken);




public sealed record AuthContext(SpaceRecord Space, DeviceRecord Device);


public sealed record StoredEnvelope(string Json, VersionRecord Version);









public sealed record SpaceSummary(
    string SpaceId,
    string Name,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    long CurrentVersion,
    long KeyWrapVersion,
    int DeviceCount,
    int RevokedDeviceCount,
    bool HasReadToken,
    bool HasEditorDevice,
    long UsedBytes,
    long QuotaBytes,
    int MaxVersions);






public sealed class SpaceService
{

    public const int MaxChunkBytes = BlobLayout.MaxChunkBytes;
    private readonly ISpaceStore _store;
    private readonly SyncServerOptions _options;
    private readonly FailureRateLimiter _limiter;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);








    private readonly ConcurrentDictionary<string, DateTime> _pendingChunks = new(StringComparer.OrdinalIgnoreCase);

    public SpaceService(ISpaceStore store, SyncServerOptions? options = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _options = options ?? new SyncServerOptions();
        _limiter = new FailureRateLimiter(_options.MaxAuthFailures, _options.AuthFailureWindow);
    }

    public SyncServerOptions Options => _options;






    public static bool IsSafeSpaceId(string? id) => Storage.BlobLayout.IsSafeId(id);


    public DeviceRecord? DeviceOf(string spaceId, string deviceId) => _store.GetDevice(spaceId, deviceId);





    public SyncResult<NewSpaceCredentials> CreateSpace(string name)
    {
        var spaceId = TokenAuth.NewSpaceId();
        var enrollmentSecret = TokenAuth.NewEnrollmentSecret();

        var record = new SpaceRecord
        {
            SpaceId = spaceId,
            Name = string.IsNullOrWhiteSpace(name) ? "novara" : name.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CurrentVersion = 0,
            KeyWrapVersion = 0,
            KeyWrapJson = "",
            EnrollmentHash = TokenAuth.Hash(enrollmentSecret),
            QuotaBytes = _options.DefaultQuotaBytes,
            MaxVersions = _options.DefaultMaxVersions,
        };
        _store.SaveSpace(record);
        _store.SaveVersions(spaceId, Array.Empty<VersionRecord>());

        return SyncResult<NewSpaceCredentials>.Ok(
            new NewSpaceCredentials(spaceId, enrollmentSecret));
    }





    public SyncResult<IReadOnlyList<SpaceSummary>> ListSpaces()
        => SyncResult<IReadOnlyList<SpaceSummary>>.Ok(_store.ListSpaces().Select(Summarise).ToList());


    public SyncResult<SpaceSummary> DescribeSpace(string spaceId)
    {
        var space = _store.GetSpace(spaceId);
        return space is null
            ? SyncResult<SpaceSummary>.Fail(SyncErrorCode.SpaceNotFound, "space not found")
            : SyncResult<SpaceSummary>.Ok(Summarise(space));
    }









    public SyncResult<SpaceSummary> DeleteSpace(string spaceId)
    {
        var gate = _locks.GetOrAdd(spaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        var deleted = false;
        try
        {
            var space = _store.GetSpace(spaceId);
            if (space is null) return SyncResult<SpaceSummary>.Fail(SyncErrorCode.SpaceNotFound, "space not found");



            var summary = Summarise(space);
            _store.DeleteSpace(spaceId);

            RemovePendingChunksForSpace(space.SpaceId);
            deleted = true;
            return SyncResult<SpaceSummary>.Ok(summary);
        }
        finally
        {
            gate.Release();


            if (deleted) _locks.TryRemove(spaceId, out _);
        }
    }


    private void RemovePendingChunksForSpace(string spaceId)
    {
        var prefix = spaceId + "/";
        foreach (var key in _pendingChunks.Keys)
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                _pendingChunks.TryRemove(key, out _);
    }




    public void SweepExpiredPendingChunks()
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-10);
        foreach (var entry in _pendingChunks)
            if (entry.Value < cutoff) _pendingChunks.TryRemove(entry.Key, out _);
    }










    public SyncResult<NewSpaceCredentials> RotateEnrollmentSecret(string spaceId)
    {
        var gate = _locks.GetOrAdd(spaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {



            var fresh = _store.GetSpace(spaceId);
            if (fresh is null) return SyncResult<NewSpaceCredentials>.Fail(SyncErrorCode.SpaceNotFound, "space not found");

            var enrollmentSecret = TokenAuth.NewEnrollmentSecret();



            _store.UpdateSpace(spaceId, s =>
            {
                s.EnrollmentHash = TokenAuth.Hash(enrollmentSecret);
                s.UpdatedAt = DateTime.UtcNow;
            });

            return SyncResult<NewSpaceCredentials>.Ok(new NewSpaceCredentials(fresh.SpaceId, enrollmentSecret));
        }
        finally { gate.Release(); }
    }






    private SpaceSummary Summarise(SpaceRecord space)
    {
        var versions = _store.GetVersions(space.SpaceId);
        var devices = _store.GetDevices(space.SpaceId);
        return new SpaceSummary(
            space.SpaceId,
            space.Name,
            space.CreatedAt,
            space.UpdatedAt,
            space.CurrentVersion,
            space.KeyWrapVersion,
            devices.Count,
            devices.Count(d => d.Revoked),
            !string.IsNullOrEmpty(space.ReadTokenHash),
            devices.Any(d => string.Equals(d.DeviceId, EditorDeviceId, StringComparison.Ordinal) && !d.Revoked),





            RetentionPolicy.UsedBytes(versions) + PhysicalChunkBytes(space.SpaceId),
            space.QuotaBytes,
            space.MaxVersions);
    }






    private long PhysicalChunkBytes(string spaceId)
        => _store.ChunkSizes(spaceId).Values.Sum();



    public long GetChunkBytes(string spaceId) => PhysicalChunkBytes(spaceId);









    public SyncResult<NewDeviceCredentials> RegisterDevice(string spaceId, string enrollmentSecret, string deviceName, string? callerAddress = null)
    {








        var gate = _locks.GetOrAdd(spaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {
            var space = _store.GetSpace(spaceId);
            if (space is null)
            {


                var missingKey = "enroll:" + spaceId + ":" + (callerAddress ?? "unknown");
                if (_limiter.IsBlocked(missingKey))
                    return SyncResult<NewDeviceCredentials>.Fail(SyncErrorCode.RateLimited, "too many failed attempts");
                _limiter.RecordFailure(missingKey);
                return SyncResult<NewDeviceCredentials>.Fail(SyncErrorCode.SpaceNotFound, "space not found");
            }


            var enrollKey = "enroll:" + space.SpaceId + ":" + (callerAddress ?? "unknown");
            if (_limiter.IsBlocked(enrollKey))
                return SyncResult<NewDeviceCredentials>.Fail(SyncErrorCode.RateLimited, "too many failed attempts");

            if (!TokenAuth.Verify(enrollmentSecret, space.EnrollmentHash))
            {
                _limiter.RecordFailure(enrollKey);
                return SyncResult<NewDeviceCredentials>.Fail(SyncErrorCode.Forbidden, "enrollment secret is not valid");
            }

            _limiter.Reset(enrollKey);

            var device = new DeviceRecord
            {
                DeviceId = TokenAuth.NewDeviceId(),
                Name = string.IsNullOrWhiteSpace(deviceName) ? "device" : deviceName.Trim(),
                TokenHash = "",
                CreatedAt = DateTime.UtcNow,
            };
            var token = TokenAuth.NewToken();
            device.TokenHash = TokenAuth.Hash(token);


            _store.SaveDevice(space.SpaceId, device);

            return SyncResult<NewDeviceCredentials>.Ok(new NewDeviceCredentials(device.DeviceId, token));
        }
        finally { gate.Release(); }
    }






    public const string EditorDeviceId = SyncApi.EditorDeviceId;





    public SyncResult<NewDeviceCredentials> IssueEditorDevice(SpaceRecord space)
    {
        ArgumentNullException.ThrowIfNull(space);

        var gate = _locks.GetOrAdd(space.SpaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {



            var device = _store.GetDevice(space.SpaceId, EditorDeviceId) ?? new DeviceRecord
            {
                DeviceId = EditorDeviceId,
                Name = "Web Editor",
                CreatedAt = DateTime.UtcNow,
            };

            var token = TokenAuth.NewToken();
            device.TokenHash = TokenAuth.Hash(token);
            device.Kind = DeviceKind.Editor;
            device.Revoked = false;
            _store.SaveDevice(space.SpaceId, device);

            return SyncResult<NewDeviceCredentials>.Ok(new NewDeviceCredentials(EditorDeviceId, token));
        }
        finally { gate.Release(); }
    }


    public SyncResult<AuthContext> Authenticate(string spaceId, string? deviceId, string? token)
    {
        if (string.IsNullOrEmpty(token))
            return SyncResult<AuthContext>.Fail(SyncErrorCode.Unauthenticated, "device token is not valid");

        var space = _store.GetSpace(spaceId);
        if (space is null)
        {

            var missingKey = "auth:" + spaceId;
            if (_limiter.IsBlocked(missingKey))
                return SyncResult<AuthContext>.Fail(SyncErrorCode.RateLimited, "too many failed attempts");
            _limiter.RecordFailure(missingKey);
            return SyncResult<AuthContext>.Fail(SyncErrorCode.SpaceNotFound, "space not found");
        }



        var canonicalId = space.SpaceId;
        if (_limiter.IsBlocked("auth:" + canonicalId))
            return SyncResult<AuthContext>.Fail(SyncErrorCode.RateLimited, "too many failed attempts");

        var device = string.IsNullOrEmpty(deviceId) ? null : _store.GetDevice(canonicalId, deviceId);
        if (device is null || !TokenAuth.Verify(token, device.TokenHash))
        {
            _limiter.RecordFailure("auth:" + canonicalId);
            return SyncResult<AuthContext>.Fail(SyncErrorCode.Unauthenticated, "device token is not valid");
        }

        if (device.Revoked)
        {




            _limiter.RecordFailure("auth-revoked:" + canonicalId + ":" + device.DeviceId);
            return SyncResult<AuthContext>.Fail(SyncErrorCode.Forbidden, "device has been revoked");
        }

        _limiter.Reset("auth:" + canonicalId);








        var seenAt = DateTime.UtcNow;
        device.LastSeenAt = seenAt;



        _store.TouchDevice(spaceId, device.DeviceId, seenAt);



        return SyncResult<AuthContext>.Ok(new AuthContext(space, device));
    }




    public SyncResult<SpaceRecord> Authorize(string spaceId, string? deviceId, string? token)
    {
        var auth = Authenticate(spaceId, deviceId, token);


        return auth.Success
            ? SyncResult<SpaceRecord>.Ok(auth.Value!.Space)
            : SyncResult<SpaceRecord>.Fail(auth.Error, auth.Message, auth.CurrentVersion);
    }





    public SyncResult<SpaceRecord> AuthorizeRead(string spaceId, string? token, string? callerAddress = null)
    {








        var space = _store.GetSpace(spaceId);

        var key = "read:" + (space?.SpaceId ?? spaceId) + ":" + (callerAddress ?? "unknown");
        if (_limiter.IsBlocked(key))
            return SyncResult<SpaceRecord>.Fail(SyncErrorCode.RateLimited, "too many failed attempts");



        if (space is null || !TokenAuth.Verify(TokenAuth.NormalizeReadToken(token), space.ReadTokenHash))
        {
            _limiter.RecordFailure(key);
            return SyncResult<SpaceRecord>.Fail(SyncErrorCode.Unauthenticated, "the read token is not valid");
        }

        _limiter.Reset(key);
        return SyncResult<SpaceRecord>.Ok(space);
    }





    public SyncResult<string> IssueReadToken(SpaceRecord space)
    {
        ArgumentNullException.ThrowIfNull(space);

        var token = TokenAuth.NewReadToken();
        var gate = _locks.GetOrAdd(space.SpaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {




            var fresh = _store.GetSpace(space.SpaceId);
            if (fresh is null) return SyncResult<string>.Fail(SyncErrorCode.SpaceNotFound, "space not found");

            _store.UpdateSpace(space.SpaceId, s =>
            {
                s.ReadTokenHash = TokenAuth.Hash(token);
                s.UpdatedAt = DateTime.UtcNow;
            });
            return SyncResult<string>.Ok(token);
        }
        finally { gate.Release(); }
    }


    public SyncResult<bool> RevokeReadToken(SpaceRecord space)
    {
        ArgumentNullException.ThrowIfNull(space);

        var gate = _locks.GetOrAdd(space.SpaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {
            var fresh = _store.GetSpace(space.SpaceId);
            if (fresh is null) return SyncResult<bool>.Fail(SyncErrorCode.SpaceNotFound, "space not found");

            _store.UpdateSpace(space.SpaceId, s =>
            {
                s.ReadTokenHash = "";
                s.UpdatedAt = DateTime.UtcNow;
            });
            return SyncResult<bool>.Ok(true);
        }
        finally { gate.Release(); }
    }

    public SyncResult<SpaceInfo> GetInfo(SpaceRecord space)
        => SyncResult<SpaceInfo>.Ok(new SpaceInfo
        {
            SpaceId = space.SpaceId,
            Version = space.CurrentVersion,
            KeyWrapVersion = space.KeyWrapVersion,
            UpdatedAt = space.UpdatedAt,
            SizeBytes = _store.GetVersions(space.SpaceId).Where(v => v.Version == space.CurrentVersion).Sum(v => v.Size),
            QuotaUsedBytes = RetentionPolicy.UsedBytes(_store.GetVersions(space.SpaceId)),
            QuotaMaxBytes = space.QuotaBytes,
            MaxVersions = space.MaxVersions,
            HasReadToken = !string.IsNullOrEmpty(space.ReadTokenHash),
            HasEditorDevice = _store.GetDevice(space.SpaceId, EditorDeviceId) is { Revoked: false },
        });






    public SyncResult<StoredEnvelope> GetData(SpaceRecord space, long version = 0, bool containerV5Capable = false, bool deviceAuth = false)
    {
        if (space.ContainerGeneration == 5 && deviceAuth && !containerV5Capable)
            return SyncResult<StoredEnvelope>.Fail(SyncErrorCode.UpgradeRequired,
                "this space has been upgraded to the v5 container format — update this client");

        var versions = _store.GetVersions(space.SpaceId);
        var target = version <= 0 ? space.CurrentVersion : version;
        if (target <= 0) return SyncResult<StoredEnvelope>.Fail(SyncErrorCode.NotFound, "the space has no data yet");

        var row = versions.FirstOrDefault(v => v.Version == target);
        if (row is null || !row.Retained) return SyncResult<StoredEnvelope>.Fail(SyncErrorCode.NotFound, "version not available");

        var blob = _store.ReadBlob(space.SpaceId, row);
        if (blob is null) return SyncResult<StoredEnvelope>.Fail(SyncErrorCode.NotFound, "version blob is missing");

        return SyncResult<StoredEnvelope>.Ok(new StoredEnvelope(System.Text.Encoding.UTF8.GetString(blob), row));
    }



    private static bool IsValidChunkId(string? chunkId) => Storage.BlobLayout.IsSafeChunkId(chunkId);



    public SyncResult<bool> PutChunk(SpaceRecord space, string chunkId, byte[] data)
    {
        if (!IsValidChunkId(chunkId)) return SyncResult<bool>.Fail(SyncErrorCode.BadRequest, "chunk id must be 64 hex chars");
        if (data is null || data.Length == 0) return SyncResult<bool>.Fail(SyncErrorCode.BadRequest, "chunk body is empty");




        if (data.Length > BlobLayout.MaxChunkBytes)
            return SyncResult<bool>.FailSized(SyncErrorCode.PayloadTooLarge,
                "chunk is larger than the per-chunk limit", BlobLayout.MaxChunkBytes);

        var gate = _locks.GetOrAdd(space.SpaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {
            var fresh = _store.GetSpace(space.SpaceId);
            if (fresh is null) return SyncResult<bool>.Fail(SyncErrorCode.SpaceNotFound, "space not found");

            var existing = _store.ChunkSizes(space.SpaceId);
            var alreadyThere = existing.TryGetValue(chunkId, out var sameSize) && sameSize == data.Length;



            var previousSize = existing.TryGetValue(chunkId, out var oldSize) ? oldSize : 0;
            var netGrowth = data.Length - previousSize;
            if (!alreadyThere && fresh.QuotaBytes > 0 && netGrowth > 0)
            {
                var used = existing.Values.Sum() + netGrowth;
                if (used > fresh.QuotaBytes)
                {



                    if (TryReclaimForChunk(space.SpaceId, fresh, netGrowth))
                    {
                        existing = _store.ChunkSizes(space.SpaceId);
                        used = existing.Values.Sum() + netGrowth;
                    }
                    if (used > fresh.QuotaBytes)
                        return SyncResult<bool>.FailSized(SyncErrorCode.QuotaExceeded,
                            "space quota exceeded (chunks)", fresh.QuotaBytes, used, fresh.CurrentVersion);
                }
            }

            _store.WriteChunk(space.SpaceId, chunkId, data);
            RememberPendingChunk(space.SpaceId, chunkId);
            return SyncResult<bool>.Ok(true);
        }
        finally { gate.Release(); }
    }












    private bool TryReclaimForChunk(string spaceId, SpaceRecord space, long incomingBytes)
    {
        if (space.QuotaBytes <= 0) return false;



        if (incomingBytes > space.QuotaBytes) return false;





        var pending = PendingChunkIds(spaceId);
        var keep = RetainedChunkIds(spaceId);
        foreach (var id in pending) keep.Add(id);
        _store.PruneChunks(spaceId, keep);

        var used = _store.ChunkSizes(spaceId).Values.Sum();
        if (used + incomingBytes <= space.QuotaBytes) return true;




        var sizes = _store.ChunkSizes(spaceId);
        var mustKeep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in _store.GetVersions(spaceId).Where(v => v.Retained && v.Version == space.CurrentVersion))
            foreach (var id in v.ChunkIds) mustKeep.Add(id);
        foreach (var id in pending) mustKeep.Add(id);
        long mustKeepBytes = 0;
        foreach (var id in mustKeep)
            if (sizes.TryGetValue(id, out var size)) mustKeepBytes += size;
        if (mustKeepBytes + incomingBytes > space.QuotaBytes) return false;

        var reclaimed = false;
        while (true)
        {
            used = _store.ChunkSizes(spaceId).Values.Sum();
            if (used + incomingBytes <= space.QuotaBytes) break;

            var versions = _store.GetVersions(spaceId);


            var victims = RetentionPolicy.PlanEviction(versions, space.CurrentVersion, space.MaxVersions, 1);
            var pendingIds = PendingChunkIds(spaceId);

            VersionRecord? selected = null;
            HashSet<string>? liveAfter = null;
            foreach (var victim in victims)
            {





                var others = versions
                    .Where(v => v.Retained && !(v.Version == victim.Version && v.IsConflict == victim.IsConflict))
                    .SelectMany(v => v.ChunkIds)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var unique = victim.ChunkIds
                    .Where(id => !others.Contains(id) && !pendingIds.Contains(id))
                    .ToList();
                if (unique.Count == 0) continue;

                selected = victim;
                liveAfter = others;
                break;
            }


            if (selected is null) break;




            selected.Retained = false;



            _store.SaveVersions(spaceId, versions);
            try { _store.DeleteBlob(spaceId, selected); }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "reclaim: could not delete blob for version " + selected.Version + ": " + ex.Message);
            }

            var keepAfter = liveAfter ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in pendingIds) keepAfter.Add(id);
            _store.PruneChunks(spaceId, keepAfter);

            var after = _store.ChunkSizes(spaceId).Values.Sum();
            if (after >= used) break;
            reclaimed = true;
        }

        return reclaimed;
    }



    private HashSet<string> RetainedChunkIds(string spaceId)
        => _store.GetVersions(spaceId).Where(v => v.Retained)
            .SelectMany(v => v.ChunkIds)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private void RememberPendingChunk(string spaceId, string chunkId)
        => _pendingChunks[PendingKey(spaceId, chunkId)] = DateTime.UtcNow;

    private void ForgetPendingChunks(string spaceId, IEnumerable<string> chunkIds)
    {
        foreach (var id in chunkIds) _pendingChunks.TryRemove(PendingKey(spaceId, id), out _);
    }


    private HashSet<string> PendingChunkIds(string spaceId)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var prefix = spaceId + "/";


        var cutoff = DateTime.UtcNow.AddMinutes(-10);
        var anyExpired = false;
        foreach (var entry in _pendingChunks)
        {
            if (entry.Value < cutoff)
            {
                if (_pendingChunks.TryRemove(entry.Key, out _)) anyExpired = true;
                continue;
            }
            if (entry.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                result.Add(entry.Key[prefix.Length..]);
        }




        if (anyExpired)
        {
            var keep = _store.GetVersions(spaceId).Where(v => v.Retained)
                .SelectMany(v => v.ChunkIds).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var id in result) keep.Add(id);
            _store.PruneChunks(spaceId, keep);
        }

        return result;
    }

    private static string PendingKey(string spaceId, string chunkId)
        => spaceId + "/" + chunkId.ToLowerInvariant();


    public SyncResult<byte[]> GetChunk(SpaceRecord space, string chunkId, bool containerV5Capable, bool deviceAuth)
    {
        if (space.ContainerGeneration == 5 && deviceAuth && !containerV5Capable)
            return SyncResult<byte[]>.Fail(SyncErrorCode.UpgradeRequired,
                "this space has been upgraded to the v5 container format — update this client");
        if (!IsValidChunkId(chunkId)) return SyncResult<byte[]>.Fail(SyncErrorCode.BadRequest, "chunk id is not valid");

        var data = _store.ReadChunk(space.SpaceId, chunkId);
        return data is null
            ? SyncResult<byte[]>.Fail(SyncErrorCode.NotFound, "chunk not found")
            : SyncResult<byte[]>.Ok(data);
    }



    public SyncResult<string> GetChunkPath(SpaceRecord space, string chunkId, bool containerV5Capable, bool deviceAuth)
    {
        if (space.ContainerGeneration == 5 && deviceAuth && !containerV5Capable)
            return SyncResult<string>.Fail(SyncErrorCode.UpgradeRequired,
                "this space has been upgraded to the v5 container format — update this client");
        if (!IsValidChunkId(chunkId)) return SyncResult<string>.Fail(SyncErrorCode.BadRequest, "chunk id is not valid");

        var path = _store.ChunkPath(space.SpaceId, chunkId);
        return path is null
            ? SyncResult<string>.Fail(SyncErrorCode.NotFound, "chunk not found")
            : SyncResult<string>.Ok(path);
    }


    public ServerCapabilities Capabilities() => new(true);

    public sealed record ServerCapabilities(bool ContainerV5);

    public SyncResult<IReadOnlyList<VersionInfo>> ListVersions(SpaceRecord space)
        => SyncResult<IReadOnlyList<VersionInfo>>.Ok(_store.GetVersions(space.SpaceId)
            .OrderByDescending(v => v.Version)
            .Select(v => new VersionInfo
            {
                Version = v.Version,
                CreatedAt = v.CreatedAt,
                DeviceId = v.DeviceId,
                Size = v.Size,
                IsConflict = v.IsConflict,
                ConflictOf = v.ConflictOf,
                Retained = v.Retained,
            })
            .ToList());

    public SyncResult<IReadOnlyList<DeviceInfo>> ListDevices(string spaceId)
        => SyncResult<IReadOnlyList<DeviceInfo>>.Ok(_store.GetDevices(spaceId)
            .Select(d => new DeviceInfo
            {
                DeviceId = d.DeviceId,
                Name = d.Name,
                CreatedAt = d.CreatedAt,
                LastSeenAt = d.LastSeenAt,
                Revoked = d.Revoked,
                Kind = d.Kind == DeviceKind.Editor ? "editor" : "standard",
            })
            .ToList());










    public SyncResult<long> PutData(SpaceRecord space, DeviceRecord device, string envelopeJson, long baseVersion, bool force,
        bool containerV5Capable = false, IReadOnlyList<string>? chunkIds = null)
    {
        if (envelopeJson.Length > _options.MaxPayloadBytes)
            return SyncResult<long>.FailSized(SyncErrorCode.PayloadTooLarge,
                "payload exceeds the server limit", _options.MaxPayloadBytes);

        SyncEnvelope envelope;
        try { envelope = SyncEnvelopeCodec.Deserialize(envelopeJson); }
        catch (InvalidDataException e)
        {
            return SyncResult<long>.Fail(SyncErrorCode.BadRequest, e.Message);
        }



        if (!SyncEnvelope.IsPayloadWellFormed(envelope, out var envelopeProblem))
            return SyncResult<long>.Fail(SyncErrorCode.BadRequest, envelopeProblem);



        var containerVer = envelope.Crypto;
        if (containerVer == 5 && !containerV5Capable)
            return SyncResult<long>.Fail(SyncErrorCode.UpgradeRequired,
                "container v5 requires an updated client");

        if (!string.Equals(envelope.Space, space.SpaceId, StringComparison.Ordinal))
            return SyncResult<long>.Fail(SyncErrorCode.BadRequest, "envelope space does not match the request path");
        if (!string.Equals(envelope.Device, device.DeviceId, StringComparison.Ordinal))
            return SyncResult<long>.Fail(SyncErrorCode.BadRequest, "envelope device does not match the authenticated device");




        var payload = System.Text.Encoding.UTF8.GetBytes(envelopeJson).AsMemory();
        if (payload.Length > _options.MaxPayloadBytes)
            return SyncResult<long>.FailSized(SyncErrorCode.PayloadTooLarge,
                "payload exceeds the server limit", _options.MaxPayloadBytes);

        var gate = _locks.GetOrAdd(space.SpaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {
            var fresh = _store.GetSpace(space.SpaceId);
            if (fresh is null) return SyncResult<long>.Fail(SyncErrorCode.SpaceNotFound, "space not found");

            var versions = _store.GetVersions(space.SpaceId).ToList();






            var highestStored = versions.Count == 0 ? 0 : versions.Max(v => v.Version);




            var inferredGeneration = versions.Any(v => v.Retained && v.ChunkIds.Count > 0) ? 5 : fresh.ContainerGeneration;
            if (fresh.CurrentVersion < highestStored || inferredGeneration > fresh.ContainerGeneration)
            {
                if (highestStored > fresh.CurrentVersion) fresh.CurrentVersion = highestStored;
                fresh.ContainerGeneration = inferredGeneration;
                fresh.UpdatedAt = DateTime.UtcNow;
                _store.UpdateSpace(space.SpaceId, s =>
                {
                    if (highestStored > s.CurrentVersion) s.CurrentVersion = highestStored;
                    if (inferredGeneration > s.ContainerGeneration) s.ContainerGeneration = inferredGeneration;
                    s.UpdatedAt = DateTime.UtcNow;
                });
            }




            if (containerVer != 5 && fresh.ContainerGeneration == 5)
                return SyncResult<long>.Fail(SyncErrorCode.UpgradeRequired,
                    "this space has been upgraded to the v5 container format — update this client");

            if (baseVersion != fresh.CurrentVersion)
                return SyncResult<long>.Fail(SyncErrorCode.VersionConflict,
                    "base version is stale; re-base and retry", fresh.CurrentVersion);

            if (envelope.Base != baseVersion || envelope.Version != baseVersion + 1)
                return SyncResult<long>.Fail(SyncErrorCode.BadRequest,
                    "envelope version must be base + 1", fresh.CurrentVersion);

            var newVersion = envelope.Version;


            var registeredChunkIds = containerVer == 5
                ? (chunkIds ?? new List<string>()).Where(BlobLayout.IsSafeChunkId)
                    .Select(c => c.ToLowerInvariant()).Distinct().ToList()
                : new List<string>();



            if (containerVer == 5 && registeredChunkIds.Count == 0)
                return SyncResult<long>.Fail(SyncErrorCode.BadRequest,
                    "a v5 manifest push must carry its chunk id list (X-Novara-Chunk-Ids)");




            foreach (var cid in registeredChunkIds)
                if (!_store.ChunkExists(space.SpaceId, cid))
                    return SyncResult<long>.Fail(SyncErrorCode.BadRequest,
                        $"manifest references chunk {cid} that this server does not have - upload it first");

            var row = new VersionRecord
            {
                Version = newVersion,
                CreatedAt = DateTime.UtcNow,
                DeviceId = device.DeviceId,
                Sha256 = envelope.PayloadSha256,
                Size = payload.Length,
                Retained = true,
                ChunkIds = registeredChunkIds,
            };






            var projected = versions.Select(v => new VersionRecord
            {
                Version = v.Version,
                Size = v.Size,
                Retained = v.Retained,


                IsConflict = force && v.Version == fresh.CurrentVersion ? true : v.IsConflict,
                ConflictOf = force && v.Version == fresh.CurrentVersion ? newVersion : v.ConflictOf,
            }).ToList();
            projected.Add(row);
            var planned = RetentionPolicy.PlanEviction(projected, newVersion, fresh.MaxVersions, fresh.QuotaBytes);
            var bytesAfterRotation = projected.Where(v => v.Retained && !planned.Contains(v)).Sum(v => v.Size);
            if (fresh.QuotaBytes > 0 && bytesAfterRotation > fresh.QuotaBytes)
                return SyncResult<long>.FailSized(SyncErrorCode.QuotaExceeded,
                    "space quota exceeded", fresh.QuotaBytes, bytesAfterRotation, fresh.CurrentVersion);





            var superseded = new List<long>();

            var writtenConflicts = new List<VersionRecord>();
            if (force)
            {
                foreach (var previous in versions.Where(v => v.Version == fresh.CurrentVersion))
                {





                    var preservedPayload = previous.IsConflict ? null : _store.ReadBlob(space.SpaceId, previous);




                    if (preservedPayload is null)
                    {

                        System.Diagnostics.Debug.WriteLine(
                            "force push: version " + previous.Version + " has no readable blob - not marking it as a conflict copy");
                        previous.Retained = false;
                        continue;
                    }

                    previous.IsConflict = true;
                    previous.ConflictOf = newVersion;
                    _store.WriteBlob(space.SpaceId, previous, preservedPayload);
                    writtenConflicts.Add(previous);
                    superseded.Add(previous.Version);
                }
            }





            if (containerVer == 5 && fresh.ContainerGeneration != 5)
            {




                fresh.ContainerGeneration = 5;
                fresh.UpdatedAt = DateTime.UtcNow;
            }

            var evicted = new List<VersionRecord>();
            try
            {
                versions.Add(row);
                _store.WriteBlob(space.SpaceId, row, payload);





                evicted = RetentionPolicy.PlanEviction(versions, newVersion, fresh.MaxVersions, fresh.QuotaBytes).ToList();
                foreach (var victim in evicted) victim.Retained = false;



                _store.SaveVersionsAndUpdateSpace(space.SpaceId, versions, s =>
                {
                    s.CurrentVersion = newVersion;
                    s.ContainerGeneration = fresh.ContainerGeneration;
                    s.UpdatedAt = DateTime.UtcNow;
                });
            }
            catch
            {

                foreach (var c in writtenConflicts)
                    try { _store.DeleteBlob(space.SpaceId, c); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("force rollback: could not delete conflict copy for version " + c.Version + ": " + ex.Message); }
                throw;
            }




            foreach (var supersededVersion in superseded)
            {

                try { _store.DeleteBlob(space.SpaceId, new VersionRecord { Version = supersededVersion }); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("force: could not delete superseded blob for version " + supersededVersion + ": " + ex.Message); }
            }

            foreach (var victim in evicted)
            {


                try { _store.DeleteBlob(space.SpaceId, victim); }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        "retention: could not delete blob for version " + victim.Version + ": " + ex.Message);
                }
            }


            var liveChunks = versions.Where(v => v.Retained)
                .SelectMany(v => v.ChunkIds).ToHashSet(StringComparer.OrdinalIgnoreCase);




            foreach (var id in PendingChunkIds(space.SpaceId)) liveChunks.Add(id);
            foreach (var removedId in _store.PruneChunks(space.SpaceId, liveChunks)) { }
            chunkIds = null;

            ForgetPendingChunks(space.SpaceId, registeredChunkIds);

            return SyncResult<long>.Ok(newVersion);
        }
        finally { gate.Release(); }
    }

    public SyncResult<bool> RevokeDevice(string spaceId, string deviceId)
    {
        var gate = _locks.GetOrAdd(spaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {


            var device = _store.GetDevice(spaceId, deviceId);
            if (device is null) return SyncResult<bool>.Fail(SyncErrorCode.NotFound, "device not found");

            device.Revoked = true;
            _store.SaveDevice(spaceId, device);
            return SyncResult<bool>.Ok(true);
        }
        finally { gate.Release(); }
    }


    public SyncResult<NewDeviceCredentials> ResetToken(string spaceId, string deviceId)
    {
        var gate = _locks.GetOrAdd(spaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {
            var device = _store.GetDevice(spaceId, deviceId);
            if (device is null) return SyncResult<NewDeviceCredentials>.Fail(SyncErrorCode.NotFound, "device not found");




            if (device.Revoked)
                return SyncResult<NewDeviceCredentials>.Fail(SyncErrorCode.Forbidden,
                    "device has been revoked; pair it again instead");

            var token = TokenAuth.NewToken();
            device.TokenHash = TokenAuth.Hash(token);
            _store.SaveDevice(spaceId, device);
            return SyncResult<NewDeviceCredentials>.Ok(new NewDeviceCredentials(device.DeviceId, token));
        }
        finally { gate.Release(); }
    }




    public SyncResult<string> GetKeyWrap(SpaceRecord space)
        => string.IsNullOrEmpty(space.KeyWrapJson)
            ? SyncResult<string>.Fail(SyncErrorCode.NotFound, "the space has no keywrap record yet")
            : SyncResult<string>.Ok(space.KeyWrapJson);





    public SyncResult<long> PutKeyWrap(SpaceRecord space, string keyWrapJson, long ifMatchVersion)
    {




        if (keyWrapJson.Length > SyncServerOptions.KeyWrapMaxBytes)
            return SyncResult<long>.Fail(SyncErrorCode.PayloadTooLarge,
                "keywrap record exceeds the server limit");

        SyncKeyWrapRecord record;
        try { record = SyncJson.DeserializeKeyWrap(keyWrapJson); }
        catch (InvalidDataException e) { return SyncResult<long>.Fail(SyncErrorCode.BadRequest, e.Message); }

        if (record.Wrap != SyncKeyWrap.WrapVersion)
            return SyncResult<long>.Fail(SyncErrorCode.BadRequest, $"unsupported keywrap version: {record.Wrap}");
        if (!string.Equals(record.Kdf, SyncKeyWrap.KdfName, StringComparison.Ordinal))
            return SyncResult<long>.Fail(SyncErrorCode.BadRequest, $"unsupported keywrap kdf: {record.Kdf}");
        if (record.Iter < 1000 || record.Iter > 5_000_000)
            return SyncResult<long>.Fail(SyncErrorCode.BadRequest, "keywrap iteration count out of range");




        if (!SyncKeyWrap.TryValidateFields(record, out var fieldError))
            return SyncResult<long>.Fail(SyncErrorCode.BadRequest, fieldError);

        var gate = _locks.GetOrAdd(space.SpaceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait();
        try
        {
            var fresh = _store.GetSpace(space.SpaceId);
            if (fresh is null) return SyncResult<long>.Fail(SyncErrorCode.SpaceNotFound, "space not found");

            if (ifMatchVersion != fresh.KeyWrapVersion)
                return SyncResult<long>.Fail(SyncErrorCode.VersionConflict, "keywrap version is stale", fresh.KeyWrapVersion);

            var nextKeyWrapVersion = fresh.KeyWrapVersion + 1;
            _store.UpdateSpace(space.SpaceId, s =>
            {
                s.KeyWrapJson = keyWrapJson;
                s.KeyWrapVersion = nextKeyWrapVersion;
                s.UpdatedAt = DateTime.UtcNow;
            });
            return SyncResult<long>.Ok(nextKeyWrapVersion);
        }
        finally { gate.Release(); }
    }
}
