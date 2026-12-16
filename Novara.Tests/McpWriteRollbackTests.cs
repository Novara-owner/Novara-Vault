using Novara.Models;
using Novara.Services;
using Xunit;

namespace Novara.Tests;


public class McpWriteRollbackTests
{
    [Fact]
    public void Capture_NonWriteOrUnknownTarget_ReturnsNull()
    {
        var db = new NovaraDatabase();
        Assert.Null(McpWriteRollback.Capture(db, "list_items", null, null));
        Assert.Null(McpWriteRollback.Capture(db, "update_memo", null, Guid.NewGuid().ToString()));
        Assert.Null(McpWriteRollback.Capture(db, "delete_item", "bogus", Guid.NewGuid().ToString()));
    }

    [Fact]
    public void CreateMemo_RollbackRemovesCreatedRow()
    {
        var db = new NovaraDatabase();
        var rollback = McpWriteRollback.Capture(db, "create_memo", "账户", null);
        Assert.NotNull(rollback);
        var id = McpLogic.CreateMemo(db, "X", "账户", "alice", null, null, null);
        rollback!.RecordCreatedResult(id);
        Assert.Single(db.MemoEntries);
        rollback.Rollback();
        Assert.Empty(db.MemoEntries);
    }

    [Fact]
    public void CreateDiary_RollbackRemovesStringIdRow()
    {
        var db = new NovaraDatabase();
        var rollback = McpWriteRollback.Capture(db, "create_diary", null, null);
        Assert.NotNull(rollback);
        var id = McpLogic.CreateDiary(db, "D", "content", "markdown");
        rollback!.RecordCreatedResult(id);
        rollback.Rollback();
        Assert.Empty(db.DiaryItems);
    }

    [Fact]
    public void UpdateMemo_RollbackRestoresAllFieldsAndPreservesEntityReference()
    {
        var db = new NovaraDatabase();
        var id = McpLogic.CreateMemo(db, "Old", "账户", "alice", new List<McpFieldInput>
        {
            new() { Label = "账号", Value = "alice", CanCopy = true },
            new() { Label = "密码", Value = "pw", CanCopy = true },
        }, null, null);
        var entity = db.MemoEntries.Single();
        var rollback = McpWriteRollback.Capture(db, "update_memo", "账户", id)!;

        McpLogic.UpdateMemo(db, id, "New", "网站", "bob", new List<McpFieldInput>
        {
            new() { Label = "密码", Value = "pw", CanCopy = true },
            new() { Label = "网址", Value = "https://example.com", CanCopy = true },
        }, null, null);

        Assert.Equal("New", entity.Name);
        rollback.Rollback();
        Assert.Same(entity, db.MemoEntries.Single());
        Assert.Equal("Old", entity.Name);
        Assert.Equal("账户", entity.Type);
        Assert.Equal("alice", entity.KeyInfo);
        Assert.Equal(2, entity.Fields.Count);
        Assert.Equal("pw", entity.Fields.Single(f => f.Label == "密码").Value);
    }

    [Fact]
    public void DeleteTodo_RollbackRestoresDeletedFlagsAndMarks()
    {
        var db = new NovaraDatabase();
        var id = McpLogic.CreateTodo(db, "T", "M", null, null);
        var card = db.TodoCards.Single();
        card.IsPinned = true;
        card.IsStarred = true;
        var rollback = McpWriteRollback.Capture(db, "delete_item", "todo", id)!;

        McpLogic.DeleteItem(db, "todo", id);
        Assert.True(card.IsDeleted);

        rollback.Rollback();
        Assert.False(card.IsDeleted);
        Assert.Equal(default, card.DeletedAt);
        Assert.True(card.IsPinned);
        Assert.True(card.IsStarred);
    }

    [Fact]
    public void UpdateMemo_NonDGuidFormat_RollbackRestores()
    {
        var db = new NovaraDatabase();
        var id = McpLogic.CreateMemo(db, "Old", "账户", "alice", new List<McpFieldInput>
        {
            new() { Label = "密码", Value = "pw", CanCopy = true },
        }, null, null);
        var nid = Guid.Parse(id).ToString("N");
        var entity = db.MemoEntries.Single();
        var rollback = McpWriteRollback.Capture(db, "update_memo", null, nid);
        Assert.NotNull(rollback);

        McpLogic.UpdateMemo(db, nid, "New", "网站", "bob", new List<McpFieldInput>
        {
            new() { Label = "密码", Value = "pw", CanCopy = true },
            new() { Label = "网址", Value = "https://example.com", CanCopy = true },
        }, null, null);
        Assert.Equal("New", entity.Name);

        rollback!.Rollback();
        Assert.Equal("Old", entity.Name);
        Assert.Equal("账户", entity.Type);
        Assert.Equal("alice", entity.KeyInfo);
    }

    [Fact]
    public void DeleteTodo_NonDGuidFormat_RollbackRestores()
    {
        var db = new NovaraDatabase();
        var id = McpLogic.CreateTodo(db, "T", "M", null, null);
        var nid = Guid.Parse(id).ToString("N");
        var card = db.TodoCards.Single();
        var rollback = McpWriteRollback.Capture(db, "delete_item", "todo", nid);
        Assert.NotNull(rollback);

        McpLogic.DeleteItem(db, "todo", nid);
        Assert.True(card.IsDeleted);

        rollback!.Rollback();
        Assert.False(card.IsDeleted);
        Assert.Equal(default, card.DeletedAt);
    }

    [Fact]
    public void Rollback_IsAppliedOnce_SecondCallKeepsNewerEdit()
    {

        var db = new NovaraDatabase();
        var id = McpLogic.CreateMemo(db, "Old", "账户", "alice", null, null, null);
        var entity = db.MemoEntries.Single();
        var rollback = McpWriteRollback.Capture(db, "update_memo", "账户", id)!;

        McpLogic.UpdateMemo(db, id, "First", "网站", "bob", null, null, null);
        rollback.Rollback();
        Assert.Equal("Old", entity.Name);

        McpLogic.UpdateMemo(db, id, "Second", "网站", "bob", null, null, null);
        rollback.Rollback();
        Assert.Equal("Second", entity.Name);
    }

    [Fact]
    public void Rollback_SkipsRestore_WhenEntityChangedAfterMutation()
    {

        var db = new NovaraDatabase();
        var id = McpLogic.CreateMemo(db, "Old", "账户", "alice", null, null, null);
        var entity = db.MemoEntries.Single();
        var rollback = McpWriteRollback.Capture(db, "update_memo", "账户", id)!;

        McpLogic.UpdateMemo(db, id, "McpEdit", "网站", "bob", null, null, null);
        rollback.CapturePostMutationState();
        McpLogic.UpdateMemo(db, id, "UiEdit", "网站", "bob", null, null, null);

        rollback.Rollback();
        Assert.Equal("UiEdit", entity.Name);
    }

    [Fact]
    public void RestoreDiary_RollbackRestoresDeletedState()
    {
        var db = new NovaraDatabase();
        var id = McpLogic.CreateDiary(db, "D", "body", "html");
        var diary = db.DiaryItems.Single();
        diary.IsDeleted = true;
        diary.DeletedAt = DateTime.Now.AddDays(-1);
        var expectedDeletedAt = diary.DeletedAt;
        var rollback = McpWriteRollback.Capture(db, "restore_item", "diary", id)!;

        McpLogic.RestoreItem(db, "diary", id);
        Assert.False(diary.IsDeleted);

        rollback.Rollback();
        Assert.True(diary.IsDeleted);
        Assert.Equal(expectedDeletedAt, diary.DeletedAt);
    }
}
