#nullable disable

namespace Baseball.WinForms.Forms
{
    partial class FormGameSetup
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

        private void BuildSide(GroupBox group, string title, Point location, ComboBox team, ComboBox pitcher,
            CheckedListBox lineup, Label count, Button up, Button down, Label teamLabel, Label pitcherLabel,
            ComboBox bats, int tabIndex)
        {
            group.Location = location;
            group.Size = new Size(420, 442);
            group.Text = title;
            group.TabIndex = tabIndex;
            group.Controls.Add(teamLabel);
            group.Controls.Add(team);
            group.Controls.Add(pitcherLabel);
            group.Controls.Add(pitcher);
            group.Controls.Add(count);
            group.Controls.Add(lineup);
            group.Controls.Add(up);
            group.Controls.Add(down);
            group.Controls.Add(new Label { Text = "選取球員的打擊側", AutoSize = true, Location = new Point(16, 405) });
            bats.DropDownStyle = ComboBoxStyle.DropDownList;
            bats.Location = new Point(151, 399);
            bats.Size = new Size(195, 25);
            bats.AccessibleName = "選取球員的打擊側";
            group.Controls.Add(bats);

            teamLabel.AutoSize = true;
            teamLabel.Location = new Point(16, 34);
            teamLabel.Text = "球隊";
            team.DropDownStyle = ComboBoxStyle.DropDownList;
            team.Location = new Point(88, 30);
            team.Size = new Size(316, 25);
            team.SelectedIndexChanged += cmbTeam_SelectedIndexChanged;

            pitcherLabel.AutoSize = true;
            pitcherLabel.Location = new Point(16, 72);
            pitcherLabel.Text = "先發投手";
            pitcher.DropDownStyle = ComboBoxStyle.DropDownList;
            pitcher.Location = new Point(88, 68);
            pitcher.Size = new Size(316, 25);

            count.Location = new Point(16, 104);
            count.Size = new Size(388, 24);
            count.TextAlign = ContentAlignment.MiddleLeft;

            lineup.CheckOnClick = false;
            lineup.FormattingEnabled = true;
            lineup.Location = new Point(16, 132);
            lineup.Size = new Size(330, 252);
            lineup.Format += clbLineup_Format;
            lineup.ItemCheck += clbLineup_ItemCheck;

            up.Location = new Point(354, 132);
            up.Size = new Size(50, 44);
            up.Text = "▲";
            up.Click += btnMove_Click;
            down.Location = new Point(354, 184);
            down.Size = new Size(50, 44);
            down.Text = "▼";
            down.Click += btnMove_Click;
        }

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            grpAway = new GroupBox();
            cmbAway = new ComboBox();
            cmbAwayPitcher = new ComboBox();
            cmbAwayBats = new ComboBox();
            clbAway = new CheckedListBox();
            lblAwayCount = new Label();
            btnAwayUp = new Button();
            btnAwayDown = new Button();
            lblAwayTeam = new Label();
            lblAwayPitcher = new Label();
            grpHome = new GroupBox();
            cmbHome = new ComboBox();
            cmbHomePitcher = new ComboBox();
            cmbHomeBats = new ComboBox();
            clbHome = new CheckedListBox();
            lblHomeCount = new Label();
            btnHomeUp = new Button();
            btnHomeDown = new Button();
            lblHomeTeam = new Label();
            lblHomePitcher = new Label();
            lblInnings = new Label();
            nudInnings = new NumericUpDown();
            rdoInteractive = new RadioButton();
            rdoRuleDemo = new RadioButton();
            btnStart = new Button();
            btnCancel = new Button();
            errProvider = new ErrorProvider(components);
            ((System.ComponentModel.ISupportInitialize)nudInnings).BeginInit();
            ((System.ComponentModel.ISupportInitialize)errProvider).BeginInit();
            SuspendLayout();
            //
            // 兩隊設定區
            //
            BuildSide(grpAway, "客隊（先攻）", new Point(18, 14), cmbAway, cmbAwayPitcher, clbAway, lblAwayCount, btnAwayUp, btnAwayDown, lblAwayTeam, lblAwayPitcher, cmbAwayBats, 0);
            BuildSide(grpHome, "主隊（後攻）", new Point(456, 14), cmbHome, cmbHomePitcher, clbHome, lblHomeCount, btnHomeUp, btnHomeDown, lblHomeTeam, lblHomePitcher, cmbHomeBats, 1);
            //
            // 我方球隊
            //
            var lblControlledTeam = new Label { Text = "我方球隊", AutoSize = true, Location = new Point(20, 473) };
            cmbControlledTeam = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(110, 470), Size = new Size(300, 25), TabIndex = 2
            };
            Controls.Add(lblControlledTeam);
            Controls.Add(cmbControlledTeam);
            //
            // lblInnings
            //
            lblInnings.AutoSize = true;
            lblInnings.Location = new Point(20, 516);
            lblInnings.Text = "局數";
            //
            // nudInnings
            //
            nudInnings.Location = new Point(66, 512);
            nudInnings.Maximum = new decimal(new int[] { 9, 0, 0, 0 });
            nudInnings.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            nudInnings.Size = new Size(64, 25);
            nudInnings.TabIndex = 2;
            nudInnings.Value = new decimal(new int[] { 3, 0, 0, 0 });
            //
            // rdoInteractive
            //
            rdoInteractive.AutoSize = true;
            rdoInteractive.Checked = true;
            rdoInteractive.Location = new Point(164, 514);
            rdoInteractive.TabIndex = 3;
            rdoInteractive.TabStop = true;
            rdoInteractive.Text = "完整比賽（投球／打擊／守備）";
            //
            // rdoRuleDemo
            //
            rdoRuleDemo.AutoSize = true;
            rdoRuleDemo.Location = new Point(390, 514);
            rdoRuleDemo.TabIndex = 4;
            rdoRuleDemo.Text = "規則展示（數字鍵指定事件）";
            //
            // btnStart
            //
            btnStart.Location = new Point(628, 502);
            btnStart.Size = new Size(140, 42);
            btnStart.TabIndex = 5;
            btnStart.Text = "開始比賽";
            btnStart.Click += btnStart_Click;
            //
            // btnCancel
            //
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Location = new Point(776, 502);
            btnCancel.Size = new Size(100, 42);
            btnCancel.TabIndex = 6;
            btnCancel.Text = "取消";
            //
            // errProvider
            //
            errProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink;
            errProvider.ContainerControl = this;
            //
            // FormGameSetup
            //
            AcceptButton = btnStart;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            CancelButton = btnCancel;
            ClientSize = new Size(894, 560);
            Controls.Add(grpAway);
            Controls.Add(grpHome);
            Controls.Add(lblInnings);
            Controls.Add(nudInnings);
            Controls.Add(rdoInteractive);
            Controls.Add(rdoRuleDemo);
            Controls.Add(btnStart);
            Controls.Add(btnCancel);
            Font = new Font("Microsoft JhengHei UI", 10F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FormGameSetup";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "比賽設定";
            ((System.ComponentModel.ISupportInitialize)nudInnings).EndInit();
            ((System.ComponentModel.ISupportInitialize)errProvider).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private ComboBox cmbControlledTeam;
        private ComboBox cmbAwayBats;
        private ComboBox cmbHomeBats;
        private GroupBox grpAway;
        private ComboBox cmbAway;
        private ComboBox cmbAwayPitcher;
        private CheckedListBox clbAway;
        private Label lblAwayCount;
        private Button btnAwayUp;
        private Button btnAwayDown;
        private Label lblAwayTeam;
        private Label lblAwayPitcher;
        private GroupBox grpHome;
        private ComboBox cmbHome;
        private ComboBox cmbHomePitcher;
        private CheckedListBox clbHome;
        private Label lblHomeCount;
        private Button btnHomeUp;
        private Button btnHomeDown;
        private Label lblHomeTeam;
        private Label lblHomePitcher;
        private Label lblInnings;
        private NumericUpDown nudInnings;
        private RadioButton rdoInteractive;
        private RadioButton rdoRuleDemo;
        private Button btnStart;
        private Button btnCancel;
        private ErrorProvider errProvider;
    }
}
