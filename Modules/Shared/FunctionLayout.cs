namespace Shared;

internal static class FunctionLayout
{
  internal static Control Create(TableLayoutPanel parameters, Label status, TableLayoutPanel values, Label? warning = null)
  {
    var sections = new TableLayoutPanel
    {
      Dock = DockStyle.Fill,
      ColumnCount = 1,
      RowCount = 2,
      Margin = Padding.Empty
    };
    const int FrameHeight = 46;
    int inputHeight = FrameHeight + parameters.RowStyles.Cast<RowStyle>().Sum(style => (int)style.Height);
    parameters.Dock = DockStyle.Top;
    parameters.Height = inputHeight - FrameHeight;
    sections.RowStyles.Add(new RowStyle(SizeType.Absolute, inputHeight));
    sections.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

    var input = new GroupBox { Text = "Параметры", Dock = DockStyle.Fill };
    input.Controls.Add(parameters);
    sections.Controls.Add(input, 0, 0);

    var output = new GroupBox { Text = "Результат", Dock = DockStyle.Fill, Margin = new Padding(0, 15, 0, 0) };
    var rows = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
    rows.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
    rows.RowStyles.Add(new RowStyle(SizeType.Absolute, 124));
    rows.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
    rows.Controls.Add(status, 0, 0);
    rows.Controls.Add(values, 0, 1);
    if (warning != null)
    {
      rows.Controls.Add(warning, 0, 2);
    }

    output.Controls.Add(rows);
    sections.Controls.Add(output, 0, 1);
    return sections;
  }
}
