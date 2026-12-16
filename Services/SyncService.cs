using Novara.Models;

namespace Novara.Services;






public static class SyncService
{










    public sealed record PairResult(
        bool Ok, string ReasonKey = "", string ServerMessage = "", string SpaceKeyBase64 = "")
    {
        public static PairResult Success(string spaceKeyBase64) => new(true, "", "", spaceKeyBase64);
        public static PairResult Local(string key) => new(false, key);
        public static PairResult Remote(string message) => new(false, "", message);
    }

    private static readonly object Gate = new();


    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(30);

    private static SyncState _state = new();
    private static string? _spaceKey;
    private static string? _deviceToken;
    private static bool _keyWrapStale;
    private static bool _credentialUnavailable;
    private static SyncApiClient? _client;




    private sealed class ClientScope
    {
        public readonly SyncApiClient Client;
        public int Holders;
        public bool Detached;
        public ClientScope(SyncApiClient client) => Client = client;
    }

    private static ClientScope? _clientScope;
    private static Timer? _timer;
    private static int _busy;
    private static CancellationTokenSource? _roundCts;





    private static CancellationTokenSource? _sessionCts;



    private static bool _pairingRemoved;



    private static ClientScope? AcquireClientLocked()
    {
        if (!IsReady) return null;
        _clientScope ??= new ClientScope(_client ??= BuildClient(_state, _deviceToken));
        _clientScope.Holders++;
        return _clientScope;
    }




    private static ClientScope? AcquirePendingClientLocked()
    {
        if (!_state.Enabled || _deviceToken is null) return null;
        _clientScope ??= new ClientScope(_client ??= BuildClient(_state, _deviceToken));
        _clientScope.Holders++;
        return _clientScope;
    }



    private static void ReleaseClient(ClientScope? scope)
    {
        if (scope is null) return;
        bool dispose = false;
        lock (Gate)
        {
            scope.Holders--;
            if (scope.Detached && scope.Holders == 0) dispose = true;
        }
        if (dispose) scope.Client.Dispose();
    }


    private static void DetachClientLocked()
    {
        if (_clientScope is { } scope)
        {
            scope.Detached = true;
            if (scope.Holders == 0) scope.Client.Dispose();
        }
        _clientScope = null;
        _client = null;
    }
    private static SyncStateStore? _store;
    private static long _savedEpoch;
    private static NovaraStore? _savedStore;


    private static SyncStateStore StateFile => _store ??= new SyncStateStore(
        System.IO.Path.Combine(
            System.IO.Path.GetDirectoryName(NovaraStore.DefaultFilePath)!, SyncStateStore.FileName));




    public static SyncState State { get { lock (Gate) return _state; } }


    public static bool IsReady { get { lock (Gate) return _spaceKey is not null && _deviceToken is not null; } }





    public static bool KeyWrapStale { get { lock (Gate) return _keyWrapStale; } }






    public static bool CredentialUnavailable { get { lock (Gate) return _credentialUnavailable; } }

    public static bool IsSyncing => Volatile.Read(ref _busy) != 0;


    public static event Action<SyncRoundOutcome>? RoundCompleted;








    public static void OnUnlocked()
    {
        var store = App.Store;
        if (store is not { IsLoaded: true } || !store.IsEncrypted)
        {
            OnLocked();
            return;
        }

        var state = StateFile.Load();



        var token = SyncCredentialVault.TryGet(state.SpaceId, out var credentialReadFailed);






        ResolveSpaceKey(state, store, out var spaceKey, out var keyWrapStale);

        lock (Gate)
        {

            DetachClientLocked();
            _state = state;

            _sessionCts ??= new CancellationTokenSource();
            _spaceKey = spaceKey;
            _deviceToken = token;
            _keyWrapStale = keyWrapStale;




            _credentialUnavailable = (credentialReadFailed || token is null || spaceKey is null)
                && !keyWrapStale && !string.IsNullOrEmpty(state.SpaceId) && state.Enabled;
        }

        AttachStoreSaved(store);
        StartTimer();








        if (state is { RestorePendingConfirm: true, Enabled: true })
            Task.Run(() => ReminderScheduler.Reconcile(new Dictionary<Guid, DateTime>(),
                ReminderScheduler.Snapshot(App.Store?.Database)));



        if (state.Enabled && spaceKey is not null && token is not null) _ = SafeSyncNowAsync();



        else if (state.Enabled && token is not null && !string.IsNullOrEmpty(state.PendingKeyWrapJson))
            _ = Task.Run(() => TryPublishPendingAsync());
    }






    private static void ResolveSpaceKey(SyncState state, NovaraStore store, out string? spaceKey, out bool keyWrapStale)
    {
        spaceKey = null;
        keyWrapStale = false;
        if (!state.Enabled || string.IsNullOrEmpty(state.KeyWrapJson) || store.Password is not { } password) return;
        try { spaceKey = SyncKeyWrap.Unwrap(SyncJson.DeserializeKeyWrap(state.KeyWrapJson), password); }
        catch (InvalidDataException) { spaceKey = null; keyWrapStale = true; }




        catch (ArgumentException) { spaceKey = null; keyWrapStale = true; }
        catch (System.Text.Json.JsonException) { spaceKey = null; keyWrapStale = true; }
    }




    private static void RefreshSessionSecrets()
    {
        var store = App.Store;
        if (store is not { IsLoaded: true, IsEncrypted: true }) return;
        SyncState state;
        lock (Gate) state = _state;
        ResolveSpaceKey(state, store, out var spaceKey, out var keyWrapStale);
        lock (Gate)
        {
            _spaceKey = spaceKey;
            _keyWrapStale = keyWrapStale;
            _credentialUnavailable = state.Enabled && !string.IsNullOrEmpty(state.SpaceId)
                && !keyWrapStale && (_deviceToken is null || spaceKey is null);
        }
    }





    public static void OnLocked()
    {
        DetachStoreSaved();
        StopTimer();
        lock (Gate)
        {




            _roundCts?.Cancel();



            _sessionCts?.Cancel();
            _sessionCts = null;



            DetachClientLocked();
            _spaceKey = null;
            _deviceToken = null;
            _keyWrapStale = false;
            _credentialUnavailable = false;
            _state = new SyncState();
            _pairingRemoved = false;



            _lastNotifiedStatus = default;
            _lastNotifiedAt = default;
            _lastRepeatableAuditStatus = default;
            _lastRepeatableAuditAt = default;
        }
    }






















    public static async Task<PairResult> PairAsync(
        string serverUrl, string spaceId, string enrollmentSecret, string spaceKeyBase64,
        string deviceName, int frequencyMinutes = 5)
    {
        var store = App.Store;
        if (store is not { IsLoaded: true } || !store.IsEncrypted)
            return PairResult.Local("Sync_Pair_NeedsEncryptedVault");
        if (store.Password is not { } password)
            return PairResult.Local("Sync_Pair_NeedsEncryptedVault");


        SyncState session;
        lock (Gate) session = _state;


        var isCreate = string.IsNullOrWhiteSpace(spaceKeyBase64);
        var effectiveSpaceKey = isCreate ? "" : spaceKeyBase64.Trim();
        if (!isCreate && !SyncKeyWrap.IsWellFormedSpaceKey(effectiveSpaceKey))
            return PairResult.Local("Sync_Pair_BadSpaceKey");
        if (string.IsNullOrWhiteSpace(spaceId) || string.IsNullOrWhiteSpace(enrollmentSecret))
            return PairResult.Local("Sync_Pair_MissingFields");

        string baseUrl;
        try { baseUrl = SyncApiClient.NormalizeBaseUrl(serverUrl); }
        catch (ArgumentException) { return PairResult.Local("Sync_Pair_BadUrl"); }

        using var pairing = new SyncApiClient(baseUrl, spaceId);
        var registered = await pairing.RegisterDeviceAsync(enrollmentSecret, deviceName).ConfigureAwait(false);
        if (!registered.Success) return PairResult.Remote(registered.Message);

        var deviceId = registered.Value!.DeviceId;
        var token = registered.Value.DeviceToken;
        using var device = new SyncApiClient(baseUrl, spaceId, deviceId, token);



        var existing = await device.GetKeyWrapAsync().ConfigureAwait(false);
        var existingJson = existing.Success ? existing.Value?.Json : null;
        if (string.IsNullOrWhiteSpace(existingJson)) existingJson = null;

        string wrapJson;
        if (existingJson is not null)
        {
            if (isCreate)
            {




                var recovered = await Task.Run(() => TryUnwrapKeyWrap(existingJson, password)).ConfigureAwait(false);
                if (recovered is null)
                    return PairResult.Local("Sync_Pair_SpaceAlreadyExists");
                effectiveSpaceKey = recovered;
                wrapJson = existingJson;
            }
            else
            {







                if (!SyncKeyWrap.IsWellFormedSpaceKey(effectiveSpaceKey))
                    return PairResult.Local("Sync_Pair_SpaceKeyInvalid");
                wrapJson = await Task.Run(() => SyncJson.SerializeKeyWrap(SyncKeyWrap.Wrap(effectiveSpaceKey, password))).ConfigureAwait(false);
            }
        }
        else
        {

            if (isCreate) effectiveSpaceKey = SyncKeyWrap.CreateSpaceKey();
            wrapJson = await Task.Run(() => SyncJson.SerializeKeyWrap(SyncKeyWrap.Wrap(effectiveSpaceKey, password))).ConfigureAwait(false);
            var uploaded = await device.PutKeyWrapAsync(wrapJson, ifMatchVersion: 0).ConfigureAwait(false);
            if (!uploaded.Success) return PairResult.Remote(uploaded.Message);
        }



        if (!await Task.Run(() => SyncCredentialVault.Store(spaceId, token)).ConfigureAwait(false))
            return PairResult.Local("Sync_Pair_CredentialStoreFailed");

        var state = new SyncState
        {
            Enabled = true,
            ServerUrl = baseUrl,
            SpaceId = spaceId,
            DeviceId = deviceId,
            DeviceName = deviceName,
            FrequencyMinutes = frequencyMinutes,
            KeyWrapJson = wrapJson,
            BaseVersion = 0,
            LastSeenVersion = 0,
            LastPushedSha256 = "",
        };




        lock (Gate)
        {
            if (!store.IsLoaded) return PairResult.Local("Sync_Pair_NeedsEncryptedVault");
            if (!ReferenceEquals(_state, session))
                return PairResult.Remote("pairing aborted: the sync session was closed while pairing");
            if (!TrySaveState(state)) return PairResult.Local("Sync_Pair_StateWriteFailed");

            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Pair, 0, deviceName));


            DetachClientLocked();
            _state = state;
            _spaceKey = effectiveSpaceKey;
            _deviceToken = token;




            _keyWrapStale = false;
            _credentialUnavailable = false;
            StartTimer();
        }

        return PairResult.Success(effectiveSpaceKey);
    }






    private static string? TryUnwrapKeyWrap(string wrapJson, string password)
    {
        try { return SyncKeyWrap.Unwrap(SyncJson.DeserializeKeyWrap(wrapJson), password); }
        catch (InvalidDataException) { return null; }
        catch (ArgumentException) { return null; }
    }


    public static void Unpair()
    {
        SyncState state;
        lock (Gate) state = _state;


        SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Unpair));


        if (!SyncCredentialVault.Clear(state.SpaceId))
            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, 0, "device token not cleared", false));
        OnLocked();
        lock (Gate) _pairingRemoved = true;
        TrySaveState(new SyncState());
    }
















    public enum RewrapOutcome
    {
        Ok,
        OkLocalOnly,
        NotOurs,
        SessionTornDown,
        StateWriteFailed,
        RoundTripFailed,
    }

    public static async Task<RewrapOutcome> RewrapForKeyPasswordChangeAsync(string oldPassword, string newPassword)
    {
        if (string.IsNullOrEmpty(newPassword)) return RewrapOutcome.RoundTripFailed;




        await TryPublishPendingAsync(waitForTurn: true).ConfigureAwait(false);

        SyncState state;
        string baseWrap;
        string previousWrapJson;
        lock (Gate)
        {
            state = _state;
            var chained = !string.IsNullOrEmpty(state.PendingKeyWrapJson);
            baseWrap = chained ? state.PendingKeyWrapJson! : state.KeyWrapJson;
            previousWrapJson = chained
                ? (state.PendingKeyWrapPrevious ?? state.KeyWrapJson)
                : state.KeyWrapJson;
        }
        if (string.IsNullOrEmpty(baseWrap)) return RewrapOutcome.Ok;





        string? rewrapped;
        try
        {
            rewrapped = await Task.Run(() => SyncKeyWrap.Rewrap(baseWrap, oldPassword, newPassword)).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, 0, "keywrap rewrap round-trip failed", false));
            return RewrapOutcome.RoundTripFailed;
        }



        catch (ArgumentException)
        {
            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, 0, "keywrap rewrap invalid record", false));
            return RewrapOutcome.RoundTripFailed;
        }
        catch (System.Text.Json.JsonException)
        {
            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, 0, "keywrap rewrap unreadable record", false));
            return RewrapOutcome.RoundTripFailed;
        }
        if (rewrapped is null)
        {


            lock (Gate) _keyWrapStale = true;
            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, 0, "keywrap record is not ours", false));
            return RewrapOutcome.NotOurs;
        }







        RewrapOutcome? WriteLocal() => WriteKeyWrapLocal(state, rewrapped);

        SyncApiClient? client;
        ClientScope? scope;
        CancellationToken ct = default;
        lock (Gate)
        {

            if (!ReferenceEquals(_state, state))
            {
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, 0, "session torn down during keywrap rewrap", false));
                return RewrapOutcome.SessionTornDown;
            }
            ct = _sessionCts?.Token ?? CancellationToken.None;
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        try
        {
            if (client is null)
            {


                var localOnly = WriteLocal();
                if (localOnly is not null) return localOnly.Value;
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyRewrap, 0, "local only (no session client)", true));
                NotifyKeyWrapLocalOnly();
                return RewrapOutcome.OkLocalOnly;
            }

            var remote = await GetKeyWrapWithRetryAsync(client, ct).ConfigureAwait(false);
            if (!remote.Success || remote.Value is null)
            {


                RecordPending(state, rewrapped, previousWrapJson);
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyRewrap, 0, "server record unavailable - publish pending", false));
                return RewrapOutcome.RoundTripFailed;
            }


            if (!string.Equals(remote.Value.Json, previousWrapJson, StringComparison.Ordinal))
            {

                var differs = WriteLocal();
                if (differs is not null) return differs.Value;
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyRewrap, 0, "local only (server record differs)", true));
                NotifyKeyWrapLocalOnly();
                return RewrapOutcome.OkLocalOnly;
            }

            var put = await PutKeyWrapWithRetryAsync(client, rewrapped, remote.Value.Version, ct).ConfigureAwait(false);
            if (!put.Success)
            {


                RecordPending(state, rewrapped, previousWrapJson);
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyRewrap, 0, "server publish failed - publish pending", false));
                return RewrapOutcome.RoundTripFailed;
            }



            RecordPending(state, rewrapped, previousWrapJson);
            var afterPut = WriteLocal();
            if (afterPut is not null) return afterPut.Value;
            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyRewrap, 0, "local+remote", true));
            return RewrapOutcome.Ok;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {


            return RewrapOutcome.RoundTripFailed;
        }
        finally { ReleaseClient(scope); }
    }





    private static RewrapOutcome? WriteKeyWrapLocal(SyncState state, string rewrapped)
    {
        string? pendingJson, pendingPrev;
        lock (Gate)
        {

            if (!ReferenceEquals(_state, state))
            {
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, 0, "session torn down during keywrap rewrap", false));
                return RewrapOutcome.SessionTornDown;
            }

            pendingJson = state.PendingKeyWrapJson;
            pendingPrev = state.PendingKeyWrapPrevious;
            state.KeyWrapJson = rewrapped;
            state.PendingKeyWrapJson = null;
            state.PendingKeyWrapPrevious = null;
        }
        if (TrySaveState(state)) return null;



        lock (Gate)
        {
            if (ReferenceEquals(_state, state))
            {
                state.PendingKeyWrapJson = pendingJson;
                state.PendingKeyWrapPrevious = pendingPrev;
            }
        }
        SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.StateSaveFailed, 0, "keywrap rewrap", false));
        return RewrapOutcome.StateWriteFailed;
    }





    private static void RecordPending(SyncState state, string rewrapped, string previousWrapJson)
    {
        lock (Gate)
        {

            if (!ReferenceEquals(_state, state)) return;
            state.PendingKeyWrapJson = rewrapped;
            state.PendingKeyWrapPrevious = previousWrapJson;
        }
        TrySaveState(state);
    }




    private static void HealSessionAfterPendingLanded()
    {
        RefreshSessionSecrets();
        if (IsReady) _ = SafeSyncNowAsync();
    }

    private static readonly SemaphoreSlim _pendingGate = new(1, 1);










    private static async Task TryPublishPendingAsync(bool waitForTurn = false)
    {










        if (waitForTurn)
        {
            CancellationToken waitCt;
            lock (Gate)
            {
                if (_sessionCts is null) return;
                waitCt = _sessionCts.Token;
            }
            try { await _pendingGate.WaitAsync(waitCt).ConfigureAwait(false); }
            catch (OperationCanceledException)
            {

                return;
            }
        }
        else if (!_pendingGate.Wait(0))
        {
            return;
        }
        CancellationToken ct = default;
        try
        {
            SyncState state;
            string pendingJson, pendingPrev;
            lock (Gate)
            {
                state = _state;
                if (string.IsNullOrEmpty(state.PendingKeyWrapJson)) return;
                pendingJson = state.PendingKeyWrapJson!;
                pendingPrev = state.PendingKeyWrapPrevious ?? state.KeyWrapJson;
            }

            ClientScope? scope;
            SyncApiClient? client;
            lock (Gate)
            {
                if (!ReferenceEquals(_state, state)) return;

                if (_sessionCts is null) return;
                ct = _sessionCts.Token;
                scope = AcquirePendingClientLocked();
                client = scope?.Client;
            }
            if (client is null) return;
            try
            {
                var remote = await GetKeyWrapWithRetryAsync(client, ct).ConfigureAwait(false);
                if (!remote.Success || remote.Value is null) return;

                if (string.Equals(remote.Value.Json, pendingPrev, StringComparison.Ordinal))
                {
                    var put = await PutKeyWrapWithRetryAsync(client, pendingJson, remote.Value.Version, ct).ConfigureAwait(false);
                    if (!put.Success) return;
                    var landed = WriteKeyWrapLocal(state, pendingJson);
                    if (landed is RewrapOutcome.SessionTornDown or RewrapOutcome.StateWriteFailed) return;
                    HealSessionAfterPendingLanded();
                    SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyRewrap, 0, "pending publish: local+remote", true));
                    return;
                }

                if (!string.Equals(remote.Value.Json, pendingJson, StringComparison.Ordinal))
                {


                    var localOnly = WriteKeyWrapLocal(state, pendingJson);
                    if (localOnly is RewrapOutcome.SessionTornDown or RewrapOutcome.StateWriteFailed) return;


                    HealSessionAfterPendingLanded();
                    SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyRewrap, 0, "pending publish: local only (server record differs)", true));
                    NotifyKeyWrapLocalOnly();
                    return;
                }


                var healed = WriteKeyWrapLocal(state, pendingJson);
                if (healed is RewrapOutcome.SessionTornDown or RewrapOutcome.StateWriteFailed) return;
                HealSessionAfterPendingLanded();
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyRewrap, 0, "pending publish: local landed (server already updated)", true));
            }
            finally { ReleaseClient(scope); }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {


        }
        catch (Exception ex)
        {

            SyncAuditLog.WriteOrdered(Audit(_state, SyncAuditEvents.Error, 0, "pending keywrap publish threw: " + ex.Message, false));
        }
        finally { _pendingGate.Release(); }
    }





    private static async Task<SyncApiResult<RemoteKeyWrap>> GetKeyWrapWithRetryAsync(SyncApiClient client, CancellationToken ct = default)
    {
        var r = await client.GetKeyWrapAsync(ct).ConfigureAwait(false);
        for (var attempt = 1; attempt <= 2 && !r.Success && r.TransportFailure && !ct.IsCancellationRequested; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), ct).ConfigureAwait(false);
            r = await client.GetKeyWrapAsync(ct).ConfigureAwait(false);
        }
        return r;
    }


    private static async Task<SyncApiResult<long>> PutKeyWrapWithRetryAsync(SyncApiClient client, string keyWrapJson, long ifMatchVersion, CancellationToken ct = default)
    {
        var r = await client.PutKeyWrapAsync(keyWrapJson, ifMatchVersion, ct).ConfigureAwait(false);
        for (var attempt = 1; attempt <= 2 && !r.Success && r.TransportFailure && !ct.IsCancellationRequested; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), ct).ConfigureAwait(false);
            r = await client.PutKeyWrapAsync(keyWrapJson, ifMatchVersion, ct).ConfigureAwait(false);
        }
        return r;
    }






    private static void NotifyKeyWrapLocalOnly()
        => App.ShowToast(App.GetString("Sync_KeyRewrap_LocalOnly"), ToastTone.Error);


    public static void SetEnabled(bool enabled)
    {
        SyncState state;
        lock (Gate)
        {
            _state.Enabled = enabled;
            state = _state;
        }
        TrySaveState(state);
        if (enabled)
        {


            RefreshSessionSecrets();
            StartTimer();
        }
        else StopTimer();
    }


    public static void SetFrequency(int minutes)
    {
        SyncState state;
        lock (Gate)
        {
            _state.FrequencyMinutes = minutes;
            state = _state;
        }
        TrySaveState(state);
    }







    public static async Task<SyncRoundOutcome> SyncNowAsync(bool force = false)
    {



        SyncState snapshot;
        lock (Gate) snapshot = _state;
        if (!snapshot.Enabled)
            return new SyncRoundOutcome(SyncRoundStatus.Disabled, "sync is off");

        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return new SyncRoundOutcome(SyncRoundStatus.NoOp, "a round is already running", Busy: true);




        if (!IsReady)
        {
            Interlocked.Exchange(ref _busy, 0);



            return Publish(new SyncRoundOutcome(SyncRoundStatus.WaitUnlocked, "not ready"));
        }



        var startEpoch = Volatile.Read(ref _savedEpoch);
        SyncApiClient? client = null;
        ClientScope? clientScope = null;
        var roundCts = new CancellationTokenSource();
        lock (Gate) _roundCts = roundCts;
        var ct = roundCts.Token;
        try
        {
            SyncState state;
            string? spaceKey;
            string? token;
            lock (Gate)
            {
                state = _state;
                spaceKey = _spaceKey;
                token = _deviceToken;
                clientScope = AcquireClientLocked();
                client = clientScope?.Client;
            }





            if (client is null)
                return Publish(new SyncRoundOutcome(SyncRoundStatus.WaitUnlocked, "not ready"));





            bool pendingSessionCurrent;
            bool pendingEnabled;
            lock (Gate)
            {
                pendingSessionCurrent = ReferenceEquals(_state, state);
                pendingEnabled = state.Enabled;
            }
            if (pendingSessionCurrent && pendingEnabled && !string.IsNullOrEmpty(state.PendingKeyWrapJson))
                await TryPublishPendingAsync().ConfigureAwait(false);

            var store = App.Store;
            if (store is null)
                return Publish(new SyncRoundOutcome(SyncRoundStatus.WaitUnlocked, "no vault"));



            var remindersBefore = ReminderSnapshot(store);

            var outcome = force
                ? await SyncEngine.ForcePushAsync(store, state, spaceKey ?? "", client!, DateTime.UtcNow, ct).ConfigureAwait(false)

                : await SyncEngine.RunRoundWithTransportRetryAsync(store, state, spaceKey ?? "",
                    _ => Task.FromResult(client!), DateTime.UtcNow, ct).ConfigureAwait(false);












            RecordRound(state, outcome, force);
            if (outcome.Status != SyncRoundStatus.Disabled)
            {


                var save = TrySaveStateIfCurrent(state);
                if (save == StateSaveOutcome.WriteFailed)
                    SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.StateSaveFailed, outcome.RemoteVersion, "sync-state.json", ok: false));
                else if (save == StateSaveOutcome.SessionTornDown)
                {





                    bool pairingRemoved;
                    lock (Gate) pairingRemoved = _pairingRemoved;
                    if (pairingRemoved)
                        SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, outcome.RemoteVersion,
                            "sync-state.json not written - the pairing was removed during this round", ok: false));
                }
            }





            if (outcome.Status == SyncRoundStatus.AutoRebased) ClearRestorePendingConfirm();
            return Publish(outcome, remindersBefore);
        }
        finally
        {
            lock (Gate) { if (ReferenceEquals(_roundCts, roundCts)) _roundCts = null; }
            roundCts.Dispose();


            ReleaseClient(clientScope);
            Interlocked.Exchange(ref _busy, 0);




            if (IsEverySaveFrequency() && Volatile.Read(ref _savedEpoch) != startEpoch)
                _ = SafeSyncNowAsync();
        }
    }








    private static async Task SafeSyncNowAsync(bool force = false)
    {
        try { await SyncNowAsync(force).ConfigureAwait(false); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"同步轮次异常: {ex}");
            Publish(new SyncRoundOutcome(SyncRoundStatus.Error, ex.Message));
        }
    }


    public static Task<SyncRoundOutcome> SyncIfDueAsync(DateTime utcNow)
    {
        SyncState state;
        lock (Gate) state = _state;
        if (!state.Enabled || !IsReady) return Task.FromResult(new SyncRoundOutcome(SyncRoundStatus.Disabled));

        var minutes = state.FrequencyMinutes;
        if (minutes <= SyncState.FrequencyManual) return Task.FromResult(new SyncRoundOutcome(SyncRoundStatus.Disabled));


        if ((state.LastAttemptAt ?? state.LastSyncAt) is { } last && (utcNow - last) < TimeSpan.FromMinutes(minutes))
            return Task.FromResult(new SyncRoundOutcome(SyncRoundStatus.NoOp, "not due yet"));
        return SyncNowAsync();
    }






    public static async Task<SyncRoundOutcome> SyncAfterSaveAsync()
    {



        try
        {
            SyncState state;
            string? spaceKey, token;
            lock (Gate)
            {
                state = _state;
                spaceKey = _spaceKey;
                token = _deviceToken;
            }



            if (state.FrequencyMinutes != SyncState.FrequencyEverySave
                || !state.Enabled || spaceKey is null || token is null)
                return new SyncRoundOutcome(SyncRoundStatus.Disabled);

            return await SyncNowAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SyncAfterSave 失败（已吞，避免未观察任务异常）: {ex}");
            return new SyncRoundOutcome(SyncRoundStatus.Error, "sync-after-save failed");
        }
    }

    private static bool IsEverySaveFrequency()
    {
        lock (Gate) return _state.FrequencyMinutes == SyncState.FrequencyEverySave;
    }



    private static void AttachStoreSaved(NovaraStore store)
    {
        lock (Gate)
        {
            if (ReferenceEquals(_savedStore, store)) return;
            if (_savedStore is not null) _savedStore.Saved -= OnStoreSaved;
            _savedStore = store;
            store.Saved += OnStoreSaved;
        }
    }

    private static void DetachStoreSaved()
    {
        lock (Gate)
        {
            if (_savedStore is null) return;
            _savedStore.Saved -= OnStoreSaved;
            _savedStore = null;
        }
    }






    private static void OnStoreSaved()
    {
        Interlocked.Increment(ref _savedEpoch);
        _ = SyncAfterSaveAsync();
    }




    public static string? SpaceKeyBase64 { get { lock (Gate) return _spaceKey; } }






    public static string? RevealSpaceKey(string lockPassword)
    {
        if (string.IsNullOrEmpty(lockPassword)) return null;

        SyncState state;
        lock (Gate) state = _state;
        if (string.IsNullOrEmpty(state.KeyWrapJson)) return null;

        try { return SyncKeyWrap.Unwrap(SyncJson.DeserializeKeyWrap(state.KeyWrapJson), lockPassword); }
        catch (InvalidDataException) { return null; }
        catch (ArgumentException) { return null; }
    }




    public sealed record SpaceKeyBackupOutcome(bool Ok, string Message, string SpaceKeyBase64 = "")
    {
        public static SpaceKeyBackupOutcome Success(string spaceKeyBase64 = "") => new(true, "", spaceKeyBase64);

        public static SpaceKeyBackupOutcome Fail(string i18nKey) => new(false, i18nKey);
    }










    public static SpaceKeyBackupOutcome ExportSpaceKeyFile(string path)
    {
        SyncState state;
        lock (Gate)
        {



            if (_keyWrapStale) return SpaceKeyBackupOutcome.Fail("Sync_Status_KeyWrapStale");
            state = _state;
        }
        if (string.IsNullOrEmpty(state.KeyWrapJson)) return SpaceKeyBackupOutcome.Fail("Sync_KeyBackup_NotPaired");




        var temp = path + ".tmp";
        try
        {
            System.IO.File.WriteAllText(temp, state.KeyWrapJson);
            System.IO.File.Move(temp, path, overwrite: true);
        }
        catch (IOException) { return SpaceKeyBackupOutcome.Fail("Sync_KeyBackup_WriteFailed"); }
        catch (UnauthorizedAccessException) { return SpaceKeyBackupOutcome.Fail("Sync_KeyBackup_WriteFailed"); }
        finally
        {
            try { if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp); } catch {  }
        }

        SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyExport));
        return SpaceKeyBackupOutcome.Success();
    }










    public static SpaceKeyBackupOutcome ImportSpaceKeyFile(string path, string password)
    {
        SyncState state;
        lock (Gate) state = _state;

        string json;
        try { json = System.IO.File.ReadAllText(path); }
        catch (IOException) { return SpaceKeyBackupOutcome.Fail("Sync_KeyBackup_ReadFailed"); }
        catch (UnauthorizedAccessException) { return SpaceKeyBackupOutcome.Fail("Sync_KeyBackup_ReadFailed"); }

        string spaceKey;
        try { spaceKey = SyncKeyWrap.Unwrap(SyncJson.DeserializeKeyWrap(json), password); }
        catch (InvalidDataException) { return SpaceKeyBackupOutcome.Fail("Sync_KeyBackup_OpenFailed"); }
        catch (ArgumentException) { return SpaceKeyBackupOutcome.Fail("Sync_KeyBackup_OpenFailed"); }

        SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyImport));
        return SpaceKeyBackupOutcome.Success(spaceKey);
    }




    public sealed record ReadTokenOutcome(bool Ok, bool Unreachable, string Token, string Message)
    {
        public static ReadTokenOutcome Success(string token) => new(true, false, token, "");

        public static ReadTokenOutcome Local(string i18nKey) => new(false, false, "", i18nKey);

        public static ReadTokenOutcome Failure(bool unreachable, string message) => new(false, unreachable, "", message);
    }






    public static async Task<ReadTokenOutcome> IssueReadTokenAsync(CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        SyncState state;
        lock (Gate)
        {
            state = _state;
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return ReadTokenOutcome.Local("Sync_ReadAccess_NeedsUnlocked");
        try
        {
            var result = await client.IssueReadTokenAsync(ct).ConfigureAwait(false);
            if (!result.Success) return ReadTokenOutcome.Failure(result.TransportFailure, result.Message);

            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.ReadTokenCreate));
            return ReadTokenOutcome.Success(result.Value!);
        }
        finally { ReleaseClient(scope); }
    }


    public static async Task<(bool Ok, string Message)> RevokeReadTokenAsync(CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        SyncState state;
        lock (Gate)
        {
            state = _state;
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return (false, "Sync_ReadAccess_NeedsUnlocked");
        try
        {
            var result = await client.RevokeReadTokenAsync(ct).ConfigureAwait(false);
            if (!result.Success) return (false, result.Message);

            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.ReadTokenRevoke));
            return (true, "");
        }
        finally { ReleaseClient(scope); }
    }





    public static async Task<(bool Ok, bool HasToken, string Message)> QueryReadTokenStateAsync(CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        lock (Gate)
        {
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return (false, false, "Sync_ReadAccess_NeedsUnlocked");
        try
        {
            var info = await client.GetInfoAsync(ct).ConfigureAwait(false);
            return info.Success ? (true, info.Value!.HasReadToken, "") : (false, false, info.Message);
        }
        finally { ReleaseClient(scope); }
    }







    public static async Task<ReadTokenOutcome> IssueEditorDeviceAsync(CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        SyncState state;
        lock (Gate)
        {
            state = _state;
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return ReadTokenOutcome.Local("Sync_EditAccess_NeedsUnlocked");
        try
        {
            var result = await client.IssueEditorDeviceAsync(ct).ConfigureAwait(false);
            if (!result.Success) return ReadTokenOutcome.Failure(result.TransportFailure, result.Message);

            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.EditorDeviceCreate));
            return ReadTokenOutcome.Success(result.Value!.DeviceToken);
        }
        finally { ReleaseClient(scope); }
    }


    public static async Task<(bool Ok, string Message)> RevokeEditorDeviceAsync(CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        SyncState state;
        lock (Gate)
        {
            state = _state;
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return (false, "Sync_EditAccess_NeedsUnlocked");
        try
        {
            var result = await client.RevokeEditorDeviceAsync(ct).ConfigureAwait(false);
            if (!result.Success) return (false, result.Message);

            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.EditorDeviceRevoke));
            return (true, "");
        }
        finally { ReleaseClient(scope); }
    }


    public static async Task<(bool Ok, bool HasDevice, string Message)> QueryEditorDeviceStateAsync(CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        lock (Gate)
        {
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return (false, false, "Sync_EditAccess_NeedsUnlocked");
        try
        {
            var info = await client.GetInfoAsync(ct).ConfigureAwait(false);
            return info.Success ? (true, info.Value!.HasEditorDevice, "") : (false, false, info.Message);
        }
        finally { ReleaseClient(scope); }
    }




    public sealed record DeviceListOutcome(bool Ok, bool Unreachable, string Message, List<DeviceInfo>? Devices)
    {
        public static DeviceListOutcome Success(List<DeviceInfo> devices) => new(true, false, "", devices);

        public static DeviceListOutcome Local(string i18nKey) => new(false, false, i18nKey, null);

        public static DeviceListOutcome Failure(bool unreachable, string message) => new(false, unreachable, message, null);
    }


    public static string CurrentDeviceId { get { lock (Gate) return _state.DeviceId ?? ""; } }


    public static async Task<DeviceListOutcome> ListDevicesAsync(CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        lock (Gate)
        {
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return DeviceListOutcome.Local("Sync_DeviceCenter_NeedsUnlocked");
        try
        {
            var result = await client.ListDevicesAsync(ct).ConfigureAwait(false);
            if (!result.Success) return DeviceListOutcome.Failure(result.TransportFailure, result.Message);

            var current = _state.DeviceId ?? "";
            var devices = result.Value!
                .OrderByDescending(d => d.LastSeenAt.HasValue)
                .ThenByDescending(d => d.LastSeenAt)
                .ThenBy(d => d.DeviceId == current ? 0 : 1)
                .ToList();
            foreach (var device in devices) device.Current = device.DeviceId == current;
            return DeviceListOutcome.Success(devices);
        }
        finally { ReleaseClient(scope); }
    }


    public static async Task<(bool Ok, string Message)> RevokeDeviceAsync(string deviceId, CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        SyncState state;
        lock (Gate)
        {
            if (deviceId == _state.DeviceId)
                return (false, "Sync_DeviceCenter_CannotRevokeSelf");
            state = _state;
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return (false, "Sync_DeviceCenter_NeedsUnlocked");
        try
        {
            var result = await client.RevokeDeviceAsync(deviceId, ct).ConfigureAwait(false);
            if (!result.Success) return (false, result.Message);

            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.DeviceRevoke, 0, deviceId));
            return (true, "");
        }
        finally { ReleaseClient(scope); }
    }


    public static async Task<(bool Ok, string Message)> ResetTokenAsync(string deviceId, CancellationToken ct = default)
    {
        SyncApiClient? client;
        ClientScope? scope;
        SyncState state;
        lock (Gate)
        {
            state = _state;
            scope = AcquireClientLocked();
            client = scope?.Client;
        }
        if (client is null) return (false, "Sync_DeviceCenter_NeedsUnlocked");
        try
        {
            var result = await client.ResetTokenAsync(deviceId, ct).ConfigureAwait(false);
            if (!result.Success) return (false, result.Message);

            SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.DeviceReset, 0, deviceId));
            return (true, "");
        }
        finally { ReleaseClient(scope); }
    }






    public static ReadOnlyLink? BuildReadOnlyLink()
    {
        SyncState state;
        lock (Gate) state = _state;
        return ReadOnlyLink.Build(state.ServerUrl, state.SpaceId);
    }





    public static async Task<SyncConflictInspection> InspectConflictAsync(CancellationToken ct = default)
    {
        SyncApiClient? client;
        SyncState state;
        string? spaceKey;
        ClientScope? scope;
        lock (Gate)
        {
            state = _state;
            spaceKey = _spaceKey;
            scope = AcquireClientLocked();
            client = scope?.Client;
        }

        var store = App.Store;
        if (store is null || client is null) { ReleaseClient(scope); return SyncConflictInspection.Fail("no vault"); }
        try
        {
            return await SyncConflictResolver.InspectAsync(store, state, spaceKey ?? "", client, ct).ConfigureAwait(false);
        }
        finally { ReleaseClient(scope); }
    }




















    public static bool MarkRestorePendingConfirm()
    {
        try
        {




            SyncState? sessionState;
            lock (Gate)
                sessionState = string.IsNullOrEmpty(_state.SpaceId) ? null : _state;

            if (sessionState is not null)
            {
                bool was;
                bool saved;
                bool current;
                lock (Gate)
                {
                    current = ReferenceEquals(_state, sessionState);
                    was = sessionState.RestorePendingConfirm;
                    if (current && !was)
                    {
                        sessionState.RestorePendingConfirm = true;
                        saved = TrySaveState(sessionState);
                    }
                    else
                    {
                        saved = was;
                    }
                }
                if (current)
                {
                    if (saved) return true;
                    lock (Gate)
                    {
                        if (ReferenceEquals(_state, sessionState) && !was)
                            sessionState.RestorePendingConfirm = false;
                    }
                    SyncAuditLog.WriteOrdered(Audit(sessionState, SyncAuditEvents.StateSaveFailed, 0, "restore pending confirm", ok: false));
                    return false;
                }


            }


            var state = StateFile.Load();
            if (string.IsNullOrEmpty(state.SpaceId)) return true;
            if (state.RestorePendingConfirm) return true;
            state.RestorePendingConfirm = true;



            if (!TrySaveState(state))
            {
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.StateSaveFailed, 0, "restore pending confirm", ok: false));
                return false;
            }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }





    public static void MarkRestorePendingConfirmOrWarn(string context)
    {
        if (MarkRestorePendingConfirm()) return;
        CrashLogger.LogNote("SyncService.RestoreGate",
            context + ": sync-state.json write failed - the restore gate will NOT survive the restart; do not let sync run until the direction is confirmed");
        App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
    }




    public static void ClearRestorePendingConfirm()
    {
        try
        {
            var state = StateFile.Load();
            if (!state.RestorePendingConfirm) return;
            state.RestorePendingConfirm = false;
            if (!TrySaveState(state))
            {
                SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.StateSaveFailed, 0, "clear restore pending confirm", ok: false));
                return;
            }
            lock (Gate) _state.RestorePendingConfirm = false;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }



    public static async Task<SyncRoundOutcome> ResolveKeepLocalAsync()
    {


        if (!State.Enabled) return new SyncRoundOutcome(SyncRoundStatus.Disabled, "sync is switched off");
        var outcome = await SyncNowAsync(force: true).ConfigureAwait(false);

        if (outcome.Status == SyncRoundStatus.Push) ClearRestorePendingConfirm();
        return outcome;
    }






    public static async Task<SyncRoundOutcome> ResolveTakeRemoteAsync(CancellationToken ct = default)
    {

        if (!State.Enabled) return new SyncRoundOutcome(SyncRoundStatus.Disabled, "sync is switched off");
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return new SyncRoundOutcome(SyncRoundStatus.NoOp, "a round is already running", Busy: true);

        Dictionary<Guid, DateTime>? remindersBefore = null;
        SyncApiClient? client = null;
        ClientScope? scope = null;
        var roundCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock (Gate) _roundCts = roundCts;
        try
        {
            SyncState state;
            string? spaceKey;
            string? token;
            lock (Gate)
            {
                state = _state;
                spaceKey = _spaceKey;
                token = _deviceToken;
                scope = AcquireClientLocked();
                client = scope?.Client;
            }

            var store = App.Store;
            if (store is null) return Publish(new SyncRoundOutcome(SyncRoundStatus.WaitUnlocked, "no vault"));
            if (client is null) return Publish(new SyncRoundOutcome(SyncRoundStatus.WaitUnlocked, "not ready"));


            remindersBefore = ReminderSnapshot(store);

            var outcome = await SyncEngine.PullAsync(store, state, spaceKey ?? "", client!, DateTime.UtcNow, roundCts.Token)
                .ConfigureAwait(false);


            if (outcome.Changed || outcome.NeedsDecision)
            {

                var save = TrySaveStateIfCurrent(state);
                if (save == StateSaveOutcome.WriteFailed)
                    SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.StateSaveFailed, 0, "sync-state.json", ok: false));
                else if (save == StateSaveOutcome.SessionTornDown)
                {


                    bool pairingRemoved;
                    lock (Gate) pairingRemoved = _pairingRemoved;
                    if (pairingRemoved)
                        SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Error, 0,
                            "sync-state.json not written - the pairing was removed during this round", ok: false));
                }
            }



            if (outcome.Status == SyncRoundStatus.Pull) ClearRestorePendingConfirm();






            SyncAuditLog.WriteOrdered(outcome.Status switch
            {
                SyncRoundStatus.Pull => Audit(state, SyncAuditEvents.TakeRemote, outcome.RemoteVersion),
                SyncRoundStatus.RollbackRejected => Audit(state, SyncAuditEvents.Rollback, outcome.RemoteVersion, outcome.Message, ok: false),
                _ => Audit(state, SyncAuditEvents.Error, outcome.RemoteVersion, outcome.Message, ok: false),
            });
            return Publish(outcome, remindersBefore);
        }
        catch (OperationCanceledException)
        {
            return Publish(new SyncRoundOutcome(SyncRoundStatus.TransportFailure, "cancelled"), remindersBefore);
        }
        catch (Exception ex)
        {


            CrashLogger.LogNote("SyncTakeRemote", ex.Message);
            return Publish(new SyncRoundOutcome(SyncRoundStatus.Error, ex.Message), remindersBefore);
        }
        finally
        {
            lock (Gate) { if (ReferenceEquals(_roundCts, roundCts)) _roundCts = null; }
            roundCts.Dispose();
            ReleaseClient(scope);
            Interlocked.Exchange(ref _busy, 0);
        }
    }


    public static SyncExportOutcome ExportLocalVersion(string path)
    {
        var store = App.Store;
        if (store is null) return SyncExportOutcome.Fail("no vault");
        return SyncConflictResolver.ExportLocalVersion(path, store, SpaceKeyBase64 ?? "");
    }







    private static SyncAuditEvent Audit(SyncState state, string ev, long ver = 0, string detail = "", bool ok = true)
        => new()
        {
            Ev = ev,


            Ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Server = state.ServerUrl,
            Space = state.SpaceId,
            Device = state.DeviceName,
            Ver = ver,
            Detail = detail,
            Ok = ok,
        };










    private static void RecordRound(SyncState state, SyncRoundOutcome outcome, bool forced)
    {


        state.LastAttemptAt = DateTime.UtcNow;
        var ev = outcome.Status switch
        {
            SyncRoundStatus.Push => forced ? SyncAuditEvents.KeepLocal : SyncAuditEvents.Push,
            SyncRoundStatus.Pull => SyncAuditEvents.Pull,
            SyncRoundStatus.AutoRebased => SyncAuditEvents.AutoRebase,
            SyncRoundStatus.Conflict => SyncAuditEvents.Conflict,
            SyncRoundStatus.RollbackRejected => SyncAuditEvents.Rollback,
            SyncRoundStatus.Error => SyncAuditEvents.Error,
            _ => null,
        };
        if (ev is null) return;




        if (outcome.Status is SyncRoundStatus.Conflict or SyncRoundStatus.RollbackRejected)
        {
            var now = DateTime.UtcNow;
            if (outcome.Status == _lastRepeatableAuditStatus && now - _lastRepeatableAuditAt < TimeSpan.FromMinutes(30)) return;
            _lastRepeatableAuditStatus = outcome.Status;
            _lastRepeatableAuditAt = now;
        }



        var detail = outcome.Status == SyncRoundStatus.Conflict ? $"local={outcome.LocalVersion}" : outcome.Message;
        var ok = outcome.Status is SyncRoundStatus.Push or SyncRoundStatus.Pull or SyncRoundStatus.AutoRebased;

        SyncAuditLog.WriteOrdered(Audit(state, ev, outcome.RemoteVersion, detail, ok));
    }


    public static void RecordExport(bool remote, long version)
    {
        SyncState state;
        lock (Gate) state = _state;
        SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.Export, version, remote ? "remote" : "local"));
    }


    public static void RecordKeyViewed()
    {
        SyncState state;
        lock (Gate) state = _state;
        SyncAuditLog.WriteOrdered(Audit(state, SyncAuditEvents.KeyView));
    }

    private static SyncApiClient BuildClient(SyncState state, string? token)
        => new(state.ServerUrl, string.IsNullOrEmpty(state.SpaceId) ? "unpaired" : state.SpaceId,
            state.DeviceId, token);





    private enum StateSaveOutcome
    {

        Saved,


        SessionTornDown,


        WriteFailed,
    }






    private static StateSaveOutcome TrySaveStateIfCurrent(SyncState state)
    {
        lock (Gate)
        {
            if (!ReferenceEquals(_state, state)) return StateSaveOutcome.SessionTornDown;
            return TrySaveState(state) ? StateSaveOutcome.Saved : StateSaveOutcome.WriteFailed;
        }
    }


    private static bool TrySaveState(SyncState state)
    {
        try { StateFile.Save(state); return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static SyncRoundOutcome Publish(SyncRoundOutcome outcome, Dictionary<Guid, DateTime>? remindersBefore = null)
    {




        AfterRoundApplied(outcome, remindersBefore);
        try { RoundCompleted?.Invoke(outcome); } catch {  }
        return outcome;
    }





    private static Dictionary<Guid, DateTime>? ReminderSnapshot(NovaraStore store)
        => ReminderScheduler.Snapshot(store.Database);








    private static void ResyncReminders(Dictionary<Guid, DateTime> before)
        => ReminderScheduler.Reconcile(before, ReminderScheduler.Snapshot(App.Store?.Database));













    private static void AfterRoundApplied(SyncRoundOutcome outcome, Dictionary<Guid, DateTime>? remindersBefore = null)
    {
        if (outcome.Status == SyncRoundStatus.Pull)
        {
            _pulledDiarySanitizePending = true;
            SanitizePulledDiaryHtml();
            if (remindersBefore is not null) ResyncReminders(remindersBefore);




            if (App.Store is { } pulledStore)
            {
                PaperTheme.SyncHintWith(pulledStore.Database.AppSettings.Theme);



                App.SaveLanguageHint(pulledStore.Database.AppSettings.AppLanguage ?? "");
            }
        }
        else if (_pulledDiarySanitizePending)
        {

            SanitizePulledDiaryHtml();
        }


        if (SyncViewRefresh.Required(outcome.Status))
        {







            var queued = App.UiQueue?.TryEnqueue(() =>
            {



                var theme = Services.StickySync.ResolveTheme();
                var language = App.CurrentLanguage;
                _ = System.Threading.Tasks.Task.Run(() =>
                {
                    if (!Services.StickySync.ReconcileDesktopCards(theme, language))
                        Services.CrashLogger.LogNote("SyncPull", "desktop card reconcile failed - retried on the next pull");
                    App.UiQueue?.TryEnqueue(() => App.MainWindow?.RefreshAfterSyncPull());
                });
            }) == true;
            if (!queued)
                Services.CrashLogger.LogNote("SyncPull", "UI queue unavailable - desktop card reconcile deferred to the next pull");
        }
    }


    private static volatile bool _pulledDiarySanitizePending;

    private static void SanitizePulledDiaryHtml()
    {




        var store = App.Store;
        var db = store?.Database;
        if (store is null || db is null) { _pulledDiarySanitizePending = true; return; }
        var queue = App.UiQueue;
        if (queue != null && !queue.HasThreadAccess)
        {
            _pulledDiarySanitizePending = true;
            if (queue.TryEnqueue(() => SanitizePulledDiaryHtmlCore(store, db)) != true)
                CrashLogger.LogNote("SyncPull", "HTML sanitize was not queued - retry on the next round");
            return;
        }
        SanitizePulledDiaryHtmlCore(store, db);
    }

    private static void SanitizePulledDiaryHtmlCore(NovaraStore store, NovaraDatabase db)
    {

        if (!ReferenceEquals(App.Store, store) || !store.IsLoaded || !ReferenceEquals(store.Database, db))
        {
            _pulledDiarySanitizePending = true;
            return;
        }
        var changed = false;
        foreach (var diary in db.DiaryItems)
        {
            if (diary.IsDeleted || string.Equals(diary.Format, "markdown", StringComparison.Ordinal)) continue;
            var clean = HtmlSanitizer.Sanitize(diary.Content ?? "");
            if (!string.Equals(clean, diary.Content, StringComparison.Ordinal)) { diary.Content = clean; changed = true; }
        }
        _pulledDiarySanitizePending = false;
        if (changed)
        {


            _ = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    if (ReferenceEquals(App.Store, store) && store.IsLoaded && ReferenceEquals(store.Database, db))
                        store.SaveSync();
                }
                catch {  }
            });
        }
    }

    private static void StartTimer()
    {
        lock (Gate)
        {
            _timer ??= new Timer(_ => _ = OnTickAsync(), null, Tick, Tick);
        }
    }

    private static void StopTimer()
    {
        Timer? timer;
        lock (Gate)
        {
            timer = _timer;
            _timer = null;
        }
        timer?.Dispose();
    }

    private static async Task OnTickAsync()
    {
        try
        {
            var outcome = await SyncIfDueAsync(DateTime.UtcNow).ConfigureAwait(false);



            if ((outcome.Changed || outcome.NeedsDecision) && ShouldNotify(outcome.Status))
                App.UiQueue?.TryEnqueue(() =>
                {
                    var (message, tone) = ToastFor(outcome);
                    App.MainWindow?.ShowToast(message, tone);
                });

        }
        catch {  }
    }

    private static SyncRoundStatus _lastNotifiedStatus;
    private static DateTime _lastNotifiedAt;
    private static SyncRoundStatus _lastRepeatableAuditStatus;
    private static DateTime _lastRepeatableAuditAt;

    private static bool ShouldNotify(SyncRoundStatus status)
    {
        var now = DateTime.UtcNow;
        if (status == _lastNotifiedStatus && now - _lastNotifiedAt < TimeSpan.FromMinutes(30)) return false;
        _lastNotifiedStatus = status;
        _lastNotifiedAt = now;
        return true;
    }


    private static (string Message, ToastTone Tone) ToastFor(SyncRoundOutcome outcome) => outcome.Status switch
    {
        SyncRoundStatus.Push => (App.GetString("Sync_Toast_Pushed"), ToastTone.Success),
        SyncRoundStatus.Pull => (App.GetString("Sync_Toast_Pulled"), ToastTone.Success),
        SyncRoundStatus.Conflict => (App.GetString("Sync_Toast_Conflict"), ToastTone.Error),
        SyncRoundStatus.RollbackRejected => (App.GetString("Sync_Toast_Rollback"), ToastTone.Error),
        _ => (App.GetString("Sync_Toast_Done"), ToastTone.Success),
    };
}
