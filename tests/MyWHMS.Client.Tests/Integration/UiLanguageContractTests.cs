using System;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class UiLanguageContractTests
{
    [Fact]
    public async Task BilingualEditorInputProducesTheSameExactPurchasingAndWarehouseBodies()
    {
        var originalUi = CultureInfo.CurrentUICulture;
        var originalRegional = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var vietnamese = await Requests("vi-VN");
            var english = await Requests("en-US");
            Assert.Equal(vietnamese, english);
            Assert.Equal("fr-FR", CultureInfo.CurrentCulture.Name);
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalUi;
            CultureInfo.CurrentCulture = originalRegional;
        }
    }

    private static async Task<(string Purchase, string Warehouse)> Requests(string language)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var purchasing = new PurchasingDocuments(session);
        var editor = new PurchaseEditor(PurchaseKind.Order, "9007199254740993", context.Binding,
            session, purchasing, CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(PurchasingDocumentTests.Detail()));
        await editor.RefreshAsync(false);
        var line = Assert.Single(editor.Lines);

        editor.Date = "01/12/2026";
        line.Price = "0,000001";
        line.Quantity = "1,";
        await editor.Save.ExecuteAsync(null);
        Assert.Equal("1,", line.Quantity);
        Assert.Equal(line.Id, editor.InvalidLine);
        line.Quantity = "9999999999999,123456";
        var order = fixture.Reply(HttpFixture.Json("{}"));
        await editor.Save.ExecuteAsync(null);
        var purchase = await order;
        Assert.EndsWith("/PurchaseOrder/Update", purchase.Line);
        Assert.False(purchase.Headers.ContainsKey("Accept-Language"));
        using (var json = JsonDocument.Parse(purchase.Body))
        {
            var body = json.RootElement;
            Assert.Equal("9007199254740993", body.GetProperty("Id").GetString());
            Assert.Equal("3", body.GetProperty("Revision").GetString());
            Assert.Equal("2026-12-01", body.GetProperty("OrderDate").GetString());
            var sentLine = Assert.Single(body.GetProperty("Lines").EnumerateArray());
            Assert.Equal("9007199254740995", sentLine.GetProperty("LineId").GetString());
            Assert.Equal("9999999999999.123456", sentLine.GetProperty("Quantity").GetString());
            Assert.Equal("0.000001", sentLine.GetProperty("UnitPrice").GetString());
        }

        var vn = CultureInfo.GetCultureInfo("vi-VN");
        Assert.Null(PurchasingFormat.InputDecimal("1,", vn, false));
        var adjustment = new AdjustmentSave(null, null, AdjustmentKind.Positive, WarehouseWorkflow.Date("01/12/2026")!,
            null, "fixture", [new AdjustmentLineInput(2, 9, 5, PurchasingFormat.InputDecimal("1,25", vn, false)!,
                PurchasingFormat.InputDecimal("0,000001", vn, true))]);
        var warehouseResponse = fixture.Reply(HttpFixture.Json("""{"Id":"9007199254740997","Revision":"1","State":1}"""));
        await new WarehouseDocuments(session).SendAsync(context,
            new WarehouseCommand(WarehouseKind.StockAdjustment, WarehouseAction.Create, adjustment, [2]), CancellationToken.None);
        var warehouse = await warehouseResponse;
        Assert.EndsWith("/StockAdjustment/Create", warehouse.Line);
        Assert.False(warehouse.Headers.ContainsKey("Accept-Language"));
        using (var json = JsonDocument.Parse(warehouse.Body))
        {
            var body = json.RootElement;
            Assert.Equal("2026-12-01", body.GetProperty("DocumentDate").GetString());
            var sentLine = Assert.Single(body.GetProperty("Lines").EnumerateArray());
            Assert.Equal("1.25", sentLine.GetProperty("Quantity").GetString());
            Assert.Equal("0.000001", sentLine.GetProperty("BaseUnitCost").GetString());
        }
        return (purchase.Body, warehouse.Body);
    }
}
