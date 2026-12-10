using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace MyWHMS.WinForms.ViewModels;

internal interface IEditor
{
    bool IsDirty { get; }
    bool TrySave();
}

internal enum Operation { None, InFlight, OutcomeUnknown, Reconciling, Resolved }
internal enum CloseChoice { Cancel, Save, Discard }

internal sealed class PageSession : IDisposable
{
    private readonly CancellationTokenSource lifetime = new();

    internal PageSession(string kind, int? id)
    {
        Kind = kind;
        Id = id;
        Lifetime = lifetime.Token;
    }

    internal string Kind { get; }
    internal int? Id { get; set; }
    internal Guid Key { get; } = Guid.NewGuid();
    internal CancellationToken Lifetime { get; }
    internal IEditor? Editor { get; set; }
    internal Operation Operation { get; set; }
    internal bool Suspended { get; set; }
    internal bool Blocked => Suspended || Operation is Operation.InFlight or Operation.OutcomeUnknown or Operation.Reconciling;
    internal bool CanSave => !Blocked && Editor?.IsDirty == true;

    public void Dispose()
    {
        if (Lifetime.IsCancellationRequested) return;
        lifetime.Cancel();
        lifetime.Dispose();
        Editor = null;
    }
}

// A workspace belongs to a single immutable context. Never transfer a page to a new workspace.
internal sealed class Workspace(string profile, string account) : IDisposable
{
    private readonly List<PageSession> pages = new();
    internal (string Profile, string Account) Context { get; } = (profile, account);
    internal IReadOnlyList<PageSession> Pages => pages;

    internal PageSession Open(string kind, int? id = null)
    {
        if (id.HasValue && pages.Find(p => p.Kind == kind && p.Id == id) is { } existing)
            return existing;

        var page = new PageSession(kind, id);
        pages.Add(page);
        return page;
    }

    internal bool Promote(PageSession page, int id)
    {
        if (page.Id != null || !pages.Contains(page) || pages.Any(p => p.Kind == page.Kind && p.Id == id))
            return false;
        page.Id = id;
        return true;
    }

    internal void Close(PageSession page)
    {
        if (pages.Remove(page)) page.Dispose();
    }

    public void Dispose()
    {
        foreach (var page in pages.ToArray()) Close(page);
    }
}

internal static class CloseGuard
{
    // Return the page that requires attention. Never dispose anything during preflight.
    internal static PageSession? Resolve(IEnumerable<PageSession> pages, Func<PageSession[], CloseChoice> ask,
        Action<PageSession>? activate = null)
    {
        var snapshot = pages.ToArray();
        if (snapshot.FirstOrDefault(p => p.Blocked) is { } blocked) return blocked;
        var dirty = snapshot.Where(p => p.Editor?.IsDirty == true).ToArray();
        if (dirty.Length == 0) return null;

        var choice = ask(dirty);
        if (choice == CloseChoice.Cancel) return dirty[0];
        if (snapshot.FirstOrDefault(p => p.Blocked) is { } changed) return changed;
        if (choice == CloseChoice.Discard) return null;
        foreach (var page in dirty)
        {
            activate?.Invoke(page);
            if (!page.CanSave || !page.Editor!.TrySave() || page.Blocked || page.Editor.IsDirty)
                return page;
        }
        return snapshot.FirstOrDefault(p => p.Blocked || p.Editor?.IsDirty == true);
    }
}
