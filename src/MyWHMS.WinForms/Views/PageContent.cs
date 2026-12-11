using System;
using System.Linq;
using Krypton.Navigator;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

// One scoped owner per page, including its control tree and subscriptions.
internal sealed class PageContent(DocumentCatalog documents, MasterCatalog masters, IClientSession clientSession,
    IPurchasingMasterApi masterApi, IPurchasingDocuments purchasingDocuments, IPurchasingReads purchasingReads,
    IWarehouseDocuments warehouseDocuments, DocumentExports documentExports, IAttachmentsApi attachmentsApi,
    PersonalApi personalApi, AccessAssignments accessAssignments, LocalizationAdmin localization) : IDisposable
{
    internal KryptonPage Tab { get; } = new();
    internal AppUserControl View { get; private set; } = null!;
    private EventHandler? changed;
    private Action<PurchaseKind>? purchaseChanged;
    private Action<PurchaseKind, string>? orderChanged;
    private Action<WarehouseKind, bool>? warehouseChanged;
    private string caption = "";

    internal void Initialize(PageSession session, string caption, Action<int> open, Func<bool> canLeave, Action save, EventHandler notify,
        Action<PurchaseKind, string?, string?> openPurchase, Action<PurchaseKind> purchaseChanged,
        Action<PurchaseKind, string> orderChanged, string? sourceOrderHint,
        Action<WarehouseKind, string?> openWarehouse, Action<WarehouseKind, bool> warehouseChanged)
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
            "Attachments" when session.Owner is { } attachmentOwner =>
                new AttachmentsView(session, attachmentOwner, clientSession, attachmentsApi),
            "PersonalProfile" when session.Owner is { } profileOwner =>
                new PersonalProfileView(session, profileOwner, clientSession, personalApi),
            "PersonalTodo" when session.Owner is { } todoOwner =>
                new PersonalTodoView(session, todoOwner, clientSession, personalApi),
            "Language" or "Translation" when session.Owner is { } languageOwner =>
                new LocalizationView(session, session.Kind == "Translation", languageOwner, clientSession, localization),
            _ when session.Owner is { } assignmentOwner && AssignmentPage(session.Kind) is { } assignmentKind =>
                new AccessAssignmentView(session, assignmentKind, assignmentOwner, clientSession, accessAssignments, masterApi),
            "PurchaseInventory" when session.Owner is { } inventoryOwner =>
                new PurchaseBrowseView(null, inventoryOwner, clientSession, purchasingDocuments, purchasingReads, session.Lifetime),
            _ when session.Owner is { } listOwner && DocumentKind(session.Kind, "List") is { } listKind =>
                new PurchaseBrowseView(listKind, listOwner, clientSession, purchasingDocuments, purchasingReads, session.Lifetime,
                    exports: documentExports),
            _ when session.Owner is { } editorOwner && DocumentKind(session.Kind, "Editor") is { } editorKind =>
                new PurchaseEditorView(session, editorKind, editorOwner, clientSession, purchasingDocuments, masterApi,
                    purchasingReads, sourceOrderHint),
            _ when session.Owner is { } warehouseListOwner && WarehousePageKind(session.Kind, "List") is { } warehouseList =>
                new WarehouseBrowseView(warehouseList, warehouseListOwner, clientSession, warehouseDocuments, session.Lifetime,
                    exports: documentExports),
            _ when session.Owner is { } warehouseEditorOwner && WarehousePageKind(session.Kind, "Editor") is { } warehouseEditor =>
                new WarehouseEditorView(session, warehouseEditor, warehouseEditorOwner, clientSession, warehouseDocuments, purchasingReads),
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
        if (View is AttachmentsView attachments)
        {
            session.AsyncEditor = attachments;
            changed = notify;
            attachments.Changed += changed;
        }
        if (View is PersonalProfileView profile)
        {
            session.AsyncEditor = profile;
            changed = notify;
            profile.Changed += changed;
        }
        if (View is PersonalTodoView todo)
        {
            session.AsyncEditor = todo;
            changed = notify;
            todo.Changed += changed;
        }
        if (View is AccessAssignmentView assignments)
        {
            session.AsyncEditor = assignments;
            changed = notify;
            assignments.Changed += changed;
        }
        if (View is LocalizationView locale)
        {
            session.AsyncEditor = locale;
            changed = notify;
            locale.Changed += changed;
        }
        if (View is PurchaseBrowseView browse && browse.Kind is { } kind)
        {
            browse.Opened += document => openPurchase(kind, document.Id, document.SourceOrderId(kind));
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
        if (View is WarehouseBrowseView warehouseBrowse)
            warehouseBrowse.OpenDocument += id => openWarehouse(warehouseBrowse.Kind, id);
        if (View is WarehouseEditorView warehouse)
        {
            session.AsyncEditor = warehouse;
            changed = notify;
            warehouse.Changed += changed;
            warehouse.ServerChanged += warehouseChanged;
            this.warehouseChanged = warehouseChanged;
            warehouse.OpenCanonical += id => openWarehouse(warehouse.Kind, id);
        }
        Tab.Controls.Add(View);
    }

    internal static WarehouseKind? WarehousePageKind(string page, string suffix)
    {
        foreach (var kind in WarehouseWorkflow.Kinds)
            if (page == kind + suffix) return kind;
        return null;
    }

    internal static AssignmentKind? AssignmentPage(string key) => key switch
    {
        "UserRole" => AssignmentKind.UserRole,
        "RolePermission" => AssignmentKind.RolePermission,
        "UserPermission" => AssignmentKind.UserPermission,
        _ => null
    };

    internal static string DocumentPage(PurchaseKind kind, string suffix) => (kind switch
    {
        PurchaseKind.Order => "PurchaseOrder",
        PurchaseKind.Receipt => "PurchaseReceipt",
        PurchaseKind.SalesOrder => "SalesOrder",
        PurchaseKind.Delivery => "SalesDelivery",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    }) + suffix;

    internal static PurchaseKind? DocumentKind(string page, string suffix) => page switch
    {
        _ when page == "PurchaseOrder" + suffix => PurchaseKind.Order,
        _ when page == "PurchaseReceipt" + suffix => PurchaseKind.Receipt,
        _ when page == "SalesOrder" + suffix => PurchaseKind.SalesOrder,
        _ when page == "SalesDelivery" + suffix => PurchaseKind.Delivery,
        _ => null
    };

    internal void RefreshState(PageSession session)
    {
        if (session.Kind == "Document" && session.Id != null) Tab.Text = T("Document", session.Id);
        if (View is PurchaseEditorView purchase)
        {
            Tab.Text = purchase.DocumentNumber is { } number ? T("PurchaseTab", number) :
                purchase.DocumentId != null ? T(session.Kind) : caption;
            if (session.LinkedPurchaseId != null) Tab.Text += " · " + T("PurchaseLinkedTab");
        }
        if (View is WarehouseEditorView warehouse)
        {
            Tab.Text = warehouse.DocumentNumber ?? (warehouse.DocumentId == null ? caption : T(session.Kind));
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
        if (View is AttachmentsView attachments) attachments.Changed -= changed;
        if (View is PersonalProfileView profile) profile.Changed -= changed;
        if (View is PersonalTodoView todo) todo.Changed -= changed;
        if (View is AccessAssignmentView assignments) assignments.Changed -= changed;
        if (View is LocalizationView locale) locale.Changed -= changed;
        if (View is PurchaseEditorView purchase)
        {
            purchase.Changed -= changed;
            purchase.ServerChanged -= purchaseChanged;
            purchase.OrderChanged -= orderChanged;
        }
        if (View is WarehouseEditorView warehouse)
        {
            warehouse.Changed -= changed;
            warehouse.ServerChanged -= warehouseChanged;
        }
        Tab.Tag = null;
        Tab.Dispose();
    }
}
