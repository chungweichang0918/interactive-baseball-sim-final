#nullable disable

namespace Baseball.WinForms.Forms
{
    partial class FormGameResult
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

        private static void SetupGrid(DataGridView grid)
        {
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.AllowUserToResizeColumns = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.MultiSelect = false;
            grid.ReadOnly = true;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.TabStop = false;
            grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        }

        private void InitializeComponent()
        {
            lblResult = new Label();
            dgvLine = new DataGridView();
            grpAway = new GroupBox();
            dgvAway = new DataGridView();
            grpHome = new GroupBox();
            dgvHome = new DataGridView();
            lblSaveStatus = new Label();
            btnClose = new Button();
            ((System.ComponentModel.ISupportInitialize)dgvLine).BeginInit();
            ((System.ComponentModel.ISupportInitialize)dgvAway).BeginInit();
            ((System.ComponentModel.ISupportInitialize)dgvHome).BeginInit();
            grpAway.SuspendLayout();
            grpHome.SuspendLayout();
            SuspendLayout();
            //
            // lblResult
            //
            lblResult.Font = new Font("Microsoft JhengHei UI", 16F, FontStyle.Bold);
            lblResult.Location = new Point(18, 10);
            lblResult.Name = "lblResult";
            lblResult.Size = new Size(944, 40);
            lblResult.TextAlign = ContentAlignment.MiddleCenter;
            //
            // dgvLine
            //
            SetupGrid(dgvLine);
            dgvLine.Location = new Point(18, 56);
            dgvLine.Name = "dgvLine";
            dgvLine.Size = new Size(944, 86);
            //
            // grpAway
            //
            grpAway.Controls.Add(dgvAway);
            grpAway.Location = new Point(18, 158);
            grpAway.Name = "grpAway";
            grpAway.Padding = new Padding(8);
            grpAway.Size = new Size(466, 322);
            //
            // dgvAway
            //
            SetupGrid(dgvAway);
            dgvAway.Dock = DockStyle.Fill;
            dgvAway.Name = "dgvAway";
            //
            // grpHome
            //
            grpHome.Controls.Add(dgvHome);
            grpHome.Location = new Point(496, 158);
            grpHome.Name = "grpHome";
            grpHome.Padding = new Padding(8);
            grpHome.Size = new Size(466, 322);
            //
            // dgvHome
            //
            SetupGrid(dgvHome);
            dgvHome.Dock = DockStyle.Fill;
            dgvHome.Name = "dgvHome";
            //
            // lblSaveStatus
            //
            lblSaveStatus.ForeColor = Color.DimGray;
            lblSaveStatus.Location = new Point(18, 492);
            lblSaveStatus.Name = "lblSaveStatus";
            lblSaveStatus.Size = new Size(760, 36);
            lblSaveStatus.TextAlign = ContentAlignment.MiddleLeft;
            //
            // btnClose
            //
            btnClose.DialogResult = DialogResult.OK;
            btnClose.Location = new Point(822, 490);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(140, 40);
            btnClose.TabIndex = 0;
            btnClose.Text = "返回";
            //
            // FormGameResult
            //
            AcceptButton = btnClose;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            CancelButton = btnClose;
            ClientSize = new Size(980, 542);
            Controls.Add(lblResult);
            Controls.Add(dgvLine);
            Controls.Add(grpAway);
            Controls.Add(grpHome);
            Controls.Add(lblSaveStatus);
            Controls.Add(btnClose);
            Font = new Font("Microsoft JhengHei UI", 10F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FormGameResult";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "比賽結果";
            Shown += FormGameResult_Shown;
            ((System.ComponentModel.ISupportInitialize)dgvLine).EndInit();
            ((System.ComponentModel.ISupportInitialize)dgvAway).EndInit();
            ((System.ComponentModel.ISupportInitialize)dgvHome).EndInit();
            grpAway.ResumeLayout(true);
            grpHome.ResumeLayout(true);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblResult;
        private DataGridView dgvLine;
        private GroupBox grpAway;
        private DataGridView dgvAway;
        private GroupBox grpHome;
        private DataGridView dgvHome;
        private Label lblSaveStatus;
        private Button btnClose;
    }
}
