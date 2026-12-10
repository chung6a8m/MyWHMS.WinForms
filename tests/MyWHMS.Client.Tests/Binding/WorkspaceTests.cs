using System;
using System.Linq;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[Trait("Suite", "Unit")]
public sealed class WorkspaceTests
{
    [Fact]
    public void DraftPromotionCannotReplaceAnotherEditorOrCrossContext()
    {
        var workspace = new Workspace("preview", "local");
        var first = workspace.Open("document");
        var second = workspace.Open("document");
        Assert.NotSame(first, second);
        Assert.True(workspace.Promote(first, 42));
        Assert.Same(first, workspace.Open("document", 42));
        Assert.False(workspace.Promote(second, 42));
        Assert.True(workspace.Promote(second, 43));
        Assert.NotSame(first, workspace.Open("anotherType", 42));
        Assert.False(new Workspace("preview", "other").Promote(first, 72));
        var token = first.Lifetime;
        workspace.Close(first);
        Assert.True(token.IsCancellationRequested);
        Assert.False(workspace.Promote(first, 72));
        Assert.NotSame(first, workspace.Open("document", 42));
        workspace.Dispose();
    }

    [Theory]
    [InlineData((int)Operation.InFlight)]
    [InlineData((int)Operation.OutcomeUnknown)]
    [InlineData((int)Operation.Reconciling)]
    public void OutstandingOperationBlocksExitBeforeAnyPromptOrSave(int operation)
    {
        using var workspace = new Workspace("preview", "local");
        var first = workspace.Open("doc");
        first.Editor = new Edit { IsDirty = true };
        var blocked = workspace.Open("doc");
        blocked.Operation = (Operation)operation;
        Assert.Same(blocked, CloseGuard.Resolve(workspace.Pages, _ => throw new InvalidOperationException()));
        Assert.True(first.Editor.IsDirty);
        Assert.Equal(2, workspace.Pages.Count());
    }

    [Fact]
    public void CancelAndFailedSaveRetainEveryPageAndFocusTheFailure()
    {
        using var workspace = new Workspace("preview", "local");
        var page = workspace.Open("doc");
        var edit = new Edit { IsDirty = true };
        page.Editor = edit;
        Assert.Same(page, CloseGuard.Resolve(workspace.Pages, _ => CloseChoice.Cancel));
        Assert.Same(page, CloseGuard.Resolve(workspace.Pages, _ => CloseChoice.Save));
        Assert.True(edit.IsDirty);
        Assert.Null(CloseGuard.Resolve(workspace.Pages, _ => CloseChoice.Discard));
        Assert.True(edit.IsDirty);
        edit.Valid = true;
        Assert.Null(CloseGuard.Resolve(workspace.Pages, _ => CloseChoice.Save));
        Assert.False(edit.IsDirty);
    }

    [Fact]
    public void MasterChangesStayOutOfTheListUntilAccepted()
    {
        var store = new MasterCatalog("A", "B");
        var edit = store.Open(1);
        var original = edit.Name;
        edit.Name = " ";
        Assert.False(store.Save(edit));
        Assert.Equal(original, store.Open(1).Name);
        edit.Name = "Kho thử";
        Assert.True(store.Save(edit));
        edit.Name = "Chưa lưu";
        Assert.Equal("Kho thử", store.Open(1).Name);
        Assert.True(edit.IsDirty);
    }

    private sealed class Edit : IEditor
    {
        public bool IsDirty { get; set; }
        public bool Valid { get; set; }
        public bool TrySave()
        {
            if (Valid) IsDirty = false;
            return Valid;
        }
    }
}
