internal static class AppTheme
{
  internal static readonly Color s_ink = Color.FromArgb(32, 44, 60);
  internal static readonly Color s_background = Color.FromArgb(244, 247, 251);
  internal static readonly Color s_accent = Color.FromArgb(46, 91, 147);
  internal static readonly Color s_header = Color.FromArgb(226, 236, 248);
  internal static readonly Color s_error = Color.FromArgb(170, 40, 40);
  internal static readonly Padding s_pageInset = new(18, 8, 18, 16);
  internal static readonly Font s_body = new("Segoe UI", 9.5f);
  private static readonly Font s_strong = new("Segoe UI", 9.5f, FontStyle.Bold);

  internal const int CaptionWidth = 82;

  internal static Label ParameterLabel(string caption) => new()
  {
    Text = caption,
    Dock = DockStyle.Fill,
    TextAlign = ContentAlignment.MiddleLeft,
    Margin = Padding.Empty,
    Font = s_body
  };

  internal static void Apply(Form page)
  {
    page.SuspendLayout();
    page.Font = s_body;
    page.ForeColor = s_ink;
    page.BackColor = s_background;
    var commands = page.MainMenuStrip!;
    commands.SendToBack();
    commands.Font = s_body;
    commands.BackColor = Color.White;
    commands.ForeColor = s_ink;
    commands.Padding = new Padding(8, 5, 8, 5);
    commands.ShowItemToolTips = true;
    foreach (ToolStripItem item in commands.Items)
    {
      item.Padding = new Padding(9, 4, 9, 4);
      if (item.Text == "Рассчитать")
      {
        item.Font = s_strong;
        item.ForeColor = s_accent;
      }
    }
    StyleChildren(page);
    page.ResumeLayout(true);
  }

  private static void SetButtonColors(Button button)
  {
    button.BackColor = button.Enabled ? s_accent : s_header;
    button.ForeColor = button.Enabled ? Color.White : s_ink;
  }

  private static void StyleChildren(Control parent)
  {
    foreach (Control control in parent.Controls)
    {
      switch (control)
      {
        case Button button:
          button.Font = button is FormulaHelpButton ? s_strong : s_body;
          button.FlatStyle = FlatStyle.Flat;
          button.UseVisualStyleBackColor = false;
          button.FlatAppearance.BorderSize = 0;
          button.FlatAppearance.MouseOverBackColor = Color.FromArgb(37, 75, 124);
          button.EnabledChanged += (_, _) => SetButtonColors(button);
          SetButtonColors(button);

          button.Cursor = Cursors.Hand;
          break;
        case Label label when label.Font.SizeInPoints <= 11:
          label.Font = label.Font.Bold ? s_strong : s_body;
          break;
        case TextBoxBase or ComboBox or CheckBox or RadioButton:
          control.Font = s_body;
          break;
        case DataGridView grid:
          grid.Font = s_body;
          grid.EnableHeadersVisualStyles = false;
          grid.BackgroundColor = Color.White;
          grid.BorderStyle = BorderStyle.None;
          grid.GridColor = Color.FromArgb(217, 225, 234);
          var header = grid.ColumnHeadersDefaultCellStyle;
          header.BackColor = header.SelectionBackColor = s_header;
          header.ForeColor = header.SelectionForeColor = s_ink;
          header.Font = s_body;
          grid.DefaultCellStyle.ForeColor = grid.DefaultCellStyle.SelectionForeColor = s_ink;
          grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(199, 223, 247);
          break;
        case GroupBox group:
          group.Padding = new Padding(13, 8, 13, 10);
          group.ForeColor = s_ink;
          group.Font = s_strong;
          foreach (Control content in group.Controls)
          {
            content.Font = s_body;
          }
          StyleChildren(group);
          break;
        case Panel panel:
          StyleChildren(panel);
          break;
      }
    }
  }
}
