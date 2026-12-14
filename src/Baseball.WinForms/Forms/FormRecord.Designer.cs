#nullable disable

namespace Baseball.WinForms.Forms
{
    partial class FormRecord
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
            DataGridViewCellStyle avgStyle = new DataGridViewCellStyle();
            lblFilter = new Label();
            txtTeamFilter = new TextBox();
            splitMain = new SplitContainer();
            dgvGames = new DataGridView();
            colPlayedAt = new DataGridViewTextBoxColumn();
            colMatchup = new DataGridViewTextBoxColumn();
            colResult = new DataGridViewTextBoxColumn();
            colStatus = new DataGridViewTextBoxColumn();
            splitDetail = new SplitContainer();
            dgvBatting = new DataGridView();
            colTeam = new DataGridViewTextBoxColumn();
            colPlayer = new DataGridViewTextBoxColumn();
            colAtBats = new DataGridViewTextBoxColumn();
            colHits = new DataGridViewTextBoxColumn();
            colHomeRuns = new DataGridViewTextBoxColumn();
            colWalks = new DataGridViewTextBoxColumn();
            colStrikeouts = new DataGridViewTextBoxColumn();
            colRuns = new DataGridViewTextBoxColumn();
            colRbi = new DataGridViewTextBoxColumn();
            colAverage = new DataGridViewTextBoxColumn();
            lstEvents = new ListBox();
            lblDetail = new Label();
            bsGames = new BindingSource(components);
            bsBatting = new BindingSource(components);
            ((System.ComponentModel.ISupportInitialize)splitMain).BeginInit();
            splitMain.Panel1.SuspendLayout();
            splitMain.Panel2.SuspendLayout();
            splitMain.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvGames).BeginInit();
            ((System.ComponentModel.ISupportInitialize)splitDetail).BeginInit();
            splitDetail.Panel1.SuspendLayout();
            splitDetail.Panel2.SuspendLayout();
            splitDetail.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvBatting).BeginInit();
            ((System.ComponentModel.ISupportInitialize)bsGames).BeginInit();
            ((System.ComponentModel.ISupportInitialize)bsBatting).BeginInit();
            SuspendLayout();
            //
            // lblFilter
            //
            lblFilter.AutoSize = true;
            lblFilter.Location = new Point(18, 20);
            lblFilter.Name = "lblFilter";
            lblFilter.Text = "隊名篩選";
            //
            // txtTeamFilter
            //
            txtTeamFilter.Location = new Point(92, 16);
            txtTeamFilter.Name = "txtTeamFilter";
            txtTeamFilter.PlaceholderText = "輸入隊名關鍵字";
            txtTeamFilter.Size = new Size(260, 25);
            txtTeamFilter.TabIndex = 0;
            txtTeamFilter.TextChanged += txtTeamFilter_TextChanged;
            //
            // splitMain
            //
            splitMain.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            splitMain.Location = new Point(18, 54);
            splitMain.Name = "splitMain";
            splitMain.Panel1.Controls.Add(dgvGames);
            splitMain.Panel2.Controls.Add(splitDetail);
            splitMain.Panel2.Controls.Add(lblDetail);
            splitMain.Size = new Size(1004, 560);
            splitMain.SplitterDistance = 500;
            splitMain.SplitterWidth = 8;
            splitMain.TabIndex = 1;
            //
            // dgvGames
            //
            dgvGames.AllowUserToAddRows = false;
            dgvGames.AllowUserToDeleteRows = false;
            dgvGames.AllowUserToResizeRows = false;
            dgvGames.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvGames.BackgroundColor = Color.White;
            dgvGames.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvGames.Columns.AddRange(new DataGridViewColumn[] { colPlayedAt, colMatchup, colResult, colStatus });
            dgvGames.DataSource = bsGames;
            dgvGames.Dock = DockStyle.Fill;
            dgvGames.Location = new Point(0, 0);
            dgvGames.MultiSelect = false;
            dgvGames.Name = "dgvGames";
            dgvGames.ReadOnly = true;
            dgvGames.RowHeadersVisible = false;
            dgvGames.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvGames.Size = new Size(420, 560);
            dgvGames.TabIndex = 0;
            //
            // colPlayedAt
            //
            colPlayedAt.DataPropertyName = "PlayedAt";
            colPlayedAt.FillWeight = 28F;
            colPlayedAt.HeaderText = "日期";
            colPlayedAt.Name = "colPlayedAt";
            colPlayedAt.ReadOnly = true;
            //
            // colMatchup
            //
            colMatchup.DataPropertyName = "Matchup";
            colMatchup.FillWeight = 36F;
            colMatchup.HeaderText = "比分";
            colMatchup.Name = "colMatchup";
            colMatchup.ReadOnly = true;
            //
            // colResult
            //
            colResult.DataPropertyName = "Result";
            colResult.FillWeight = 24F;
            colResult.HeaderText = "結果";
            colResult.Name = "colResult";
            colResult.ReadOnly = true;
            //
            // colStatus
            //
            colStatus.DataPropertyName = "Status";
            colStatus.FillWeight = 22F;
            colStatus.HeaderText = "狀態";
            colStatus.Name = "colStatus";
            colStatus.ReadOnly = true;
            //
            // splitDetail
            //
            splitDetail.Dock = DockStyle.Fill;
            splitDetail.Location = new Point(0, 34);
            splitDetail.Name = "splitDetail";
            splitDetail.Orientation = Orientation.Horizontal;
            splitDetail.Panel1.Controls.Add(dgvBatting);
            splitDetail.Panel2.Controls.Add(lstEvents);
            splitDetail.Size = new Size(576, 526);
            splitDetail.SplitterDistance = 330;
            splitDetail.SplitterWidth = 8;
            splitDetail.TabIndex = 1;
            //
            // dgvBatting
            //
            dgvBatting.AllowUserToAddRows = false;
            dgvBatting.AllowUserToDeleteRows = false;
            dgvBatting.AllowUserToResizeRows = false;
            dgvBatting.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvBatting.BackgroundColor = Color.White;
            dgvBatting.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvBatting.Columns.AddRange(new DataGridViewColumn[] { colTeam, colPlayer, colAtBats, colHits, colHomeRuns, colWalks, colStrikeouts, colRuns, colRbi, colAverage });
            dgvBatting.DataSource = bsBatting;
            dgvBatting.Dock = DockStyle.Fill;
            dgvBatting.Location = new Point(0, 0);
            dgvBatting.Name = "dgvBatting";
            dgvBatting.ReadOnly = true;
            dgvBatting.RowHeadersVisible = false;
            dgvBatting.Size = new Size(576, 330);
            dgvBatting.TabIndex = 0;
            //
            // colTeam
            //
            colTeam.DataPropertyName = "TeamName";
            colTeam.FillWeight = 16F;
            colTeam.HeaderText = "球隊";
            colTeam.Name = "colTeam";
            colTeam.ReadOnly = true;
            //
            // colPlayer
            //
            colPlayer.DataPropertyName = "PlayerName";
            colPlayer.FillWeight = 18F;
            colPlayer.HeaderText = "球員";
            colPlayer.Name = "colPlayer";
            colPlayer.ReadOnly = true;
            //
            // colAtBats
            //
            colAtBats.DataPropertyName = "AtBats";
            colAtBats.FillWeight = 8F;
            colAtBats.HeaderText = "AB";
            colAtBats.Name = "colAtBats";
            colAtBats.ReadOnly = true;
            //
            // colHits
            //
            colHits.DataPropertyName = "Hits";
            colHits.FillWeight = 8F;
            colHits.HeaderText = "H";
            colHits.Name = "colHits";
            colHits.ReadOnly = true;
            //
            // colHomeRuns
            //
            colHomeRuns.DataPropertyName = "HomeRuns";
            colHomeRuns.FillWeight = 8F;
            colHomeRuns.HeaderText = "HR";
            colHomeRuns.Name = "colHomeRuns";
            colHomeRuns.ReadOnly = true;
            //
            // colWalks
            //
            colWalks.DataPropertyName = "Walks";
            colWalks.FillWeight = 8F;
            colWalks.HeaderText = "BB";
            colWalks.Name = "colWalks";
            colWalks.ReadOnly = true;
            //
            // colStrikeouts
            //
            colStrikeouts.DataPropertyName = "Strikeouts";
            colStrikeouts.FillWeight = 8F;
            colStrikeouts.HeaderText = "K";
            colStrikeouts.Name = "colStrikeouts";
            colStrikeouts.ReadOnly = true;
            //
            // colRuns
            //
            colRuns.DataPropertyName = "Runs";
            colRuns.FillWeight = 8F;
            colRuns.HeaderText = "R";
            colRuns.Name = "colRuns";
            colRuns.ReadOnly = true;
            //
            // colRbi
            //
            colRbi.DataPropertyName = "RunsBattedIn";
            colRbi.FillWeight = 8F;
            colRbi.HeaderText = "RBI";
            colRbi.Name = "colRbi";
            colRbi.ReadOnly = true;
            //
            // colAverage
            //
            colAverage.DataPropertyName = "Average";
            avgStyle.Format = "0.000";
            colAverage.DefaultCellStyle = avgStyle;
            colAverage.FillWeight = 10F;
            colAverage.HeaderText = "AVG";
            colAverage.Name = "colAverage";
            colAverage.ReadOnly = true;
            //
            // lstEvents
            //
            lstEvents.Dock = DockStyle.Fill;
            lstEvents.FormattingEnabled = true;
            lstEvents.IntegralHeight = false;
            lstEvents.Location = new Point(0, 0);
            lstEvents.Name = "lstEvents";
            lstEvents.Size = new Size(576, 188);
            lstEvents.TabIndex = 0;
            //
            // lblDetail
            //
            lblDetail.Dock = DockStyle.Top;
            lblDetail.Font = new Font("Microsoft JhengHei UI", 11F, FontStyle.Bold);
            lblDetail.Location = new Point(0, 0);
            lblDetail.Name = "lblDetail";
            lblDetail.Size = new Size(576, 34);
            lblDetail.TextAlign = ContentAlignment.MiddleLeft;
            //
            // bsGames
            //
            bsGames.CurrentChanged += bsGames_CurrentChanged;
            //
            // FormRecord
            //
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1040, 632);
            Controls.Add(lblFilter);
            Controls.Add(txtTeamFilter);
            Controls.Add(splitMain);
            Font = new Font("Microsoft JhengHei UI", 10F);
            MinimumSize = new Size(900, 560);
            Name = "FormRecord";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "比賽紀錄";
            splitMain.Panel1.ResumeLayout(false);
            splitMain.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitMain).EndInit();
            splitMain.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvGames).EndInit();
            splitDetail.Panel1.ResumeLayout(false);
            splitDetail.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitDetail).EndInit();
            splitDetail.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvBatting).EndInit();
            ((System.ComponentModel.ISupportInitialize)bsGames).EndInit();
            ((System.ComponentModel.ISupportInitialize)bsBatting).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblFilter;
        private TextBox txtTeamFilter;
        private SplitContainer splitMain;
        private DataGridView dgvGames;
        private DataGridViewTextBoxColumn colPlayedAt;
        private DataGridViewTextBoxColumn colMatchup;
        private DataGridViewTextBoxColumn colResult;
        private DataGridViewTextBoxColumn colStatus;
        private SplitContainer splitDetail;
        private DataGridView dgvBatting;
        private DataGridViewTextBoxColumn colTeam;
        private DataGridViewTextBoxColumn colPlayer;
        private DataGridViewTextBoxColumn colAtBats;
        private DataGridViewTextBoxColumn colHits;
        private DataGridViewTextBoxColumn colHomeRuns;
        private DataGridViewTextBoxColumn colWalks;
        private DataGridViewTextBoxColumn colStrikeouts;
        private DataGridViewTextBoxColumn colRuns;
        private DataGridViewTextBoxColumn colRbi;
        private DataGridViewTextBoxColumn colAverage;
        private ListBox lstEvents;
        private Label lblDetail;
        private BindingSource bsGames;
        private BindingSource bsBatting;
    }
}
