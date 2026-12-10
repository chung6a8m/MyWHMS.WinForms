using System;
using System.ComponentModel;
using System.Threading;
using System.Windows.Forms;
using MyWHMS.WinForms.Views;
using System.Linq;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class DocumentTests
{
    [Fact]
    public void SaveReplacesOnlyTheChosenSnapshot()
    {
        var catalog = new DocumentCatalog();
        var draft = catalog.Open(1);
        var other = catalog.Open(1);
        draft.Lines.First().Quantity = "2,50";
        Assert.True(draft.IsDirty);
        Assert.False(other.IsDirty);
        Assert.NotEqual("2,50", catalog.Open(1).Lines.First().Quantity);
        Assert.Null(catalog.Save(draft));
        Assert.False(draft.IsDirty);
        draft.Lines.First().Quantity = "2,5000";
        Assert.False(draft.IsDirty);
        draft.Lines.First().Quantity = "3";
        Assert.Equal("2,50", catalog.Open(1).Lines.First().Quantity);
        Assert.NotEqual("2,50", other.Lines.First().Quantity);
    }

    [Fact]
    public void LineIdentityAndSelectionSurviveReorderingAndDeletion()
    {
        var catalog = new DocumentCatalog();
        var draft = catalog.Open(null);
        draft.Title = "A";
        draft.Date = "29/02/2024";
        var deleted = draft.Add();
        var line = draft.Add();
        draft.Remove(deleted);
        Assert.True(line.Id > deleted.Id && deleted.Id > 0);
        Assert.False(line.Select(DocumentField.Product, 98765));
        Assert.Equal(DocumentField.Product, catalog.Save(draft)?.Field);
        Assert.Null(draft.Id);
        Assert.True(line.Select(DocumentField.Product, 2));
        Assert.True(line.Select(DocumentField.Unit, 101));
        line.Quantity = "0,0001";
        line.Price = "123456789,0123";
        Assert.Equal(12345.67890123m, draft.Total);
        Assert.Null(catalog.Save(draft));
        var saved = catalog.Open(draft.Id);
        var added = saved.Add();
        Assert.True(added.Id > line.Id);
        Assert.Equal(2, saved.Lines.OrderByDescending(x => x.Id).Last().ProductId);
        Assert.Equal(101, saved.Lines.Single(x => x.Id == line.Id).UnitId);
    }

    [Fact]
    public void MaximumSampleSizePreservesAllEightFractionalPlaces()
    {
        var draft = new DocumentDraft();
        for (int i = 0; i < 500; i++)
        {
            var line = draft.Add();
            line.Quantity = "999999999,9999";
            line.Price = "999999999,9999";
        }
        Assert.Equal(499999999999900000000.00000500m, draft.Total);
        Assert.Throws<InvalidOperationException>(() => draft.Add());
        Assert.Equal(500, draft.Lines.Count);
    }

    [Theory]
    [InlineData("1,")]
    [InlineData("1.2")]
    [InlineData("0,00001")]
    [InlineData("1234567890")]
    [InlineData("0")]
    [InlineData("")]
    public void InvalidQuantityStaysVerbatimAndCannotReplaceSavedValues(string text)
    {
        var catalog = new DocumentCatalog();
        var draft = catalog.Open(1);
        var line = draft.Lines.First();
        line.Quantity = text;
        Assert.Equal(line.Id, catalog.Save(draft)?.LineId);
        Assert.Equal(text, line.Quantity);
        Assert.Null(draft.Total);
        Assert.NotEqual(text, catalog.Open(1).Lines.First().Quantity);
    }

    [Fact]
    public void InvalidCalendarDateCannotBeSaved()
    {
        var catalog = new DocumentCatalog();
        var draft = catalog.Open(1);
        draft.Date = "29/02/2025";
        Assert.Equal(DocumentField.Date, catalog.Save(draft)?.Field);
        Assert.Equal("29/02/2025", draft.Date);
    }

    [Fact]
    public void SortedGridCommitsOnlyTheChosenLookupAndKeepsPartialInputUntilCancelled()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var catalog = new DocumentCatalog();
                var draft = catalog.Open(1);
                var second = draft.Add();
                second.Select(DocumentField.Product, 1);
                second.Select(DocumentField.Unit, 101);
                second.Quantity = "2";
                second.Price = "5";
                Assert.Null(catalog.Save(draft));
                using var host = new Form { Width = 900, Height = 600 };
                var view = new DocumentView(catalog, 1, () => { });
                host.Controls.Add(view);
                host.Show();
                var grid = Assert.IsType<DocumentGrid>(Assert.Single(view.Controls.Find("documentLines", true)));
                grid.Sort(grid.Columns["Id"], ListSortDirection.Descending);
                Assert.Equal(second.Id, grid.Rows[0].Cells[0].Value);
                grid.EditField(second.Id, DocumentField.Product);
                grid.EditingControl.Text = "SP02";
                Assert.True(grid.Pending, "Edited cell has no pending input.");
                Assert.False(view.TrySave(), "Save accepted unresolved input.");
                Assert.True(grid.HandleKey(Keys.Escape));
                Assert.False(view.IsDirty, "Esc left the original draft dirty.");
                grid.EditField(second.Id, DocumentField.Product);
                grid.EditingControl.Text = "SP02";
                Assert.True(grid.HandleKey(Keys.Down));
                Assert.True(grid.HandleKey(Keys.Enter));
                Assert.True(grid.HandleKey(Keys.Tab));
                Assert.Equal("Unit", grid.CurrentCell.OwningColumn.Name);
                Assert.True(grid.HandleKey(Keys.Shift | Keys.Tab));
                Assert.Equal("Product", grid.CurrentCell.OwningColumn.Name);
                grid.EditField(second.Id, DocumentField.Quantity);
                grid.EditingControl.Text = "1,";
                Assert.True(grid.Pending, "Edited cell has no pending input.");
                Assert.False(view.TrySave(), "Save accepted unresolved input.");
                Assert.Equal("1,", grid.EditingControl.Text);
                var title = view.Controls.Find("documentTitle", true).Single();
                title.Text += " updated";
                Assert.Contains(DocumentSample.Text("QuantityError"), view.Controls.Find("validation", true).Single().Text);
                Assert.True(grid.HandleKey(Keys.Escape));
                Assert.True(view.TrySave());
                var saved = catalog.Open(1);
                Assert.Equal(1, saved.Lines.First().ProductId);
                Assert.Equal(2, saved.Lines.Last().ProductId);
                Assert.Equal("2", saved.Lines.Last().Quantity);
            }
            catch (Exception ex) { failure = ex; }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Document grid did not close.");
        Assert.Null(failure);
    }
}
