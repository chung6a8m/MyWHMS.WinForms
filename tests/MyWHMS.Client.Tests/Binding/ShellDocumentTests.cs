using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Krypton.Navigator;
using Krypton.Ribbon;
using Krypton.Toolkit;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Binding;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class ShellDocumentTests
{
    private static TControl Find<TControl>(Control page, string name) where TControl : Control =>
        Assert.IsType<TControl>(Assert.Single(page.Controls.Find(name, true)));

    private static DocumentGrid Grid(KryptonPage page) => Find<DocumentGrid>(page, "documentLines");

    private static DocumentLine Line(KryptonPage page) =>
        Assert.IsType<DocumentLine>(Assert.Single(Grid(page).Rows.Cast<DataGridViewRow>()).Tag);

    private static KryptonPage OpenRecord(KryptonNavigator tabs, KryptonRibbonGroupButton documents, int id)
    {
        documents.PerformClick();
        var list = tabs.SelectedPage!;
        var records = Find<KryptonListView>(list, "records");
        records.Items.Cast<ListViewItem>().Single(item => id.Equals(item.Tag)).Selected = true;
        Find<KryptonButton>(list, "openRecord").PerformClick();
        Assert.NotSame(list, tabs.SelectedPage);
        Assert.Equal(id, Assert.IsType<PageSession>(tabs.SelectedPage!.Tag).Id);
        return tabs.SelectedPage;
    }

    private static IEnumerable<KryptonButton> Buttons(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(child => child is KryptonButton button
            ? new[] { button } : Buttons(child));

    private static void FillDraft(KryptonPage page, string title, string product, string quantity)
    {
        Find<KryptonTextBox>(page, "documentTitle").Text = title;
        Find<KryptonTextBox>(page, "documentDate").Text = "12/12/2026";
        var grid = Grid(page);
        Buttons(page).Single(b => b.Text == DocumentSample.Text("Add")).PerformClick();
        int lineId = Line(page).Id;
        void Choose(DocumentField field, string query)
        {
            grid.EditField(lineId, field);
            grid.EditingControl.Text = query;
            Assert.True(grid.HandleKey(Keys.Down));
            Assert.True(grid.HandleKey(Keys.Enter));
        }
        Choose(DocumentField.Product, product);
        Choose(DocumentField.Unit, "kg");
        grid.EditField(lineId, DocumentField.Quantity);
        grid.EditingControl.Text = quantity;
        Assert.True(grid.HandleKey(Keys.Tab));
        grid.EditField(lineId, DocumentField.Price);
        grid.EditingControl.Text = "125,50";
        Assert.True(grid.HandleKey(Keys.Enter));
    }

    private static void AssertValues(KryptonPage page, string title, int productId, string quantity)
    {
        Assert.Equal(title, Find<KryptonTextBox>(page, "documentTitle").Text);
        var line = Line(page);
        Assert.Equal(productId, line.ProductId);
        Assert.Equal(101, line.UnitId);
        Assert.Equal(quantity, line.Quantity);
        Assert.Equal("125,50", line.Price);
    }

    [Fact]
    public void SavingConcurrentDraftsPromotesOnlyTheActiveTabAndReopensIndependentSnapshots()
    {
        ShellTests.RunShell((_, _, tabs, button) =>
        {
            var records = Find<KryptonListView>(tabs.SelectedPage!, "records");
            int initialCount = records.Items.Count;
            button("New").PerformClick();
            var a = tabs.SelectedPage!;
            FillDraft(a, "Phiếu A", "SP01", "2,5");
            button("New").PerformClick();
            var b = tabs.SelectedPage!;
            Assert.NotSame(a, b);
            FillDraft(b, "Phiếu B", "SP03", "7");

            int SaveCurrent(KryptonPage page, string title, int expectedCount)
            {
                Assert.Same(page, tabs.SelectedPage);
                var session = Assert.IsType<PageSession>(page.Tag);
                Assert.Null(session.Id);
                Assert.True(button("Save").Enabled);
                button("Save").PerformClick();
                Assert.Same(page, tabs.SelectedPage);
                int id = Assert.IsType<int>(session.Id);
                Assert.True(id > 0);
                Assert.Equal(id, Assert.IsType<DocumentView>(session.Editor).DocumentId);
                Assert.Equal(T("Document", id), page.Text);
                Assert.False(session.Editor!.IsDirty);
                Assert.False(button("Save").Enabled);
                Assert.Equal(expectedCount, records.Items.Count);
                var item = records.Items.Cast<ListViewItem>().Single(row => id.Equals(row.Tag));
                Assert.Equal(title, item.SubItems[1].Text);
                Assert.Same(page, OpenRecord(tabs, button("Documents"), id));
                Assert.Equal(3, tabs.Pages.Count);
                return id;
            }

            tabs.SelectedPage = a;
            int idA = SaveCurrent(a, "Phiếu A", initialCount + 1);
            AssertValues(a, "Phiếu A", 1, "2,5");
            tabs.SelectedPage = b;
            AssertValues(b, "Phiếu B", 3, "7");
            Assert.EndsWith("*", b.Text);
            int idB = SaveCurrent(b, "Phiếu B", initialCount + 2);
            Assert.NotEqual(idA, idB);
            button("Close").PerformClick();
            tabs.SelectedPage = a;
            button("Close").PerformClick();
            Assert.True(a.IsDisposed && b.IsDisposed);
            AssertValues(OpenRecord(tabs, button("Documents"), idA), "Phiếu A", 1, "2,5");
            AssertValues(OpenRecord(tabs, button("Documents"), idB), "Phiếu B", 3, "7");
        });
    }

    private static void CloseWith(KryptonRibbonGroupButton close, DialogResult choice)
    {
        using var timer = new System.Windows.Forms.Timer { Interval = 20 };
        timer.Tick += (_, _) =>
        {
            if (Application.OpenForms.OfType<CloseDialog>().SingleOrDefault() is not { } prompt) return;
            timer.Stop();
            Buttons(prompt).Single(b => b.DialogResult == choice).PerformClick();
        };
        timer.Start();
        close.PerformClick();
        Assert.False(timer.Enabled, "Closing the dirty document did not prompt.");
    }

    [Theory]
    [InlineData("Quantity", "1,")]
    [InlineData("Product", "SP02")]
    public void PendingCellSurvivesTabSwitchAndRejectedSavesUntilTargetedDiscard(string column, string input)
    {
        ShellTests.RunShell((_, _, tabs, button) =>
        {
            var documents = button("Documents");
            var a = OpenRecord(tabs, documents, 1);
            var b = OpenRecord(tabs, documents, 2);
            var titleB = Find<KryptonTextBox>(b, "documentTitle");
            string originalB = titleB.Text;
            titleB.Text = "Unsaved B";
            tabs.SelectedPage = a;
            string originalA = Find<KryptonTextBox>(a, "documentTitle").Text;
            var grid = Grid(a);
            var field = (DocumentField)Enum.Parse(typeof(DocumentField), column);
            grid.EditField(Line(a).Id, field);
            grid.EditingControl.Text = input;
            tabs.SelectedPage = b;
            Assert.Same(b, tabs.SelectedPage);
            Assert.True(titleB.Focus());
            tabs.SelectedPage = a;

            void CheckPending(bool rejected)
            {
                Assert.Same(a, tabs.SelectedPage);
                Assert.Equal(3, tabs.Pages.Count);
                Assert.Equal(1, Assert.IsType<PageSession>(a.Tag).Id);
                Assert.Equal(1, Line(a).ProductId);
                Assert.Equal("1", Line(a).Quantity);
                Assert.True(button("Save").Enabled);
                Assert.Equal(column, grid.CurrentCell.OwningColumn.Name);
                Assert.True(grid.IsCurrentCellInEditMode);
                Assert.Equal(input, grid.EditingControl.Text);
                Assert.Equal("Unsaved B", titleB.Text);
                Assert.EndsWith("*", b.Text);
                if (!rejected) return;
                Assert.True(grid.EditingControl.ContainsFocus);
                Assert.Contains(DocumentSample.Text(column + "Error"), Assert.Single(a.Controls.Find("validation", true)).Text);
            }

            CheckPending(false);
            var titleA = Find<KryptonTextBox>(a, "documentTitle");
            Assert.True(titleA.Focus());
            button("Save").PerformClick();
            CheckPending(true);
            Assert.True(titleA.Focus());
            CloseWith(button("Close"), DialogResult.Yes);
            CheckPending(true);
            CloseWith(button("Close"), DialogResult.Cancel);
            CheckPending(false);
            CloseWith(button("Close"), DialogResult.No);
            Assert.True(a.IsDisposed);
            Assert.Equal(2, tabs.Pages.Count);
            Assert.Same(b, OpenRecord(tabs, documents, 2));
            Assert.Equal("Unsaved B", titleB.Text);
            Assert.True(button("Save").Enabled);
            var reopened = OpenRecord(tabs, documents, 1);
            Assert.Equal(originalA, Find<KryptonTextBox>(reopened, "documentTitle").Text);
            Assert.Equal(1, Line(reopened).ProductId);
            Assert.Equal("1", Line(reopened).Quantity);
            Assert.False(button("Save").Enabled);
            tabs.SelectedPage = b;
            CloseWith(button("Close"), DialogResult.No);
            var savedB = OpenRecord(tabs, documents, 2);
            Assert.Equal(originalB, Find<KryptonTextBox>(savedB, "documentTitle").Text);
            Assert.Equal(2, Line(savedB).ProductId);
            Assert.Equal("1", Line(savedB).Quantity);
        });
    }
}
