using System.Text.Json;
using Novara.Models;

namespace Novara.Services;

public sealed class McpWriteRollback
{
    private static readonly JsonSerializerOptions CloneOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly NovaraDatabase _db;
    private readonly string _zone;
    private readonly string? _id;
    private readonly Guid? _guidId;
    private readonly bool _isCreate;
    private readonly byte[]? _entityJson;
    private string? _createdId;
    private byte[]? _postMutationJson;
    private int _finished;

    private McpWriteRollback(NovaraDatabase db, string zone, string? id, Guid? guidId, bool isCreate, byte[]? entityJson)
    {
        _db = db;
        _zone = zone;
        _id = id;
        _guidId = guidId;
        _isCreate = isCreate;
        _entityJson = entityJson;
    }


    public static McpWriteRollback? Capture(NovaraDatabase db, string method, string? typeArg, string? id)
    {
        var zone = ZoneOf(method, typeArg);
        if (zone == null) return null;
        bool isCreate = method.StartsWith("create_", StringComparison.Ordinal);
        if (isCreate) return new McpWriteRollback(db, zone, null, null, true, null);
        if (string.IsNullOrEmpty(id)) return null;

        Guid? guidId = Guid.TryParse(id, out var parsed) ? parsed : null;
        byte[]? json = zone switch
        {
            "memo" => FindGuidJson(db.MemoEntries, guidId, x => x.Id),
            "todo" => FindGuidJson(db.TodoCards, guidId, x => x.Id),
            "note" => FindGuidJson(db.NoteCards, guidId, x => x.Id),
            "diary" => FindJson(db.DiaryItems, id, x => x.Id),
            "path" => FindGuidJson(db.PathBackupItems, guidId, x => x.Id),
            _ => null,
        };
        return json == null ? null : new McpWriteRollback(db, zone, id, guidId, false, json);
    }


    public void RecordCreatedResult(object? result)
    {
        if (_isCreate && result is string s && s.Length > 0) _createdId = s;
    }



    public void CapturePostMutationState()
    {
        if (_isCreate || _entityJson == null) return;
        _postMutationJson = SerializeCurrent();
    }



    public void Rollback()
    {
        if (System.Threading.Interlocked.Exchange(ref _finished, 1) != 0) return;
        if (_isCreate)
        {
            if (string.IsNullOrEmpty(_createdId)) return;
            var id = _createdId;
            Guid? createdGuid = Guid.TryParse(id, out var cg) ? cg : null;
            switch (_zone)
            {
                case "memo": _db.MemoEntries.RemoveAll(x => GuidEq(x.Id, createdGuid, id)); break;
                case "todo": _db.TodoCards.RemoveAll(x => GuidEq(x.Id, createdGuid, id)); break;
                case "note": _db.NoteCards.RemoveAll(x => GuidEq(x.Id, createdGuid, id)); break;
                case "diary": _db.DiaryItems.RemoveAll(x => IdEq(x.Id, id)); break;
                case "path": _db.PathBackupItems.RemoveAll(x => GuidEq(x.Id, createdGuid, id)); break;
            }
            return;
        }
        if (_entityJson == null || (_id == null && _guidId == null)) return;

        if (_postMutationJson != null)
        {
            var current = SerializeCurrent();
            if (current == null || !current.AsSpan().SequenceEqual(_postMutationJson)) return;
        }
        switch (_zone)
        {
            case "memo": RestoreInPlace(_db.MemoEntries, x => GuidEq(x.Id, _guidId, _id), _entityJson); break;
            case "todo": RestoreInPlace(_db.TodoCards, x => GuidEq(x.Id, _guidId, _id), _entityJson); break;
            case "note": RestoreInPlace(_db.NoteCards, x => GuidEq(x.Id, _guidId, _id), _entityJson); break;
            case "diary": RestoreInPlace(_db.DiaryItems, x => IdEq(x.Id, _id ?? ""), _entityJson); break;
            case "path": RestoreInPlace(_db.PathBackupItems, x => GuidEq(x.Id, _guidId, _id), _entityJson); break;
        }
    }

    private byte[]? SerializeCurrent()
    {
        switch (_zone)
        {
            case "memo": return FindGuidJson(_db.MemoEntries, _guidId, x => x.Id);
            case "todo": return FindGuidJson(_db.TodoCards, _guidId, x => x.Id);
            case "note": return FindGuidJson(_db.NoteCards, _guidId, x => x.Id);
            case "diary": return _id == null ? null : FindJson(_db.DiaryItems, _id, x => x.Id);
            case "path": return FindGuidJson(_db.PathBackupItems, _guidId, x => x.Id);
            default: return null;
        }
    }

    private static string? ZoneOf(string method, string? typeArg)
    {
        if (method is "delete_item" or "restore_item")
            return typeArg is "memo" or "todo" or "note" or "diary" or "path" ? typeArg : null;
        if (method.StartsWith("create_", StringComparison.Ordinal) || method.StartsWith("update_", StringComparison.Ordinal))
        {
            var z = method[(method.IndexOf('_') + 1)..];
            return z is "memo" or "todo" or "note" or "diary" or "path" ? z : null;
        }
        return null;
    }

    private static byte[]? FindGuidJson<T>(List<T> list, Guid? id, Func<T, Guid> idOf) where T : class
    {
        if (!id.HasValue) return null;
        var entity = list.FirstOrDefault(x => idOf(x) == id.Value);
        return entity == null ? null : JsonSerializer.SerializeToUtf8Bytes(entity, CloneOpts);
    }

    private static byte[]? FindJson<T>(List<T> list, string id, Func<T, string> idOf) where T : class
    {
        var entity = list.FirstOrDefault(x => IdEq(idOf(x), id));
        return entity == null ? null : JsonSerializer.SerializeToUtf8Bytes(entity, CloneOpts);
    }

    private static void RestoreInPlace<T>(List<T> list, Func<T, bool> match, byte[] json) where T : class
    {
        var index = list.FindIndex(x => match(x));
        if (index < 0) return;
        var restored = JsonSerializer.Deserialize<T>(json, CloneOpts);
        if (restored == null) return;
        CopyInto(list[index], restored);
    }


    private static bool GuidEq(Guid actual, Guid? parsed, string? raw)
        => parsed.HasValue ? actual == parsed.Value : Guid.TryParse(raw, out var g) && actual == g;

    private static bool IdEq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static void CopyInto(object target, object source)
    {
        var props = target.GetType().GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        foreach (var p in props)
        {
            if (!p.CanRead || !p.CanWrite || p.GetIndexParameters().Length > 0) continue;
            p.SetValue(target, p.GetValue(source));
        }
    }
}
