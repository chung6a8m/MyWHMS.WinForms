using System;
using System.Linq;
using Krypton.Navigator;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

// One scoped owner per page, including its control tree and subscriptions.
internal sealed class PageContent(DocumentCatalog documents, MasterCatalog masters, IClientSession clientSession,
    IPurchasingMasterApi masterApi, IPurchasingDocuments purchasingDocuments, IPurchasingReads purchasingReads) : IDisposable
{
    internal KryptonPage Tab { get; } = new();
    internal AppUserControl View { get; private set; } = null!;
    private EventHandler? changed;
    private Action<PurchaseKind>? purchaseChanged;
    private Action<string>? orderChanged;
    private string caption = "";

    internal void Initialize(PageSession session, string caption, Action<int> open, Func<bool> canLeave, Action save, EventHandler notify,
        Action<PurchaseKind, string?, string?> openPurchase, Action<PurchaseKind> purchaseChanged,
        Action<string> orderChanged, string? sourceOrderHint)
    {
        this.caption = caption;
        Tab.UniqueName = session.Key.ToString("N");
        Tab.Text = caption;
        Tab.Tag = session;
        Tab.ClearFlags(KryptonPageFlags.AllowPageDrag | KryptonPageFlags.AllowConfigSave);
        View = session.Kind switch
        {
            "Documents" => new RecordList(() => documents.Documents, open),
            "Master" => new MasterView(masters, canLeave, save),
            "BindingNative" => new BindingPreviewView(session),
            "Document" => new DocumentView(documents, session.Id, save),
            "PurchaseOrderList" or "PurchaseReceiptList" or "PurchaseInventory" when session.Owner is { } listOwner =>
                new PurchaseBrowseView(session.Kind switch
                {
                    "PurchaseOrderList" => PurchaseKind.Order,
                    "PurchaseReceiptList" => PurchaseKind.Receipt,
                    _ => null
                }, listOwner, clientSession, purchasingDocuments, purchasingReads, session.Lifetime),
            "PurchaseOrderEditor" or "PurchaseReceiptEditor" when session.Owner is { } editorOwner =>
                new PurchaseEditorView(session, session.Kind == "PurchaseOrderEditor" ? PurchaseKind.Order : PurchaseKind.Receipt,
                    editorOwner, clientSession, purchasingDocuments, masterApi, purchasingReads, sourceOrderHint),
            _ when session.Owner is { } owner => new PurchasingMasterView(session,
                MasterDefinitions.All.First(definition => definition.Key == session.Kind), owner, clientSession, masterApi),
            _ => throw new ArgumentOutOfRangeException(nameof(session), session.Kind, "Unknown page kind.")
        };
        if (View is IEditorView editor)
        {
            session.Editor = editor;
            changed = notify;
            editor.Changed += changed;
        }
        if (View is PurchasingMasterView purchasing)
        {
            session.AsyncEditor = purchasing;
            changed = notify;
            purchasing.Changed += changed;
        }
        if (View is PurchaseBrowseView browse && browse.Kind is { } kind)
        {
            browse.Opened += document => openPurchase(kind, document.Id, document.PurchaseOrderId);
            browse.NewRequested += () => openPurchase(kind, null, null);
        }
        if (View is PurchaseEditorView purchase)
        {
            session.AsyncEditor = purchase;
            changed = notify;
            purchase.Changed += changed;
            purchase.ServerChanged += purchaseChanged;
            this.purchaseChanged = purchaseChanged;
            purchase.OrderChanged += orderChanged;
            this.orderChanged = orderChanged;
            purchase.OpenCanonical += id => openPurchase(purchase.Kind, id, null);
        }
        Tab.Controls.Add(View);
    }

    internal void RefreshState(PageSession session)
    {
        if (session.Kind == "Document" && session.Id != null) Tab.Text = T("Document", session.Id);
        if (View is PurchaseEditorView purchase)
        {
            Tab.Text = purchase.DocumentNumber is { } number ? T("PurchaseTab", number) :
                purchase.DocumentId != null ? T(session.Kind) : caption;
            if (session.LinkedPurchaseId != null) Tab.Text += " · " + T("PurchaseLinkedTab");
        }
        Tab.Text = Tab.Text.TrimEnd(' ', '*') + (session.IsDirty ? " *" : "");
        if (View is DocumentView document) document.SaveButton.Enabled = session.CanSave;
        if (View is MasterView master) master.SaveButton.Enabled = session.CanSave;
    }

    public void Dispose()
    {
        if (View is IEditorView editor) editor.Changed -= changed;
        if (View is PurchasingMasterView purchasing) purchasing.Changed -= changed;
        if (View is PurchaseEditorView purchase)
        {
            purchase.Changed -= changed;
            purchase.ServerChanged -= purchaseChanged;
            purchase.OrderChanged -= orderChanged;
        }
        Tab.Tag = null;
        Tab.Dispose();
    }
}
