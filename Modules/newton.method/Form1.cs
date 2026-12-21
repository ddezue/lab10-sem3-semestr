using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using ScottPlot.WinForms;

namespace NewtonMethod
{
    public partial class Form1 : Form
    {
        private TextBox _textBoxA;
        private TextBox _textBoxB;
        private TextBox _textBoxE;
        private TextBox _textBoxFormula;

        private RadioButton _radioMin;
        private RadioButton _radioMax;

        private FormsPlot _formsPlot;
        private TrackBar _yZoomTrackBar;

        private Label _labelResult;
        private Label _labelWarning;

        private Label _labelRootName;
        private Label _valueRoot;
        private Label _labelFunctionName;
        private Label _valueFunction;
        private Label _labelPrecisionName;
        private Label _valuePrecision;
        private Label _labelStepName;
        private Label _valueStep;

        private TableLayoutPanel _resultTable;

        private Button _btnPrevStep;
        private Button _btnNextStep;
        private Button _btnFinalStep;

        private ToolTip _formulaToolTip;

        private readonly System.Windows.Forms.Timer _autoCalcTimer;

        private double _leftBound;
        private double _rightBound;
        private double _precision;

        private NewtonResult? _solverResult;
        private bool _hasPlot;
        private double _yCenter;
        private double _yHalfRange;
        private readonly List<ScottPlot.IPlottable> _stepPlottables = new();

        private int _currentStepIndex = 0;

        public Form1()
        {
            BuildUserInterface();

            _autoCalcTimer = new System.Windows.Forms.Timer { Interval = 300 };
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
        }

        private OptimizationMode CurrentMode => _radioMax.Checked ? OptimizationMode.Maximum : OptimizationMode.Minimum;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _autoCalcTimer.Dispose();
                _formulaToolTip.Dispose();
            }

            base.Dispose(disposing);
        }




        [MemberNotNull(nameof(_textBoxA), nameof(_textBoxB), nameof(_textBoxE), nameof(_textBoxFormula),
                       nameof(_radioMin), nameof(_radioMax), nameof(_formsPlot), nameof(_yZoomTrackBar),
                       nameof(_labelResult), nameof(_labelWarning), nameof(_resultTable),
                       nameof(_labelRootName), nameof(_valueRoot), nameof(_labelFunctionName), nameof(_valueFunction),
                       nameof(_labelPrecisionName), nameof(_valuePrecision), nameof(_labelStepName), nameof(_valueStep),
                       nameof(_btnPrevStep), nameof(_btnNextStep), nameof(_btnFinalStep), nameof(_formulaToolTip))]
        private void BuildUserInterface()
        {
            Text = "Метод Ньютона";
            Width = 1250;
            Height = 750;
            MinimumSize = new Size(950, 620);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
            BackColor = AppTheme.Background;

            var menuStrip = new MenuStrip();
            var calculateItem = new ToolStripMenuItem("Рассчитать");
            var clearItem = new ToolStripMenuItem("Очистить");
            calculateItem.Click += (s, e) => Calculate();
            clearItem.Click += (s, e) => ClearAll();
            menuStrip.Items.Add(calculateItem);
            menuStrip.Items.Add(clearItem);
            MainMenuStrip = menuStrip;
            Controls.Add(menuStrip);

            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = AppTheme.PageInset
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(rootLayout);

            var leftContainer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0)
            };
            leftContainer.RowStyles.Add(new RowStyle(SizeType.Absolute, 260));
            leftContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var groupParams = new GroupBox
            {
                Text = " Параметры ",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(60, 60, 60),
                Padding = new Padding(10, 15, 10, 10)
            };

            var paramsLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 6
            };
            paramsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, AppTheme.CaptionWidth));
            paramsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            for (int itemIndex = 0; itemIndex < 5; itemIndex++) paramsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            paramsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            paramsLayout.Controls.Add(AppTheme.ParameterLabel("a ="), 0, 0);
            _textBoxA = MakeTextBox();
            paramsLayout.Controls.Add(_textBoxA, 1, 0);

            paramsLayout.Controls.Add(AppTheme.ParameterLabel("b ="), 0, 1);
            _textBoxB = MakeTextBox();
            paramsLayout.Controls.Add(_textBoxB, 1, 1);

            paramsLayout.Controls.Add(AppTheme.ParameterLabel("e ="), 0, 2);
            _textBoxE = MakeTextBox();
            _textBoxE.Text = "0,0001";
            paramsLayout.Controls.Add(_textBoxE, 1, 2);

            paramsLayout.Controls.Add(AppTheme.ParameterLabel("f(x) ="), 0, 3);
            var formulaPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            formulaPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            formulaPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 35));
            _textBoxFormula = MakeTextBox();
            _textBoxFormula.Text = "x^2 + 2*x - 6";
            formulaPanel.Controls.Add(_textBoxFormula, 0, 0);

            var helpIcon = new Label
            {
                Text = "?",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = AppTheme.Accent,
                Cursor = Cursors.Help,
                Margin = new Padding(4, 6, 0, 6)
            };
            formulaPanel.Controls.Add(helpIcon, 1, 0);
            paramsLayout.Controls.Add(formulaPanel, 1, 3);

            paramsLayout.Controls.Add(AppTheme.ParameterLabel("Режим:"), 0, 4);
            var modePanel = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                WrapContents = false,
                Margin = Padding.Empty
            };
            _radioMin = new RadioButton { Text = "Глоб. минимум", Checked = true, AutoSize = true, Margin = new Padding(0, 0, 6, 0) };
            _radioMax = new RadioButton { Text = "Глоб. максимум", AutoSize = true, Margin = new Padding(0) };
            modePanel.Controls.Add(_radioMin);
            modePanel.Controls.Add(_radioMax);
            paramsLayout.Controls.Add(modePanel, 1, 4);

            groupParams.Controls.Add(paramsLayout);
            leftContainer.Controls.Add(groupParams, 0, 0);

            var groupResult = new GroupBox
            {
                Text = " Результат ",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(60, 60, 60),
                Padding = new Padding(10, 15, 10, 10),
                Margin = new Padding(0, 15, 0, 0)
            };

            _labelResult = new Label
            {
                Text = "Ожидание данных...",
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.Gray,
                TextAlign = ContentAlignment.MiddleLeft
            };

            _resultTable = CreateResultTable();
            _resultTable.Visible = false;

            _labelWarning = new Label
            {
                Text = "",
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = new Font("Segoe UI", 9F, FontStyle.Italic),
                ForeColor = Color.DarkOrange,
                TextAlign = ContentAlignment.TopLeft,
                Padding = new Padding(0, 10, 0, 0)
            };

            var resLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
            resLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            resLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
            resLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            resLayout.Controls.Add(_labelResult, 0, 0);
            resLayout.Controls.Add(_resultTable, 0, 1);
            resLayout.Controls.Add(_labelWarning, 0, 2);

            groupResult.Controls.Add(resLayout);
            leftContainer.Controls.Add(groupResult, 0, 1);

            rootLayout.Controls.Add(leftContainer, 0, 0);

            var plotContainer = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = new Padding(15, 0, 0, 0) };
            plotContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            plotContainer.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));

            _formsPlot = new FormsPlot { Dock = DockStyle.Fill };
            plotContainer.Controls.Add(_formsPlot, 0, 0);

            var bottomPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
            bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottomPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            bottomPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

            var stepPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 2, 0, 0) };

            _btnPrevStep = new Button { Text = "← Пред.", Width = 98, Height = 34, Enabled = false, Font = new Font("Segoe UI", 9F) };
            _btnPrevStep.Click += (s, e) => ChangeStep(-1);

            _btnNextStep = new Button { Text = "След. →", Width = 98, Height = 34, Enabled = false, Font = new Font("Segoe UI", 9F) };
            _btnNextStep.Click += (s, e) => ChangeStep(1);

            _btnFinalStep = new Button { Text = "В конец", Width = 98, Height = 34, Enabled = false, Font = new Font("Segoe UI", 9F) };
            _btnFinalStep.Click += (s, e) => GoToFinalStep();

            stepPanel.Controls.Add(_btnPrevStep);
            stepPanel.Controls.Add(_btnNextStep);
            stepPanel.Controls.Add(_btnFinalStep);

            bottomPanel.Controls.Add(stepPanel, 0, 0);

            var zoomPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 5, 0, 0) };
            zoomPanel.Controls.Add(new Label { Text = "Масштаб Y:", AutoSize = true, Margin = new Padding(0, 8, 10, 0), ForeColor = Color.DimGray });

            _yZoomTrackBar = new TrackBar { Minimum = 10, Maximum = 300, Value = 100, TickFrequency = 20, Width = 180, AutoSize = false, Height = 30 };
            _yZoomTrackBar.Scroll += (s, e) => UpdateYZoom();
            zoomPanel.Controls.Add(_yZoomTrackBar);

            var lblZoom = new Label { Text = "1.0x", AutoSize = true, Margin = new Padding(10, 8, 0, 0), ForeColor = Color.DimGray };
            _yZoomTrackBar.ValueChanged += (s, e) => { lblZoom.Text = (_yZoomTrackBar.Value / 100.0).ToString("0.0") + "x"; };
            zoomPanel.Controls.Add(lblZoom);

            bottomPanel.Controls.Add(zoomPanel, 0, 1);
            plotContainer.Controls.Add(bottomPanel, 0, 1);

            rootLayout.Controls.Add(plotContainer, 1, 0);

            _formulaToolTip = new ToolTip { AutoPopDelay = 60000, InitialDelay = 150, ToolTipTitle = "Справка" };
            _formulaToolTip.SetToolTip(helpIcon, "Поддерживается: + - * / ^ ( )\nsin, cos, tan, exp, ln, log, sqrt, abs\npi, e\n\nДесятичный разделитель - точка или запятая.");
        }

        [MemberNotNull(nameof(_labelRootName), nameof(_valueRoot), nameof(_labelFunctionName), nameof(_valueFunction),
                       nameof(_labelPrecisionName), nameof(_valuePrecision), nameof(_labelStepName), nameof(_valueStep))]
        private TableLayoutPanel CreateResultTable()
        {
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            for (int itemIndex = 0; itemIndex < 4; itemIndex++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

            _labelRootName = CreateResultNameLabel("Точка экстремума");
            _valueRoot = CreateResultValueLabel();
            _labelFunctionName = CreateResultNameLabel("f(x)");
            _valueFunction = CreateResultValueLabel();
            _labelPrecisionName = CreateResultNameLabel("Точность");
            _valuePrecision = CreateResultValueLabel();

            _labelStepName = CreateResultNameLabel("Шаг:");
            _valueStep = CreateResultValueLabel();

            table.Controls.Add(_labelRootName, 0, 0); table.Controls.Add(_valueRoot, 1, 0);
            table.Controls.Add(_labelFunctionName, 0, 1); table.Controls.Add(_valueFunction, 1, 1);
            table.Controls.Add(_labelPrecisionName, 0, 2); table.Controls.Add(_valuePrecision, 1, 2);
            table.Controls.Add(_labelStepName, 0, 3); table.Controls.Add(_valueStep, 1, 3);

            return table;
        }

        private Label CreateResultNameLabel(string text) => new Label { Text = text, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5F), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(80, 80, 80) };
        private Label CreateResultValueLabel() => new Label { Text = "-", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        private TextBox MakeTextBox() => new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10F), Margin = new Padding(0, 4, 0, 4) };




        private void ScheduleAutoCalculate()
        {
            _autoCalcTimer.Stop();
            _autoCalcTimer.Start();
        }

        private void TryAutoCalculate()
        {
            if (string.IsNullOrWhiteSpace(_textBoxA.Text) || string.IsNullOrWhiteSpace(_textBoxB.Text) ||
                string.IsNullOrWhiteSpace(_textBoxE.Text) || string.IsNullOrWhiteSpace(_textBoxFormula.Text))
            {
                ClearResult();
                return;
            }
            Calculate();
        }

        private void Calculate()
        {
            _autoCalcTimer.Stop();
            ResetInputColors();
            if (!TryParseDouble(_textBoxA.Text, out _leftBound)) { _textBoxA.BackColor = Color.MistyRose; ShowError("некорректное a"); return; }
            if (!TryParseDouble(_textBoxB.Text, out _rightBound)) { _textBoxB.BackColor = Color.MistyRose; ShowError("некорректное b"); return; }
            if (!TryParseDouble(_textBoxE.Text, out _precision)) { _textBoxE.BackColor = Color.MistyRose; ShowError("некорректное e"); return; }

            if (_leftBound > _rightBound) { ShowError("должно выполняться a ≤ b"); return; }
            if (_precision <= 0) { _textBoxE.BackColor = Color.MistyRose; ShowError("e должно быть > 0"); return; }

            double span = _rightBound - _leftBound;
            double margin = span == 0 ? Math.Max(1, Math.Abs(_leftBound) * 0.1) : span * 0.1;
            double xMin = Math.Max(-double.MaxValue, _leftBound - margin);
            double xMax = Math.Min(double.MaxValue, _rightBound + margin);
            if (!double.IsFinite(xMax - xMin)) (xMin, xMax) = (_leftBound, _rightBound);

            FunctionParser parser;
            try { parser = new FunctionParser(_textBoxFormula.Text); }
            catch (FormatException ex) { _textBoxFormula.BackColor = Color.MistyRose; ShowError("ошибка в формуле: " + ex.Message); return; }
            catch (ArgumentException ex) { _textBoxFormula.BackColor = Color.MistyRose; ShowError("ошибка в формуле: " + ex.Message); return; }

            _solverResult = NewtonSolver.Solve(parser, _leftBound, _rightBound, _precision, CurrentMode);
            _currentStepIndex = Math.Max(0, _solverResult.Steps.Count - 1);
            UpdateNavigationButtons();
            if (double.IsFinite(xMax - xMin) && double.IsFinite(1e6 / (xMax - xMin))) DrawFunction(parser, xMin, xMax);
            else ClearPlot();
            ShowResult();
        }

        private void ChangeStep(int delta)
        {
            if (_solverResult == null || _solverResult.Steps.Count == 0) return;

            _currentStepIndex = Math.Max(0, Math.Min(_solverResult.Steps.Count - 1, _currentStepIndex + delta));

            UpdateNavigationButtons();
            ShowResult();
            UpdatePlotSteps();
            _formsPlot.Refresh();
        }

        private void GoToFinalStep()
        {
            if (_solverResult == null || _solverResult.Steps.Count == 0) return;

            _currentStepIndex = _solverResult.Steps.Count - 1;

            UpdateNavigationButtons();
            ShowResult();
            UpdatePlotSteps();
            _formsPlot.Refresh();
        }

        private void UpdateNavigationButtons()
        {
            if (_solverResult == null || _solverResult.Steps.Count == 0)
            {
                _btnPrevStep.Enabled = false;
                _btnNextStep.Enabled = false;
                _btnFinalStep.Enabled = false;
                return;
            }

            _btnPrevStep.Enabled = _currentStepIndex > 0;
            _btnNextStep.Enabled = _currentStepIndex < _solverResult.Steps.Count - 1;
            _btnFinalStep.Enabled = _currentStepIndex < _solverResult.Steps.Count - 1;
        }

        private void ShowResult()
        {
            if (_solverResult == null) return;
            string name = _solverResult.Mode == OptimizationMode.Minimum ? "минимум" : "максимум";
            string plotWarning = _hasPlot ? "" : "\nДиапазон оси X не позволяет построить график.";
            if (!_solverResult.Success)
            {
                ShowErrorMessage($"Глобальный {name} не найден", _solverResult.Error + plotWarning);
                return;
            }

            bool final = _currentStepIndex == _solverResult.Steps.Count - 1;
            _labelResult.Text = final ? $"Глобальный {name} найден" : "Шаг метода Ньютона";
            _labelResult.ForeColor = AppTheme.Accent;

            _labelRootName.Text = "Точка (x)";
            _labelFunctionName.Text = "f(x)";
            _valuePrecision.Text = _precision.ToString("G", CultureInfo.InvariantCulture);

            var step = _solverResult.Steps[_currentStepIndex];
            _valueRoot.Text = step.X.ToString("G", CultureInfo.InvariantCulture);
            _valueFunction.Text = step.Y.ToString("G", CultureInfo.InvariantCulture);
            _valueStep.Text = $"{_currentStepIndex + 1} из {_solverResult.Steps.Count}";

            double slope = step.Slope;
            string tangent = double.IsFinite(slope)
                ? $"Угол наклона касательной {(Math.Atan(slope) * 180 / Math.PI):0.##}°"
                : "В этой точке наклон касательной не определён.";
            string warning = final && !string.IsNullOrEmpty(_solverResult.Warning) ? "⚠ " + _solverResult.Warning + "\n" : "";
            _labelWarning.Text = warning + tangent + plotWarning;
            _resultTable.Visible = true;
        }

        private void ShowError(string msg)
        {
            ShowErrorMessage("Ошибка: " + msg);
            ResetCalculation();
        }

        private void ShowErrorMessage(string message, string reason = "")
        {
            _labelResult.Text = message;
            _labelResult.ForeColor = AppTheme.Error;
            _resultTable.Visible = false;
            _labelWarning.Text = reason;
        }

        private void ClearResult()
        {
            _labelResult.Text = "Ожидание данных...";
            _labelResult.ForeColor = Color.Gray;
            _resultTable.Visible = false;
            _labelWarning.Text = "";
            ResetInputColors();
            ResetCalculation();
        }

        private void ResetCalculation()
        {
            _solverResult = null;
            _currentStepIndex = 0;
            UpdateNavigationButtons();
            ClearPlot();
        }

        private void ClearPlot()
        {
            _hasPlot = false;
            _stepPlottables.Clear();
            _formsPlot.Plot.Clear();
            _formsPlot.Plot.Title("График не построен");
            _formsPlot.Plot.Axes.AutoScale();
            _formsPlot.Refresh();
        }

        private void ResetInputColors()
        {
            _textBoxA.BackColor = SystemColors.Window;
            _textBoxB.BackColor = SystemColors.Window;
            _textBoxE.BackColor = SystemColors.Window;
            _textBoxFormula.BackColor = SystemColors.Window;
        }

        private void ClearAll()
        {
            _textBoxA.Text = ""; _textBoxB.Text = ""; _textBoxE.Text = "0,0001"; _textBoxFormula.Text = "";
            _autoCalcTimer.Stop();
            ClearResult();
        }

        private static bool TryParseDouble(string text, out double value)
        {
            text = (text ?? "").Trim().Replace(',', '.');
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
        }




        private void DrawFunction(FunctionParser parser, double xMin, double xMax)
        {
            _formsPlot.Plot.Clear();
            _stepPlottables.Clear();
            _hasPlot = true;

            const int samples = 600;
            var xs = new SortedSet<double> { xMin, _leftBound, _rightBound, xMax };
            if (xMin < 0 && xMax > 0) xs.Add(0);
            for (int itemIndex = 1; itemIndex < samples - 1; itemIndex++)
                xs.Add(xMin + (xMax - xMin) * (itemIndex / (double)(samples - 1)));
            foreach (double point in parser.DomainPoints(_leftBound, _rightBound)) xs.Add(point);
            if (_solverResult is { Success: true } result)
            {
                xs.Add(result.Point);
                double gap = (xMax - xMin) / samples;
                for (int itemIndex = 0; itemIndex < 20; itemIndex++, gap *= 0.5)
                {
                    xs.Add(Math.Max(xMin, result.Point - gap));
                    xs.Add(Math.Min(xMax, result.Point + gap));
                }
            }

            var segment = new List<ScottPlot.Coordinates>();
            var ys = new List<double>();
            foreach (double x in xs)
            {
                if (!NewtonSolver.TryEvaluate(parser.Evaluate, x, out double y))
                {
                    DrawSegment(segment);
                    continue;
                }

                if (segment.Count > 0 && !parser.IsContinuousBetween(segment[^1].X, x))
                    DrawSegment(segment);

                segment.Add(new ScottPlot.Coordinates(x, y));
                ys.Add(y);
            }
            DrawSegment(segment);

            var l1 = _formsPlot.Plot.Add.VerticalLine(_leftBound); l1.Color = ScottPlot.Color.FromSDColor(Color.Orange).WithAlpha(0.5); l1.LinePattern = ScottPlot.LinePattern.Dashed;
            if (_rightBound != _leftBound)
            {
                var l2 = _formsPlot.Plot.Add.VerticalLine(_rightBound); l2.Color = ScottPlot.Color.FromSDColor(Color.Orange).WithAlpha(0.5); l2.LinePattern = ScottPlot.LinePattern.Dashed;
            }
            UpdatePlotSteps();

            string modeStr = CurrentMode == OptimizationMode.Minimum ? "поиск min" : "поиск max";
            _formsPlot.Plot.Title($"f(x) = {_textBoxFormula.Text}   ({modeStr})");
            _formsPlot.Plot.Axes.SetLimitsX(xMin, xMax);

            SetBaseYLimits(ys);
            UpdateYZoom();
        }

        private void DrawSegment(List<ScottPlot.Coordinates> points)
        {
            if (points.Count == 0) return;
            var scatter = _formsPlot.Plot.Add.Scatter(points.ToArray());
            scatter.Color = ScottPlot.Color.FromSDColor(AppTheme.Accent);
            scatter.LineWidth = 2;
            scatter.MarkerSize = points.Count == 1 ? 4 : 0;
            points.Clear();
        }

        private void UpdatePlotSteps()
        {
            foreach (var plottable in _stepPlottables)
                _formsPlot.Plot.Remove(plottable);
            _stepPlottables.Clear();

            if (!_hasPlot || _solverResult == null || !_solverResult.Success || _solverResult.Steps.Count == 0) return;
            DrawTangent(_solverResult.Steps[_currentStepIndex]);
            for (int itemIndex = 0; itemIndex <= _currentStepIndex; itemIndex++)
            {
                var step = _solverResult.Steps[itemIndex];

                var marker = _formsPlot.Plot.Add.Marker(step.X, step.Y);
                marker.Color = (itemIndex == _currentStepIndex) ? ScottPlot.Color.FromSDColor(Color.Red) : ScottPlot.Color.FromSDColor(Color.Gray);
                marker.Size = (itemIndex == _currentStepIndex) ? 12 : 7;
                _stepPlottables.Add(marker);

                if (itemIndex > 0)
                {
                    var prev = _solverResult.Steps[itemIndex - 1];
                    var line = _formsPlot.Plot.Add.Line(prev.X, prev.Y, step.X, step.Y);
                    line.Color = ScottPlot.Color.FromSDColor(Color.DarkOrange);
                    _stepPlottables.Add(line);
                }
            }
        }

        private void DrawTangent(NewtonStep step)
        {
            if (!double.IsFinite(step.Slope)) return;

            double radius = (_rightBound - _leftBound) * 0.08;
            double left = Math.Max(_leftBound, step.X - radius);
            double right = Math.Min(_rightBound, step.X + radius);
            double yLeft = Math.FusedMultiplyAdd(step.Slope, left - step.X, step.Y);
            double yRight = Math.FusedMultiplyAdd(step.Slope, right - step.X, step.Y);
            if (left == right || !double.IsFinite(yLeft) || !double.IsFinite(yRight)) return;

            var tangent = _formsPlot.Plot.Add.Line(left, yLeft, right, yRight);
            tangent.Color = ScottPlot.Color.FromSDColor(Color.DarkOrange);
            tangent.LinePattern = ScottPlot.LinePattern.Dashed;
            _stepPlottables.Add(tangent);
        }

        private void SetBaseYLimits(List<double> ys)
        {
            ys.Sort();
            double low = ys.Count == 0 ? -5 : ys[(int)(ys.Count * 0.02)];
            double high = ys.Count == 0 ? 5 : ys[(int)(ys.Count * 0.98)];
            if (_solverResult is { Success: true } result)
            {
                low = Math.Min(low, result.Value);
                high = Math.Max(high, result.Value);
            }

            _yCenter = low * 0.5 + high * 0.5;
            double minimumHalfRange = Math.Max(Math.Abs(_yCenter) * 1e-14, 1e-300);
            _yHalfRange = low == high ? Math.Max(1, Math.Abs(_yCenter) * 0.05) :
                          Math.Max((high * 0.5 - low * 0.5) * 1.2, minimumHalfRange);
        }

        private void UpdateYZoom()
        {
            if (!_hasPlot) return;

            double zoomFactor = _yZoomTrackBar.Value / 100.0;
            double halfRange = Math.Min(_yHalfRange / zoomFactor, double.MaxValue / 4);
            double yMin = Math.Max(_yCenter - halfRange, -double.MaxValue);
            double yMax = Math.Min(_yCenter + halfRange, double.MaxValue);
            if (yMin < yMax) _formsPlot.Plot.Axes.SetLimitsY(yMin, yMax);
            _formsPlot.Refresh();
        }
    }
}
