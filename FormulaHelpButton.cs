internal sealed class FormulaHelpButton : Button
{
  private const int Gap = 6;
  internal const int ColumnWidth = 35;

  internal TextBox FormulaField
  {
    get;
  }

  internal FormulaHelpButton(TextBox field, ToolTip hints, string description)
  {
    FormulaField = field;
    field.Font = AppTheme.s_body;
    Text = "?";
    AccessibleName = "Подсказка по вводу формулы";
    Anchor = AnchorStyles.Top | AnchorStyles.Right;
    Margin = new Padding(Gap, field.Margin.Top, 0, 0);
    Size = new Size(field.PreferredHeight, field.PreferredHeight);
    hints.SetToolTip(this, description);
    Click += (_, _) => MessageBox.Show(this, description, "Ввод формулы",
        MessageBoxButtons.OK, MessageBoxIcon.Information);
  }
}
