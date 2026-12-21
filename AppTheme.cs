internal static class AppTheme
{
    internal static readonly Color Ink = Color.FromArgb(32, 44, 60);
    internal static readonly Color Background = Color.FromArgb(244, 247, 251);
    internal static readonly Color Accent = Color.FromArgb(46, 91, 147);
    internal static readonly Color Header = Color.FromArgb(226, 236, 248);
    internal static readonly Color Error = Color.FromArgb(170, 40, 40);
    internal static readonly Padding PageInset = new(18, 8, 18, 16);
    internal static readonly Font Body = new("Segoe UI", 9.5f);
    private static readonly Font Strong = new("Segoe UI", 9.5f, FontStyle.Bold);

    internal const int CaptionWidth = 82;

    internal static Label ParameterLabel(string caption) => new()
    {
        Text = caption,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        Margin = Padding.Empty,
        Font = Body
    };

    internal static void Apply(Form page)
    {
        page.SuspendLayout();
        page.Font = Body;
        page.ForeColor = Ink;
        page.BackColor = Background;
        var commands = page.MainMenuStrip!;
        commands.SendToBack();
        commands.Font = Body;
        commands.BackColor = Color.White;
        commands.ForeColor = Ink;
        commands.Padding = new Padding(8, 5, 8, 5);
        commands.ShowItemToolTips = true;
        foreach (ToolStripItem item in commands.Items)
        {
            item.Padding = new Padding(9, 4, 9, 4);
            if (item.Text == "Рассчитать")
            {
                item.Font = Strong;
                item.ForeColor = Accent;
            }
        }
        StyleChildren(page);
        page.ResumeLayout(true);
    }

    private static void StyleChildren(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            switch (control)
            {
                case Button button:
                    button.Font = Body;
                    button.FlatStyle = FlatStyle.Flat;
                    button.UseVisualStyleBackColor = false;
                    button.FlatAppearance.BorderSize = 0;
                    button.FlatAppearance.MouseOverBackColor = Color.FromArgb(37, 75, 124);
                    button.BackColor = Accent;
                    button.ForeColor = Color.White;
                    button.Cursor = Cursors.Hand;
                    break;
                case Label { Text: "?" } help:
                    help.Font = Strong;
                    help.BackColor = Accent;
                    help.ForeColor = Color.White;
                    break;
                case Label label when label.Font.SizeInPoints <= 11:
                    label.Font = label.Font.Bold ? Strong : Body;
                    break;
                case TextBoxBase or ComboBox or CheckBox or RadioButton:
                    control.Font = Body;
                    break;
                case DataGridView grid:
                    grid.EnableHeadersVisualStyles = false;
                    grid.BackgroundColor = Color.White;
                    grid.BorderStyle = BorderStyle.None;
                    grid.GridColor = Color.FromArgb(217, 225, 234);
                    var header = grid.ColumnHeadersDefaultCellStyle;
                    header.BackColor = header.SelectionBackColor = Header;
                    header.ForeColor = header.SelectionForeColor = Ink;
                    header.Font = Body;
                    grid.DefaultCellStyle.ForeColor = grid.DefaultCellStyle.SelectionForeColor = Ink;
                    grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(199, 223, 247);
                    break;
                case GroupBox group:
                    group.Padding = new Padding(13, 8, 13, 10);
                    group.ForeColor = Ink;
                    StyleChildren(group);
                    break;
                case Panel panel:
                    StyleChildren(panel);
                    break;
            }
        }
    }
}


