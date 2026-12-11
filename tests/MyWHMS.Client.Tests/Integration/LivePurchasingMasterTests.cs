using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "LivePurchasingMaster")]
public sealed class LivePurchasingMasterTests
{
    [Fact(Timeout = 90000)]
    public async Task NativeMasterDataRoundTripAgainstAnIsolatedBackend()
    {
        var token = TestContext.Current.CancellationToken;
        var endpoint = TrialEndpoint();
        using var session = new NativeSession(endpoint);
        var context = await session.SignInAsync(Required("USER"), Required("PASSWORD"), token);
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        string marker = "WF03-" + Guid.NewGuid().ToString("N").Substring(0, 8);

        Task<MasterRow> Get(MasterDefinition definition, int id) => api.RetrieveAsync(context, definition, id, token);
        Task<int> Save(MasterDefinition definition, int? id, params (string, object)[] fields) =>
            api.SaveAsync(context, definition, new MasterChange(id, fields.ToDictionary(pair => pair.Item1,
                pair => (object?)pair.Item2, StringComparer.Ordinal)), token);
        Task<int> CreateNamed(MasterDefinition definition) => Save(definition, null, ("Name", marker));
        Task<LookupPage> List(MasterDefinition definition, string? search = null) =>
            api.ListAsync(context, definition, search, 0, 25, token);

        int warehouse = await CreateNamed(MasterDefinitions.Warehouse);
        context = await session.RefreshAsync(true, token);
        Assert.Contains(context.Warehouses, w => w.Id == warehouse);
        Assert.Equal(marker, (await Get(MasterDefinitions.Warehouse, warehouse)).Name);
        int unit = await CreateNamed(MasterDefinitions.UnitMeasure);
        int otherUnit = await Save(MasterDefinitions.UnitMeasure, null, ("Name", marker + " quy đổi"));
        int group = await CreateNamed(MasterDefinitions.ProductGroup);
        int product = await Save(MasterDefinitions.Product, null, ("Name", marker), ("Physical", true),
            ("UnitPriceText", "9999999999999.999999"), ("BaseUnitMeasureId", unit), ("ProductGroupId", group));
        var productRow = await Get(MasterDefinitions.Product, product);
        Assert.Equal("9999999999999.999999", productRow.UnitPriceText);
        Assert.False(string.IsNullOrWhiteSpace(productRow.Number));
        Assert.Equal(unit, productRow.BaseUnitMeasureId);
        Assert.Equal(marker, productRow.BaseUnitMeasureName);
        var foundProduct = Assert.Single((await api.LookupAsync(context, MasterDefinitions.Product, marker, 0, 25, token)).Items);
        Assert.Equal(product, foundProduct.Id);
        Assert.Equal(productRow.Number, foundProduct.Number);

        int conversion = await Save(MasterDefinitions.Conversion, null, ("ProductId", product),
            ("UnitMeasureId", otherUnit), ("FactorText", "9999999999.999999999"));
        Assert.Equal("9999999999.999999999", (await Get(MasterDefinitions.Conversion, conversion)).FactorText);
        Assert.Equal(conversion, Assert.Single((await List(MasterDefinitions.Conversion, productRow.Number)).Items).Id);
        Assert.Equal(conversion, await Save(MasterDefinitions.Conversion, conversion, ("FactorText", "0.000000001")));
        Assert.Equal("0.000000001", (await Get(MasterDefinitions.Conversion, conversion)).FactorText);

        int category = await CreateNamed(MasterDefinitions.VendorCategory);
        int vendorGroup = await CreateNamed(MasterDefinitions.VendorGroup);
        int vendor = await Save(MasterDefinitions.Vendor, null, ("Name", marker), ("Street", "1 Main"),
            ("City", "Hà Nội"), ("State", "Hà Nội"), ("ZipCode", "10000"), ("PhoneNumber", "0101234567"),
            ("EmailAddress", "wf03@example.test"), ("VendorCategoryId", category), ("VendorGroupId", vendorGroup));
        var vendorRow = await Get(MasterDefinitions.Vendor, vendor);
        int contact = await Save(MasterDefinitions.VendorContact, null, ("Name", marker), ("VendorId", vendor),
            ("JobTitle", "Mua hàng"), ("PhoneNumber", "0101234567"), ("EmailAddress", "contact@example.test"));
        var contactRow = await Get(MasterDefinitions.VendorContact, contact);
        Assert.Equal(vendor, contactRow.VendorId);
        Assert.Equal(vendorRow.Number, contactRow.VendorNumber);

        int tax = await Save(MasterDefinitions.Tax, null, ("Name", marker), ("PercentageText", "7.123456"));
        Assert.Equal("7.123456", (await Get(MasterDefinitions.Tax, tax)).PercentageText);
        int company = Assert.Single((await List(MasterDefinitions.Company)).Items).Id;
        Assert.Equal(company, await Save(MasterDefinitions.Company, company, ("Description", marker)));
        Assert.Equal(marker, (await Get(MasterDefinitions.Company, company)).Description);
        var sequences = await List(MasterDefinitions.NumberSequence);
        Assert.NotEmpty(sequences.Items);
        var sequence = await Get(MasterDefinitions.NumberSequence, sequences.Items[0].Id);
        Assert.False(string.IsNullOrWhiteSpace(sequence.SequenceKey));
        Assert.NotNull(sequence.LastValue);

        foreach (var definition in MasterDefinitions.Purchasing.Where(definition => definition != MasterDefinitions.Conversion &&
            definition != MasterDefinitions.Company && definition != MasterDefinitions.NumberSequence))
            Assert.NotEmpty((await List(definition, marker)).Items);
    }

    [Fact(Timeout = 45000)]
    public async Task ScopedUserCanBrowseSharedMasterDataWithNoWarehouseOrWriteWidening()
    {
        var token = TestContext.Current.CancellationToken;
        using var session = new NativeSession(TrialEndpoint());
        var context = await session.SignInAsync(Required("SCOPED_USER"), Required("SCOPED_PASSWORD"), token);
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        int visible = Assert.Single(context.Warehouses).Id;

        var list = await api.ListAsync(context, MasterDefinitions.Warehouse, null, 0, 25, token);
        Assert.Equal(visible, Assert.Single(list.Items).Id);
        Assert.NotEmpty((await api.LookupAsync(context, MasterDefinitions.UnitMeasure, null, 0, 25, token)).Items);
        Assert.False(MasterDefinitions.Warehouse.CanSave(context, null));
        var denied = await Assert.ThrowsAsync<BackendException>(() => api.SaveAsync(context, MasterDefinitions.UnitMeasure,
            new MasterChange(null, new Dictionary<string, object?> { ["Name"] = "WF03-not-authorized" }), token));
        Assert.Equal(BackendFailure.Denied, denied.Failure);
        denied = await Assert.ThrowsAsync<BackendException>(() =>
            api.ListAsync(context, MasterDefinitions.Company, null, 0, 25, token));
        Assert.Equal(BackendFailure.Denied, denied.Failure);
    }

    private static Uri TrialEndpoint()
    {
        var uri = new Uri(Required("URL"));
        if (!uri.IsLoopback || Required("DISPOSABLE") != "1")
            throw new InvalidOperationException("Live WF-03 writes require an explicitly disposable loopback fixture.");
        return uri;
    }

    private static string Required(string name) =>
        Environment.GetEnvironmentVariable("MYWHMS_WF03_TRIAL_" + name) is { Length: > 0 } value
            ? value : throw new InvalidOperationException("Missing disposable WF-03 fixture setting " + name);
}
