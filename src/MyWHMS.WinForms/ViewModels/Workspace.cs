using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;

namespace MyWHMS.WinForms.ViewModels;

internal interface IEditor
{
    bool IsDirty { get; }
    bool TrySave();
}

internal interface IAsyncEditor
{
    bool IsDirty { get; }
    bool BlocksClose { get; }
    bool CanSave { get; }
    Task<bool> TrySaveAsync();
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
    internal string? PurchaseId { get; set; }
    internal string? LinkedPurchaseId { get; set; }
    internal Guid Key { get; } = Guid.NewGuid();
    internal CancellationToken Lifetime { get; }
    internal IEditor? Editor { get; set; }
    internal IAsyncEditor? AsyncEditor { get; set; }
    internal SessionBinding? Owner { get; set; }
    internal Operation Operation { get; set; }
    internal bool Suspended { get; set; }
    internal bool Blocked => Suspended || AsyncEditor?.BlocksClose == true ||
        Operation is Operation.InFlight or Operation.OutcomeUnknown or Operation.Reconciling;
    internal bool IsDirty => (AsyncEditor?.IsDirty ?? Editor?.IsDirty) == true;
    internal bool CanSave => !Blocked && (AsyncEditor?.CanSave ?? Editor?.IsDirty) == true;
    internal Task<bool> SaveAsync() => AsyncEditor?.TrySaveAsync() ?? Task.FromResult(Editor?.TrySave() == true);

    public void Dispose()
    {
        if (Lifetime.IsCancellationRequested) return;
        lifetime.Cancel();
        lifetime.Dispose();
        Editor = null;
        AsyncEditor = null;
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

    internal PageSession OpenPurchasing(string kind, SessionBinding owner, string? id, bool singleton)
    {
        if (id != null || singleton)
        {
            if (pages.Find(page => MatchesPurchase(page, kind, owner) && page.PurchaseId == id) is { } existing)
                return existing;
            if (id != null && pages.Find(page => MatchesPurchase(page, kind, owner) && page.LinkedPurchaseId == id) is { } linked)
            {
                linked.PurchaseId = id;
                linked.LinkedPurchaseId = null;
                return linked;
            }
        }
        var page = new PageSession(kind, null) { Owner = owner, PurchaseId = id };
        pages.Add(page);
        return page;
    }

    internal void PromotePurchase(PageSession page, string id)
    {
        if (page.PurchaseId != null || page.LinkedPurchaseId != null || page.Owner == null || !pages.Contains(page))
            return;
        if (pages.Any(other => MatchesPurchase(other, page.Kind, page.Owner) && other.PurchaseId == id))
            page.LinkedPurchaseId = id;
        else
            page.PurchaseId = id;
    }

    private static bool MatchesPurchase(PageSession page, string kind, SessionBinding owner) =>
        page.Kind == kind && ReferenceEquals(page.Owner, owner);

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

    internal static async Task<PageSession?> ResolveAsync(IEnumerable<PageSession> pages, Func<PageSession[], CloseChoice> ask,
        Action<PageSession> activate, Func<PageSession, Task<bool>>? save = null)
    {
        var snapshot = pages.ToArray();
        if (snapshot.All(page => page.AsyncEditor == null)) return Resolve(snapshot, ask, activate);
        if (snapshot.FirstOrDefault(page => page.Blocked) is { } blocked) return blocked;
        var dirty = snapshot.Where(page => page.IsDirty).ToArray();
        if (dirty.Length == 0) return null;
        var choice = ask(dirty);
        if (choice == CloseChoice.Cancel) return dirty[0];
        if (snapshot.FirstOrDefault(page => page.Blocked) is { } changed) return changed;
        if (choice == CloseChoice.Discard) return null;
        save ??= static page => page.SaveAsync();
        foreach (var page in dirty)
        {
            activate(page);
            if (!page.CanSave || !await save(page) || page.Blocked || page.IsDirty) return page;
        }
        return snapshot.FirstOrDefault(page => page.Blocked || page.IsDirty);
    }
}
