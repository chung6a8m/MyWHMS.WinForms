using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using MyWHMS.WinForms.Integration;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

public sealed partial class FirstFlowTests
{
    [Fact(Timeout = 90000)]
    public async Task CustomerMastersExportFilteredNativeWorkbooksAndRespectDeleteDependencies()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        string name = fixture.Marker + " Tiếng Việt";
        string unrelated = fixture.Marker + " Khác";
        const string phone = "0101234567";
        var groups = MasterDefinitions.CustomerGroup;
        var categories = MasterDefinitions.CustomerCategory;
        var customers = MasterDefinitions.Customer;
        var contacts = MasterDefinitions.CustomerContact;
        int group = await fixture.Create(groups, name);
        for (int index = 1; index <= 25; index++) await fixture.Create(groups, name + " " + index);
        await fixture.Create(groups, unrelated);
        int category = await fixture.Create(categories, name);
        int customer = await fixture.Create(customers, name, ("CustomerGroupId", group), ("CustomerCategoryId", category),
            ("Street", "1 Trial"), ("City", "Hà Nội"), ("State", "Hà Nội"), ("ZipCode", "10000"),
            ("PhoneNumber", phone), ("EmailAddress", "customer@example.test"));
        int contact = await fixture.Create(contacts, name, ("CustomerId", customer), ("JobTitle", "Điều phối"),
            ("PhoneNumber", phone), ("EmailAddress", "contact@example.test"));

        foreach (var definition in MasterDefinitions.Sales)
        {
            var file = await fixture.ExportMaster(definition, name);
            var cells = WorkbookText(file);
            Assert.Contains(name, cells);
            Assert.DoesNotContain(unrelated, cells);
            if (definition == groups)
                Assert.Equal(26, cells.Distinct().Count(cell => cell.StartsWith(name, System.StringComparison.Ordinal)));
            if (definition == customers || definition == contacts)
                Assert.Contains(phone, cells);
        }

        var reader = await fixture.CreateOperatorAsync("MasterData:Read");
        using (var session = new NativeSession(fixture.Endpoint))
        {
            var context = await session.SignInAsync(reader.Username, reader.Password, fixture.Token);
            var api = new PurchasingMasterApi(session, new PurchasingReads(session));
            Assert.Contains(name, WorkbookText(await api.ExportAsync(context, contacts, name, fixture.Token)));
            var denied = await Assert.ThrowsAsync<BackendException>(() => api.DeleteAsync(context, contacts, contact, fixture.Token));
            Assert.Equal(BackendFailure.Denied, denied.Failure);
        }

        var dependency = await Assert.ThrowsAsync<BackendException>(() => fixture.DeleteMaster(groups, group));
        Assert.Equal("RelatedRecordExist", dependency.Code);
        Assert.Equal(group, (await fixture.Master(customers, customer)).CustomerGroupId);
        foreach (var (definition, id) in new[] { (contacts, contact), (customers, customer), (groups, group), (categories, category) })
        {
            Assert.False(await fixture.DeleteMaster(definition, id));
            var unavailable = await Assert.ThrowsAsync<BackendException>(() => fixture.Master(definition, id));
            Assert.Equal("EntityNotFound", unavailable.Code);
        }
    }

    private static string[] WorkbookText(BackendFile file)
    {
        using var stream = new MemoryStream(file.Content, writable: false);
        using var archive = new ZipArchive(stream);
        return archive.Entries.Where(entry => entry.FullName == "xl/sharedStrings.xml" ||
                entry.FullName.StartsWith("xl/worksheets/sheet", System.StringComparison.Ordinal))
            .SelectMany(entry =>
            {
                using var xml = entry.Open();
                return XDocument.Load(xml).Descendants().Where(element => element.Name.LocalName == "t")
                    .Select(element => element.Value);
            }).ToArray();
    }
}
