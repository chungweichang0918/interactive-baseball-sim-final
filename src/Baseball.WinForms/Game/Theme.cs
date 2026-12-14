namespace Baseball.WinForms.Game;

// 球場與對話方塊共用深藍、暖金配色。
public static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(14, 27, 43);
    public static readonly Color Slate = Color.FromArgb(33, 52, 72);
    public static readonly Color Gold = Color.FromArgb(255, 204, 110);
    public static readonly Color PaleGold = Color.FromArgb(255, 233, 187);
    public static readonly Color Surface = Color.FromArgb(239, 244, 249);
    public static readonly Color Red = Color.FromArgb(135, 61, 66);
    private const int HeaderHeight = 58;

    // 在視窗頂端加上標題帶，既有控制項整批下移，再替內容套上配色。
    public static void Apply(Form form, string title)
    {
        form.SuspendLayout();
        foreach (Control control in form.Controls) control.Top += HeaderHeight;
        form.ClientSize = new Size(form.ClientSize.Width, form.ClientSize.Height + HeaderHeight);
        form.MinimumSize = new Size(form.MinimumSize.Width, form.MinimumSize.Height + HeaderHeight);
        form.BackColor = Surface;
        foreach (Control control in form.Controls) Style(control);

        var header = new Label
        {
            Dock = DockStyle.Top,
            Height = HeaderHeight,
            BackColor = Slate,
            ForeColor = PaleGold,
            Font = new Font("Microsoft JhengHei UI", 18F, FontStyle.Bold),
            Padding = new Padding(18, 0, 0, 0),
            Text = title,
            TextAlign = ContentAlignment.MiddleLeft
        };
        form.Controls.Add(header);
        header.SendToBack();
        form.ResumeLayout(true);
    }

    public static void Style(Control control)
    {
        switch (control)
        {
            case DataGridView grid:
                grid.EnableHeadersVisualStyles = false;
                grid.ColumnHeadersDefaultCellStyle.BackColor = Slate;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
                grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Slate;
                grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
                grid.DefaultCellStyle.SelectionBackColor = PaleGold;
                grid.DefaultCellStyle.SelectionForeColor = Color.Black;
                grid.BackgroundColor = Color.White;
                grid.BorderStyle = BorderStyle.None;
                grid.GridColor = Color.FromArgb(219, 228, 237);
                grid.DefaultCellStyle.ForeColor = Canvas;
                grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(246, 249, 252);
                break;
            case Button button:
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = Color.FromArgb(190, 145, 50);
                button.FlatAppearance.MouseOverBackColor = PaleGold;
                button.BackColor = Gold;
                button.ForeColor = Color.FromArgb(40, 30, 10);
                button.UseVisualStyleBackColor = false;
                break;
        }
        foreach (Control child in control.Controls) Style(child);
    }
}
