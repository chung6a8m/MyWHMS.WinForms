#nullable disable

namespace MyWHMS.WinForms.Views;

partial class WorkbenchForm
{
    private System.ComponentModel.IContainer components = null;
    private Krypton.Toolkit.KryptonPanel contentPanel;
    private Krypton.Toolkit.KryptonWrapLabel configurationStatus;
    private Krypton.Navigator.KryptonNavigator navigator;
    private Krypton.Navigator.KryptonPage previewPage;
    private Krypton.Navigator.KryptonPage informationPage;
    private Krypton.Toolkit.KryptonTableLayoutPanel pageLayout;
    private Krypton.Toolkit.KryptonPanel inputScrollHost;
    private Krypton.Toolkit.KryptonTableLayoutPanel inputTable;
    private Krypton.Toolkit.KryptonLabel sampleTextLabel;
    private Krypton.Toolkit.KryptonTextBox sampleTextBox;
    private Krypton.Toolkit.KryptonLabel quantityLabel;
    private Krypton.Toolkit.KryptonNumericUpDown sampleQuantity;
    private Krypton.Toolkit.KryptonLabel selectionLabel;
    private Krypton.Toolkit.KryptonComboBox sampleSelection;
    private Krypton.Toolkit.KryptonLabel dateLabel;
    private Krypton.Toolkit.KryptonDateTimePicker sampleDate;
    private Krypton.Toolkit.KryptonWrapLabel sampleHelp;
    private Krypton.Toolkit.KryptonListView sampleList;
    private System.Windows.Forms.ColumnHeader controlColumn;
    private System.Windows.Forms.ColumnHeader purposeColumn;
    private Krypton.Toolkit.KryptonButton resetButton;
    private Krypton.Toolkit.KryptonWrapLabel informationText;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DetachBindings();
            components?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(WorkbenchForm));
			this.contentPanel = new Krypton.Toolkit.KryptonPanel();
			this.navigator = new Krypton.Navigator.KryptonNavigator();
			this.previewPage = new Krypton.Navigator.KryptonPage();
			this.pageLayout = new Krypton.Toolkit.KryptonTableLayoutPanel();
			this.inputScrollHost = new Krypton.Toolkit.KryptonPanel();
			this.inputTable = new Krypton.Toolkit.KryptonTableLayoutPanel();
			this.sampleTextLabel = new Krypton.Toolkit.KryptonLabel();
			this.sampleTextBox = new Krypton.Toolkit.KryptonTextBox();
			this.quantityLabel = new Krypton.Toolkit.KryptonLabel();
			this.sampleQuantity = new Krypton.Toolkit.KryptonNumericUpDown();
			this.selectionLabel = new Krypton.Toolkit.KryptonLabel();
			this.sampleSelection = new Krypton.Toolkit.KryptonComboBox();
			this.dateLabel = new Krypton.Toolkit.KryptonLabel();
			this.sampleDate = new Krypton.Toolkit.KryptonDateTimePicker();
			this.sampleHelp = new Krypton.Toolkit.KryptonWrapLabel();
			this.sampleList = new Krypton.Toolkit.KryptonListView();
			this.controlColumn = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
			this.purposeColumn = ((System.Windows.Forms.ColumnHeader)(new System.Windows.Forms.ColumnHeader()));
			this.resetButton = new Krypton.Toolkit.KryptonButton();
			this.informationPage = new Krypton.Navigator.KryptonPage();
			this.informationText = new Krypton.Toolkit.KryptonWrapLabel();
			this.configurationStatus = new Krypton.Toolkit.KryptonWrapLabel();
			((System.ComponentModel.ISupportInitialize)(this.contentPanel)).BeginInit();
			this.contentPanel.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this.navigator)).BeginInit();
			this.navigator.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this.previewPage)).BeginInit();
			this.previewPage.SuspendLayout();
			this.pageLayout.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this.inputScrollHost)).BeginInit();
			this.inputScrollHost.SuspendLayout();
			this.inputTable.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this.sampleSelection)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.informationPage)).BeginInit();
			this.informationPage.SuspendLayout();
			this.SuspendLayout();
			//
			// contentPanel
			//
			this.contentPanel.Controls.Add(this.navigator);
			this.contentPanel.Controls.Add(this.configurationStatus);
			resources.ApplyResources(this.contentPanel, "contentPanel");
			this.contentPanel.Name = "contentPanel";
			//
			// navigator
			//
			this.navigator.Button.CloseButtonAction = Krypton.Navigator.CloseButtonAction.None;
			this.navigator.Button.CloseButtonDisplay = Krypton.Navigator.ButtonDisplay.Hide;
			resources.ApplyResources(this.navigator, "navigator");
			this.navigator.Pages.AddRange(new Krypton.Navigator.KryptonPage[] {
            this.previewPage,
            this.informationPage});
			this.navigator.SelectedIndex = 0;
			//
			// previewPage
			//
			this.previewPage.AutoHiddenSlideSize = new System.Drawing.Size(200, 200);
			this.previewPage.Controls.Add(this.pageLayout);
			this.previewPage.Flags = 65534;
			this.previewPage.LastVisibleSet = true;
			resources.ApplyResources(this.previewPage, "previewPage");
			this.previewPage.Name = "previewPage";
			this.previewPage.UniqueName = "foundation-preview";
			//
			// pageLayout
			//
			resources.ApplyResources(this.pageLayout, "pageLayout");
			this.pageLayout.Controls.Add(this.inputScrollHost, 0, 0);
			this.pageLayout.Controls.Add(this.sampleList, 0, 1);
			this.pageLayout.Controls.Add(this.resetButton, 0, 2);
			this.pageLayout.Name = "pageLayout";
			//
			// inputScrollHost
			//
			resources.ApplyResources(this.inputScrollHost, "inputScrollHost");
			this.inputScrollHost.Controls.Add(this.inputTable);
			this.inputScrollHost.Name = "inputScrollHost";
			//
			// inputTable
			//
			resources.ApplyResources(this.inputTable, "inputTable");
			this.inputTable.Controls.Add(this.sampleTextLabel, 0, 0);
			this.inputTable.Controls.Add(this.sampleTextBox, 1, 0);
			this.inputTable.Controls.Add(this.quantityLabel, 0, 1);
			this.inputTable.Controls.Add(this.sampleQuantity, 1, 1);
			this.inputTable.Controls.Add(this.selectionLabel, 0, 2);
			this.inputTable.Controls.Add(this.sampleSelection, 1, 2);
			this.inputTable.Controls.Add(this.dateLabel, 0, 3);
			this.inputTable.Controls.Add(this.sampleDate, 1, 3);
			this.inputTable.Controls.Add(this.sampleHelp, 0, 4);
			this.inputTable.GrowStyle = System.Windows.Forms.TableLayoutPanelGrowStyle.FixedSize;
			this.inputTable.Name = "inputTable";
			//
			// sampleTextLabel
			//
			resources.ApplyResources(this.sampleTextLabel, "sampleTextLabel");
			this.sampleTextLabel.Name = "sampleTextLabel";
			this.sampleTextLabel.Values.Text = resources.GetString("sampleTextLabel.Values.Text");
			//
			// sampleTextBox
			//
			resources.ApplyResources(this.sampleTextBox, "sampleTextBox");
			this.sampleTextBox.Name = "sampleTextBox";
			//
			// quantityLabel
			//
			resources.ApplyResources(this.quantityLabel, "quantityLabel");
			this.quantityLabel.Name = "quantityLabel";
			this.quantityLabel.Values.Text = resources.GetString("quantityLabel.Values.Text");
			//
			// sampleQuantity
			//
			resources.ApplyResources(this.sampleQuantity, "sampleQuantity");
			this.sampleQuantity.AllowDecimals = true;
			this.sampleQuantity.DecimalPlaces = 2;
			this.sampleQuantity.Increment = new decimal(new int[] {
            5,
            0,
            0,
            65536});
			this.sampleQuantity.Maximum = new decimal(new int[] {
            1000000,
            0,
            0,
            0});
			this.sampleQuantity.Name = "sampleQuantity";
			//
			// selectionLabel
			//
			resources.ApplyResources(this.selectionLabel, "selectionLabel");
			this.selectionLabel.Name = "selectionLabel";
			this.selectionLabel.Values.Text = resources.GetString("selectionLabel.Values.Text");
			//
			// sampleSelection
			//
			resources.ApplyResources(this.sampleSelection, "sampleSelection");
			this.sampleSelection.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
			this.sampleSelection.Items.AddRange(new object[] {
            resources.GetString("sampleSelection.Items"),
            resources.GetString("sampleSelection.Items1")});
			this.sampleSelection.Name = "sampleSelection";
			//
			// dateLabel
			//
			resources.ApplyResources(this.dateLabel, "dateLabel");
			this.dateLabel.Name = "dateLabel";
			this.dateLabel.Values.Text = resources.GetString("dateLabel.Values.Text");
			//
			// sampleDate
			//
			resources.ApplyResources(this.sampleDate, "sampleDate");
			this.sampleDate.Format = System.Windows.Forms.DateTimePickerFormat.Short;
			this.sampleDate.Name = "sampleDate";
			//
			// sampleHelp
			//
			this.inputTable.SetColumnSpan(this.sampleHelp, 2);
			resources.ApplyResources(this.sampleHelp, "sampleHelp");
			this.sampleHelp.Name = "sampleHelp";
			//
			// sampleList
			//
			resources.ApplyResources(this.sampleList, "sampleList");
			this.sampleList.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this.controlColumn,
            this.purposeColumn});
			this.sampleList.FullRowSelect = true;
			this.sampleList.HideSelection = false;
			this.sampleList.Items.AddRange(new System.Windows.Forms.ListViewItem[] {
            ((System.Windows.Forms.ListViewItem)(resources.GetObject("sampleList.Items"))),
            ((System.Windows.Forms.ListViewItem)(resources.GetObject("sampleList.Items1"))),
            ((System.Windows.Forms.ListViewItem)(resources.GetObject("sampleList.Items2")))});
			this.sampleList.MultiSelect = false;
			this.sampleList.Name = "sampleList";
			this.sampleList.View = System.Windows.Forms.View.Details;
			//
			// controlColumn
			//
			resources.ApplyResources(this.controlColumn, "controlColumn");
			//
			// purposeColumn
			//
			resources.ApplyResources(this.purposeColumn, "purposeColumn");
			//
			// resetButton
			//
			resources.ApplyResources(this.resetButton, "resetButton");
			this.resetButton.Name = "resetButton";
			this.resetButton.Values.Text = resources.GetString("resetButton.Values.Text");
			//
			// informationPage
			//
			this.informationPage.AutoHiddenSlideSize = new System.Drawing.Size(200, 200);
			this.informationPage.Controls.Add(this.informationText);
			this.informationPage.Flags = 65534;
			this.informationPage.LastVisibleSet = true;
			resources.ApplyResources(this.informationPage, "informationPage");
			this.informationPage.Name = "informationPage";
			this.informationPage.UniqueName = "foundation-information";
			//
			// informationText
			//
			resources.ApplyResources(this.informationText, "informationText");
			this.informationText.Name = "informationText";
			//
			// configurationStatus
			//
			resources.ApplyResources(this.configurationStatus, "configurationStatus");
			this.configurationStatus.Name = "configurationStatus";
			//
			// WorkbenchForm
			//
			resources.ApplyResources(this, "$this");
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
			this.Controls.Add(this.contentPanel);
			this.Name = "WorkbenchForm";
			((System.ComponentModel.ISupportInitialize)(this.contentPanel)).EndInit();
			this.contentPanel.ResumeLayout(false);
			this.contentPanel.PerformLayout();
			((System.ComponentModel.ISupportInitialize)(this.navigator)).EndInit();
			this.navigator.ResumeLayout(false);
			((System.ComponentModel.ISupportInitialize)(this.previewPage)).EndInit();
			this.previewPage.ResumeLayout(false);
			this.pageLayout.ResumeLayout(false);
			this.pageLayout.PerformLayout();
			((System.ComponentModel.ISupportInitialize)(this.inputScrollHost)).EndInit();
			this.inputScrollHost.ResumeLayout(false);
			this.inputScrollHost.PerformLayout();
			this.inputTable.ResumeLayout(false);
			this.inputTable.PerformLayout();
			((System.ComponentModel.ISupportInitialize)(this.sampleSelection)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.informationPage)).EndInit();
			this.informationPage.ResumeLayout(false);
			this.informationPage.PerformLayout();
			this.ResumeLayout(false);

    }
}
