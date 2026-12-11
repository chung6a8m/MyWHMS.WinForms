#nullable disable

namespace MyWHMS.WinForms.Views;

partial class WorkbenchForm
{
    private System.ComponentModel.IContainer components;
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
        components = new System.ComponentModel.Container();
        var resources = new System.ComponentModel.ComponentResourceManager(typeof(WorkbenchForm));
        contentPanel = new Krypton.Toolkit.KryptonPanel();
        configurationStatus = new Krypton.Toolkit.KryptonWrapLabel();
        navigator = new Krypton.Navigator.KryptonNavigator();
        previewPage = new Krypton.Navigator.KryptonPage();
        informationPage = new Krypton.Navigator.KryptonPage();
        pageLayout = new Krypton.Toolkit.KryptonTableLayoutPanel();
        inputScrollHost = new Krypton.Toolkit.KryptonPanel();
        inputTable = new Krypton.Toolkit.KryptonTableLayoutPanel();
        sampleTextLabel = new Krypton.Toolkit.KryptonLabel();
        sampleTextBox = new Krypton.Toolkit.KryptonTextBox();
        quantityLabel = new Krypton.Toolkit.KryptonLabel();
        sampleQuantity = new Krypton.Toolkit.KryptonNumericUpDown();
        selectionLabel = new Krypton.Toolkit.KryptonLabel();
        sampleSelection = new Krypton.Toolkit.KryptonComboBox();
        dateLabel = new Krypton.Toolkit.KryptonLabel();
        sampleDate = new Krypton.Toolkit.KryptonDateTimePicker();
        sampleHelp = new Krypton.Toolkit.KryptonWrapLabel();
        sampleList = new Krypton.Toolkit.KryptonListView();
        controlColumn = new System.Windows.Forms.ColumnHeader();
        purposeColumn = new System.Windows.Forms.ColumnHeader();
        resetButton = new Krypton.Toolkit.KryptonButton();
        informationText = new Krypton.Toolkit.KryptonWrapLabel();
        ((System.ComponentModel.ISupportInitialize)contentPanel).BeginInit();
        ((System.ComponentModel.ISupportInitialize)navigator).BeginInit();
        ((System.ComponentModel.ISupportInitialize)previewPage).BeginInit();
        ((System.ComponentModel.ISupportInitialize)informationPage).BeginInit();
        ((System.ComponentModel.ISupportInitialize)inputScrollHost).BeginInit();
        ((System.ComponentModel.ISupportInitialize)sampleSelection).BeginInit();
        contentPanel.SuspendLayout();
        navigator.SuspendLayout();
        previewPage.SuspendLayout();
        informationPage.SuspendLayout();
        pageLayout.SuspendLayout();
        inputScrollHost.SuspendLayout();
        inputTable.SuspendLayout();
        SuspendLayout();
        //
        // contentPanel
        //
        contentPanel.Controls.Add(navigator);
        contentPanel.Controls.Add(configurationStatus);
        contentPanel.Dock = System.Windows.Forms.DockStyle.Fill;
        contentPanel.Name = "contentPanel";
        contentPanel.Padding = new System.Windows.Forms.Padding(12);
        contentPanel.TabIndex = 0;
        //
        // configurationStatus
        //
        configurationStatus.AutoSize = true;
        configurationStatus.Dock = System.Windows.Forms.DockStyle.Top;
        configurationStatus.Name = "configurationStatus";
        configurationStatus.Padding = new System.Windows.Forms.Padding(0, 0, 0, 12);
        configurationStatus.Text = resources.GetString("configurationStatus.Text");
        //
        // navigator
        //
        navigator.Button.CloseButtonAction = Krypton.Navigator.CloseButtonAction.None;
        navigator.Button.CloseButtonDisplay = Krypton.Navigator.ButtonDisplay.Hide;
        navigator.Dock = System.Windows.Forms.DockStyle.Fill;
        navigator.Name = "navigator";
        navigator.Pages.AddRange(new Krypton.Navigator.KryptonPage[] { previewPage, informationPage });
        navigator.SelectedIndex = 0;
        navigator.TabIndex = 0;
        //
        // previewPage
        //
        previewPage.Controls.Add(pageLayout);
        previewPage.Name = "previewPage";
        previewPage.Text = resources.GetString("previewPage.Text");
        previewPage.UniqueName = "foundation-preview";
        //
        // pageLayout
        //
        pageLayout.ColumnCount = 1;
        pageLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
        pageLayout.Controls.Add(inputScrollHost, 0, 0);
        pageLayout.Controls.Add(sampleList, 0, 1);
        pageLayout.Controls.Add(resetButton, 0, 2);
        pageLayout.Dock = System.Windows.Forms.DockStyle.Fill;
        pageLayout.Name = "pageLayout";
        pageLayout.Padding = new System.Windows.Forms.Padding(12);
        pageLayout.RowCount = 3;
        pageLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 55F));
        pageLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 45F));
        pageLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
        pageLayout.TabIndex = 0;
        //
        // inputScrollHost
        //
        inputScrollHost.AutoScroll = true;
        inputScrollHost.Controls.Add(inputTable);
        inputScrollHost.Dock = System.Windows.Forms.DockStyle.Fill;
        inputScrollHost.Margin = new System.Windows.Forms.Padding(0, 0, 0, 8);
        inputScrollHost.Name = "inputScrollHost";
        inputScrollHost.TabIndex = 0;
        //
        // inputTable
        //
        inputTable.AutoSize = true;
        inputTable.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
        inputTable.ColumnCount = 2;
        inputTable.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize));
        inputTable.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
        inputTable.Controls.Add(sampleTextLabel, 0, 0);
        inputTable.Controls.Add(sampleTextBox, 1, 0);
        inputTable.Controls.Add(quantityLabel, 0, 1);
        inputTable.Controls.Add(sampleQuantity, 1, 1);
        inputTable.Controls.Add(selectionLabel, 0, 2);
        inputTable.Controls.Add(sampleSelection, 1, 2);
        inputTable.Controls.Add(dateLabel, 0, 3);
        inputTable.Controls.Add(sampleDate, 1, 3);
        inputTable.Controls.Add(sampleHelp, 0, 4);
        inputTable.Dock = System.Windows.Forms.DockStyle.Top;
        inputTable.GrowStyle = System.Windows.Forms.TableLayoutPanelGrowStyle.FixedSize;
        inputTable.Name = "inputTable";
        inputTable.RowCount = 5;
        inputTable.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
        inputTable.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
        inputTable.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
        inputTable.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
        inputTable.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
        inputTable.TabIndex = 0;
        //
        // sampleTextLabel / sampleTextBox
        //
        sampleTextLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
        sampleTextLabel.Margin = new System.Windows.Forms.Padding(0, 4, 12, 4);
        sampleTextLabel.Name = "sampleTextLabel";
        sampleTextLabel.Values.Text = resources.GetString("sampleTextLabel.Text");
        sampleTextBox.AccessibleName = resources.GetString("sampleTextLabel.AccessibleName");
        sampleTextBox.Dock = System.Windows.Forms.DockStyle.Fill;
        sampleTextBox.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
        sampleTextBox.Name = "sampleTextBox";
        sampleTextBox.TabIndex = 0;
        //
        // quantityLabel / sampleQuantity
        //
        quantityLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
        quantityLabel.Margin = new System.Windows.Forms.Padding(0, 4, 12, 4);
        quantityLabel.Name = "quantityLabel";
        quantityLabel.Values.Text = resources.GetString("quantityLabel.Text");
        sampleQuantity.AccessibleName = resources.GetString("quantityLabel.AccessibleName");
        sampleQuantity.DecimalPlaces = 2;
        sampleQuantity.Dock = System.Windows.Forms.DockStyle.Fill;
        sampleQuantity.Increment = 0.5M;
        sampleQuantity.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
        sampleQuantity.Maximum = 1000000M;
        sampleQuantity.Name = "sampleQuantity";
        sampleQuantity.TabIndex = 1;
        //
        // selectionLabel / sampleSelection
        //
        selectionLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
        selectionLabel.Margin = new System.Windows.Forms.Padding(0, 4, 12, 4);
        selectionLabel.Name = "selectionLabel";
        selectionLabel.Values.Text = resources.GetString("selectionLabel.Text");
        sampleSelection.AccessibleName = resources.GetString("selectionLabel.AccessibleName");
        sampleSelection.Dock = System.Windows.Forms.DockStyle.Fill;
        sampleSelection.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        sampleSelection.Items.AddRange(new object[] { resources.GetString("Selection.First"), resources.GetString("Selection.Second") });
        sampleSelection.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
        sampleSelection.Name = "sampleSelection";
        sampleSelection.TabIndex = 2;
        //
        // dateLabel / sampleDate
        //
        dateLabel.Anchor = System.Windows.Forms.AnchorStyles.Left;
        dateLabel.Margin = new System.Windows.Forms.Padding(0, 4, 12, 4);
        dateLabel.Name = "dateLabel";
        dateLabel.Values.Text = resources.GetString("dateLabel.Text");
        sampleDate.AccessibleName = resources.GetString("dateLabel.AccessibleName");
        sampleDate.Dock = System.Windows.Forms.DockStyle.Fill;
        sampleDate.Format = System.Windows.Forms.DateTimePickerFormat.Short;
        sampleDate.Margin = new System.Windows.Forms.Padding(0, 4, 0, 4);
        sampleDate.Name = "sampleDate";
        sampleDate.TabIndex = 3;
        //
        // sampleHelp
        //
        sampleHelp.AutoSize = true;
        inputTable.SetColumnSpan(sampleHelp, 2);
        sampleHelp.Dock = System.Windows.Forms.DockStyle.Fill;
        sampleHelp.Margin = new System.Windows.Forms.Padding(0, 8, 0, 8);
        sampleHelp.Name = "sampleHelp";
        sampleHelp.Text = resources.GetString("sampleHelp.Text");
        //
        // sampleList
        //
        controlColumn.Text = resources.GetString("controlColumn.Text");
        controlColumn.Width = 220;
        purposeColumn.Text = resources.GetString("purposeColumn.Text");
        purposeColumn.Width = 420;
        sampleList.AccessibleName = resources.GetString("sampleList.AccessibleName");
        sampleList.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] { controlColumn, purposeColumn });
        sampleList.Dock = System.Windows.Forms.DockStyle.Fill;
        sampleList.FullRowSelect = true;
        sampleList.HideSelection = false;
        sampleList.Items.Add(new System.Windows.Forms.ListViewItem(new string[] { resources.GetString("List.Text"), resources.GetString("List.TextPurpose") }));
        sampleList.Items.Add(new System.Windows.Forms.ListViewItem(new string[] { resources.GetString("List.Number"), resources.GetString("List.NumberPurpose") }));
        sampleList.Items.Add(new System.Windows.Forms.ListViewItem(new string[] { resources.GetString("List.Selection"), resources.GetString("List.SelectionPurpose") }));
        sampleList.LabelEdit = false;
        sampleList.Margin = new System.Windows.Forms.Padding(0, 4, 0, 8);
        sampleList.MultiSelect = false;
        sampleList.Name = "sampleList";
        sampleList.TabIndex = 1;
        sampleList.View = System.Windows.Forms.View.Details;
        //
        // resetButton
        //
        resetButton.AutoSize = true;
        resetButton.Enabled = false;
        resetButton.Margin = new System.Windows.Forms.Padding(0, 4, 0, 0);
        resetButton.Name = "resetButton";
        resetButton.TabIndex = 2;
        resetButton.Values.Text = resources.GetString("resetButton.Text");
        //
        // informationPage / informationText
        //
        informationPage.Controls.Add(informationText);
        informationPage.Name = "informationPage";
        informationPage.Padding = new System.Windows.Forms.Padding(16);
        informationPage.Text = resources.GetString("informationPage.Text");
        informationPage.UniqueName = "foundation-information";
        informationText.AutoSize = true;
        informationText.Dock = System.Windows.Forms.DockStyle.Top;
        informationText.Name = "informationText";
        informationText.Text = resources.GetString("informationText.Text");
        //
        // WorkbenchForm
        //
        AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
        ClientSize = new System.Drawing.Size(940, 640);
        Controls.Add(contentPanel);
        MinimumSize = new System.Drawing.Size(820, 600);
        Name = "WorkbenchForm";
        StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
        Text = resources.GetString("$this.Text");
        ((System.ComponentModel.ISupportInitialize)contentPanel).EndInit();
        ((System.ComponentModel.ISupportInitialize)navigator).EndInit();
        ((System.ComponentModel.ISupportInitialize)previewPage).EndInit();
        ((System.ComponentModel.ISupportInitialize)informationPage).EndInit();
        ((System.ComponentModel.ISupportInitialize)inputScrollHost).EndInit();
        ((System.ComponentModel.ISupportInitialize)sampleSelection).EndInit();
        contentPanel.ResumeLayout(false);
        contentPanel.PerformLayout();
        navigator.ResumeLayout(false);
        previewPage.ResumeLayout(false);
        informationPage.ResumeLayout(false);
        informationPage.PerformLayout();
        pageLayout.ResumeLayout(false);
        pageLayout.PerformLayout();
        inputScrollHost.ResumeLayout(false);
        inputScrollHost.PerformLayout();
        inputTable.ResumeLayout(false);
        inputTable.PerformLayout();
        ResumeLayout(false);
    }
}
