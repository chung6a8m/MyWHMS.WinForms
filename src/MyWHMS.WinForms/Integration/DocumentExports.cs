using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static MyWHMS.WinForms.Integration.PurchasingFormat;

namespace MyWHMS.WinForms.Integration;

internal sealed class DocumentExports(NativeSession session)
{
    private const string Path = "Services/Reports/WarehouseDocumentExport/";

    internal static string Kind(PurchaseKind kind) => kind switch
    {
        PurchaseKind.Order => "PurchaseOrder",
        PurchaseKind.Receipt => "PurchaseReceipt",
        PurchaseKind.SalesOrder => "SalesOrder",
        PurchaseKind.Delivery => "SalesDelivery",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static bool Allows(SessionContext? context, PurchaseKind kind, bool detail) =>
        PurchasingDocuments.Allows(context, kind, detail ? "Retrieve" : "List") &&
        AllowedRoute(context!, Kind(kind), detail);

    internal static bool Allows(SessionContext? context, WarehouseKind kind, bool detail) =>
        WarehouseDocuments.Allows(context, kind, detail ? "Retrieve" : "List") &&
        AllowedRoute(context!, WarehouseRoute(kind, detail), detail);

    internal static bool AllowsReceiptHistory(SessionContext? context) =>
        WarehouseDocuments.Allows(context, WarehouseKind.WarehouseTransfer, "Retrieve") &&
        AllowedRoute(context!, "TransferReceipt", true);

    internal Task<BackendFile> ListAsync(SessionContext context, PurchaseKind kind, string? filter, CancellationToken token)
    {
        Demand(Allows(context, kind, false));
        return ListAsync(context, Kind(kind), filter, kind.IsOrder() ? "OrderDate" : "DocumentDate", token);
    }

    internal Task<BackendFile> ListAsync(SessionContext context, WarehouseKind kind, string? filter, CancellationToken token)
    {
        Demand(Allows(context, kind, false));
        return ListAsync(context, WarehouseRoute(kind, false), filter, "DocumentDate", token);
    }

    internal Task<BackendFile> DetailAsync(SessionContext context, PurchaseKind kind, PurchaseDocument row, CancellationToken token)
    {
        Demand(Allows(context, kind, true) && PurchasingDocuments.InScope(context, row.WarehouseId));
        return DetailAsync(context, Kind(kind), row.Id, row.Revision, token);
    }

    internal Task<BackendFile> DetailAsync(SessionContext context, WarehouseKind kind, WarehouseHeader row, CancellationToken token)
    {
        Demand(Allows(context, kind, true) && WarehouseDocuments.ValidHeader(context, kind, row));
        return DetailAsync(context, WarehouseRoute(kind, true), row.Id, row.Revision, token);
    }

    internal Task<BackendFile> ReceiptAsync(SessionContext context, WarehouseDetail transfer, TransferReceipt receipt, CancellationToken token)
    {
        Demand(AllowsReceiptHistory(context) && WarehouseDocuments.InScope(context, transfer.Warehouses(WarehouseKind.WarehouseTransfer)) &&
            transfer.ReceiptHistory.Contains(receipt));
        return DetailAsync(context, "TransferReceipt", transfer.Header.Id, receipt.Revision, token);
    }

    private Task<BackendFile> ListAsync(SessionContext context, string kind, string? filter, string date, CancellationToken token) =>
        session.ReadAsync(context, (client, account) => client.FileAsync(Route(kind, false), account,
            new { ContainsText = filter, Sort = new[] { date + " DESC", "Id DESC" } }, true, token));

    private Task<BackendFile> DetailAsync(SessionContext context, string kind, string id, string revision, CancellationToken token)
    {
        if (Identity(id) == 0 || Identity(revision) == 0) throw new BackendException(BackendFailure.Validation);
        return session.ReadAsync(context, (client, account) => client.FileAsync(Route(kind, true), account,
            new { Id = id, Revision = revision }, true, token));
    }

    private static string WarehouseRoute(WarehouseKind kind, bool detail) => kind == WarehouseKind.WarehouseTransfer && detail
        ? "TransferDispatch" : kind.ToString();

    private static bool AllowedRoute(SessionContext context, string kind, bool detail) =>
        context.HasPermission("Warehouse:Export") && !context.IsDenied(Route(kind, detail));

    private static string Route(string kind, bool detail) => Path + kind + (detail ? "/DetailExcel" : "/ListExcel");

    private static void Demand(bool allowed)
    {
        if (!allowed) throw new BackendException(BackendFailure.Denied);
    }
}
