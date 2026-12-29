using Shared;
using System.Globalization;
using ScottPlot.WinForms;

namespace GoldenSectionMethod
{
  public partial class MainForm : Form
  {
    private void InitializeComponent()
    {
    }

    private TextBox _textBoxA;
    private TextBox _textBoxB;
    private TextBox _textBoxE;
    private TextBox _textBoxFormula;

    private RadioButton _radioMin;
    private RadioButton _radioMax;
    private RadioButton _radioRoot;

    private FormsPlot _formsPlot;

    private Label _labelResult;
    private Label _labelWarning;

    private Label _labelRootName;
    private Label _valueRoot;
    private Label _labelFunctionName;
    private Label _valueFunction;
    private Label _labelPrecisionName;
    private Label _valuePrecision;

    private TableLayoutPanel _resultTable;

    private MenuStrip _menuStrip;
    private ToolTip _formulaToolTip;

    private System.Windows.Forms.Timer _autoCalcTimer;

    private double _leftBound;
    private double _rightBound;
    private double _precision;

    private FunctionParser _parser;
    private GoldenSectionResult _solverResult;

    public MainForm()
    {
      BuildUserInterface();

      _autoCalcTimer = new System.Windows.Forms.Timer { Interval = 250 };

      _autoCalcTimer.Tick += (sender, args) =>
      {
        _autoCalcTimer.Stop();
        TryAutoCalculate();
      };

      _textBoxA.TextChanged += (sender, args) => ScheduleAutoCalculate();
      _textBoxB.TextChanged += (sender, args) => ScheduleAutoCalculate();
      _textBoxE.TextChanged += (sender, args) => ScheduleAutoCalculate();
      _textBoxFormula.TextChanged += (sender, args) => ScheduleAutoCalculate();

      _radioMin.CheckedChanged += (sender, args) => ScheduleAutoCalculate();
      _radioMax.CheckedChanged += (sender, args) => ScheduleAutoCalculate();
      _radioRoot.CheckedChanged += (sender, args) => ScheduleAutoCalculate();
    }

    private OptimizationMode CurrentMode
    {
      get
      {
        if (_radioMax.Checked)
        {
          return OptimizationMode.Maximum;
        }

        if (_radioRoot.Checked)
        {
          return OptimizationMode.Root;
        }

        return OptimizationMode.Minimum;
      }
    }

    private void BuildUserInterface()
    {
      Text = "Метод золотого сечения";
      Width = 1200;
      Height = 720;
      MinimumSize = new Size(950, 620);
      StartPosition = FormStartPosition.CenterScreen;
      Font = new Font("Segoe UI", 9F, FontStyle.Regular);

      _menuStrip = new MenuStrip();

      var calculateItem = new ToolStripMenuItem("Рассчитать");
      var plotItem = new ToolStripMenuItem("Построить график");
      var clearItem = new ToolStripMenuItem("Очистить");

      calculateItem.Click += (sender, args) => Calculate();
      plotItem.Click += (sender, args) => BuildGraphOnly();
      clearItem.Click += (sender, args) => ClearAll();

      _menuStrip.Items.Add(calculateItem);
      _menuStrip.Items.Add(plotItem);
      _menuStrip.Items.Add(clearItem);

      MainMenuStrip = _menuStrip;
      Controls.Add(_menuStrip);

      var rootLayout = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 2,
        RowCount = 1,
        Padding = AppTheme.s_pageInset
      };

      rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 440));
      rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

      Controls.Add(rootLayout);

      var parameters = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 3,
        RowCount = 5,
        Padding = new Padding(0)
      };

      parameters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, AppTheme.CaptionWidth));
      parameters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      parameters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, FormulaHelpButton.ColumnWidth));

      parameters.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
      parameters.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
      parameters.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
      parameters.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
      parameters.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
      parameters.Controls.Add(AppTheme.ParameterLabel("a ="), 0, 0);
      _textBoxA = MakeTextBox();
      parameters.Controls.Add(_textBoxA, 1, 0);
      parameters.SetColumnSpan(_textBoxA, 2);

      parameters.Controls.Add(AppTheme.ParameterLabel("b ="), 0, 1);
      _textBoxB = MakeTextBox();
      parameters.Controls.Add(_textBoxB, 1, 1);
      parameters.SetColumnSpan(_textBoxB, 2);

      parameters.Controls.Add(AppTheme.ParameterLabel("e ="), 0, 2);
      _textBoxE = MakeTextBox();
      _textBoxE.Text = "0,0001";
      parameters.Controls.Add(_textBoxE, 1, 2);
      parameters.SetColumnSpan(_textBoxE, 2);

      parameters.Controls.Add(AppTheme.ParameterLabel("f(x) ="), 0, 3);
      _textBoxFormula = MakeTextBox();
      _textBoxFormula.Text = "x^2 + 2*x - 6";
      parameters.Controls.Add(_textBoxFormula, 1, 3);

      _formulaToolTip = new ToolTip
      {
        AutoPopDelay = 60000,
        InitialDelay = 150,
        ReshowDelay = 50,
        ShowAlways = true,
        IsBalloon = false,
        ToolTipTitle = "Поддерживаемые формулы"
      };
      var helpIcon = new FormulaHelpButton(_textBoxFormula, _formulaToolTip, BuildFormulaTooltipText());

      parameters.Controls.Add(helpIcon, 2, 3);

      parameters.Controls.Add(AppTheme.ParameterLabel("Режим:"), 0, 4);

      var modePanel = new FlowLayoutPanel
      {
        Anchor = AnchorStyles.Left,
        AutoSize = true,
        WrapContents = false,
        Margin = Padding.Empty
      };

      _radioMin = new RadioButton { Text = "Минимум", Checked = true, AutoSize = true, Margin = new Padding(0, 0, 10, 0) };
      _radioMax = new RadioButton { Text = "Максимум", AutoSize = true, Margin = new Padding(0, 0, 10, 0) };
      _radioRoot = new RadioButton { Text = "Корень", AutoSize = true, Margin = Padding.Empty };

      modePanel.Controls.Add(_radioMin);
      modePanel.Controls.Add(_radioMax);
      modePanel.Controls.Add(_radioRoot);

      parameters.Controls.Add(modePanel, 1, 4);
      parameters.SetColumnSpan(modePanel, 2);

      _labelResult = new Label
      {
        Text = "Ожидание данных...",
        Dock = DockStyle.Fill,
        AutoSize = false,
        Font = new Font("Segoe UI", 10F, FontStyle.Bold),
        ForeColor = Color.DimGray,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(0, 4, 0, 4),
        Margin = new Padding(0)
      };

      _resultTable = CreateResultTable();

      _labelWarning = new Label
      {
        Text = "",
        Dock = DockStyle.Fill,
        AutoSize = false,
        Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
        ForeColor = Color.DarkOrange,
        TextAlign = ContentAlignment.TopLeft,
        Padding = new Padding(0, 10, 10, 0),
        Margin = new Padding(0)
      };

      rootLayout.Controls.Add(FunctionLayout.Create(parameters, _labelResult, _resultTable, _labelWarning), 0, 0);

      _formsPlot = new FormsPlot { Dock = DockStyle.Fill };
      rootLayout.Controls.Add(_formsPlot, 1, 0);

    }

    private TableLayoutPanel CreateResultTable()
    {
      var table = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 2,
        RowCount = 3,
        Margin = new Padding(0),
        Padding = new Padding(0)
      };

      table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
      table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

      for (int itemIndex = 0; itemIndex < 3; ++itemIndex)
      {
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
      }

      _labelRootName = CreateResultNameLabel("Точка минимума");
      table.Controls.Add(_labelRootName, 0, 0);
      _valueRoot = CreateResultValueLabel();
      table.Controls.Add(_valueRoot, 1, 0);

      _labelFunctionName = CreateResultNameLabel("f(x_min)");
      table.Controls.Add(_labelFunctionName, 0, 1);
      _valueFunction = CreateResultValueLabel();
      table.Controls.Add(_valueFunction, 1, 1);

      _labelPrecisionName = CreateResultNameLabel("Точность e");
      table.Controls.Add(_labelPrecisionName, 0, 2);
      _valuePrecision = CreateResultValueLabel();
      table.Controls.Add(_valuePrecision, 1, 2);

      return table;
    }

    private Label CreateResultNameLabel(string text)
    {
      return new Label
      {
        Text = text,
        Dock = DockStyle.Fill,
        AutoSize = false,
        Font = new Font("Segoe UI", 9F, FontStyle.Regular),
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(2, 0, 0, 0),
        Margin = new Padding(0),
        AutoEllipsis = true
      };
    }

    private Label CreateResultValueLabel()
    {
      return new Label
      {
        Text = "-",
        Dock = DockStyle.Fill,
        AutoSize = false,
        Font = new Font("Segoe UI", 9F, FontStyle.Regular),
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(2, 0, 0, 0),
        Margin = new Padding(0),
        AutoEllipsis = true
      };
    }

    private void UpdateResultLabels(OptimizationMode mode)
    {
      switch (mode)
      {
        case OptimizationMode.Minimum:
          _labelRootName.Text = "Точка минимума";
          _labelFunctionName.Text = "f(x_min)";
          break;
        case OptimizationMode.Maximum:
          _labelRootName.Text = "Точка максимума";
          _labelFunctionName.Text = "f(x_max)";
          break;
        case OptimizationMode.Root:
          _labelRootName.Text = "Корень";
          _labelFunctionName.Text = "f(x)";
          break;
      }
      _labelPrecisionName.Text = "Точность e";
    }

    private void SetResultValues(string root, string functionValue, string precision)
    {
      _valueRoot.Text = root;
      _valueFunction.Text = functionValue;
      _valuePrecision.Text = precision;
    }

    private void ClearResultTable() => SetResultValues("-", "-", "-");

    private void ShowResultTable()
    {
      _resultTable.Visible = true;
    }

    private void HideResultTable()
    {
      _resultTable.Visible = false;
    }

    private TextBox MakeTextBox()
    {
      return new TextBox
      {
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 10F, FontStyle.Regular),
        Margin = new Padding(0, 6, 0, 6)
      };
    }

    private static string BuildFormulaTooltipText()
    {
      return
          "ОПЕРАТОРЫ:\r\n" +
          "  + - * / ^  и  ( )\r\n" +
          "\r\n" +
          "ФУНКЦИИ:\r\n" +
          "  sin(x)   cos(x)   tan(x)\r\n" +
          "  exp(x)   ln(x)    log(x)\r\n" +
          "  sqrt(x)  abs(x)\r\n" +
          "\r\n" +
          "КОНСТАНТЫ:\r\n" +
          "  pi ≈ 3.14159    e ≈ 2.71828\r\n" +
          "\r\n" +
          "ПРИМЕРЫ:\r\n" +
          "  x^2 + 2*x - 6\r\n" +
          "  sin(x) - 0.5\r\n" +
          "  sqrt(x) - 1\r\n" +
          "  ln(x) - 1\r\n" +
          "\r\n" +
          "ВАЖНО: метод золотого сечения корректен только для\r\n" +
          "УНИМОДАЛЬНЫХ функций на [a; b] и функций БЕЗ РАЗРЫВОВ.";
    }

    private void ScheduleAutoCalculate()
    {
      _autoCalcTimer.Stop();
      _autoCalcTimer.Start();
    }

    private void ShowError(string message)
    {
      _labelResult.ForeColor = AppTheme.s_error;
      _labelResult.Text = "Ошибка: " + message;
      _labelWarning.Text = "";
      ClearResultTable();
      HideResultTable();
    }

    private void ClearAll()
    {
      _textBoxA.Text = "";
      _textBoxB.Text = "";
      _textBoxE.Text = "0,0001";
      _textBoxFormula.Text = "";

      ResetFieldColors();

      _labelResult.ForeColor = Color.DimGray;
      _labelResult.Text = "Ожидание данных...";
      _labelWarning.Text = "";

      ClearResultTable();
      UpdateResultLabels(CurrentMode);
      ShowResultTable();

      _solverResult = null;
      _parser = null;

      _formsPlot.Plot.Clear();
      _formsPlot.Plot.Title("");
      _formsPlot.Refresh();
    }

    private void ResetFieldColors()
    {
      _textBoxA.BackColor = SystemColors.Window;
      _textBoxB.BackColor = SystemColors.Window;
      _textBoxE.BackColor = SystemColors.Window;
      _textBoxFormula.BackColor = SystemColors.Window;
    }

    private void MarkInvalid(TextBox textBox, bool isInvalid)
    {
      textBox.BackColor = isInvalid ? Color.MistyRose : SystemColors.Window;
    }

    private void Calculate()
    {
      ResetFieldColors();

      if (!TryParseDouble(_textBoxA.Text, out _leftBound))
      {
        MarkInvalid(_textBoxA, true);
        ShowError("некорректное значение a.");
        return;
      }

      if (!TryParseDouble(_textBoxB.Text, out _rightBound))
      {
        MarkInvalid(_textBoxB, true);
        ShowError("некорректное значение b.");
        return;
      }

      if (!TryParseDouble(_textBoxE.Text, out _precision))
      {
        MarkInvalid(_textBoxE, true);
        ShowError("некорректное значение e.");
        return;
      }

      if (_leftBound >= _rightBound)
      {
        MarkInvalid(_textBoxA, true);
        MarkInvalid(_textBoxB, true);
        ShowError("должно выполняться a < b.");
        return;
      }

      if (_precision <= 0)
      {
        MarkInvalid(_textBoxE, true);
        ShowError("точность e должна быть больше 0.");
        return;
      }

      if (string.IsNullOrWhiteSpace(_textBoxFormula.Text))
      {
        MarkInvalid(_textBoxFormula, true);
        ShowError("введите формулу.");
        return;
      }

      try
      {
        _parser = new FunctionParser(_textBoxFormula.Text);
        _parser.Evaluate(_leftBound);
        _parser.Evaluate(_rightBound);
      }
      catch (Exception exception)
      {
        MarkInvalid(_textBoxFormula, true);
        ShowError("ошибка формулы: " + exception.Message);
        return;
      }

      _solverResult = GoldenSectionSolver.Solve(
          _parser.Evaluate, _leftBound, _rightBound, _precision, CurrentMode);

      ShowResult();
      UpdatePlot();
    }

    private void TryAutoCalculate()
    {
      ResetFieldColors();

      if (string.IsNullOrWhiteSpace(_textBoxA.Text) ||
          string.IsNullOrWhiteSpace(_textBoxB.Text) ||
          string.IsNullOrWhiteSpace(_textBoxE.Text) ||
          string.IsNullOrWhiteSpace(_textBoxFormula.Text))
      {
        _solverResult = null;
        _parser = null;

        _labelResult.ForeColor = Color.DimGray;
        _labelResult.Text = "Ожидание данных...";
        _labelWarning.Text = "";

        ClearResultTable();
        UpdateResultLabels(CurrentMode);
        ShowResultTable();

        _formsPlot.Plot.Clear();
        _formsPlot.Plot.Title("");
        _formsPlot.Refresh();

        return;
      }

      if (!TryParseDouble(_textBoxA.Text, out _leftBound))
      {
        MarkInvalid(_textBoxA, true);
        ShowError("некорректное значение a.");
        return;
      }

      if (!TryParseDouble(_textBoxB.Text, out _rightBound))
      {
        MarkInvalid(_textBoxB, true);
        ShowError("некорректное значение b.");
        return;
      }

      if (!TryParseDouble(_textBoxE.Text, out _precision))
      {
        MarkInvalid(_textBoxE, true);
        ShowError("некорректное значение e.");
        return;
      }

      if (_leftBound >= _rightBound)
      {
        MarkInvalid(_textBoxA, true);
        MarkInvalid(_textBoxB, true);
        ShowError("должно выполняться a < b.");
        return;
      }

      if (_precision <= 0)
      {
        MarkInvalid(_textBoxE, true);
        ShowError("точность e должна быть больше 0.");
        return;
      }

      try
      {
        _parser = new FunctionParser(_textBoxFormula.Text);
        MarkInvalid(_textBoxFormula, false);
      }
      catch (Exception exception)
      {
        MarkInvalid(_textBoxFormula, true);
        ShowError("ошибка формулы: " + exception.Message);
        return;
      }

      try
      {
        _solverResult = GoldenSectionSolver.Solve(
            _parser.Evaluate, _leftBound, _rightBound, _precision, CurrentMode);

        ShowResult();
        UpdatePlot();
      }
      catch (Exception exception)
      {
        _solverResult = null;
        ShowError(exception.Message);
      }
    }

    private void ShowResult()
    {
      if (_solverResult == null)
      {
        return;
      }

      UpdateResultLabels(_solverResult.Mode);

      if (!_solverResult.Success)
      {
        _labelResult.ForeColor = AppTheme.s_error;
        _labelResult.Text = "Ошибка: " + _solverResult.Error;
        _labelWarning.Text = "";
        ClearResultTable();
        HideResultTable();
        return;
      }

      _labelResult.ForeColor = AppTheme.s_accent;
      _labelResult.Text = "Расчёт выполнен";

      SetResultValues(
          FormatByPrecision(_solverResult.Point, _precision),
          _solverResult.Value.ToString("F8", CultureInfo.InvariantCulture),
          _precision.ToString("G", CultureInfo.InvariantCulture));

      _labelWarning.Text = string.IsNullOrEmpty(_solverResult.Warning)
          ? ""
          : "⚠ " + _solverResult.Warning;

      ShowResultTable();
      _resultTable.PerformLayout();
      _resultTable.Refresh();
    }

    private static string FormatByPrecision(double value, double tolerance)
    {
      int decimals = 0;
      double temp = Math.Abs(tolerance);

      while (temp < 1.0 && decimals < 15)
      {
        temp *= 10.0;
        ++decimals;
      }

      if (decimals < 1)
      {
        decimals = 1;
      }

      return value.ToString("F" + decimals, CultureInfo.InvariantCulture);
    }

    private static bool TryParseDouble(string text, out double value)
    {
      text = (text ?? "").Trim().Replace(',', '.');

      return double.TryParse(
          text,
          NumberStyles.Float,
          CultureInfo.InvariantCulture,
          out value);
    }

    private void BuildGraphOnly()
    {
      ResetFieldColors();

      if (!TryParseDouble(_textBoxA.Text, out _leftBound))
      {
        MarkInvalid(_textBoxA, true);
        ShowError("некорректное значение a.");
        return;
      }

      if (!TryParseDouble(_textBoxB.Text, out _rightBound))
      {
        MarkInvalid(_textBoxB, true);
        ShowError("некорректное значение b.");
        return;
      }

      if (!TryParseDouble(_textBoxE.Text, out _precision))
      {
        MarkInvalid(_textBoxE, true);
        ShowError("некорректное значение e.");
        return;
      }

      if (_leftBound >= _rightBound)
      {
        MarkInvalid(_textBoxA, true);
        MarkInvalid(_textBoxB, true);
        ShowError("должно выполняться a < b.");
        return;
      }

      if (_precision <= 0)
      {
        MarkInvalid(_textBoxE, true);
        ShowError("точность e должна быть больше 0.");
        return;
      }

      if (string.IsNullOrWhiteSpace(_textBoxFormula.Text))
      {
        MarkInvalid(_textBoxFormula, true);
        ShowError("введите формулу.");
        return;
      }

      try
      {
        _parser = new FunctionParser(_textBoxFormula.Text);
        MarkInvalid(_textBoxFormula, false);
      }
      catch (Exception exception)
      {
        MarkInvalid(_textBoxFormula, true);
        ShowError("ошибка формулы: " + exception.Message);
        return;
      }

      UpdatePlot();
    }

    private void UpdatePlot()
    {
      _formsPlot.Plot.Clear();

      if (_parser == null)
      {
        _formsPlot.Plot.Title("График не построен");
        _formsPlot.Refresh();
        return;
      }

      double margin = (_rightBound - _leftBound) * 0.5;
      if (margin < 1e-9)
      {
        margin = 1.0;
      }

      double xMin = _leftBound - margin;
      double xMax = _rightBound + margin;

      const int sampleCount = 800;

      double[] sampleArguments = new double[sampleCount + 1];
      double[] sampleValues = new double[sampleCount + 1];

      for (int itemIndex = 0; itemIndex <= sampleCount; ++itemIndex)
      {
        double argument = xMin + (xMax - xMin) * itemIndex / sampleCount;
        sampleArguments[itemIndex] = argument;

        try
        {
          double functionValue = _parser.Evaluate(argument);
          sampleValues[itemIndex] = (double.IsNaN(functionValue) || double.IsInfinity(functionValue)) ? double.NaN : functionValue;
        }
        catch
        {
          sampleValues[itemIndex] = double.NaN;
        }
      }

      double[] deltas = new double[sampleCount];
      int deltaCount = 0;

      for (int itemIndex = 1; itemIndex <= sampleCount; ++itemIndex)
      {
        if (!double.IsNaN(sampleValues[itemIndex]) && !double.IsNaN(sampleValues[itemIndex - 1]))
        {
          deltas[deltaCount] = Math.Abs(sampleValues[itemIndex] - sampleValues[itemIndex - 1]);
          ++deltaCount;
        }
      }

      if (deltaCount > 0)
      {
        Array.Sort(deltas, 0, deltaCount);
        double medianDelta = deltas[deltaCount / 2];

        double[] absValues = new double[sampleCount + 1];
        int absCount = 0;
        for (int itemIndex = 0; itemIndex <= sampleCount; ++itemIndex)
        {
          if (!double.IsNaN(sampleValues[itemIndex]) && !double.IsInfinity(sampleValues[itemIndex]))
          {
            absValues[absCount] = Math.Abs(sampleValues[itemIndex]);
            ++absCount;
          }
        }

        double medianAbsY = 1.0;
        if (absCount > 0)
        {
          Array.Sort(absValues, 0, absCount);
          medianAbsY = absValues[absCount / 2];
        }

        double jumpThreshold = Math.Max(medianDelta * 20.0, medianAbsY * 5.0);
        if (jumpThreshold < 1e-9)
        {
          jumpThreshold = 1e-9;
        }

        for (int itemIndex = 1; itemIndex <= sampleCount; ++itemIndex)
        {
          if (double.IsNaN(sampleValues[itemIndex]) || double.IsNaN(sampleValues[itemIndex - 1]))
          {
            continue;
          }

          if (Math.Abs(sampleValues[itemIndex] - sampleValues[itemIndex - 1]) > jumpThreshold)
          {
            sampleValues[itemIndex] = double.NaN;
          }
        }
      }

      var scatter = _formsPlot.Plot.Add.Scatter(sampleArguments, sampleValues);
      scatter.Color = ScottPlot.Color.FromSDColor(AppTheme.s_accent);
      scatter.LineWidth = 2;
      scatter.MarkerSize = 0;

      var leftLine = _formsPlot.Plot.Add.VerticalLine(_leftBound);
      leftLine.Color = ScottPlot.Color.FromSDColor(Color.Orange).WithAlpha(0.6);
      leftLine.LinePattern = ScottPlot.LinePattern.Dashed;

      var rightLine = _formsPlot.Plot.Add.VerticalLine(_rightBound);
      rightLine.Color = ScottPlot.Color.FromSDColor(Color.Orange).WithAlpha(0.6);
      rightLine.LinePattern = ScottPlot.LinePattern.Dashed;

      if (_solverResult != null &&
          _solverResult.FinalIntervalRight > _solverResult.FinalIntervalLeft &&
          _solverResult.FinalIntervalRight - _solverResult.FinalIntervalLeft <
          (_rightBound - _leftBound) * 0.9)
      {
        var foundRange = _formsPlot.Plot.Add.HorizontalSpan(
            _solverResult.FinalIntervalLeft,
            _solverResult.FinalIntervalRight);

        foundRange.FillColor = ScottPlot.Color
            .FromSDColor(Color.Green).WithAlpha(0.2);
      }

      if (_solverResult != null && _solverResult.Success && Math.Abs(_solverResult.Value) < 1e5)
      {
        var pointMarker = _formsPlot.Plot.Add.Marker(
            _solverResult.Point,
            _solverResult.Value);

        pointMarker.Color = ScottPlot.Color.FromSDColor(Color.Red);
        pointMarker.Size = 12;
      }

      string modeLabel =
          CurrentMode == OptimizationMode.Minimum ? "min" :
          CurrentMode == OptimizationMode.Maximum ? "max" : "root";

      _formsPlot.Plot.Title($"f(x) = {_textBoxFormula.Text}   ({modeLabel})");

      var validYs = sampleValues.Where(functionValue => !double.IsNaN(functionValue) && !double.IsInfinity(functionValue)).ToArray();
      if (validYs.Length > 0)
      {
        Array.Sort(validYs);

        double low = validYs[(int)(validYs.Length * 0.02)];
        double high = validYs[(int)(validYs.Length * 0.98)];
        if (Math.Abs(high - low) < 1e-9)
        {
          low -= 1;
          high += 1;
        }
        double yMargin = (high - low) * 0.1;
        _formsPlot.Plot.Axes.SetLimitsY(low - yMargin, high + yMargin);
      }

      _formsPlot.Plot.Axes.SetLimitsX(xMin, xMax);
      _formsPlot.Refresh();
    }
  }
}
