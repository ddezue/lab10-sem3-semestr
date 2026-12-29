namespace SortingLab
{
  public partial class MainForm
  {
    private void BuildLayout()
    {
      Text = "Олимпиадные сортировки";
      Size = new Size(1300, 880);
      StartPosition = FormStartPosition.CenterScreen;
      MinimumSize = new Size(1020, 750);

      var mainMenu = new MenuStrip();

      mainMenu.Items.Add("Рассчитать", null, (_, _) => RunSorts());
      mainMenu.Items.Add("Очистить", null, (_, _) => ClearAll());

      var dataMenu = new ToolStripMenuItem("Данные");
      dataMenu.DropDownItems.Add("Сгенерировать случайные данные", null, (_, _) => GenerateData());
      dataMenu.DropDownItems.Add("Загрузить пример", null, (_, _) => LoadSample());
      dataMenu.DropDownItems.Add(new ToolStripSeparator());
      dataMenu.DropDownItems.Add("Импорт из Excel…", null, (_, _) => LoadFromExcel());
      dataMenu.DropDownItems.Add("Импорт из Google Таблиц…", null, (_, _) => LoadFromGoogle());
      mainMenu.Items.Add(dataMenu);

      _exportMenu.DropDownItems.Add("Новый лист Excel…", null, async (_, _) => await ExportAsync(false));
      _exportMenu.DropDownItems.Add("Новый лист Google Таблиц…", null, async (_, _) => await ExportAsync(true));
      _exportMenu.DropDownOpening += (_, _) => _updateSource.Visible = File.Exists(_lastExcelFilePath);
      _updateSource.Click += (_, _) => SaveSortedToExcel();
      _exportMenu.DropDownItems.Add(_updateSource);
      mainMenu.Items.Add(_exportMenu);
      MainMenuStrip = mainMenu;
      Controls.Add(mainMenu);

      _statusLabel = new Label
      {
        Dock = DockStyle.Bottom,
        Height = 38,
        Padding = new Padding(18, 0, 0, 0),
        TextAlign = ContentAlignment.MiddleLeft
      };
      _statusLabel.Visible = false;
      _statusLabel.TextChanged += (_, _) => _statusLabel.Visible = _statusLabel.Text.Length > 0;
      Controls.Add(_statusLabel);

      var root = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 2,
        RowCount = 1,
        Padding = AppTheme.s_pageInset
      };
      root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 404));
      root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      _settings = BuildSettings();
      root.Controls.Add(_settings, 0, 0);
      var layout = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 1,
        RowCount = 3,
        Margin = new Padding(10, 0, 0, 0)
      };
      layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
      layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 242));
      root.Controls.Add(layout, 1, 0);
      _dataInputGrid = new BufferedGrid
      {
        Dock = DockStyle.Fill,
        ColumnHeadersHeight = 32,
        RowTemplate = { Height = 28 },
        Name = "InputGrid",
        AllowUserToAddRows = true,
        AllowUserToDeleteRows = true,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        RowHeadersVisible = false,
        BackgroundColor = Color.White,
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
        ScrollBars = ScrollBars.Both,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
        AllowUserToResizeRows = false,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
      };

      var valueColumn = new DataGridViewTextBoxColumn
      {
        Name = "ValueColumn",
        MinimumWidth = 150,
        HeaderText = "Значение",
        AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
        SortMode = DataGridViewColumnSortMode.NotSortable
      };
      _dataInputGrid.Columns.Add(valueColumn);
      _dataInputGrid.CellValueChanged += (_, change) =>
      {
        if (change.ColumnIndex == 0 && change.RowIndex >= 0)
        {
          _exportMenu.Enabled = false;
        }
      };
      _dataInputGrid.RowsRemoved += (_, _) => _exportMenu.Enabled = false;

      layout.Controls.Add(Section("Данные", _dataInputGrid), 0, 0);

      _visualizationPanel = new DoubleBufferedPanel
      {
        Dock = DockStyle.Fill,
        BackColor = Color.White,
        BorderStyle = BorderStyle.None
      };
      _visualizationPanel.Paint += PaintVisualization;
      var chart = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
      chart.Controls.Add(_visualizationPanel);
      chart.Controls.Add(_chartHeading);
      layout.Controls.Add(Section("Визуализация", chart), 0, 1);

      _resultsGrid = new BufferedGrid
      {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        RowHeadersVisible = false,
        BackgroundColor = Color.White,
        RowTemplate = { Height = 26 },
        ColumnHeadersHeight = 30,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        AllowUserToResizeRows = false,
        ScrollBars = ScrollBars.Vertical
      };
      _resultsGrid.Columns.Add("AlgorithmColumn", "Алгоритм");
      _resultsGrid.Columns.Add("TimeColumn", "Время (мс)");
      _resultsGrid.Columns.Add("IterationsColumn", "Проходы");
      _resultsGrid.Columns.Add("StatusColumn", "Статус");
      layout.Controls.Add(Section("Сравнение алгоритмов", _resultsGrid), 0, 2);

      Controls.Add(root);
      root.BringToFront();
      LoadSample();
    }

    private void LoadSample()
    {
      _manualInputTextBox.Clear();
      _statusLabel.Text = string.Empty;
      SetData([12, 4, 17, 8, 15, 2, 10, 6, 14, 1, 18, 9, 3, 11, 7, 19, 5, 16, 13, 20]);
    }

    private static GroupBox Section(string title, Control content)
    {
      var group = new GroupBox { Text = title, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 8) };
      group.Controls.Add(content);
      return group;
    }

    private static CheckBox Option(string text, bool selected = true) => new()
    {
      Text = text,
      Checked = selected,
      AutoSize = true,
      Anchor = AnchorStyles.Left,
      Margin = new Padding(2, 4, 6, 4)
    };

    private static TextBox Field(string text) => new()
    {
      Text = text,
      Anchor = AnchorStyles.Left | AnchorStyles.Right,
      Margin = new Padding(3, 4, 8, 4)
    };

    private static TableLayoutPanel Rows(int count)
    {
      var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = count };
      table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      for (int row = 0; row < count; ++row)
      {
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / count));
      }
      return table;
    }

    private Control BuildSettings()
    {
      var settings = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = Padding.Empty };
      settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 212));
      settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 164));
      settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 168));
      settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
      settings.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

      var generation = Rows(4);
      _countTextBox = Field("20");
      _minValueTextBox = Field("-1000000000000");
      _maxValueTextBox = Field("1000000000000");
      _fractionalCheckBox = Option("Дробные числа");
      generation.Controls.Add(AppTheme.ParameterLabel("Количество"), 0, 0);
      generation.Controls.Add(_countTextBox, 1, 0);
      generation.Controls.Add(AppTheme.ParameterLabel("Минимум"), 0, 1);
      generation.Controls.Add(AppTheme.ParameterLabel("Максимум"), 1, 1);
      generation.Controls.Add(_minValueTextBox, 0, 2);
      generation.Controls.Add(_maxValueTextBox, 1, 2);
      generation.Controls.Add(_fractionalCheckBox, 0, 3);
      generation.SetColumnSpan(_fractionalCheckBox, 2);
      settings.Controls.Add(Section("Генерация чисел", generation), 0, 0);

      var manual = Rows(3);
      var hint = AppTheme.ParameterLabel("Разделяйте числа пробелом или «;»");
      _manualInputTextBox = Field("");
      _manualInputTextBox.PlaceholderText = "Например, 12 4 17 8";
      _manualInputTextBox.KeyDown += (_, eventArgs) =>
      {
        if (eventArgs.KeyCode == Keys.Enter)
        {
          eventArgs.SuppressKeyPress = true;
          ApplyManualInput();
        }
      };
      var apply = new Button { Text = "Применить", Dock = DockStyle.Fill, Margin = new Padding(3, 4, 8, 0) };
      apply.Click += (_, _) => ApplyManualInput();
      manual.Controls.Add(hint, 0, 0);
      manual.Controls.Add(_manualInputTextBox, 0, 1);
      manual.Controls.Add(apply, 0, 2);
      manual.SetColumnSpan(hint, 2);
      manual.SetColumnSpan(_manualInputTextBox, 2);
      manual.SetColumnSpan(apply, 2);
      settings.Controls.Add(Section("Ручной ввод", manual), 0, 1);

      settings.Controls.Add(BuildAlgorithms(), 0, 2);
      settings.Controls.Add(BuildOptions(), 0, 3);
      return settings;
    }

    private GroupBox BuildAlgorithms()
    {
      var algorithms = Rows(3);
      algorithms.Name = "AlgorithmChoices";
      _bubbleCheckBox = Option("Пузырьковая");
      _insertionCheckBox = Option("Вставками");
      _shakerCheckBox = Option("Шейкерная");
      _quickCheckBox = Option("Быстрая");
      _bogoCheckBox = Option("BOGO", false);
      _maxIterationsTextBox = Field("100000");
      _maxIterationsTextBox.AccessibleName = "Лимит итераций BOGO";
      _maxIterationsTextBox.Enabled = _bogoCheckBox.Checked;
      _bogoCheckBox.CheckedChanged += (_, _) => _maxIterationsTextBox.Enabled = _bogoCheckBox.Checked;

      var limit = new TableLayoutPanel
      {
        ColumnCount = 2,
        RowCount = 1,
        Dock = DockStyle.Fill,
        Margin = Padding.Empty
      };
      limit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
      limit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      limit.Controls.Add(AppTheme.ParameterLabel("Лимит"), 0, 0);
      limit.Controls.Add(_maxIterationsTextBox, 1, 0);

      algorithms.Controls.Add(_bubbleCheckBox, 0, 0);
      algorithms.Controls.Add(_insertionCheckBox, 1, 0);
      algorithms.Controls.Add(_shakerCheckBox, 0, 1);
      algorithms.Controls.Add(_quickCheckBox, 1, 1);
      algorithms.Controls.Add(_bogoCheckBox, 0, 2);
      algorithms.Controls.Add(limit, 1, 2);
      return Section("Алгоритмы", algorithms);
    }

    private GroupBox BuildOptions()
    {
      var options = Rows(2);
      options.Name = "SortOptions";
      _ascendingCheckBox = Option("По возрастанию");
      _detailCheckBox = Option("Пошаговый показ");
      _detailCheckBox.Name = "ShowSteps";
      _detailCheckBox.CheckedChanged += (_, _) => ToggleVisualization();

      options.Controls.Add(_ascendingCheckBox, 0, 0);
      options.Controls.Add(_detailCheckBox, 0, 1);
      options.SetColumnSpan(_ascendingCheckBox, 2);
      options.SetColumnSpan(_detailCheckBox, 2);
      return Section("Параметры сортировки", options);
    }
  }
}
