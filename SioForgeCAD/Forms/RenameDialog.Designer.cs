namespace SioForgeCAD.Forms
{
    partial class RenameDialog
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle1 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle2 = new System.Windows.Forms.DataGridViewCellStyle();
            this.dataGridView1 = new System.Windows.Forms.DataGridView();
            this.StripContextMenu = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.CopyOriginalMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.CopyRenamedMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.DeselectToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.SelectToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.headerCheckBox = new System.Windows.Forms.CheckBox();
            this.txtSearch = new System.Windows.Forms.TextBox();
            this.txtReplace = new System.Windows.Forms.TextBox();
            this.lblSearch = new System.Windows.Forms.Label();
            this.lblReplace = new System.Windows.Forms.Label();
            this.chkUseRegex = new System.Windows.Forms.CheckBox();
            this.btnApply = new System.Windows.Forms.Button();
            this.panelLeft = new System.Windows.Forms.Panel();
            this.flowControls = new System.Windows.Forms.FlowLayoutPanel();
            this.pnlSearchRow = new System.Windows.Forms.Panel();
            this.btnRegexHelper = new System.Windows.Forms.Button();
            this.pnlReplaceRow = new System.Windows.Forms.Panel();
            this.btnVarHelper = new System.Windows.Forms.Button();
            this.lblMessage = new System.Windows.Forms.Label();
            this.menuRegexHelper = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.menuVarHelper = new System.Windows.Forms.ContextMenuStrip(this.components);
            ((System.ComponentModel.ISupportInitialize)(this.dataGridView1)).BeginInit();
            this.StripContextMenu.SuspendLayout();
            this.panelLeft.SuspendLayout();
            this.flowControls.SuspendLayout();
            this.pnlSearchRow.SuspendLayout();
            this.pnlReplaceRow.SuspendLayout();
            this.SuspendLayout();
            // 
            // dataGridView1
            // 
            this.dataGridView1.AllowUserToAddRows = false;
            this.dataGridView1.AllowUserToDeleteRows = false;
            this.dataGridView1.AllowUserToResizeRows = false;
            this.dataGridView1.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dataGridView1.BackgroundColor = System.Drawing.Color.White;
            this.dataGridView1.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.dataGridView1.CellBorderStyle = System.Windows.Forms.DataGridViewCellBorderStyle.SingleHorizontal;
            this.dataGridView1.ColumnHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.None;
            dataGridViewCellStyle1.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle1.BackColor = System.Drawing.Color.White;
            dataGridViewCellStyle1.Font = new System.Drawing.Font("Segoe UI Semibold", 9.5F, System.Drawing.FontStyle.Bold);
            this.dataGridView1.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle1;
            this.dataGridView1.ColumnHeadersHeight = 35;
            this.dataGridView1.ContextMenuStrip = this.StripContextMenu;
            dataGridViewCellStyle2.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle2.BackColor = System.Drawing.Color.White;
            dataGridViewCellStyle2.Font = new System.Drawing.Font("Segoe UI", 9F);
            dataGridViewCellStyle2.ForeColor = System.Drawing.SystemColors.ControlText;
            dataGridViewCellStyle2.SelectionBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(230)))), ((int)(((byte)(240)))), ((int)(((byte)(250)))));
            dataGridViewCellStyle2.SelectionForeColor = System.Drawing.Color.Black;
            dataGridViewCellStyle2.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            this.dataGridView1.DefaultCellStyle = dataGridViewCellStyle2;
            this.dataGridView1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dataGridView1.EnableHeadersVisualStyles = false;
            this.dataGridView1.GridColor = System.Drawing.Color.FromArgb(((int)(((byte)(230)))), ((int)(((byte)(230)))), ((int)(((byte)(230)))));
            this.dataGridView1.Location = new System.Drawing.Point(320, 0);
            this.dataGridView1.Name = "dataGridView1";
            this.dataGridView1.RowHeadersVisible = false;
            this.dataGridView1.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dataGridView1.Size = new System.Drawing.Size(580, 480);
            this.dataGridView1.TabIndex = 5;
            // 
            // StripContextMenu
            // 
            this.StripContextMenu.BackColor = System.Drawing.Color.White;
            this.StripContextMenu.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.StripContextMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.CopyOriginalMenuItem,
            this.CopyRenamedMenuItem,
            new System.Windows.Forms.ToolStripSeparator(),
            this.SelectToolStripMenuItem,
            this.DeselectToolStripMenuItem});
            this.StripContextMenu.Name = "StripContextMenu";
            this.StripContextMenu.RenderMode = System.Windows.Forms.ToolStripRenderMode.System;
            this.StripContextMenu.ShowImageMargin = false;
            this.StripContextMenu.Size = new System.Drawing.Size(174, 98);
            // 
            // CopyOriginalMenuItem
            // 
            this.CopyOriginalMenuItem.Name = "CopyOriginalMenuItem";
            this.CopyOriginalMenuItem.Size = new System.Drawing.Size(173, 22);
            this.CopyOriginalMenuItem.Text = "Copier le nom original";
            this.CopyOriginalMenuItem.Click += new System.EventHandler(this.CopyOriginalMenuItem_Click);
            // 
            // CopyRenamedMenuItem
            // 
            this.CopyRenamedMenuItem.Name = "CopyRenamedMenuItem";
            this.CopyRenamedMenuItem.Size = new System.Drawing.Size(173, 22);
            this.CopyRenamedMenuItem.Text = "Copier le nouveau nom";
            this.CopyRenamedMenuItem.Click += new System.EventHandler(this.CopyRenamedMenuItem_Click);
            // 
            // DeselectToolStripMenuItem
            // 
            this.DeselectToolStripMenuItem.Name = "DeselectToolStripMenuItem";
            this.DeselectToolStripMenuItem.Size = new System.Drawing.Size(173, 22);
            this.DeselectToolStripMenuItem.Text = "Déselectionner";
            this.DeselectToolStripMenuItem.Click += new System.EventHandler(this.DeselectToolStripMenuItem_Click);
            // 
            // SelectToolStripMenuItem
            // 
            this.SelectToolStripMenuItem.Name = "SelectToolStripMenuItem";
            this.SelectToolStripMenuItem.Size = new System.Drawing.Size(173, 22);
            this.SelectToolStripMenuItem.Text = "Sélectionner";
            this.SelectToolStripMenuItem.Click += new System.EventHandler(this.SelectToolStripMenuItem_Click);
            // 
            // headerCheckBox
            // 
            this.headerCheckBox.Location = new System.Drawing.Point(0, 0);
            this.headerCheckBox.Name = "headerCheckBox";
            this.headerCheckBox.Size = new System.Drawing.Size(104, 24);
            this.headerCheckBox.TabIndex = 0;
            // 
            // lblSearch
            // 
            this.lblSearch.AutoSize = true;
            this.lblSearch.Font = new System.Drawing.Font("Segoe UI Semibold", 9F, System.Drawing.FontStyle.Bold);
            this.lblSearch.Location = new System.Drawing.Point(23, 25);
            this.lblSearch.Margin = new System.Windows.Forms.Padding(3, 0, 3, 2);
            this.lblSearch.Name = "lblSearch";
            this.lblSearch.Size = new System.Drawing.Size(72, 15);
            this.lblSearch.TabIndex = 0;
            this.lblSearch.Text = "Rechercher :";
            // 
            // pnlSearchRow
            // 
            this.pnlSearchRow.Controls.Add(this.txtSearch);
            this.pnlSearchRow.Controls.Add(this.btnRegexHelper);
            this.pnlSearchRow.Location = new System.Drawing.Point(23, 42);
            this.pnlSearchRow.Margin = new System.Windows.Forms.Padding(3, 0, 3, 15);
            this.pnlSearchRow.Name = "pnlSearchRow";
            this.pnlSearchRow.Size = new System.Drawing.Size(275, 25);
            this.pnlSearchRow.TabIndex = 1;
            // 
            // txtSearch
            // 
            this.txtSearch.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtSearch.Font = new System.Drawing.Font("Segoe UI", 9.75F);
            this.txtSearch.Location = new System.Drawing.Point(0, 0);
            this.txtSearch.Name = "txtSearch";
            this.txtSearch.Size = new System.Drawing.Size(243, 25);
            this.txtSearch.TabIndex = 0;
            // 
            // btnRegexHelper
            // 
            this.btnRegexHelper.BackColor = System.Drawing.Color.White;
            this.btnRegexHelper.Dock = System.Windows.Forms.DockStyle.Right;
            this.btnRegexHelper.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(200)))), ((int)(((byte)(200)))), ((int)(((byte)(200)))));
            this.btnRegexHelper.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnRegexHelper.Font = new System.Drawing.Font("Consolas", 8.5F, System.Drawing.FontStyle.Bold);
            this.btnRegexHelper.Location = new System.Drawing.Point(243, 0);
            this.btnRegexHelper.Name = "btnRegexHelper";
            this.btnRegexHelper.Size = new System.Drawing.Size(32, 25);
            this.btnRegexHelper.TabIndex = 1;
            this.btnRegexHelper.Text = ".*";
            this.btnRegexHelper.UseVisualStyleBackColor = false;
            this.btnRegexHelper.Click += new System.EventHandler(this.BtnRegexHelper_Click);
            // 
            // lblReplace
            // 
            this.lblReplace.AutoSize = true;
            this.lblReplace.Font = new System.Drawing.Font("Segoe UI Semibold", 9F, System.Drawing.FontStyle.Bold);
            this.lblReplace.Location = new System.Drawing.Point(23, 82);
            this.lblReplace.Margin = new System.Windows.Forms.Padding(3, 0, 3, 2);
            this.lblReplace.Name = "lblReplace";
            this.lblReplace.Size = new System.Drawing.Size(89, 15);
            this.lblReplace.TabIndex = 2;
            this.lblReplace.Text = "Remplacer par :";
            // 
            // pnlReplaceRow
            // 
            this.pnlReplaceRow.Controls.Add(this.txtReplace);
            this.pnlReplaceRow.Controls.Add(this.btnVarHelper);
            this.pnlReplaceRow.Location = new System.Drawing.Point(23, 99);
            this.pnlReplaceRow.Margin = new System.Windows.Forms.Padding(3, 0, 3, 0);
            this.pnlReplaceRow.Name = "pnlReplaceRow";
            this.pnlReplaceRow.Size = new System.Drawing.Size(275, 25);
            this.pnlReplaceRow.TabIndex = 3;
            // 
            // txtReplace
            // 
            this.txtReplace.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtReplace.Font = new System.Drawing.Font("Segoe UI", 9.75F);
            this.txtReplace.Location = new System.Drawing.Point(0, 0);
            this.txtReplace.Name = "txtReplace";
            this.txtReplace.Size = new System.Drawing.Size(243, 25);
            this.txtReplace.TabIndex = 0;
            // 
            // btnVarHelper
            // 
            this.btnVarHelper.BackColor = System.Drawing.Color.White;
            this.btnVarHelper.Dock = System.Windows.Forms.DockStyle.Right;
            this.btnVarHelper.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(200)))), ((int)(((byte)(200)))), ((int)(((byte)(200)))));
            this.btnVarHelper.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnVarHelper.Font = new System.Drawing.Font("Consolas", 8.5F, System.Drawing.FontStyle.Bold);
            this.btnVarHelper.Location = new System.Drawing.Point(243, 0);
            this.btnVarHelper.Name = "btnVarHelper";
            this.btnVarHelper.Size = new System.Drawing.Size(32, 25);
            this.btnVarHelper.TabIndex = 1;
            this.btnVarHelper.Text = "{}";
            this.btnVarHelper.UseVisualStyleBackColor = false;
            this.btnVarHelper.Click += new System.EventHandler(this.BtnVarHelper_Click);
            // 
            // chkUseRegex
            // 
            this.chkUseRegex.AutoSize = true;
            this.chkUseRegex.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.chkUseRegex.Location = new System.Drawing.Point(23, 157);
            this.chkUseRegex.Margin = new System.Windows.Forms.Padding(3, 5, 3, 0);
            this.chkUseRegex.Name = "chkUseRegex";
            this.chkUseRegex.Size = new System.Drawing.Size(132, 19);
            this.chkUseRegex.TabIndex = 5;
            this.chkUseRegex.Text = "Utiliser les Regex (.*)";
            // 
            // btnApply
            // 
            this.btnApply.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
            this.btnApply.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(249)))), ((int)(((byte)(250)))));
            this.btnApply.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnApply.Font = new System.Drawing.Font("Segoe UI", 9.75F);
            this.btnApply.Location = new System.Drawing.Point(23, 428);
            this.btnApply.Name = "btnApply";
            this.btnApply.Size = new System.Drawing.Size(275, 30);
            this.btnApply.TabIndex = 1;
            this.btnApply.Text = "Appliquer le renommage";
            this.btnApply.UseVisualStyleBackColor = false;
            this.btnApply.Click += new System.EventHandler(this.BtnApply_Click);
            // 
            // panelLeft
            // 
            this.panelLeft.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(249)))), ((int)(((byte)(250)))));
            this.panelLeft.Controls.Add(this.flowControls);
            this.panelLeft.Controls.Add(this.btnApply);
            this.panelLeft.Dock = System.Windows.Forms.DockStyle.Left;
            this.panelLeft.Location = new System.Drawing.Point(0, 0);
            this.panelLeft.Name = "panelLeft";
            this.panelLeft.Size = new System.Drawing.Size(320, 480);
            this.panelLeft.TabIndex = 6;
            // 
            // flowControls
            // 
            this.flowControls.AutoSize = true;
            this.flowControls.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.flowControls.Controls.Add(this.lblSearch);
            this.flowControls.Controls.Add(this.pnlSearchRow);
            this.flowControls.Controls.Add(this.lblReplace);
            this.flowControls.Controls.Add(this.pnlReplaceRow);
            this.flowControls.Controls.Add(this.lblMessage);
            this.flowControls.Controls.Add(this.chkUseRegex);
            this.flowControls.Dock = System.Windows.Forms.DockStyle.Top;
            this.flowControls.FlowDirection = System.Windows.Forms.FlowDirection.TopDown;
            this.flowControls.Location = new System.Drawing.Point(0, 0);
            this.flowControls.Name = "flowControls";
            this.flowControls.Padding = new System.Windows.Forms.Padding(20, 25, 20, 0);
            this.flowControls.Size = new System.Drawing.Size(320, 176);
            this.flowControls.TabIndex = 0;
            this.flowControls.WrapContents = false;
            // 
            // lblMessage
            // 
            this.lblMessage.AutoSize = true;
            this.lblMessage.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Italic);
            this.lblMessage.ForeColor = System.Drawing.Color.DimGray;
            this.lblMessage.Location = new System.Drawing.Point(23, 129);
            this.lblMessage.Margin = new System.Windows.Forms.Padding(3, 5, 3, 10);
            this.lblMessage.Name = "lblMessage";
            this.lblMessage.Size = new System.Drawing.Size(95, 13);
            this.lblMessage.TabIndex = 4;
            this.lblMessage.Text = "Message d\'exemple";
            this.lblMessage.Visible = false;
            // 
            // menuRegexHelper
            // 
            this.menuRegexHelper.BackColor = System.Drawing.Color.White;
            this.menuRegexHelper.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.menuRegexHelper.Name = "menuRegexHelper";
            this.menuRegexHelper.RenderMode = System.Windows.Forms.ToolStripRenderMode.System;
            this.menuRegexHelper.ShowImageMargin = false;
            // 
            // menuVarHelper
            // 
            this.menuVarHelper.BackColor = System.Drawing.Color.White;
            this.menuVarHelper.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.menuVarHelper.Name = "menuVarHelper";
            this.menuVarHelper.RenderMode = System.Windows.Forms.ToolStripRenderMode.System;
            this.menuVarHelper.ShowImageMargin = false;
            // 
            // RenameDialog
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.White;
            this.ClientSize = new System.Drawing.Size(900, 480);
            this.Controls.Add(this.dataGridView1);
            this.Controls.Add(this.panelLeft);
            this.MinimumSize = new System.Drawing.Size(700, 400);
            this.Name = "RenameDialog";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "PowerRename SioForge";
            this.Shown += new System.EventHandler(this.RenameDialog_Shown);
            ((System.ComponentModel.ISupportInitialize)(this.dataGridView1)).EndInit();
            this.StripContextMenu.ResumeLayout(false);
            this.panelLeft.ResumeLayout(false);
            this.panelLeft.PerformLayout();
            this.flowControls.ResumeLayout(false);
            this.flowControls.PerformLayout();
            this.pnlSearchRow.ResumeLayout(false);
            this.pnlSearchRow.PerformLayout();
            this.pnlReplaceRow.ResumeLayout(false);
            this.pnlReplaceRow.PerformLayout();
            this.ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.DataGridView dataGridView1;
        private System.Windows.Forms.CheckBox headerCheckBox;
        private System.Windows.Forms.TextBox txtSearch;
        private System.Windows.Forms.TextBox txtReplace;
        private System.Windows.Forms.Label lblSearch;
        private System.Windows.Forms.Label lblReplace;
        private System.Windows.Forms.CheckBox chkUseRegex;
        private System.Windows.Forms.Button btnApply;
        private System.Windows.Forms.Panel panelLeft;
        private System.Windows.Forms.FlowLayoutPanel flowControls;
        private System.Windows.Forms.Label lblMessage;
        private System.Windows.Forms.ContextMenuStrip StripContextMenu;
        private System.Windows.Forms.ToolStripMenuItem CopyOriginalMenuItem;
        private System.Windows.Forms.ToolStripMenuItem CopyRenamedMenuItem;
        private System.Windows.Forms.ToolStripMenuItem DeselectToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem SelectToolStripMenuItem;
        private System.Windows.Forms.Panel pnlSearchRow;
        private System.Windows.Forms.Button btnRegexHelper;
        private System.Windows.Forms.Panel pnlReplaceRow;
        private System.Windows.Forms.Button btnVarHelper;
        private System.Windows.Forms.ContextMenuStrip menuRegexHelper;
        private System.Windows.Forms.ContextMenuStrip menuVarHelper;
    }
}