#nullable disable

namespace Baseball.WinForms.Forms
{
    partial class FormMain
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
            if (disposing) foreach (var font in hudFonts) font.Dispose();
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            view = new Baseball.WinForms.Widgets.GameView();
            btnPlayers = new Baseball.WinForms.Widgets.HudButton();
            btnRecords = new Baseball.WinForms.Widgets.HudButton();
            btnLog = new Baseball.WinForms.Widgets.HudButton();
            btnPause = new Baseball.WinForms.Widgets.HudButton();
            btnAbandon = new Baseball.WinForms.Widgets.HudButton();
            btnRetry = new Baseball.WinForms.Widgets.HudButton();
            btnNewGame = new Baseball.WinForms.Widgets.HudButton();
            pnlLog = new Panel();
            rtbLog = new RichTextBox();
            lblLogTitle = new Label();
            gameTimer = new System.Windows.Forms.Timer(components);
            view.SuspendLayout();
            pnlLog.SuspendLayout();
            SuspendLayout();
            //
            // view
            //
            view.Controls.Add(btnPlayers);
            view.Controls.Add(btnRecords);
            view.Controls.Add(btnLog);
            view.Controls.Add(btnPause);
            view.Controls.Add(btnAbandon);
            view.Controls.Add(btnRetry);
            view.Controls.Add(btnNewGame);
            view.Controls.Add(pnlLog);
            view.Dock = DockStyle.Fill;
            view.Location = new Point(0, 0);
            view.Name = "view";
            view.Size = new Size(1280, 720);
            view.TabIndex = 0;
            view.TabStop = false;
            view.Resize += view_Resize;
            //
            // btnPlayers
            //
            btnPlayers.Name = "btnPlayers";
            btnPlayers.Text = "球員管理";
            btnPlayers.Click += btnPlayers_Click;
            //
            // btnRecords
            //
            btnRecords.Name = "btnRecords";
            btnRecords.Text = "歷史紀錄";
            btnRecords.Click += btnRecords_Click;
            //
            // btnLog
            //
            btnLog.Name = "btnLog";
            btnLog.Text = "賽事訊息";
            btnLog.Click += btnLog_Click;
            //
            // btnPause
            //
            btnPause.Name = "btnPause";
            btnPause.Text = "暫停";
            btnPause.Click += btnPause_Click;
            //
            // btnAbandon
            //
            btnAbandon.Name = "btnAbandon";
            btnAbandon.Text = "中止比賽";
            btnAbandon.Click += btnAbandon_Click;
            //
            // btnRetry
            //
            btnRetry.Name = "btnRetry";
            btnRetry.Text = "重試儲存（0）";
            btnRetry.Click += btnRetry_Click;
            //
            // btnNewGame
            //
            btnNewGame.Name = "btnNewGame";
            btnNewGame.Text = "開始新比賽";
            btnNewGame.Click += btnNewGame_Click;
            //
            // pnlLog
            //
            pnlLog.BackColor = Game.Theme.Canvas;
            pnlLog.BorderStyle = BorderStyle.FixedSingle;
            pnlLog.Controls.Add(rtbLog);
            pnlLog.Controls.Add(lblLogTitle);
            pnlLog.Name = "pnlLog";
            pnlLog.Padding = new Padding(8, 4, 4, 6);
            //
            // rtbLog
            //
            rtbLog.BackColor = Game.Theme.Canvas;
            rtbLog.BorderStyle = BorderStyle.None;
            rtbLog.Dock = DockStyle.Fill;
            rtbLog.ForeColor = Color.White;
            rtbLog.Name = "rtbLog";
            rtbLog.ReadOnly = true;
            rtbLog.ScrollBars = RichTextBoxScrollBars.None;
            rtbLog.TabStop = false;
            rtbLog.Text = "";
            //
            // lblLogTitle
            //
            lblLogTitle.Dock = DockStyle.Top;
            lblLogTitle.ForeColor = Game.Theme.Gold;
            lblLogTitle.Name = "lblLogTitle";
            lblLogTitle.Size = new Size(200, 30);
            lblLogTitle.Text = "賽事訊息";
            lblLogTitle.TextAlign = ContentAlignment.MiddleLeft;
            //
            // gameTimer
            //
            gameTimer.Enabled = true;
            gameTimer.Interval = 16;
            gameTimer.Tick += gameTimer_Tick;
            //
            // FormMain
            //
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Game.Theme.Canvas;
            ClientSize = new Size(1120, 630);
            Controls.Add(view);
            Font = new Font("Microsoft JhengHei UI", 10F);
            KeyPreview = true;
            MinimumSize = new Size(816, 500);
            Name = "FormMain";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "棒球互動模擬";
            Deactivate += FormMain_Deactivate;
            FormClosing += FormMain_FormClosing;
            KeyDown += FormMain_KeyDown;
            KeyUp += FormMain_KeyUp;
            view.ResumeLayout(false);
            pnlLog.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Baseball.WinForms.Widgets.GameView view;
        private Baseball.WinForms.Widgets.HudButton btnPlayers;
        private Baseball.WinForms.Widgets.HudButton btnRecords;
        private Baseball.WinForms.Widgets.HudButton btnLog;
        private Baseball.WinForms.Widgets.HudButton btnPause;
        private Baseball.WinForms.Widgets.HudButton btnAbandon;
        private Baseball.WinForms.Widgets.HudButton btnRetry;
        private Baseball.WinForms.Widgets.HudButton btnNewGame;
        private Panel pnlLog;
        private RichTextBox rtbLog;
        private Label lblLogTitle;
        private System.Windows.Forms.Timer gameTimer;
    }
}
