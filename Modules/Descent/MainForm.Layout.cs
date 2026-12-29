namespace Descent;

internal sealed partial class MainForm
{
  private const string FontName = "Segoe UI";
  private static readonly Color s_ink = Color.FromArgb(32, 44, 60);

  private void BuildLayout()
  {
    Text = "Метод покоординатного спуска";
    Font = new Font(FontName, 9.5f);
    BackColor = Color.FromArgb(244, 247, 251);
    ForeColor = s_ink;
    AutoScaleMode = AutoScaleMode.Dpi;
    MinimumSize = new Size(990, 710);
    ClientSize = new Size(1160, 738);
    StartPosition = FormStartPosition.CenterScreen;

    var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = AppTheme.s_pageInset, ColumnCount = 2, RowCount = 1 };
    root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 410));
    root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

    var left = CreateRows(224, 232);
    left.RowCount = 3;
    left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
    var right = CreateRows(0, 215);
    root.Controls.Add(left, 0, 0);
    root.Controls.Add(right, 1, 0);

    AddGroup(left, 0, "Исходные данные", CreateInputPanel());
    var output = CreateRows(0, 68);
    output.Controls.Add(_result, 0, 0);
    output.Controls.Add(_status, 0, 1);
    AddGroup(left, 1, "Результат", output);
    AddGroup(right, 0, "Траектория спуска", _plot);
    AddGroup(right, 1, "Итерации", _grid);
    Controls.Add(root);
    var commands = new MenuStrip();
    commands.Items.Add("Рассчитать", null, (_, _) => Calculate());
    commands.Items.Add("Случайная точка", null, (_, _) => GenerateStart());
    commands.Items.Add("Пример", null, (_, _) => LoadExample());
    commands.Items.Add("Очистить", null, (_, _) => ClearInput());
    MainMenuStrip = commands;
    Controls.Add(commands);
  }

  private Control CreateInputPanel()
  {
    var input = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
    input.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
    input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
    for (int row = 0; row < input.RowCount; ++row)
    {
      input.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
    }

    var formula = CreateLabel("F(x, y) = (x − 1)² + (y − 1)² − xy", s_ink, true, 11);
    input.Controls.Add(formula, 0, 0);
    input.SetColumnSpan(formula, 2);
    input.Controls.Add(AppTheme.ParameterLabel("Начало x₀"), 0, 1);
    input.Controls.Add(_startX, 1, 1);
    input.Controls.Add(AppTheme.ParameterLabel("Начало y₀"), 0, 2);
    input.Controls.Add(_startY, 1, 2);
    input.Controls.Add(AppTheme.ParameterLabel("Точность ε"), 0, 3);
    input.Controls.Add(_tolerance, 1, 3);
    return input;
  }

  private void ConfigureGrid()
  {
    _grid.ReadOnly = true;
    _grid.MultiSelect = false;
    _grid.CurrentCellChanged += (_, _) => _plot.SelectStep(_grid.CurrentCell?.RowIndex ?? -1);
    _grid.VirtualMode = true;
    _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

    foreach (var name in new[] { "Цикл", "X", "Y", "F(x, y)" })
    {
      _grid.Columns.Add(CreateColumn(name, name == "Цикл" ? 50 : 100));
    }

    _grid.CellValueNeeded += (_, eventArgs) =>
    {
      if (eventArgs.RowIndex < 0 || eventArgs.RowIndex >= _steps.Count)
      {
        return;
      }

      var (cycle, position, value, _) = _steps[eventArgs.RowIndex];
      eventArgs.Value = eventArgs.ColumnIndex switch
      {
        0 => cycle,
        1 => FormatNumber(position.CoordinateX),
        2 => FormatNumber(position.CoordinateY),
        _ => FormatNumber(value)
      };
    };
  }

  private static TableLayoutPanel CreateRows(int top, int bottom)
  {
    var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
    foreach (int height in new[] { top, bottom })
    {
      panel.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
    }

    return panel;
  }

  private static void AddGroup(TableLayoutPanel parent, int row, string title, Control child)
  {
    var group = CreateGroup(title, new Padding(4));
    group.Controls.Add(child);
    parent.Controls.Add(group, 0, row);
  }

  private static GroupBox CreateGroup(string title, Padding margin) => new()
  {
    Text = title,
    Dock = DockStyle.Fill,
    Margin = margin,
    Padding = new Padding(10, 9, 10, 9)
  };

  private static Label CreateLabel(string text, Color color, bool bold = false, float fontSize = 9.5f) => new()
  {
    Text = text,
    Dock = DockStyle.Fill,
    Margin = Padding.Empty,
    ForeColor = color,
    Font = new Font(FontName, fontSize, bold ? FontStyle.Bold : FontStyle.Regular),
    TextAlign = ContentAlignment.MiddleLeft,
    UseCompatibleTextRendering = true
  };

  private static DataGridView CreateGrid() => new()
  {
    Dock = DockStyle.Fill,
    Margin = Padding.Empty,
    BackgroundColor = Color.White,
    BorderStyle = BorderStyle.FixedSingle,
    GridColor = Color.FromArgb(217, 225, 234),
    RowHeadersVisible = false,
    AllowUserToAddRows = false,
    AllowUserToDeleteRows = false,
    AllowUserToResizeRows = false,
    EnableHeadersVisualStyles = false,
    ColumnHeadersHeight = 28,
    ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
    RowTemplate = { Height = 25 },
    ColumnHeadersDefaultCellStyle =
        {
            BackColor = Color.FromArgb(226, 236, 248), ForeColor = s_ink,
            SelectionBackColor = Color.FromArgb(226, 236, 248), SelectionForeColor = s_ink
        },
    DefaultCellStyle =
        {
            BackColor = Color.White, ForeColor = s_ink,
            SelectionBackColor = Color.FromArgb(199, 223, 247), SelectionForeColor = s_ink
        }
  };

  private static DataGridViewTextBoxColumn CreateColumn(string title, float weight) => new()
  {
    HeaderText = title,
    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
    FillWeight = weight,
    SortMode = DataGridViewColumnSortMode.NotSortable
  };
}
