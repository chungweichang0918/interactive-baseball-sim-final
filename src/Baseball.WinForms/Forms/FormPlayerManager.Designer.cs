#nullable disable

namespace Baseball.WinForms.Forms
{
    partial class FormPlayerManager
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
            components = new System.ComponentModel.Container();
            lblSearch = new Label();
            txtSearch = new TextBox();
            dgvPlayers = new DataGridView();
            colTeam = new DataGridViewTextBoxColumn();
            colNumber = new DataGridViewTextBoxColumn();
            colName = new DataGridViewTextBoxColumn();
            colSkill = new DataGridViewTextBoxColumn();
            bsPlayers = new BindingSource(components);
            grpEditor = new GroupBox();
            lblEditorMode = new Label();
            lblTeam = new Label();
            cmbTeam = new ComboBox();
            lblPlayerName = new Label();
            txtPlayerName = new TextBox();
            lblNumber = new Label();
            nudNumber = new NumericUpDown();
            lblSkill = new Label();
            nudSkill = new NumericUpDown();
            btnSave = new Button();
            btnNew = new Button();
            lblStatus = new Label();
            errProvider = new ErrorProvider(components);
            ((System.ComponentModel.ISupportInitialize)dgvPlayers).BeginInit();
            ((System.ComponentModel.ISupportInitialize)bsPlayers).BeginInit();
            grpEditor.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)nudNumber).BeginInit();
            ((System.ComponentModel.ISupportInitialize)nudSkill).BeginInit();
            ((System.ComponentModel.ISupportInitialize)errProvider).BeginInit();
            SuspendLayout();
            //
            // lblSearch
            //
            lblSearch.AutoSize = true;
            lblSearch.Location = new Point(18, 20);
            lblSearch.Name = "lblSearch";
            lblSearch.Text = "搜尋";
            //
            // txtSearch
            //
            txtSearch.Location = new Point(64, 16);
            txtSearch.Name = "txtSearch";
            txtSearch.PlaceholderText = "輸入姓名、背號或隊名";
            txtSearch.Size = new Size(300, 25);
            txtSearch.TabIndex = 0;
            txtSearch.TextChanged += txtSearch_TextChanged;
            //
            // dgvPlayers
            //
            dgvPlayers.AllowUserToAddRows = false;
            dgvPlayers.AllowUserToDeleteRows = false;
            dgvPlayers.AllowUserToResizeRows = false;
            dgvPlayers.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvPlayers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvPlayers.BackgroundColor = Color.White;
            dgvPlayers.BorderStyle = BorderStyle.FixedSingle;
            dgvPlayers.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvPlayers.Columns.AddRange(new DataGridViewColumn[] { colTeam, colNumber, colName, colSkill });
            dgvPlayers.DataSource = bsPlayers;
            dgvPlayers.Location = new Point(18, 54);
            dgvPlayers.MultiSelect = false;
            dgvPlayers.Name = "dgvPlayers";
            dgvPlayers.ReadOnly = true;
            dgvPlayers.RowHeadersVisible = false;
            dgvPlayers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvPlayers.Size = new Size(480, 454);
            dgvPlayers.TabIndex = 1;
            dgvPlayers.SelectionChanged += dgvPlayers_SelectionChanged;
            //
            // colTeam
            //
            colTeam.DataPropertyName = "TeamName";
            colTeam.FillWeight = 40F;
            colTeam.HeaderText = "球隊";
            colTeam.Name = "colTeam";
            colTeam.ReadOnly = true;
            //
            // colNumber
            //
            colNumber.DataPropertyName = "Number";
            colNumber.FillWeight = 25F;
            colNumber.HeaderText = "背號";
            colNumber.Name = "colNumber";
            colNumber.ReadOnly = true;
            //
            // colName
            //
            colName.DataPropertyName = "Name";
            colName.FillWeight = 50F;
            colName.HeaderText = "姓名";
            colName.Name = "colName";
            colName.ReadOnly = true;
            //
            // colSkill
            //
            colSkill.DataPropertyName = "BattingSkill";
            colSkill.FillWeight = 34F;
            colSkill.HeaderText = "打擊能力";
            colSkill.Name = "colSkill";
            colSkill.ReadOnly = true;
            //
            // grpEditor
            //
            grpEditor.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            grpEditor.Controls.Add(lblEditorMode);
            grpEditor.Controls.Add(lblTeam);
            grpEditor.Controls.Add(cmbTeam);
            grpEditor.Controls.Add(lblPlayerName);
            grpEditor.Controls.Add(txtPlayerName);
            grpEditor.Controls.Add(lblNumber);
            grpEditor.Controls.Add(nudNumber);
            grpEditor.Controls.Add(lblSkill);
            grpEditor.Controls.Add(nudSkill);
            grpEditor.Controls.Add(new Label { Text = "打擊側", AutoSize = true, Location = new Point(18, 226) });
            cmbBats = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(96, 222),
                Size = new Size(170, 25), TabIndex = 3
            };
            grpEditor.Controls.Add(cmbBats);
            grpEditor.Controls.Add(btnSave);
            grpEditor.Controls.Add(btnNew);
            grpEditor.Location = new Point(516, 48);
            grpEditor.Name = "grpEditor";
            grpEditor.Size = new Size(300, 360);
            grpEditor.TabIndex = 2;
            grpEditor.TabStop = false;
            grpEditor.Text = "球員資料";
            //
            // lblEditorMode
            //
            lblEditorMode.Font = new Font("Microsoft JhengHei UI", 11F, FontStyle.Bold);
            lblEditorMode.Location = new Point(18, 28);
            lblEditorMode.Name = "lblEditorMode";
            lblEditorMode.Size = new Size(264, 26);
            lblEditorMode.Text = "新增球員";
            //
            // lblTeam
            //
            lblTeam.AutoSize = true;
            lblTeam.Location = new Point(18, 72);
            lblTeam.Name = "lblTeam";
            lblTeam.Text = "球隊";
            //
            // cmbTeam
            //
            cmbTeam.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTeam.Location = new Point(96, 68);
            cmbTeam.Name = "cmbTeam";
            cmbTeam.Size = new Size(170, 25);
            cmbTeam.TabIndex = 5;
            //
            // lblPlayerName
            //
            lblPlayerName.AutoSize = true;
            lblPlayerName.Location = new Point(18, 112);
            lblPlayerName.Name = "lblPlayerName";
            lblPlayerName.Text = "姓名";
            //
            // txtPlayerName
            //
            txtPlayerName.Location = new Point(96, 108);
            txtPlayerName.MaxLength = 20;
            txtPlayerName.Name = "txtPlayerName";
            txtPlayerName.Size = new Size(170, 25);
            txtPlayerName.TabIndex = 0;
            //
            // lblNumber
            //
            lblNumber.AutoSize = true;
            lblNumber.Location = new Point(18, 152);
            lblNumber.Name = "lblNumber";
            lblNumber.Text = "背號";
            //
            // nudNumber
            //
            nudNumber.Location = new Point(96, 148);
            nudNumber.Maximum = new decimal(new int[] { 99, 0, 0, 0 });
            nudNumber.Name = "nudNumber";
            nudNumber.Size = new Size(90, 25);
            nudNumber.TabIndex = 1;
            //
            // lblSkill
            //
            lblSkill.AutoSize = true;
            lblSkill.Location = new Point(18, 192);
            lblSkill.Name = "lblSkill";
            lblSkill.Text = "打擊能力";
            //
            // nudSkill
            //
            nudSkill.Location = new Point(96, 188);
            nudSkill.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudSkill.Name = "nudSkill";
            nudSkill.Size = new Size(90, 25);
            nudSkill.TabIndex = 2;
            nudSkill.Value = new decimal(new int[] { 50, 0, 0, 0 });
            //
            // btnSave
            //
            btnSave.Location = new Point(96, 258);
            btnSave.Name = "btnSave";
            btnSave.Size = new Size(170, 36);
            btnSave.TabIndex = 4;
            btnSave.Text = "儲存";
            btnSave.Click += btnSave_Click;
            //
            // btnNew
            //
            btnNew.Location = new Point(96, 302);
            btnNew.Name = "btnNew";
            btnNew.Size = new Size(170, 36);
            btnNew.TabIndex = 5;
            btnNew.Text = "改為新增球員";
            btnNew.Click += btnNew_Click;
            //
            // lblStatus
            //
            lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblStatus.ForeColor = Color.DimGray;
            lblStatus.Location = new Point(516, 417);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(300, 90);
            //
            // errProvider
            //
            errProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;
            errProvider.ContainerControl = this;
            //
            // FormPlayerManager
            //
            AcceptButton = btnSave;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(834, 526);
            Controls.Add(lblSearch);
            Controls.Add(txtSearch);
            Controls.Add(dgvPlayers);
            Controls.Add(grpEditor);
            Controls.Add(lblStatus);
            Font = new Font("Microsoft JhengHei UI", 10F);
            MinimumSize = new Size(760, 480);
            Name = "FormPlayerManager";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "球員管理";
            ((System.ComponentModel.ISupportInitialize)dgvPlayers).EndInit();
            ((System.ComponentModel.ISupportInitialize)bsPlayers).EndInit();
            grpEditor.ResumeLayout(false);
            grpEditor.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)nudNumber).EndInit();
            ((System.ComponentModel.ISupportInitialize)nudSkill).EndInit();
            ((System.ComponentModel.ISupportInitialize)errProvider).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblSearch;
        private TextBox txtSearch;
        private DataGridView dgvPlayers;
        private DataGridViewTextBoxColumn colTeam;
        private DataGridViewTextBoxColumn colNumber;
        private DataGridViewTextBoxColumn colName;
        private DataGridViewTextBoxColumn colSkill;
        private BindingSource bsPlayers;
        private GroupBox grpEditor;
        private Label lblEditorMode;
        private Label lblTeam;
        private ComboBox cmbTeam;
        private Label lblPlayerName;
        private TextBox txtPlayerName;
        private Label lblNumber;
        private NumericUpDown nudNumber;
        private Label lblSkill;
        private ComboBox cmbBats;
        private NumericUpDown nudSkill;
        private Button btnSave;
        private Button btnNew;
        private Label lblStatus;
        private ErrorProvider errProvider;
    }
}
