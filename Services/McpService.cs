using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Novara.Models;

namespace Novara.Services;

public static class McpService
{



    public static string PipeName => Novara.Ipc.McpIpcName.Current;


    public static Func<string, bool>? AuthorizeClient;

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private static readonly object _gate = new();
    private static bool _started;
    private const int MaxConcurrentConnections = 32;
    private static readonly SemaphoreSlim ConnectionSlots = new(MaxConcurrentConnections, MaxConcurrentConnections);

    public static void Start()
    {
        lock (_gate)
        {
            if (_started) return;
            _started = true;
        }


        var cts = new CancellationTokenSource();
        new Thread(() => ServerLoop(cts.Token)) { IsBackground = true, Name = "McpServer" }.Start();
    }

    private static void ServerLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            bool slotHeld = false;
            try
            {
                ConnectionSlots.Wait(ct);
                slotHeld = true;
                pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut,
                    MaxConcurrentConnections, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                try { pipe.WaitForConnectionAsync(ct).GetAwaiter().GetResult(); }
                catch (OperationCanceledException) { break; }


                catch { Thread.Sleep(500); continue; }



                var conn = pipe;
                _ = System.Threading.Tasks.Task.Run(() =>
                {
                    try { HandleConnection(conn, ct); }
                    catch { }
                    finally
                    {
                        try { conn.Dispose(); } catch { }
                        ConnectionSlots.Release();
                    }
                }, CancellationToken.None);


                pipe = null;
                slotHeld = false;
            }
            catch (OperationCanceledException) { break; }
            catch { Thread.Sleep(500); }
            finally
            {
                try { pipe?.Dispose(); }
                finally { if (slotHeld) ConnectionSlots.Release(); }
            }
        }
    }

    private static void HandleConnection(NamedPipeServerStream pipe, CancellationToken ct)
    {
        try
        {
            using var reader = new StreamReader(pipe, Encoding.UTF8, false, 4096, leaveOpen: true);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true)
            { AutoFlush = true, NewLine = "\n" };


            var lineReader = new CappedLineReader(reader);

            var helloLine = ReadLineWithTimeout(lineReader, TimeSpan.FromSeconds(10), HandshakeMaxLineChars, out var helloTooLong);
            if (helloTooLong)
            {
                try { writer.WriteLine(JsonSerializer.Serialize(new HelloResp { Ok = false, Error = App.GetString("Mcp_Audit_HandshakeTooLong") }, JsonOpts)); } catch { }
                return;
            }
            if (helloLine == null) return;




            HelloMsg? hello;
            try
            {
                hello = JsonSerializer.Deserialize<HelloMsg>(helloLine, JsonOpts);
            }
            catch (System.Text.Json.JsonException)
            {
                try
                {
                    writer.WriteLine(JsonSerializer.Serialize(new HelloResp
                    {
                        Ok = false,
                        Error = App.GetString("Mcp_Audit_HandshakeNotJson"),
                    }, JsonOpts));
                }
                catch { }
                return;
            }



            var identity = McpClientIdentity.ResolveAgent(pipe);
            var helloResp = Authorize(hello, identity, out var canonicalPath);
            writer.WriteLine(JsonSerializer.Serialize(helloResp, JsonOpts));
            if (!helloResp.Ok) return;




            var clientPath = canonicalPath;



            var handshakeToken = hello?.Token ?? "";

            while (!ct.IsCancellationRequested)
            {
                var line = ReadLineWithTimeout(lineReader, TimeSpan.FromSeconds(60), RequestMaxLineChars, out var lineTooLong);
                if (lineTooLong)
                {

                    try
                    {
                        writer.WriteLine(JsonSerializer.Serialize(new RespMsg
                        {
                            Id = 0, Ok = false,
                            Error = new RespError { Message = "请求过长" }
                        }, JsonOpts));
                    }
                    catch { }
                    break;
                }
                if (line == null) break;

                try
                {
                    var req = JsonSerializer.Deserialize<ReqMsg>(line, JsonOpts);
                    if (req == null) { System.Diagnostics.Debug.WriteLine("null/blank line from a pipe client (no reply, not audited - a direct-connect client could flood the user-visible list)"); continue; }
                    var resp = Execute(req, clientPath, handshakeToken);
                    writer.WriteLine(JsonSerializer.Serialize(resp, JsonOpts));
                }
                catch (System.Text.Json.JsonException)
                {


                    try
                    {
                        writer.WriteLine(JsonSerializer.Serialize(new RespMsg
                        {
                            Id = 0, Ok = false,
                            Error = new RespError { Message = "请求不是合法 JSON" }
                        }, JsonOpts));
                    }
                    catch { }
                }
                catch (IOException) { throw; }
                catch { continue; }
            }
        }
        catch { }
    }



    private const int HandshakeMaxLineChars = 8 * 1024;
    private const int RequestMaxLineChars = 4 * 1024 * 1024;

    private static string? ReadLineWithTimeout(CappedLineReader reader, TimeSpan timeout, int maxChars, out bool tooLong)
    {
        tooLong = false;
        using var cts = new CancellationTokenSource(timeout);
        try { return reader.ReadLineAsync(maxChars, cts.Token).GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { return null; }
        catch (System.IO.InvalidDataException) { tooLong = true; return null; }
    }



    private sealed class CappedLineReader
    {
        private readonly StreamReader _reader;
        private readonly char[] _buffer = new char[4096];
        private int _pos;
        private int _len;

        internal CappedLineReader(StreamReader reader) => _reader = reader;

        internal async Task<string?> ReadLineAsync(int maxChars, CancellationToken ct)
        {
            var line = new StringBuilder();
            while (true)
            {
                if (_pos >= _len)
                {
                    _len = await _reader.ReadAsync(_buffer.AsMemory(0, _buffer.Length), ct).ConfigureAwait(false);
                    _pos = 0;
                    if (_len == 0) return line.Length == 0 ? null : line.ToString();
                }
                var start = _pos;
                while (_pos < _len && _buffer[_pos] != '\n') _pos++;
                var count = _pos - start;
                if (line.Length + count > maxChars) throw new System.IO.InvalidDataException("line exceeds the allowed length");
                line.Append(_buffer, start, count);
                if (_pos < _len && _buffer[_pos] == '\n')
                {
                    _pos++;
                    if (line.Length > 0 && line[^1] == '\r') line.Length--;
                    return line.ToString();
                }
            }
        }
    }

    private static HelloResp Authorize(HelloMsg? hello, McpClientIdentity.AgentIdentity identity, out string canonicalPath)
    {

        var reported = (hello?.ClientPath ?? "").Trim();
        var clientPath = identity.ImagePath.Trim();




        canonicalPath = clientPath;
        if (hello == null)
        {
            Audit("auth_denied", reported, ok: false, reason: App.GetString("Mcp_Audit_HandshakeInvalid"));
            return new HelloResp { Ok = false, Error = App.GetString("Mcp_Audit_HandshakeInvalid") };
        }





        if (clientPath.Length == 0)
        {


        var why = identity.FailureReason.Length > 0 ? identity.FailureReason : "Mcp_Iden_Unknown";
            Audit("auth_denied", reported, ok: false, reason: App.GetString(why));
            return new HelloResp
            {
                Ok = false,


                Error = string.Format(App.GetString("Mcp_Iden_AgentAdvice"), App.GetString(why)),
            };
        }
        var identityMismatch = reported.Length > 0 && !string.Equals(reported, clientPath, StringComparison.OrdinalIgnoreCase);
        var store = App.Store;
        if (store == null || !store.IsLoaded)
        {
            Audit("auth_denied", clientPath, ok: false, reason: App.GetString("Mcp_Audit_DbLocked"));
            return new HelloResp { Ok = false, Error = App.GetString("Mcp_Audit_DbLocked") };
        }




        var db = store.Database;
        if (db == null)
        {
            Audit("auth_denied", clientPath, ok: false, reason: App.GetString("Mcp_Audit_DbLocked"));
            return new HelloResp { Ok = false, Error = App.GetString("Mcp_Audit_DbLocked") };
        }

        var settings = db.AppSettings;
        if (!settings.McpEnabled)
        {
            Audit("auth_denied", clientPath, ok: false, reason: App.GetString("Mcp_Audit_Disabled"));
            return new HelloResp { Ok = false, Error = App.GetString("Mcp_Audit_Disabled") };
        }
        if (string.IsNullOrEmpty(settings.McpToken) || !FixedTimeEquals(hello.Token, settings.McpToken))
        {
            Audit("auth_denied", clientPath, ok: false, reason: App.GetString("Mcp_Audit_TokenInvalid"));
            return new HelloResp { Ok = false, Error = App.GetString("Mcp_Audit_TokenInvalid") };
        }







        bool known;
        lock (WhitelistGate)
        {
            known = clientPath.Length > 0 && db.AppSettings.McpAllowedProcesses.Contains(clientPath);



            if (!known && clientPath.Length > 0)
            {
                var existing = db.AppSettings.McpAllowedProcesses
                    .FirstOrDefault(p => string.Equals(p, clientPath, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrEmpty(existing)) { clientPath = existing; known = true; }
            }
        }

        canonicalPath = clientPath;
        if (identityMismatch)
            System.Diagnostics.Debug.WriteLine($"MCP 客户端自报身份与系统解析不一致：reported={reported} resolved={clientPath}");
        if (!known)
        {
            bool allowed = AuthorizeClient?.Invoke(clientPath) ?? false;




            var storeNow = App.Store;
            if (storeNow is null || !storeNow.IsLoaded
                || !ReferenceEquals(storeNow, store) || !ReferenceEquals(storeNow.Database, db))
            {
                Audit("auth_denied", clientPath, ok: false, reason: App.GetString("Mcp_Audit_AuthStateChanged"));
                return new HelloResp { Ok = false, Error = App.GetString("Mcp_Audit_AuthStateChanged") };
            }
            if (!allowed)
            {
                Audit("auth_denied", clientPath, ok: false, reason: App.GetString("Mcp_Audit_NotAuthorized"));
                return new HelloResp { Ok = false, Error = App.GetString("Mcp_Audit_NotAuthorized") };
            }
            bool addedNow = false;
            lock (WhitelistGate)
            {
                if (clientPath.Length > 0 && !db.AppSettings.McpAllowedProcesses.Contains(clientPath))
                {
                    db.AppSettings.McpAllowedProcesses.Add(clientPath);
                    addedNow = true;
                }


                if (clientPath.Length > 0)
                    McpPermissions.EnsureDefaultRecord(db.AppSettings, clientPath);
            }
            _ = store.SaveAsync();


            if (addedNow) Audit("auth_new", clientPath, reason: identityMismatch ? string.Format(App.GetString("Mcp_Audit_IdentityMismatch"), reported) : "");
        }
        else
        {

            Audit("auth_ok", clientPath, reason: identityMismatch ? string.Format(App.GetString("Mcp_Audit_IdentityMismatch"), reported) : "");
        }
        return new HelloResp { Ok = true };
    }


    private static readonly object WhitelistGate = new();




    private static readonly object AuthDeniedThrottleGate = new();


    private static readonly Dictionary<string, (DateTimeOffset Last, int Suppressed)> _authDeniedWindows =
        new(StringComparer.Ordinal);
    private static readonly TimeSpan AuthDeniedThrottleWindow = TimeSpan.FromMinutes(1);



    public static void SeedDefaultPermission(string path)
    {
        lock (WhitelistGate)
        {


            var db = App.Store?.Database;
            if (db != null) McpPermissions.EnsureDefaultRecord(db.AppSettings, path);
        }
    }







    public static void SaveClientPermissions(string path, McpPerm bits)
    {
        lock (WhitelistGate)
        {
            var db = App.Store?.Database;
            if (db == null) return;
            var settings = db.AppSettings;


            var rec = settings.McpClientPermissions.FirstOrDefault(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));
            bits = McpPermissions.ApplyDeleteGate(bits, (McpPerm)(rec?.Permissions ?? 0L), !settings.McpDeleteEnabled);
            if (rec != null) rec.Permissions = (long)bits;
            else settings.McpClientPermissions.Add(new Novara.Models.McpClientPermRecord { Path = path, Permissions = (long)bits });
        }
    }





    public static void RevokeAllDeleteBits()
    {
        lock (WhitelistGate)
        {
            var db = App.Store?.Database;
            if (db == null) return;
            var settings = db.AppSettings;
            var keep = ~(long)McpPermissions.AllDelete;
            foreach (var record in settings.McpClientPermissions)
                record.Permissions &= keep;
        }
    }


    public static McpPerm ReadClientPermissions(string path)
    {
        lock (WhitelistGate)
        {
            var db = App.Store?.Database;
            var settings = db?.AppSettings;
            return (McpPerm)(settings?.McpClientPermissions
                .FirstOrDefault(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase))?.Permissions ?? 0L);
        }
    }



    public static bool RevokeAuthorizedProcess(string path)
    {
        lock (WhitelistGate)
        {
            var db = App.Store?.Database;
            if (db == null) return false;
            var settings = db.AppSettings;




            var list = settings?.McpAllowedProcesses;
            var removed = (list?.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) ?? 0) > 0;
            removed |= (settings?.McpClientPermissions.RemoveAll(
                            r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase)) ?? 0) > 0;
            if (removed) Audit("revoke", path);
            return removed;
        }
    }



    public static void RecordTokenReset()
        => Audit("token_reset", "", reason: App.GetString("Mcp_Audit_TokenReset"));

    public static void RecordPermissionChange(string clientPath, string detail)
        => Audit("perm_change", clientPath, reason: detail);




    public static void RecordMasterSwitch(bool deleteSwitch, bool enabled)


        => Audit(deleteSwitch ? "delete_switch" : "master_switch", "",
        reason: enabled ? "Mcp_Audit_SwitchedOn" : "Mcp_Audit_SwitchedOff");


    public static List<string> GetAuthorizedSnapshot()
    {
        lock (WhitelistGate)
        {
            var settings = App.Store?.Database?.AppSettings;
            return settings?.McpAllowedProcesses.ToList() ?? new List<string>();
        }
    }


    private static readonly object ExecGate = new();

    private static RespMsg Execute(ReqMsg req, string clientPath, string handshakeToken)
    {
        req.Method ??= "";
        var store = App.Store;
        if (store == null || !store.IsLoaded)
        {
            Audit("call", clientPath, req.Method, ok: false, reason: App.GetString("Mcp_Audit_DbLocked"));
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = "数据库未解锁，请先在 Novara 中解锁" } };
        }




        var entryDb = store.Database;
        if (entryDb == null)
        {
            Audit("call", clientPath, req.Method, ok: false, reason: App.GetString("Mcp_Audit_DbLocked"));
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = "数据库未解锁，请先在 Novara 中解锁" } };
        }


        if (!entryDb.AppSettings.McpEnabled)
        {
            Audit("call", clientPath, req.Method, ok: false, reason: App.GetString("Mcp_Audit_Disabled"));
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = "MCP 接口已关闭，请在 Novara 设置中开启" } };
        }



        var currentToken = entryDb.AppSettings.McpToken;
        if (string.IsNullOrEmpty(currentToken) || !FixedTimeEquals(handshakeToken, currentToken))
        {
            Audit("call", clientPath, req.Method, ok: false, reason: App.GetString("Mcp_Audit_TokenReset"));
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = "访问令牌已重置，请用最新配置重新连接" } };
        }
        if (store.IsSaveSuppressed)
        {
            Audit("call", clientPath, req.Method, ok: false, reason: App.GetString("Mcp_Audit_RestorePending"));
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = "已恢复备份数据，请重启 Novara 后再操作" } };
        }

        bool isWrite = req.Method.StartsWith("create_", StringComparison.Ordinal)
                    || req.Method.StartsWith("update_", StringComparison.Ordinal)
                    || req.Method == "delete_item"
                    || req.Method == "restore_item";






        string? validatedType = null;
        if (req.Method is "read_item" or "list_items" or "search_items")
        {
            try
            {
                var strictType = GetStrStrict(req.Params, "type");
                if (req.Method == "read_item") validatedType = CheckType(strictType ?? throw new McpError("缺少参数 type"));
                else if (strictType != null) validatedType = CheckType(strictType);
            }
            catch (McpError ex)
            {
                Audit("call", clientPath, req.Method, ok: false, reason: ex.Message);
                return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = ex.Message } };
            }
        }












        string? gateType;
        if (req.Method is "read_item" or "list_items" or "search_items")
        {
            gateType = validatedType;
        }
        else if (req.Method is "delete_item" or "restore_item")
        {
            var strictDeleteType = GetStrStrict(req.Params, "type");
            if (strictDeleteType == null)
            {

                var missingMsg = "缺少参数 type";
                Audit("call", clientPath, req.Method, ok: false, reason: missingMsg);
                return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = missingMsg } };
            }
            gateType = strictDeleteType;
        }
        else
        {
            gateType = GetStr(req.Params, "type");
        }
        var required = McpPermissions.RequiredFor(req.Method, gateType);





        McpPerm granted;
        try
        {
            var g = McpPerm.None;
            RunOnUiSync(() => { lock (WhitelistGate) g = McpPermissions.GetFor(entryDb.AppSettings, clientPath); });
            granted = g;
        }
        catch (Exception ex)
        {
            var reason = ex is McpError ? ex.Message : "权限读取失败，请稍后重试";
            Audit("call", clientPath, req.Method, ok: false, reason: reason);
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = reason } };
        }
        if (!McpPermissions.IsPermitted(granted, req.Method, gateType))
        {


            var mixedForm = req.Method is "list_items" or "search_items" && validatedType == null;
            var denyReason = mixedForm
                ? App.GetString("Mcp_Audit_NoReadPermission")
                : string.Format(App.GetString("Mcp_Audit_PermissionDenied"), McpPermissions.Describe(required));
            Audit("call", clientPath, req.Method, ok: false, reason: denyReason);



            var needDesc = mixedForm ? App.GetString("Mcp_Deny_NeedAnyRead") : McpPermissions.Describe(required);
            var denyMsg = string.Format(App.GetString("Mcp_Deny_ClientMsg"), needDesc, McpPermissions.Describe(granted));
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = denyMsg } };
        }

        var target = "-";
        var title = "";
        Action? postGate = null;
        var rollbackHolder = new RollbackHolder();


        var grpRaw = GetStr(req.Params, "groupId");
        var clearGroup = grpRaw != null && grpRaw.Trim().Length == 0;





        bool saveFailed = false;
        bool abandoned = false;
        try
        {
            object? result = null;
            lock (ExecGate)
            {





                RunOnUiSync(state =>
                {
                try
                {







                if (!ReferenceEquals(App.Store, store) || !store.IsLoaded || store.Database == null)
                    throw new McpError("数据库已锁定，请先在 Novara 中解锁");


                if (!ReferenceEquals(store.Database, entryDb))
                    throw new McpError("数据库已切换，请稍后重试");



                if (!store.Database.AppSettings.McpEnabled)
                    throw new McpError("MCP 接口已关闭，请在 Novara 设置中开启");





                if (store.IsSaveSuppressed)
                    throw new McpError("已恢复备份数据，请重启 Novara 后再操作");
                var currentWs = App.CurrentWorkspaceId;
                var db = store.Database;

                if (state.Abandoned) { abandoned = true; return; }
                if (isWrite)
                    rollbackHolder.Value = McpWriteRollback.Capture(db, req.Method, gateType, GetStr(req.Params, "id"));
                (target, title) = CaptureTarget(db, req);
                result = req.Method switch
            {


                "list_items" => McpLogic.ListItems(db, validatedType, granted),
                "read_item" => McpLogic.ReadItem(db, validatedType!, ReqStr(req.Params, "id")),
                "search_items" => McpLogic.SearchItems(db, ReqStr(req.Params, "query"), validatedType, granted),
                "delete_item" => Delete(store, db, ReqStr(req.Params, "type"), ReqStr(req.Params, "id"), ref postGate),
                "restore_item" => McpLogic.RestoreItem(db, ReqStr(req.Params, "type"), ReqStr(req.Params, "id")),
                "get_auth_status" => McpLogic.AuthStatus(granted, entryDb.AppSettings.McpDeleteEnabled),



                "create_memo" => McpLogic.CreateMemo(db, ReqStr(req.Params, "name"), ReqStr(req.Params, "type"),
                    GetStrStrict(req.Params, "keyInfo"), GetFields(req.Params), GetGuid(req.Params, "groupId"), GetStrStrict(req.Params, "iconKey"), currentWs),
                "create_todo" => McpLogic.CreateTodo(db, ReqStr(req.Params, "title"), ReqStr(req.Params, "mainText"),
                    GetStrings(req.Params, "subTexts"), GetStrStrict(req.Params, "iconKey"), currentWs),
                "create_note" => McpLogic.CreateNote(db, ReqStr(req.Params, "title"), ReqStr(req.Params, "content"), GetStrStrict(req.Params, "iconKey"), currentWs),
                "create_diary" => CreateDiary(db, ReqStr(req.Params, "title"), ReqStr(req.Params, "content"), GetStrStrict(req.Params, "format"), currentWs),
                "create_path" => McpLogic.CreatePath(db, ReqStr(req.Params, "name"), ReqStr(req.Params, "path"), GetStrStrict(req.Params, "note"), currentWs),

                "update_memo" => UpdateMemo(db, ReqStr(req.Params, "id"), GetStrStrict(req.Params, "name"), GetStrStrict(req.Params, "type"),
                    GetStrStrict(req.Params, "keyInfo"), GetFields(req.Params), clearGroup ? (Guid?)null : GetGuid(req.Params, "groupId"), GetStrStrict(req.Params, "iconKey"), clearGroup),
                "update_todo" => UpdateTodo(db, ReqStr(req.Params, "id"), GetStrStrict(req.Params, "title"), GetStrStrict(req.Params, "mainText"),
                    GetStrings(req.Params, "subTexts"), GetStrStrict(req.Params, "iconKey"), ref postGate),
                "update_note" => UpdateNote(db, ReqStr(req.Params, "id"), GetStrStrict(req.Params, "title"), GetStrStrict(req.Params, "content"), GetStrStrict(req.Params, "iconKey"), ref postGate),
                "update_diary" => UpdateDiary(db, ReqStr(req.Params, "id"), GetStrStrict(req.Params, "title"), GetStrStrict(req.Params, "content")),
                "update_path" => UpdatePath(db, ReqStr(req.Params, "id"), GetStrStrict(req.Params, "name"), GetStrStrict(req.Params, "path"), GetStrStrict(req.Params, "note")),

                _ => throw new McpError($"未知工具: {req.Method}")
                };


                rollbackHolder.Value?.RecordCreatedResult(result);
                rollbackHolder.Value?.CapturePostMutationState();

                if (state.Abandoned)
                {
                    try { rollbackHolder.Value?.Rollback(); } catch { }
                    rollbackHolder.Value = null;
                    abandoned = true;
                }
                }
                catch
                {
                    if (isWrite)
                    {
                        try { rollbackHolder.Value?.Rollback(); } catch { }
                        rollbackHolder.Value = null;
                    }
                    throw;
                }
                });

                if (isWrite && !abandoned)
                {


                    if (!ReferenceEquals(App.Store, store) || !store.IsLoaded || store.IsSaveSuppressed
                        || !ReferenceEquals(store.Database, entryDb))
                    {
                        rollbackHolder.Value = null;
                        saveFailed = true;
                    }
                    else
                    {
                        bool saved = false;
                        try { saved = store.SaveSync(); } catch { }
                        if (!saved)
                        {


                            RollbackOnUi(rollbackHolder.Value);
                            rollbackHolder.Value = null;
                            saveFailed = true;
                        }
                        else
                        {
                            rollbackHolder.Value = null;
                        }
                    }
                }
            }
            if (isWrite)
            {
                if (saveFailed)
                {
                    Audit("call", clientPath, req.Method, target, title, isWrite, false, App.GetString("Mcp_Audit_SaveFailed"));
                    return new RespMsg
                    {
                        Id = req.Id,
                        Ok = false,
                        Error = new RespError { Message = "保存失败：改动未落盘，请检查磁盘空间或解锁状态后重试" },
                    };
                }
                App.MainWindow?.NotifyExternalDbMutation();
            }




            try { postGate?.Invoke(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"McpService postGate 失败（已忽略，主操作已成功）: {ex}"); }
            Audit("call", clientPath, req.Method, target, title, isWrite, true);
            return new RespMsg { Id = req.Id, Ok = true, Result = result };
        }
        catch (McpError ex)
        {
            RollbackOnUi(rollbackHolder.Value);
            Audit("call", clientPath, req.Method, target, title, isWrite, false, ex.Message);
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = ex.Message } };
        }
        catch (Exception ex)
        {
            RollbackOnUi(rollbackHolder.Value);
            System.Diagnostics.Debug.WriteLine($"McpService 执行失败: {ex}");
            Audit("call", clientPath, req.Method, target, title, isWrite, false, App.GetString("Mcp_Audit_InternalError"));
            return new RespMsg { Id = req.Id, Ok = false, Error = new RespError { Message = "内部错误" } };
        }
    }


    private static (string Target, string Title) CaptureTarget(NovaraDatabase db, ReqMsg req)
    {
        try
        {
            var m = req.Method;
            if (m == "list_items")
                return ($"list:{GetStr(req.Params, "type") ?? "all"}", "");
            if (m == "search_items")
                return ($"search:{GetStr(req.Params, "type") ?? "all"}", McpAuditLog.TruncateTitle(GetStr(req.Params, "query")));
            if (m == "get_auth_status")
                return ("auth:status", "");

            switch (m)
            {
                case "create_memo": return ("memo:new", McpAuditLog.TruncateTitle(GetStr(req.Params, "name")));
                case "create_todo":
                case "create_note":
                case "create_diary": return ($"{InferType(m)}:new", McpAuditLog.TruncateTitle(GetStr(req.Params, "title")));
                case "create_path": return ("path:new", McpAuditLog.TruncateTitle(GetStr(req.Params, "name")));
            }

            var type = GetStr(req.Params, "type") ?? InferType(m);










            if (m.StartsWith("update_") || !McpLogic.IsValidType(type))
                type = InferType(m);
            var id = GetStr(req.Params, "id") ?? "";
            if (id.Length > 0 && Guid.TryParse(id, out _))
                return ($"{type}:{IdShort(id)}", McpAuditLog.TruncateTitle(FindTitle(db, type, id)));
            return ($"{type}:-", "");
        }
        catch { return ("-", ""); }
    }

    private static string FindTitle(NovaraDatabase db, string type, string id)
    {


        var hasGuid = Guid.TryParse(id, out var guid);
        return type switch
        {
            "memo" => db.MemoEntries.FirstOrDefault(x => GuidMatches(x.Id, hasGuid, guid, id))?.Name ?? "",
            "path" => db.PathBackupItems.FirstOrDefault(x => GuidMatches(x.Id, hasGuid, guid, id))?.Name ?? "",
            "todo" => db.TodoCards.FirstOrDefault(x => GuidMatches(x.Id, hasGuid, guid, id))?.Title ?? "",
            "note" => db.NoteCards.FirstOrDefault(x => GuidMatches(x.Id, hasGuid, guid, id))?.Title ?? "",
            "diary" => db.DiaryItems.FirstOrDefault(x => x.Id == id)?.Title ?? "",
            _ => ""
        };
    }


    private static bool GuidMatches(Guid actual, bool hasParsed, Guid parsed, string raw)
        => hasParsed ? actual == parsed : string.Equals(actual.ToString(), raw, StringComparison.OrdinalIgnoreCase);

    private static string InferType(string method)
        => method.EndsWith("_memo", StringComparison.Ordinal) ? "memo"
         : method.EndsWith("_todo", StringComparison.Ordinal) ? "todo"
         : method.EndsWith("_note", StringComparison.Ordinal) ? "note"
         : method.Contains("diary", StringComparison.Ordinal) ? "diary"
         : method.Contains("path", StringComparison.Ordinal) ? "path"
         : "-";

    private static string IdShort(string id) => id.Length <= 8 ? id : id.Substring(0, 8);








    private static void Audit(string ev, string path, string tool = "", string target = "", string title = "",
        bool write = false, bool ok = true, string reason = "")
    {
        try
        {

            if (ev == "auth_denied")
            {
                lock (AuthDeniedThrottleGate)
                {
                    var now = DateTimeOffset.UtcNow;
                    var key = (path ?? "") + "\u001F" + (reason ?? "");



                    if (_authDeniedWindows.Count >= 256)
                    {
                        foreach (var stale in _authDeniedWindows
                                     .Where(kv => now - kv.Value.Last > TimeSpan.FromMinutes(10))
                                     .Select(kv => kv.Key).ToList())
                            _authDeniedWindows.Remove(stale);
                        while (_authDeniedWindows.Count >= 256)
                            _authDeniedWindows.Remove(_authDeniedWindows.OrderBy(kv => kv.Value.Last).First().Key);
                    }
                    _authDeniedWindows.TryGetValue(key, out var window);
                    if (now - window.Last < AuthDeniedThrottleWindow)
                    {
                        _authDeniedWindows[key] = (window.Last, window.Suppressed + 1);
                        return;
                    }
                    if (window.Suppressed > 0)
                        reason = reason + string.Format(App.GetString("Mcp_Audit_SuppressedSuffix"), window.Suppressed);
                    _authDeniedWindows[key] = (now, 0);
                }
            }
            var evt = new McpAuditEvent
            {
                Ev = ev,



                Ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Path = path ?? "",
                Tool = tool ?? "",
                Target = target ?? "",
                Title = title ?? "",
                Write = write,
                Ok = ok,
                Reason = reason ?? ""
            };

            McpAuditLog.WriteOrdered(evt);
        }
        catch { }
    }





    private static string CreateDiary(NovaraDatabase db, string title, string content, string? format, string? workspaceId)
    {
        var fmt = string.IsNullOrWhiteSpace(format) ? "markdown" : format.Trim().ToLowerInvariant();
        if (fmt == "html") content = HtmlSanitizer.Sanitize(content);
        return McpLogic.CreateDiary(db, title, content, fmt, workspaceId);
    }

    private static object UpdateDiary(NovaraDatabase db, string id, string? title, string? content)
    {
        if (content != null)
        {
            var e = db.DiaryItems.FirstOrDefault(x => x.Id == id && !x.IsDeleted);
            if (e != null && e.Format == "html") content = HtmlSanitizer.Sanitize(content);
        }
        McpLogic.UpdateDiary(db, id, title, content);
        return true;
    }

    private static object UpdateMemo(NovaraDatabase db, string id, string? name, string? type, string? keyInfo,
        List<McpFieldInput>? fields, Guid? groupId, string? iconKey, bool clearGroupId)
    {
        McpLogic.UpdateMemo(db, id, name, type, keyInfo, fields, groupId, iconKey, clearGroupId);
        return true;
    }

    private static object UpdateTodo(NovaraDatabase db, string id, string? title, string? mainText, List<string>? subTexts, string? iconKey, ref Action? postGate)
    {
        McpLogic.UpdateTodo(db, id, title, mainText, subTexts, iconKey);



        if (Guid.TryParse(id, out var gid) && db.TodoCards.FirstOrDefault(x => x.Id == gid) is { } todo)
        {
            var items = BuildStickyTodoItems(todo.MainText ?? "", todo.SubTexts, todo.CheckedStates);
            postGate += () => RunStickyOnUi(() =>
            {
                if (Services.StickySync.Contains(id))
                    if (!Services.StickySync.UpdateNote(id, "todo", todo.Title ?? "", "", items))


                    Audit("sticky_sync_failed", "", tool: "update_todo", target: id, ok: false,
                        reason: "Setting_Mcp_Audit_Reason_StickySyncFailed");
            });
        }
        return true;
    }

    private static object UpdateNote(NovaraDatabase db, string id, string? title, string? content, string? iconKey, ref Action? postGate)
    {
        McpLogic.UpdateNote(db, id, title, content, iconKey);
        if (Guid.TryParse(id, out var gid) && db.NoteCards.FirstOrDefault(x => x.Id == gid) is { } note)
        {
            var finalTitle = note.Title ?? "";
            var finalContent = note.Content ?? "";
            postGate += () => RunStickyOnUi(() =>
            {
                if (Services.StickySync.Contains(id))
                    if (!Services.StickySync.UpdateNote(id, "note", finalTitle, finalContent))

                    Audit("sticky_sync_failed", "", tool: "update_note", target: id, ok: false,
                        reason: "Setting_Mcp_Audit_Reason_StickySyncFailed");
            });
        }
        return true;
    }








    private static void RunStickyOnUi(Action action)
    {
        var dq = App.MainWindow?.DispatcherQueue;
        if (dq is null) { action(); return; }

        var done = new System.Threading.Tasks.TaskCompletionSource<bool>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
        if (dq.TryEnqueue(() => { try { action(); } finally { done.TrySetResult(true); } }))
        {
            if (!done.Task.Wait(TimeSpan.FromSeconds(5)))
                System.Diagnostics.Debug.WriteLine("便签同步投递 UI 线程 5s 未完成（放弃等待，写盘可能稍后仍会落地）");
        }
        else
        {
            System.Diagnostics.Debug.WriteLine("便签同步投递 UI 线程失败（DispatcherQueue 拒绝入队）");
        }
    }

    private sealed class RollbackHolder
    {
        public volatile McpWriteRollback? Value;
    }




    private static void RunOnUiSync(Action action) => RunOnUiSync(_ => action());

    private static void RunOnUiSync(Action<UiDispatchState> action)
    {
        var dq = App.MainWindow?.DispatcherQueue;
        if (dq is null || dq.HasThreadAccess) { action(new UiDispatchState()); return; }
        var done = new System.Threading.Tasks.TaskCompletionSource<bool>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
        var state = new UiDispatchState();
        Exception? error = null;
        if (!dq.TryEnqueue(() =>
        {
            if (state.Abandoned) { done.TrySetResult(true); return; }
            try { action(state); }
            catch (Exception ex) { error = ex; }
            finally { done.TrySetResult(true); }
        }))
            throw new McpError("Novara 界面线程不可用，请稍后重试");
        if (!done.Task.Wait(TimeSpan.FromSeconds(30)))
        {
            state.Abandoned = true;
            throw new McpError("Novara 界面线程繁忙，请稍后重试");
        }
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }

    private sealed class UiDispatchState
    {
        public volatile bool Abandoned;
    }

    private static void RollbackOnUi(McpWriteRollback? rollback)
    {
        if (rollback == null) return;
        try { RunOnUiSync(rollback.Rollback); }
        catch (Exception ex)
        {

            CrashLogger.LogNote("McpRollback", "rollback not applied: " + ex.Message);
        }
    }


    private static List<Services.StickyTodoItem> BuildStickyTodoItems(string mainText, List<string>? subTexts, List<bool>? states)
    {
        var items = new List<Services.StickyTodoItem>
        {
            new() { Label = mainText ?? "", Checked = states is { Count: > 0 } && states[0] }
        };
        if (subTexts != null)
            for (int i = 0; i < subTexts.Count; i++)
                items.Add(new() { Label = subTexts[i], Checked = states is { Count: > 0 } && i + 1 < states.Count && states[i + 1] });
        return items;
    }

    private static object UpdatePath(NovaraDatabase db, string id, string? name, string? path, string? note)
    {
        McpLogic.UpdatePath(db, id, name, path, note);
        return true;
    }




    private static object Delete(NovaraStore store, NovaraDatabase db, string type, string id, ref Action? postGate)
    {





        if (!db.AppSettings.McpDeleteEnabled)
            throw new McpError("MCP 删除操作未开启，请在 Novara 设置中打开权限");
        McpLogic.DeleteItem(db, type, id);



        if ((type == "todo" || type == "note") && Guid.TryParse(id, out var delId))
        {
            var card = type == "todo"
                ? db.TodoCards.FirstOrDefault(x => x.Id == delId) as object
                : db.NoteCards.FirstOrDefault(x => x.Id == delId);




            DateTime? reminderAt = card switch
            {
                Models.TodoCard t => t.ReminderAt,
                Models.NoteCard n => n.ReminderAt,
                _ => null,
            };
            if (reminderAt != null)
            {
                Services.ReminderScheduler.ClearFields(card);
                postGate += () => Services.ReminderScheduler.Cancel(delId);
            }
            postGate += () => Services.StickySync.RemoveNote(id);
        }
        return true;
    }



    private static string? GetStr(JsonElement? p, string key)
        => p is { } e && e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;




    private static string? GetStrStrict(JsonElement? p, string key)
    {
        if (p is not { } e || e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(key, out var v)) return null;
        if (v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (v.ValueKind != JsonValueKind.String) throw new McpError($"{key} 必须是字符串");
        return v.GetString();
    }

    private static string ReqStr(JsonElement? p, string key)
        => GetStr(p, key) ?? throw new McpError($"缺少参数 {key}");

    private static string? CheckType(string? type)
        => type == null ? null : (McpLogic.IsValidType(type) ? type : throw new McpError($"未知类型: {type}"));

    private static Guid? GetGuid(JsonElement? p, string key)
    {



        if (p is { } pe && pe.ValueKind == JsonValueKind.Object && pe.TryGetProperty(key, out var pv)
            && pv.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined or JsonValueKind.String))
            throw new McpError($"{key} 必须是字符串 GUID");
        var s = GetStr(p, key);
        if (string.IsNullOrEmpty(s)) return null;
        if (!Guid.TryParse(s, out var g)) throw new McpError($"{key} 不是有效的 GUID: {s}");
        return g;
    }

    private static List<McpFieldInput>? GetFields(JsonElement? p)
    {


        if (p is not { } e || e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("fields", out var v)) return null;
        if (v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (v.ValueKind != JsonValueKind.Array) throw new McpError("fields 必须是对象数组 {label, value, canCopy}");
        var list = new List<McpFieldInput>();
        foreach (var x in v.EnumerateArray())
        {
            if (x.ValueKind != JsonValueKind.Object)
                throw new McpError("fields: 每个元素必须是对象 {label, value, canCopy}");
            list.Add(new McpFieldInput
            {
                Label = x.TryGetProperty("label", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() ?? "" : "",
                Value = x.TryGetProperty("value", out var val) && val.ValueKind == JsonValueKind.String ? val.GetString() ?? "" : "",
                CanCopy = x.TryGetProperty("canCopy", out var c) && c.ValueKind == JsonValueKind.True
            });
        }
        return list;
    }

    private static List<string>? GetStrings(JsonElement? p, string key)
    {

        if (p is not { } e || e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(key, out var v)) return null;
        if (v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (v.ValueKind != JsonValueKind.Array) throw new McpError($"{key} 必须是字符串数组");


        foreach (var x in v.EnumerateArray())
            if (x.ValueKind != JsonValueKind.String) throw new McpError($"{key} 必须是字符串数组");
        return v.EnumerateArray().Select(x => x.GetString()!).ToList();
    }

    private static bool FixedTimeEquals(string? a, string b)
    {
        if (a == null) return false;
        var ba = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }



    private class HelloMsg
    {
        public string Type { get; set; } = "";
        public string Token { get; set; } = "";
        public string ClientPath { get; set; } = "";
    }

    private class HelloResp
    {
        public bool Ok { get; set; }
        public string? Error { get; set; }
    }

    private class ReqMsg
    {
        public long Id { get; set; }
        public string Method { get; set; } = "";
        public JsonElement? Params { get; set; }
    }

    private class RespMsg
    {
        public long Id { get; set; }
        public bool Ok { get; set; }
        public object? Result { get; set; }
        public RespError? Error { get; set; }
    }

    private class RespError
    {
        public string Message { get; set; } = "";
    }
}
