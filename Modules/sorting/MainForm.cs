using System.Globalization;

namespace SortingLab
{
  public partial class MainForm : Form
  {
    private readonly ToolStripMenuItem _exportMenu = new("Экспорт") { Enabled = false };
    private readonly ToolStripMenuItem _updateSource = new("Записать в копию или исходный файл Excel…");
    private DataGridView _dataInputGrid;
    private DataGridView _resultsGrid;
    private DoubleBufferedPanel _visualizationPanel;

    private CheckBox _bubbleCheckBox;
    private CheckBox _insertionCheckBox;
    private CheckBox _shakerCheckBox;
    private CheckBox _quickCheckBox;
    private CheckBox _bogoCheckBox;
    private CheckBox _ascendingCheckBox;
    private CheckBox _fractionalCheckBox;
    private CheckBox _detailCheckBox;

    private TextBox _countTextBox;
    private TextBox _minValueTextBox;
    private TextBox _maxValueTextBox;
    private TextBox _manualInputTextBox;
    private TextBox _maxIterationsTextBox;

    private Label _statusLabel;

    private Control _settings;
    private List<double> _currentData = new List<double>();
    private const int HistogramLimit = 50;
    private bool _detailedVisualization = true;
    private const int DetailedThreshold = 50;
    private const int MaxRenderedBars = 500;
    private const int MaxRecordedSteps = 5000;

    private double[] _displayedArray = new double[0];
    private int _highlightedIndex1 = -1;
    private int _highlightedIndex2 = -1;
    private readonly Label _chartHeading = new()
    {
      Dock = DockStyle.Top,
      Height = 40,
      TextAlign = ContentAlignment.MiddleLeft,
      Padding = new Padding(10, 0, 0, 0),
      Font = new Font("Segoe UI", 10, FontStyle.Bold),
      ForeColor = AppTheme.s_accent,
      BackColor = Color.White
    };
    private double _cachedMin = 0;
    private double _cachedMax = 1;

    private string _lastExcelFilePath = "";
    private double[] _lastSortedResult = null;

    private readonly SolidBrush _normalBrush = new SolidBrush(AppTheme.s_accent);
    private readonly SolidBrush _highlightBrush1 = new SolidBrush(Color.Red);
    private readonly SolidBrush _highlightBrush2 = new SolidBrush(Color.Orange);
    private readonly Font _infoFont = new Font("Segoe UI", 9);
    private readonly SolidBrush _infoBrush = new SolidBrush(Color.Gray);

    public MainForm()
    {
      BuildLayout();
    }

    private void ShowInputError(string message, string title = "Некорректный ввод")
    {
      MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void ApplyManualInput()
    {
      string manualRaw = _manualInputTextBox.Text.Trim();
      if (string.IsNullOrEmpty(manualRaw))
      {
        ShowInputError("Поле ручного ввода пусто. Введите числа через пробел, например: 5 4 3 2 1");
        return;
      }

      if (manualRaw.Length > 2000000)
      {
        ShowInputError("Слишком много символов во вводе (максимум 2 миллиона).", "Ошибка");
        return;
      }

      var manualTokens = manualRaw.Split(new[] { ' ', '\t', '\n', '\r', ';' }, StringSplitOptions.RemoveEmptyEntries);
      var manualNumbers = new List<double>();

      if (manualTokens.Length > 0 && TryParseAll(manualTokens, manualNumbers))
      {
        CommitManual(manualNumbers);
        return;
      }

      manualNumbers.Clear();
      manualTokens = manualRaw.Split(new[] { ' ', '\t', '\n', '\r', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
      if (manualTokens.Length > 0 && TryParseAll(manualTokens, manualNumbers))
      {
        CommitManual(manualNumbers);
        return;
      }

      ShowInputError(
          "Не удалось разобрать числа.\n\n" +
          "Примеры корректного ввода:\n" +
          "  5 4 3 2 1\n" +
          "  1.5 2.7 -3.14\n" +
          "  1,5 2,7 -3,14\n" +
          "  1.5; 2.7; -3.14",
          "Ошибка ручного ввода");
    }

    private void CommitManual(List<double> numbers)
    {
      SetData(numbers);
      _manualInputTextBox.Clear();
      _statusLabel.Text = $"Применён ручной ввод: загружено {numbers.Count} чисел";
    }

    private static bool TryParseNumber(string text, out double value)
    {
      value = 0;
      if (string.IsNullOrWhiteSpace(text))
      {
        return false;
      }

      string normalized = text.Trim().Replace(',', '.');
      return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    private static bool TryParseAll(string[] tokens, List<double> result)
    {
      foreach (var token in tokens)
      {
        if (!TryParseNumber(token, out double parsedValue))
        {
          return false;
        }

        if (double.IsNaN(parsedValue) || double.IsInfinity(parsedValue))
        {
          return false;
        }

        result.Add(parsedValue);
      }

      return true;
    }

    private void GenerateData()
    {
      if (!int.TryParse(_countTextBox.Text.Trim(), out int requestedCount) || requestedCount <= 0 || requestedCount > 1000000)
      {
        ShowInputError("Количество должно быть целым числом от 1 до 1000000.", "Некорректное количество");
        return;
      }

      if (!TryParseNumber(_minValueTextBox.Text, out double minimumValue))
      {
        ShowInputError("Минимум должен быть числом.", "Некорректный минимум");
        return;
      }

      if (!TryParseNumber(_maxValueTextBox.Text, out double maximumValue))
      {
        ShowInputError("Максимум должен быть числом.", "Некорректный максимум");
        return;
      }

      if (minimumValue >= maximumValue)
      {
        ShowInputError("Минимум должен быть меньше максимума.", "Неверный диапазон");
        return;
      }

      if (minimumValue < -1e15 || maximumValue > 1e15)
      {
        ShowInputError("Диапазон не должен превышать ±10^15 (иначе теряется точность double).", "Слишком большой диапазон");
        return;
      }

      var randomGenerator = Random.Shared;
      var generatedNumbers = new List<double>(requestedCount);

      if (_fractionalCheckBox.Checked)
      {
        double range = maximumValue - minimumValue;
        for (int counter = 0; counter < requestedCount; ++counter)
        {
          generatedNumbers.Add(Math.Round(randomGenerator.NextDouble() * range + minimumValue, 4));
        }
      }
      else
      {
        long intMin = (long)Math.Ceiling(minimumValue);
        long intMax = (long)Math.Floor(maximumValue);
        if (intMin > intMax)
        {
          ShowInputError("В диапазоне нет целых чисел.", "Ошибка");
          return;
        }
        double intRange = (double)intMax - intMin + 1;
        for (int counter = 0; counter < requestedCount; ++counter)
        {
          generatedNumbers.Add(intMin + Math.Floor(randomGenerator.NextDouble() * intRange));
        }
      }

      SetData(generatedNumbers);
      _statusLabel.Text = $"Сгенерировано {requestedCount} чисел";
    }

    private void SetData(List<double> numbers, string sourcePath = "")
    {
      _lastExcelFilePath = sourcePath;
      _exportMenu.Enabled = false;
      _currentData = new List<double>(numbers);
      _resultsGrid.Rows.Clear();
      _lastSortedResult = null;
      _chartHeading.Text = $"Исходные данные · {numbers.Count}";
      DrawArray(numbers.ToArray(), -1, -1);

      while (_dataInputGrid.Columns.Count > 1)
      {
        _dataInputGrid.Columns.RemoveAt(1);
      }

      _dataInputGrid.SuspendLayout();

      var oldAutoSize = _dataInputGrid.AutoSizeColumnsMode;
      bool oldAllowAdd = _dataInputGrid.AllowUserToAddRows;

      _dataInputGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
      _dataInputGrid.AllowUserToAddRows = false;

      _dataInputGrid.Rows.Clear();
      if (numbers.Count > 0)
      {
        _dataInputGrid.RowCount = numbers.Count;
      }

      for (int index = 0; index < numbers.Count; ++index)
      {
        _dataInputGrid.Rows[index].Cells[0].Value = numbers[index];
      }

      _dataInputGrid.AutoSizeColumnsMode = oldAutoSize;
      _dataInputGrid.AllowUserToAddRows = oldAllowAdd;
      _dataInputGrid.ResumeLayout();
      _dataInputGrid.Refresh();
    }

    private void EnsureSortedColumns(List<SortBase> algorithms)
    {
      while (_dataInputGrid.Columns.Count > 1)
      {
        _dataInputGrid.Columns.RemoveAt(1);
      }

      foreach (var algorithm in algorithms)
      {
        _dataInputGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
          Name = "sorted_" + algorithm.Name,
          MinimumWidth = 136,
          HeaderText = algorithm.Name,
          ReadOnly = true,
          SortMode = DataGridViewColumnSortMode.NotSortable,
          AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });
      }
    }

    private void WriteSortedColumn(int columnIndex, double[] sortedArray)
    {
      _dataInputGrid.SuspendLayout();

      var oldAutoSize = _dataInputGrid.AutoSizeColumnsMode;
      bool oldAllowAdd = _dataInputGrid.AllowUserToAddRows;

      _dataInputGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
      _dataInputGrid.AllowUserToAddRows = false;

      if (_dataInputGrid.RowCount < sortedArray.Length)
      {
        _dataInputGrid.RowCount = sortedArray.Length;
      }

      for (int rowIndex = 0; rowIndex < sortedArray.Length; ++rowIndex)
      {
        _dataInputGrid.Rows[rowIndex].Cells[columnIndex].Value = sortedArray[rowIndex];
      }

      _dataInputGrid.AutoSizeColumnsMode = oldAutoSize;
      _dataInputGrid.AllowUserToAddRows = oldAllowAdd;
      _dataInputGrid.ResumeLayout();
    }

    private bool ReadGrid()
    {
      if (!_dataInputGrid.EndEdit())
      {
        return false;
      }

      var values = new List<double>(_dataInputGrid.RowCount);
      foreach (DataGridViewRow row in _dataInputGrid.Rows)
      {
        if (row.IsNewRow)
        {
          continue;
        }

        string text = Convert.ToString(row.Cells[0].Value, CultureInfo.InvariantCulture);
        if (!TryParseNumber(text, out double value) || !double.IsFinite(value))
        {
          _dataInputGrid.CurrentCell = row.Cells[0];
          ShowInputError($"Введите число в строке {row.Index + 1}.");
          return false;
        }

        values.Add(value);
      }

      _currentData = values;
      return true;
    }

    private async void RunSorts()
    {
      try
      {
        if (!ReadGrid())
        {
          return;
        }

        if (_currentData.Count == 0)
        {
          ShowInputError("Нет данных для сортировки.", "Нет данных");
          return;
        }

        if (_currentData.Count > DetailedThreshold && _detailCheckBox.Checked)
        {
          var animAnswer = MessageBox.Show(
              $"Динамическая сортировка отображаться не будет - элементов больше {DetailedThreshold}.\n\n" +
              $"Показан будет только финальный отсортированный массив.\n\n" +
              $"Продолжить?",
              "Слишком много элементов для анимации",
              MessageBoxButtons.YesNo, MessageBoxIcon.Information);
          if (animAnswer == DialogResult.No)
          {
            return;
          }
        }

        if (_currentData.Count > 50000)
        {
          var bigAnswer = MessageBox.Show(
              $"Сортировка {_currentData.Count} элементов может занять несколько минут.\n\nПродолжить?",
              "Много элементов",
              MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
          if (bigAnswer == DialogResult.No)
          {
            return;
          }
        }

        long bogoLimit = long.MaxValue;
        if (_bogoCheckBox.Checked)
        {
          if (!long.TryParse(_maxIterationsTextBox.Text.Trim(), out bogoLimit) || bogoLimit <= 0)
          {
            ShowInputError("Лимит итераций - целое число > 0.", "Некорректный лимит");
            return;
          }
        }

        var selectedAlgorithms = new List<SortBase>();

        if (_bubbleCheckBox.Checked)
        {
          selectedAlgorithms.Add(new BubbleSort());
        }

        if (_insertionCheckBox.Checked)
        {
          selectedAlgorithms.Add(new InsertionSort());
        }

        if (_shakerCheckBox.Checked)
        {
          selectedAlgorithms.Add(new ShakerSort());
        }

        if (_quickCheckBox.Checked)
        {
          selectedAlgorithms.Add(new QuickSort());
        }

        if (_bogoCheckBox.Checked)
        {
          selectedAlgorithms.Add(new BogoSort { MaxIterations = bogoLimit });
        }

        if (selectedAlgorithms.Count == 0)
        {
          ShowInputError("Не выбран ни один алгоритм.", "Алгоритмы не выбраны");
          return;
        }

        if (_bogoCheckBox.Checked && _currentData.Count > 500)
        {
          var answer = MessageBox.Show(
              $"BOGO на {_currentData.Count} элементах практически не имеет шанса завершиться успешно.\n" +
              "Скорее всего будет достигнут лимит итераций.\n\nПродолжить?",
              "BOGO на больших данных", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
          if (answer == DialogResult.No)
          {
            return;
          }
        }

        _exportMenu.Enabled = false;
        _resultsGrid.Rows.Clear();
        _lastSortedResult = null;

        bool ascending = _ascendingCheckBox.Checked;
        bool detailed = _currentData.Count <= DetailedThreshold && _detailedVisualization;
        double[] baseArray = _currentData.ToArray();

        MainMenuStrip.Enabled = false;
        _settings.Enabled = false;
        _dataInputGrid.ReadOnly = true;
        _statusLabel.Text = "Выполняется сортировка…";
        EnsureSortedColumns(selectedAlgorithms);

        for (int algorithmIndex = 0; algorithmIndex < selectedAlgorithms.Count; ++algorithmIndex)
        {
          var algorithm = selectedAlgorithms[algorithmIndex];
          if (detailed)
          {
            _chartHeading.Text = $"{algorithm.Name} · {baseArray.Length}";
          }

          List<SortStep> recordedSteps = detailed ? new List<SortStep>() : null;
          var inputArray = (double[])baseArray.Clone();

          var sortResult = await Task.Run(() =>
          {
            Action<SortStep> recorder = null;
            if (detailed)
            {
              var localSteps = recordedSteps;
              recorder = (step) => { if (localSteps.Count < MaxRecordedSteps) { localSteps.Add(step); } };
            }

            return algorithm.Sort(inputArray, ascending, recorder);
          });

          string statusText = sortResult.LimitReached ? "Лимит итераций" : "Завершено";
          _resultsGrid.Rows.Add(sortResult.Name, sortResult.ElapsedMs.ToString("F4"),
              sortResult.Iterations, statusText);

          WriteSortedColumn(algorithmIndex + 1, sortResult.Result);
          _lastSortedResult = sortResult.Result;

          if (detailed && recordedSteps != null && recordedSteps.Count > 0)
          {
            int totalSteps = recordedSteps.Count;
            int frameSkip = Math.Max(1, totalSteps / 300);

            for (int stepIndex = 0; stepIndex < totalSteps; stepIndex += frameSkip)
            {
              var step = recordedSteps[stepIndex];
              DrawArray(step.Array, step.Index1, step.Index2);
              await Task.Delay(25);
            }
          }

          if (detailed)
          {
            DrawArray(sortResult.Result, -1, -1);
            await Task.Delay(350);
          }

        }

        if (!detailed)
        {
          _chartHeading.Text = $"Результат · {baseArray.Length}";
          DrawArray(_lastSortedResult, -1, -1);
        }

        _exportMenu.Enabled = true;
        _statusLabel.Text = "Все сортировки завершены";
      }
      catch (Exception exception)
      {
        MessageBox.Show("Непредвиденная ошибка:\n\n" + exception.Message,
            "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
      finally
      {
        if (!IsDisposed)
        {
          _dataInputGrid.ReadOnly = false;
          _dataInputGrid.Columns[0].ReadOnly = false;
          _settings.Enabled = true;
          MainMenuStrip.Enabled = true;
        }
      }
    }

    private void ClearAll()
    {
      _manualInputTextBox.Clear();
      _exportMenu.Enabled = false;
      _currentData.Clear();
      while (_dataInputGrid.Columns.Count > 1)
      {
        _dataInputGrid.Columns.RemoveAt(1);
      }

      _dataInputGrid.Rows.Clear();
      _resultsGrid.Rows.Clear();
      _displayedArray = new double[0];
      _chartHeading.Text = string.Empty;
      _lastExcelFilePath = "";
      _lastSortedResult = null;
      _visualizationPanel.Invalidate();
      _statusLabel.Text = string.Empty;
    }
  }
}
