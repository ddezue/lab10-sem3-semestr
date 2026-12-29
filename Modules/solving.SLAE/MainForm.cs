using System.Globalization;

namespace SlaeSolver;

internal sealed partial class MainForm : Form
{
  private static readonly CultureInfo s_russian = CultureInfo.GetCultureInfo("ru-RU");
  private static readonly Color s_ink = AppTheme.s_ink;
  private static readonly Color s_error = AppTheme.s_error;
  private static readonly Color s_windowBackground = AppTheme.s_background;
  private static readonly Color s_matrixAccent = Color.FromArgb(77, 111, 150);
  private static readonly Font s_comparisonFont = new("Segoe UI", 10.5f);
  private static readonly Font s_expandedGridFont = new("Segoe UI", 11.5f);

  private readonly DataGridView _input = CreateGrid();
  private readonly Panel _inputFrame = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
  private readonly DataGridView _comparison = CreateGrid();
  private readonly DataGridView _roots = CreateGrid();
  private readonly Panel _workspace = new() { Dock = DockStyle.Fill };
  private readonly TableLayoutPanel _layout = new() { ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
  private readonly ComboBox _sizeInput = new()
  {
    DropDownStyle = ComboBoxStyle.DropDownList,
    Width = 60,
    Anchor = AnchorStyles.Left,
    Margin = new Padding(7, 0, 0, 0),
    AccessibleName = "Сколько параметров?"
  };
  private readonly Label _status = CreateLabel("", Color.DimGray);
  private readonly Label _solutionTitle = CreateLabel("", s_ink, bold: true, fontSize: 12.5f);
  private readonly Label _solutionNote = CreateLabel("", Color.DimGray, fontSize: 10.5f);
  private readonly Label _rootsNote = CreateLabel("", Color.DimGray);
  private readonly Label _rootsHint = CreateLabel("", Color.DimGray);
  private readonly MenuStrip _menu = new();
  private SolverMethods _selectedMethods = SolverMethods.All;
  private readonly ToolStripMenuItem _exportMenu = new("Экспорт") { Enabled = false };
  private readonly GroupBox _inputGroup;
  private object[][]? _exportRows;
  private bool _updatingInput;

  public MainForm()
  {
    Text = "Методы решения СЛАУ";
    Font = new Font("Segoe UI", 9.5f);
    BackColor = s_windowBackground;
    ForeColor = s_ink;
    AutoScaleMode = AutoScaleMode.Dpi;
    Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
    MinimumSize = new Size(Math.Min(860, workArea.Width), Math.Min(560, workArea.Height));
    Size = new Size(Math.Min(1120, workArea.Width), Math.Min(650, workArea.Height));
    StartPosition = FormStartPosition.CenterScreen;

    _menu.Items.Add("Рассчитать", null, async (_, _) => await CalculateAsync());
    var methodsMenu = new ToolStripMenuItem("Методы");
    void AddMethod(string name, SolverMethods method)
    {
      var item = new ToolStripMenuItem(name) { Checked = true };
      item.Click += (_, _) =>
      {
        if (_selectedMethods == method)
        {
          SetStatus("Выберите другой метод, прежде чем снять последнюю галочку.", s_error);
          return;
        }
        _selectedMethods ^= method;
        item.Checked = _selectedMethods.HasFlag(method);
        InvalidateResult("Выбор методов изменён. Нажмите «Рассчитать».");
        LayoutWorkspace();
      };
      methodsMenu.DropDownItems.Add(item);
    }
    AddMethod("Гаусса", SolverMethods.Gauss);
    AddMethod("Жордана - Гаусса", SolverMethods.GaussJordan);
    AddMethod("Крамера", SolverMethods.Cramer);
    _menu.Items.Add(methodsMenu);
    _menu.Items.Add("Очистить", null, (_, _) => ClearInput());
    var dataMenu = new ToolStripMenuItem("Данные");
    dataMenu.DropDownItems.Add("Сгенерировать случайные данные", null, (_, _) => GenerateSystem());
    dataMenu.DropDownItems.Add("Загрузить пример", null, (_, _) => LoadSample());
    dataMenu.DropDownItems.Add(new ToolStripSeparator());
    dataMenu.DropDownItems.Add("Импорт из Excel…", null, async (_, _) => await ImportExcelAsync());
    dataMenu.DropDownItems.Add("Импорт из Google Таблиц…", null, async (_, _) => await TransferGoogleAsync(export: false));
    _menu.Items.Add(dataMenu);
    _exportMenu.DropDownItems.Add("Новый лист Excel…", null, async (_, _) => await ExportExcelAsync());
    _exportMenu.DropDownItems.Add("Новый лист Google Таблиц…", null, async (_, _) => await TransferGoogleAsync(export: true));
    _menu.Items.Add(_exportMenu);
    MainMenuStrip = _menu;

    _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
    _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
    _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 240));
    _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 152));
    _inputGroup = BuildInput();
    _layout.Controls.Add(_inputGroup, 0, 0);
    _layout.Controls.Add(BuildRoots(), 1, 0);
    var results = BuildResults();
    _layout.Controls.Add(results, 0, 1);
    _layout.SetColumnSpan(results, 2);
    _workspace.Controls.Add(_layout);
    _workspace.Resize += (_, _) => LayoutWorkspace();

    Controls.Add(_workspace);
    Controls.Add(_menu);
    _sizeInput.SelectedIndexChanged += (_, _) => ResizeInput();
    _input.CellValueChanged += (_, args) =>
    {
      if (_updatingInput || args.RowIndex < 0 || args.ColumnIndex < 0)
      {
        return;
      }

      _input[args.ColumnIndex, args.RowIndex].ErrorText = "";
      InvalidateResult("Данные изменены. Нажмите «Рассчитать».");
    };
    LoadSample();
    Shown += async (_, _) => await CalculateAsync();
  }

  private GroupBox BuildInput()
  {
    var group = CreateGroup("Исходные данные", new Padding(0, 0, 7, 0));
    var settings = new TableLayoutPanel { Dock = DockStyle.Top, Height = 62, ColumnCount = 1, RowCount = 2 };
    settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
    settings.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
    var dimensions = new TableLayoutPanel
    {
      Dock = DockStyle.Fill,
      ColumnCount = 3,
      RowCount = 1,
      Margin = Padding.Empty
    };
    dimensions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
    dimensions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
    dimensions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
    dimensions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
    dimensions.Controls.Add(new Label
    {
      Text = "Сколько параметров?",
      AutoSize = true,
      Anchor = AnchorStyles.Left,
      Margin = Padding.Empty
    }, 0, 0);
    _sizeInput.Items.AddRange(Enumerable.Range(LinearSolver.MinSize, LinearSolver.MaxSize - LinearSolver.MinSize + 1).Cast<object>().ToArray());
    _sizeInput.SelectedItem = 3;
    dimensions.Controls.Add(_sizeInput, 1, 0);
    dimensions.Controls.Add(new Label
    {
      Text = $"От {LinearSolver.MinSize} до {LinearSolver.MaxSize}",
      ForeColor = Color.DimGray,
      AutoSize = true,
      Anchor = AnchorStyles.Left,
      Margin = new Padding(10, 0, 0, 0)
    }, 2, 0);
    settings.Controls.Add(dimensions, 0, 0);
    settings.Controls.Add(CreateLabel("A · X + B = 0", s_ink, bold: true, fontSize: 14f), 0, 1);

    _input.AccessibleName = "Матрица A и столбец B";
    _input.Dock = DockStyle.None;
    _input.BorderStyle = BorderStyle.None;
    _input.RowHeadersVisible = true;
    _input.RowHeadersWidth = 50;
    _input.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
    _input.RowTemplate.Height = 30;
    _input.RowHeadersDefaultCellStyle.BackColor = s_windowBackground;
    _input.RowHeadersDefaultCellStyle.ForeColor = s_matrixAccent;
    _inputFrame.Controls.Add(_input);
    _inputFrame.Resize += (_, _) => LayoutMatrix();
    _inputFrame.Paint += (_, args) => PaintMatrixFrame(args.Graphics);
    _status.AccessibleRole = AccessibleRole.StatusBar;
    _status.Dock = DockStyle.Bottom;
    _status.Height = 36;
    group.Controls.Add(_inputFrame);
    group.Controls.Add(_status);
    group.Controls.Add(settings);
    return group;
  }

  private void LayoutWorkspace()
  {
    int Scale(int value) => (int)Math.Round(value * DeviceDpi / 96d);
    int width = Math.Max(0, _workspace.ClientSize.Width - Scale(36));
    int count = Math.Max(2, _input.Rows.Count);
    int headerHeight = Math.Max(Scale(36), s_expandedGridFont.Height + Scale(14));
    _input.ColumnHeadersHeight = _roots.ColumnHeadersHeight = _comparison.ColumnHeadersHeight = headerHeight;
    int methodCount = System.Numerics.BitOperations.PopCount((uint)_selectedMethods);
    int available = _workspace.ClientSize.Height - Scale(222) - 2 * headerHeight;
    int methodHeight = Math.Clamp(available / (count + methodCount), Scale(30), Scale(68));
    int rowHeight = Math.Clamp((available - methodCount * methodHeight) / count, Scale(30), Scale(88));
    bool expandedRows = rowHeight >= Scale(44) && width >= Scale(1050);
    _input.Font = expandedRows ? s_expandedGridFont : Font;
    _roots.Font = expandedRows ? s_expandedGridFont : Font;
    _comparison.Font = expandedRows ? s_expandedGridFont : s_comparisonFont;
    SetRowHeight(_input, rowHeight);
    SetRowHeight(_roots, rowHeight);
    SetRowHeight(_comparison, methodHeight);
    _comparison.Height = _comparison.ColumnHeadersHeight + methodCount * methodHeight + 2;

    int resultsHeight = Scale(50) + Math.Max(Scale(115), _comparison.Height);
    int maxHeight = _workspace.ClientSize.Height - resultsHeight - Scale(24);
    int desired = Scale(140) + _input.ColumnHeadersHeight + count * rowHeight;
    int groupsHeight = Math.Min(Math.Max(Scale(152), maxHeight), desired);
    int gap = Scale(6);
    int height = groupsHeight + resultsHeight + gap;
    int top = Scale(8);
    _layout.RowStyles[0].Height = groupsHeight;
    _layout.RowStyles[1].Height = resultsHeight + gap;
    _layout.GetControlFromPosition(0, 1)!.Margin = new Padding(0, gap + Scale(10), 0, 0);
    _layout.SetBounds((_workspace.ClientSize.Width - width) / 2, top, width, height);
    LayoutMatrix();
    FitRoots();
  }

  private static void SetRowHeight(DataGridView grid, int height)
  {
    if (grid.RowTemplate.Height == height)
    {
      return;
    }

    grid.RowTemplate.Height = height;
    foreach (DataGridViewRow row in grid.Rows)
    {
      row.Height = height;
    }
  }

  private void LayoutMatrix()
  {
    int width = Math.Max(0, _inputFrame.ClientSize.Width - 22);
    int naturalWidth = _input.RowHeadersWidth + _input.Columns.Cast<DataGridViewColumn>().Sum(column => column.MinimumWidth);
    int horizontalBar = naturalWidth > width ? SystemInformation.HorizontalScrollBarHeight : 0;
    int height = _input.ColumnHeadersHeight + _input.Rows.GetRowsHeight(DataGridViewElementStates.Visible) + horizontalBar;
    _input.SetBounds((_inputFrame.ClientSize.Width - width) / 2, 0, width, Math.Min(_inputFrame.ClientSize.Height, height));
    _inputFrame.Invalidate();
  }

  private void PaintMatrixFrame(Graphics graphics)
  {
    int top = _input.ColumnHeadersHeight;
    int bottom = _input.Bottom - 1;
    if (_input.Controls.OfType<HScrollBar>().FirstOrDefault() is { Visible: true } scroll)
    {
      bottom -= scroll.Height;
    }

    if (bottom <= top + 2 || _input.Width < 30)
    {
      return;
    }

    using var pen = new Pen(s_matrixAccent, 2);
    int left = _input.Left - 8;
    int right = _input.Right + 7;
    graphics.DrawLines(pen, [new Point(left + 6, top), new Point(left, top), new Point(left, bottom), new Point(left + 6, bottom)]);
    graphics.DrawLines(pen, [new Point(right - 6, top), new Point(right, top), new Point(right, bottom), new Point(right - 6, bottom)]);
  }

  private GroupBox BuildResults()
  {
    var group = CreateGroup("Результаты расчёта", new Padding(0, 12, 0, 0));
    var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
    content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29));
    content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 71));
    var summary = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 0, 14, 0) };
    _solutionTitle.Dock = DockStyle.Top;
    void FitTitle() => _solutionTitle.Height = Math.Max(_solutionTitle.Font.Height + 12,
        TextRenderer.MeasureText(_solutionTitle.Text, _solutionTitle.Font, new Size(Math.Max(1, summary.Width - 8), int.MaxValue),
            TextFormatFlags.WordBreak).Height + 10);
    summary.Resize += (_, _) => FitTitle();
    _solutionTitle.TextChanged += (_, _) => FitTitle();
    _solutionNote.TextAlign = ContentAlignment.TopLeft;
    summary.Controls.Add(_solutionNote);
    summary.Controls.Add(_solutionTitle);
    _comparison.AccessibleName = "Время работы и результат каждого метода";
    _comparison.ReadOnly = true;
    _comparison.BorderStyle = BorderStyle.FixedSingle;
    _comparison.Dock = DockStyle.Top;
    _comparison.Font = s_comparisonFont;
    _comparison.ColumnHeadersHeight = 28;
    _comparison.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    _comparison.MultiSelect = false;
    _comparison.Columns.Add(CreateColumn("Метод", 35));
    _comparison.Columns.Add(CreateColumn("Время, мс", 22));
    _comparison.Columns.Add(CreateColumn("Результат", 43));
    content.Controls.Add(summary, 0, 0);
    content.Controls.Add(_comparison, 1, 0);
    group.Controls.Add(content);
    return group;
  }

  private GroupBox BuildRoots()
  {
    var group = CreateGroup("Корни уравнений", new Padding(7, 0, 0, 0));
    var gridFrame = new Panel { Dock = DockStyle.Fill };
    _roots.AccessibleName = "Сравнение корней, полученных тремя методами";
    _roots.ReadOnly = true;
    _roots.Dock = DockStyle.Top;
    _roots.BorderStyle = BorderStyle.FixedSingle;
    _roots.RowTemplate.Height = 30;
    _roots.Columns.Add(CreateColumn("Корень", 15));
    gridFrame.Resize += (_, _) => FitRoots();
    _rootsNote.TextAlign = ContentAlignment.MiddleCenter;
    gridFrame.Controls.Add(_rootsNote);
    gridFrame.Controls.Add(_roots);
    var heading = CreateLabel("Вектор решения X", s_ink, bold: true, fontSize: 14f);
    heading.Dock = DockStyle.Top;
    heading.Height = 62;
    heading.TextAlign = ContentAlignment.BottomLeft;
    heading.Padding = new Padding(0, 0, 0, 4);
    _rootsHint.Dock = DockStyle.Bottom;
    _rootsHint.Height = 46;
    group.Controls.Add(gridFrame);
    group.Controls.Add(_rootsHint);
    group.Controls.Add(heading);
    return group;
  }

  private void FitRoots()
  {
    _roots.Height = Math.Min(_roots.Parent!.ClientSize.Height,
        _roots.ColumnHeadersHeight + _roots.Rows.GetRowsHeight(DataGridViewElementStates.Visible) + 2);
    _roots.Visible = _roots.Rows.Count > 0;
    _rootsNote.Visible = _roots.Rows.Count == 0;
  }

  private int SizeOfSystem => (int)_sizeInput.SelectedItem!;

  private void ResizeInput()
  {
    _input.EndEdit();
    int size = SizeOfSystem;
    int oldSize = _input.Rows.Count;
    var previous = new object?[size, size + 1];
    int retained = Math.Min(size, oldSize);
    for (int row = 0; row < retained; ++row)
    {
      for (int column = 0; column < retained; ++column)
      {
        previous[row, column] = _input[column, row].Value;
      }

      previous[row, size] = _input[oldSize, row].Value;
    }

    _updatingInput = true;
    _input.SuspendLayout();
    try
    {
      _input.Columns.Clear();
      for (int column = 0; column <= size; ++column)
      {
        var cell = CreateColumn(column < size ? $"x{column + 1}" : "B", 1);
        cell.MinimumWidth = 63;
        cell.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        if (column == size)
        {
          cell.DefaultCellStyle.BackColor = Color.FromArgb(232, 243, 252);
          cell.HeaderCell.Style.BackColor = Color.FromArgb(204, 223, 244);
          cell.HeaderCell.Style.SelectionBackColor = cell.HeaderCell.Style.BackColor;
          cell.HeaderCell.ToolTipText = "Свободный член в уравнении A · X + B = 0";
        }

        if (column == size - 1)
        {
          cell.DividerWidth = 2;
        }

        _input.Columns.Add(cell);
      }
      _input.Rows.Add(size);
      for (int row = 0; row < size; ++row)
      {
        _input.Rows[row].HeaderCell.Value = (row + 1).ToString(s_russian);
        for (int column = 0; column <= size; ++column)
        {
          _input[column, row].Value = previous[row, column];
        }
      }
    }
    finally
    {
      _input.ResumeLayout();
      _updatingInput = false;
    }

    LayoutWorkspace();
    InvalidateResult($"Введите {size} уравнений с {size} переменными.");
  }

  private void LoadSample()
  {
    decimal[,] sample = { { 0, 2, 1, 3.5m }, { 1, -2, -3, -4 }, { 2, 3, 1, 2.5m } };
    LoadData(sample);
  }

  private void GenerateSystem()
  {
    using var dialog = new Shared.GeneratorDialog("Генерация СЛАУ", "Число неизвестных", SizeOfSystem,
        LinearSolver.MinSize, LinearSolver.MaxSize, -10, 10, offerKnownSolution: true);
    if (dialog.ShowDialog(this) != DialogResult.OK)
    {
      return;
    }

    int size = dialog.Count;
    if (dialog.UseKnownSolution)
    {
      LoadData(MatrixInput.CreateRandom(size));
      return;
    }

    var values = new decimal[size, size + 1];
    for (int row = 0; row < size; ++row)
    {
      for (int column = 0; column <= size; ++column)
      {
        values[row, column] = dialog.Range.Next();
      }
    }

    LoadData(values);
  }

  private void LoadData(decimal[,] values)
  {
    _input.CancelEdit();
    _sizeInput.SelectedItem = values.GetLength(0);
    if (_input.Rows.Count == 0)
    {
      ResizeInput();
    }

    _updatingInput = true;
    try
    {
      for (int row = 0; row < SizeOfSystem; ++row)
      {
        for (int column = 0; column <= SizeOfSystem; ++column)
        {
          _input[column, row].ErrorText = "";
          _input[column, row].Value = values[row, column].ToString("G29", s_russian);
        }
      }
    }
    finally
    {
      _updatingInput = false;
    }

    InvalidateResult("Данные готовы. Нажмите «Рассчитать».");
  }

  private void ClearInput()
  {
    _input.CancelEdit();
    _updatingInput = true;
    try
    {
      foreach (DataGridViewRow row in _input.Rows)
      {
        foreach (DataGridViewCell cell in row.Cells)
        {
          cell.Value = null;
          cell.ErrorText = "";
        }
      }
    }
    finally
    {
      _updatingInput = false;
    }
    InvalidateResult("Введите данные и нажмите «Рассчитать».");
    _input.Focus();
  }

  private async Task CalculateAsync()
  {
    if (!_menu.Enabled)
    {
      return;
    }

    int size = SizeOfSystem;
    if (!_input.EndEdit())
    {
      return;
    }

    var values = new decimal[size, size + 1];
    for (int row = 0; row < size; ++row)
    {
      for (int column = 0; column <= size; ++column)
      {
        DataGridViewCell cell = _input[column, row];
        if (MatrixInput.TryParseNumber(cell.Value?.ToString(), out values[row, column]))
        {
          continue;
        }

        string name = column == size ? "B" : $"x{column + 1}";
        InvalidateResult($"Уравнение {row + 1}, столбец {name}. Проверьте число и его точность.", s_error);
        cell.ErrorText = "Введите число. Дробную часть можно отделить запятой или точкой.";
        _input.CurrentCell = cell;
        _input.Focus();
        return;
      }
    }

    InvalidateResult("Выполняется расчёт…");
    SetBusy(true);
    try
    {
      MethodResult[] results = await LinearSolver.SolveAsync(values, _selectedMethods);
      if (!IsDisposed && !Disposing)
      {
        ShowResults(results, values);
      }
    }
    finally
    {
      if (!IsDisposed && !Disposing)
      {
        SetBusy(false);
      }
    }
  }

  private void ShowResults(MethodResult[] results, decimal[,] values)
  {
    int size = values.GetLength(0);
    foreach (MethodResult result in results)
    {
      _comparison.Rows.Add(result.Name, result.Solution.Kind == SolutionKind.CramerTooLarge
                ? "-" : result.Elapsed.TotalMilliseconds.ToString("F4", s_russian), result.Solution.Kind switch
                {
                  SolutionKind.Unique => "Единственное решение",
                  SolutionKind.Inconsistent => "Нет решений",
                  SolutionKind.Infinite => "Бесконечно много",
                  SolutionKind.CramerTooLarge => $"Ошибка: максимум {LinearSolver.MaxCramerSize}×{LinearSolver.MaxCramerSize}",
                  _ => "Неприменим (det A = 0)"
                });
    }

    _comparison.ClearSelection();

    _status.Text = $"Уравнений: {size}. Переменных: {size}.";
    if (results.Any(result => result.Solution.Kind == SolutionKind.CramerTooLarge))
    {
      SetStatus($"Метод Крамера ограничен размером {LinearSolver.MaxCramerSize}×{LinearSolver.MaxCramerSize} из-за числа миноров.", s_error);
      _comparison.Rows[results.Length - 1].DefaultCellStyle.ForeColor = s_error;
      results = results.Where(result => result.Solution.Kind != SolutionKind.CramerTooLarge).ToArray();
      if (results.Length == 0)
      {
        _solutionTitle.Text = "Расчёт невозможен";
        _solutionNote.Text = "Уменьшите размер матрицы или выберите другой метод.";
        _rootsNote.Text = "Для этой системы выберите метод Гаусса или Жордана - Гаусса.";
        return;
      }
    }
    Solution solution = results[0].Solution;
    if (solution.Kind == SolutionKind.CramerUnavailable)
    {
      _solutionTitle.Text = "Метод неприменим";
      _solutionNote.Text = "det A = 0. Выберите метод Гаусса или Жордана - Гаусса для проверки совместности.";
      _rootsNote.Text = "Единственного решения нет.";
      return;
    }

    if (solution.Kind != SolutionKind.Unique)
    {
      _solutionTitle.Text = solution.Kind == SolutionKind.Inconsistent ? "Нет решений" : "Бесконечно много решений";
      _solutionNote.Text = "Матрица коэффициентов вырождена.";
      _rootsNote.Text = "У системы отсутствует единственный набор корней.";
      return;
    }

    bool sameRoots = results.All(result => solution.Roots.SequenceEqual(result.Solution.Roots));
    if (results.Length == 1)
    {
      _solutionTitle.Text = "Решение найдено";
      _solutionNote.Text = $"Метод {results[0].Name}";
    }
    else
    {
      _solutionTitle.Text = sameRoots ? "Корни совпадают" : "Результаты различаются";
      _solutionNote.Text = sameRoots ? "Выбранные методы дали одинаковые значения." : "Сравните значения в таблице корней.";
    }

    foreach (var result in results)
    {
      _roots.Columns.Add(CreateColumn(result.Name, result.Name == "Жордана - Гаусса" ? 35 : 25));
    }

    _rootsHint.Text = "Наведите на ячейку, чтобы увидеть точную дробь.";

    for (int itemIndex = 0; itemIndex < size; ++itemIndex)
    {
      DataGridViewRow row = _roots.Rows[_roots.Rows.Add($"x{itemIndex + 1}")];
      for (int method = 0; method < results.Length; ++method)
      {
        Fraction[] methodRoots = results[method].Solution.Roots;
        if (itemIndex >= methodRoots.Length)
        {
          continue;
        }

        row.Cells[method + 1].Value = methodRoots[itemIndex].Format(s_russian);
        row.Cells[method + 1].ToolTipText = methodRoots[itemIndex].ToString();
      }
    }
    _roots.ClearSelection();
    FitRoots();

    if (sameRoots)
    {
      _exportRows = MatrixInput.BuildExport(values, solution.Roots);
      _exportMenu.Enabled = true;
    }
  }

  private void InvalidateResult(string message, Color? color = null)
  {
    _exportRows = null;
    _exportMenu.Enabled = false;
    _comparison.Rows.Clear();
    _roots.Rows.Clear();
    while (_roots.Columns.Count > 1)
    {
      _roots.Columns.RemoveAt(_roots.Columns.Count - 1);
    }

    _solutionTitle.Text = "Сравнение методов";
    _solutionNote.Text = "";
    _rootsHint.Text = "";
    _rootsNote.Text = "Нажмите «Рассчитать», чтобы получить корни.";
    FitRoots();
    SetStatus(message, color);
  }

  private void SetStatus(string message, Color? color = null)
  {
    _status.Text = message;
    _status.ForeColor = color ?? Color.DimGray;
  }

  private void SetBusy(bool busy)
  {
    _inputGroup.Enabled = !busy;
    _menu.Enabled = !busy;
    UseWaitCursor = busy;
  }

  private static GroupBox CreateGroup(string title, Padding margin) => new()
  {
    Text = title,
    Dock = DockStyle.Fill,
    Margin = margin,
    Padding = new Padding(13, 8, 13, 10)
  };

  private static Label CreateLabel(string text, Color color, bool bold = false, float fontSize = 9.5f) => new()
  {
    Text = text,
    Dock = DockStyle.Fill,
    Margin = Padding.Empty,
    ForeColor = color,
    Font = new Font("Segoe UI", fontSize, bold ? FontStyle.Bold : FontStyle.Regular),
    TextAlign = ContentAlignment.MiddleLeft
  };

  private sealed class BufferedGrid : DataGridView
  {
    public BufferedGrid()
    {
      DoubleBuffered = true;
    }
  }

  private static DataGridView CreateGrid() => new BufferedGrid
  {
    Dock = DockStyle.Fill,
    Margin = Padding.Empty,
    BackgroundColor = Color.White,
    BorderStyle = BorderStyle.None,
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
            Alignment = DataGridViewContentAlignment.MiddleLeft, WrapMode = DataGridViewTriState.False,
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
