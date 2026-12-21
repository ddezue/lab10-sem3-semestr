using System.Globalization;

namespace Integral;

internal sealed class MainForm : Form
{
    private static readonly Color Accent = IntegralPlot.CurveColor;
    private static readonly Color ErrorColor = AppTheme.Error;
    private static readonly Color WarningColor = Color.FromArgb(150, 77, 10);
    private static readonly IntegrationMethod[] Methods = Enum.GetValues<IntegrationMethod>();

    private readonly TextBox _formula = new() { Text = "x^2", MaxLength = Formula.MaxLength };
    private readonly TextBox _lower = new() { Text = "0" };
    private readonly TextBox _upper = new() { Text = "1" };
    private readonly TextBox _partitions = new() { Text = "8" };
    private readonly TextBox _tolerance = new() { Text = "0,0001" };
    private readonly RadioButton _manual = new() { Text = "Вручную", Checked = true, AutoSize = true };
    private readonly RadioButton _automatic = new() { Text = "По точности ε", AutoSize = true };
    private readonly CheckBox[] _methodBoxes = Methods.Select(method => new CheckBox
    {
        Text = Integration.Name(method),
        Checked = true,
        AutoSize = true,
        Margin = new Padding(0, 0, 12, 1)
    }).ToArray();
    private readonly Button _calculate = new() { Text = "Рассчитать", AutoSize = true };
    private readonly ToolStripMenuItem _calculateMenu = new("Рассчитать");
    private readonly ToolStripMenuItem _clearMenu = new("Очистить");
    private readonly Label _status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _selectionNote = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft };
    private readonly DataGridView _results = new();
    private readonly IntegralPlot _plot = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };
    private readonly ToolTip _help = new() { AutoPopDelay = 30_000, InitialDelay = 150, ToolTipTitle = "Ввод формулы" };
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 350 };
    private GroupBox _parameters = null!;
    private bool _busy;
    private int _inputVersion;
    private IntegrationMethod? _selectedMethod;
    private double? _sharpChange;

    public MainForm()
    {
        Text = "Численное интегрирование";
        ClientSize = new Size(1340, 765);
        MinimumSize = new Size(1140, 780);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = AppTheme.Background;

        var menu = new MenuStrip();
        menu.Items.AddRange([_calculateMenu, _clearMenu]);
        MainMenuStrip = menu;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = AppTheme.PageInset
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 610));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 380));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _parameters = BuildParameters();
        left.Controls.Add(_parameters, 0, 0);
        left.Controls.Add(BuildResults(), 0, 1);
        root.Controls.Add(left, 0, 0);
        root.Controls.Add(BuildGraph(), 1, 0);
        Controls.Add(root);
        Controls.Add(menu);

        AcceptButton = _calculate;
        _calculate.Click += async (_, _) => await Calculate();
        _calculateMenu.Click += async (_, _) => await Calculate();
        _clearMenu.Click += (_, _) => Clear();
        _results.CurrentCellChanged += (_, _) => ShowSelectedResult();
        foreach (var field in new[] { _formula, _tolerance })
            field.TextChanged += (_, _) => InputsChanged();
        foreach (var field in new[] { _lower, _upper, _partitions })
            field.TextChanged += (_, _) => InputsChanged(refresh: field != _partitions || _manual.Checked);
        _refreshTimer.Tick += async (_, _) =>
        {
            if (!_busy)
                await Calculate(refresh: true);
        };
        foreach (var box in _methodBoxes)
            box.CheckedChanged += (_, _) => InputsChanged();
        _manual.CheckedChanged += (_, _) => UpdateMode();
        UpdateMode();
        Shown += async (_, _) => await Calculate();
    }

    private GroupBox BuildParameters()
    {
        var group = CreateGroup("Параметры", new Padding(0));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 9 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var itemIndex = 0; itemIndex < 6; itemIndex++)
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 77));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var formulaPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        formulaPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        formulaPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 35));
        PrepareField(_formula, "Формула f(x)");
        formulaPanel.Controls.Add(_formula, 0, 0);
        var helpButton = new Button
        {
            Text = "?",
            AccessibleName = "Подсказка по вводу формулы",
            Dock = DockStyle.Fill,
            Margin = new Padding(5, 2, 0, 2),
            BackColor = Accent,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Help,
            UseVisualStyleBackColor = false
        };
        helpButton.FlatAppearance.BorderSize = 0;
        _help.SetToolTip(helpButton, Formula.Help);
        helpButton.Click += (_, _) => MessageBox.Show(this, Formula.Help, "Ввод формулы",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        formulaPanel.Controls.Add(helpButton, 1, 0);
        layout.Controls.Add(FieldLabel("Функция f(x)"), 0, 0);
        layout.Controls.Add(formulaPanel, 1, 0);

        AddField(layout, "Левая граница a", _lower, 1);
        AddField(layout, "Правая граница b", _upper, 2);
        var modePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 2, 0, 0) };
        modePanel.Controls.AddRange([_manual, _automatic]);
        layout.Controls.Add(FieldLabel("Режим расчёта"), 0, 3);
        layout.Controls.Add(modePanel, 1, 3);
        AddField(layout, "Разбиения n", _partitions, 4);
        AddField(layout, "Точность ε", _tolerance, 5);

        var methodsLabel = new Label { Text = "Методы", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        layout.Controls.Add(methodsLabel, 0, 6);
        layout.SetColumnSpan(methodsLabel, 2);
        var methods = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Margin = new Padding(0, 2, 0, 0)
        };
        methods.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
        methods.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
        for (var itemIndex = 0; itemIndex < 3; itemIndex++)
            methods.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 3));
        for (var itemIndex = 0; itemIndex < _methodBoxes.Length; itemIndex++)
            methods.Controls.Add(_methodBoxes[itemIndex], itemIndex / 3, itemIndex % 3);
        layout.Controls.Add(methods, 0, 7);
        layout.SetColumnSpan(methods, 2);
        _calculate.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        _calculate.MinimumSize = new Size(110, 28);
        _calculate.Margin = new Padding(0, 3, 0, 0);
        _calculate.FlatStyle = FlatStyle.Flat;
        _calculate.FlatAppearance.BorderSize = 0;
        _calculate.BackColor = Accent;
        _calculate.ForeColor = Color.White;
        _calculate.UseVisualStyleBackColor = false;
        layout.Controls.Add(_calculate, 0, 8);
        layout.SetColumnSpan(_calculate, 2);
        group.Controls.Add(layout);
        return group;
    }

    private GroupBox BuildResults()
    {
        var group = CreateGroup("Результаты", new Padding(0, 12, 0, 0));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        _results.Dock = DockStyle.Fill;
        _results.BackgroundColor = Color.White;
        _results.BorderStyle = BorderStyle.FixedSingle;
        _results.GridColor = Color.FromArgb(217, 225, 234);
        _results.Font = new Font("Segoe UI", 11f);
        _results.EnableHeadersVisualStyles = false;
        _results.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(226, 236, 248);
        _results.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(27, 52, 80);
        _results.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(226, 236, 248);
        _results.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.FromArgb(27, 52, 80);
        _results.DefaultCellStyle.ForeColor = AppTheme.Ink;
        _results.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        _results.RowHeadersVisible = false;
        _results.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _results.RowTemplate.Height = 29;
        _results.ColumnHeadersHeight = 36;
        _results.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _results.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _results.MultiSelect = false;
        _results.ReadOnly = true;
        _results.AllowUserToAddRows = false;
        _results.AllowUserToDeleteRows = false;
        _results.AllowUserToResizeRows = false;
        _results.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(244, 248, 253);
        _results.DefaultCellStyle.SelectionBackColor = Color.FromArgb(215, 234, 249);
        _results.DefaultCellStyle.SelectionForeColor = Color.FromArgb(22, 56, 81);
        _results.AccessibleName = "Сравнение методов интегрирования";
        AddColumn("Метод", 38);
        _results.Columns[0].MinimumWidth = 55;
        AddColumn("n", 12, "Количество разбиений");
        AddColumn("Интеграл", 20);
        AddColumn("Оценка", 19, "Оценка погрешности по сравнению сеток. В ручном режиме относится к результату на 2n.");
        AddColumn("Шаги", 11, "Количество проверенных значений n");

        _selectionNote.Margin = new Padding(3, 2, 3, 0);
        layout.Controls.Add(_status, 0, 0);
        layout.Controls.Add(_results, 0, 1);
        layout.Controls.Add(_selectionNote, 0, 2);
        group.Controls.Add(layout);
        return group;
    }

    private GroupBox BuildGraph()
    {
        var group = CreateGroup("График функции", new Padding(15, 0, 0, 0));
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var legend = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        legend.Controls.Add(new Label { Text = "━  f(x)", AutoSize = true, ForeColor = Accent });
        legend.Controls.Add(new Label { Text = "━  Разбиения выбранного метода", AutoSize = true, ForeColor = IntegralPlot.PartitionColor });
        layout.Controls.Add(legend, 0, 0);
        layout.Controls.Add(_plot, 0, 1);

        var graphTools = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        graphTools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        graphTools.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        graphTools.Controls.Add(new Label
        {
            Text = "Колесо — масштаб. Потяните для сдвига.",
            Dock = DockStyle.Fill,
            ForeColor = Color.DimGray,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);
        var zoomButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0)
        };
        var zoomOut = new Button { Text = "−", AccessibleName = "Отдалить график", Size = new Size(36, 34) };
        zoomOut.Click += (_, _) => _plot.Zoom(1.6);
        var zoomIn = new Button { Text = "+", AccessibleName = "Приблизить график", Size = new Size(36, 34) };
        zoomIn.Click += (_, _) => _plot.Zoom(1 / 1.6);
        var reset = new Button { Text = "Весь интервал", AutoSize = true };
        reset.Click += (_, _) => _plot.ResetZoom();
        zoomButtons.Controls.AddRange([zoomOut, zoomIn, reset]);
        graphTools.Controls.Add(zoomButtons, 1, 0);
        layout.Controls.Add(graphTools, 0, 2);
        group.Controls.Add(layout);
        return group;
    }

    private async Task Calculate(bool refresh = false)
    {
        if (_busy)
            return;

        _refreshTimer.Stop();
        var inputVersion = _inputVersion;
        var preferredMethod = refresh ? _selectedMethod : null;
        ResetOutputs();
        void ReportInputError(TextBox field, string message) => ShowInputError(field, message, focus: !refresh);
        var selected = Methods.Where((_, index) => _methodBoxes[index].Checked).ToArray();
        if (selected.Length == 0)
        {
            SetStatus("Выберите хотя бы один метод.", ErrorColor);
            if (!refresh)
                _methodBoxes[0].Focus();
            return;
        }

        Formula.Parsed formula;
        try
        {
            formula = Formula.Parse(_formula.Text);
        }
        catch (FormatException error)
        {
            ReportInputError(_formula, error.Message);
            return;
        }

        if (!Formula.TryReadNumber(_lower.Text, out var lower))
        {
            ReportInputError(_lower, "Введите конечное число для границы a.");
            return;
        }
        if (!Formula.TryReadNumber(_upper.Text, out var upper))
        {
            ReportInputError(_upper, "Введите конечное число для границы b.");
            return;
        }
        if (lower >= upper)
        {
            ReportInputError(_upper, "Верхняя граница b должна быть строго больше нижней границы a.");
            return;
        }
        if (!double.IsFinite(upper - lower))
        {
            ReportInputError(_upper, "Длина интервала выходит за числовой диапазон. Сблизьте границы.");
            return;
        }

        _plot.SetFunction(formula, lower, upper);
        int? partitions = null;
        double tolerance = 0;
        if (_manual.Checked)
        {
            if (!int.TryParse(_partitions.Text, out var count) || count < 1)
            {
                ReportInputError(_partitions, $"Введите целое положительное n, не больше {Integration.MaxPartitions:N0}.");
                return;
            }
            if (count > Integration.MaxPartitions)
            {
                ReportInputError(_partitions, $"Число разбиений превышает предел {Integration.MaxPartitions:N0}.");
                return;
            }
            if (selected.Contains(IntegrationMethod.Simpson) && (count < 2 || count % 2 != 0))
            {
                ReportInputError(_partitions, "Для метода Симпсона введите чётное n, не меньше 2.");
                return;
            }
            partitions = count;
        }
        else if (!Formula.TryReadNumber(_tolerance.Text, out tolerance) || tolerance <= 0)
        {
            ReportInputError(_tolerance, "Введите положительное конечное число для ε.");
            return;
        }

        var function = formula.Evaluate;
        try
        {
            _sharpChange = Integration.FindSharpChange(formula, lower, upper);
        }
        catch (ArithmeticException error)
        {
            ReportInputError(_formula, "Интеграл не рассчитан.");
            _selectionNote.ForeColor = ErrorColor;
            _selectionNote.Text = error.Message;
            return;
        }

        SetBusy(true, allowEditing: refresh);
        SetStatus("Выполняется расчёт…", Color.DimGray);
        try
        {
            var outcomes = await Task.Run(() => selected.Select(method =>
            {
                try
                {
                    return new Outcome(method, Integration.Calculate(function, lower, upper, method, partitions, tolerance), null);
                }
                catch (ArithmeticException error)
                {
                    return new Outcome(method, null, error.Message);
                }
            }).ToArray());

            if (IsDisposed || Disposing || inputVersion != _inputVersion)
                return;

            PopulateResults(outcomes, partitions is null, preferredMethod);
        }
        finally
        {
            if (!IsDisposed && !Disposing)
                SetBusy(false);
        }
    }

    private void PopulateResults(Outcome[] outcomes, bool automatic, IntegrationMethod? preferredMethod)
    {
        var converged = outcomes
            .Where(outcome => outcome.Result?.ReachedTolerance == true)
            .Select(outcome => outcome.Result!)
            .ToArray();
        var minimum = converged.Length == 0 ? (int?)null : converged.Min(result => result.Partitions);
        int? selectedRow = null;
        foreach (var outcome in outcomes)
        {
            var result = outcome.Result;
            var index = _results.Rows.Add(Integration.Name(outcome.Method),
                result?.Partitions.ToString("N0") ?? "—",
                result?.Value.ToString("G8") ?? "Ошибка",
                result?.EstimatedError?.ToString("G3") ?? "—",
                automatic ? result?.Checks.ToString(CultureInfo.CurrentCulture) ?? "—" : "—");
            var row = _results.Rows[index];
            row.Tag = outcome;
            row.Cells[0].ToolTipText = Integration.Name(outcome.Method);
            if (result?.EstimatedError is double estimate)
                row.Cells[3].ToolTipText = estimate.ToString("G17");
            if (result is null)
            {
                row.DefaultCellStyle.ForeColor = ErrorColor;
                row.Cells[2].ToolTipText = outcome.Error;
            }
            else
            {
                row.Cells[2].ToolTipText = result.Value.ToString("G17");
                if (!result.ReachedTolerance || result.Warning is not null)
                {
                    row.DefaultCellStyle.ForeColor = WarningColor;
                    row.DefaultCellStyle.BackColor = Color.FromArgb(255, 242, 219);
                    row.Cells[2].ToolTipText = $"{result.Value:G17}\n{ResultWarning(result)}";
                }
                else if (automatic && result.Partitions == minimum)
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(232, 243, 252);
                    row.Cells[1].ToolTipText = "Наименьшее n среди методов, прошедших проверку по ε";
                    selectedRow ??= index;
                }
            }
        }

        var failed = outcomes.Count(outcome => outcome.Result is null);
        var incomplete = outcomes.Count(outcome => outcome.Result?.ReachedTolerance == false);
        var warnings = outcomes.Count(outcome => outcome.Result?.Warning is not null);
        var message = automatic && minimum is int count ? $"Наименьшее найденное n среди методов — {count:N0}." : "Расчёт завершён.";
        if (failed == outcomes.Length)
            message = "Расчёт завершился с ошибками.";
        else if (_sharpChange is double x)
            message = $"Резкое изменение f(x) около x = {x:G6}. Возможна большая погрешность.";
        else if (failed + incomplete + warnings > 0)
            message = $"Ошибок: {failed}. Предупреждений: {incomplete + warnings}.";
        SetStatus(message, failed == outcomes.Length ? ErrorColor :
            failed + incomplete + warnings > 0 || _sharpChange.HasValue ? WarningColor : Accent);

        var firstIssue = Array.FindIndex(outcomes,
            outcome => outcome.Result is null || ResultWarning(outcome.Result) is not null);
        var preferredRow = Array.FindIndex(outcomes, outcome => outcome.Method == preferredMethod);
        var activeRow = preferredRow >= 0 ? preferredRow : firstIssue >= 0 ? firstIssue : selectedRow ?? 0;
        _results.CurrentCell = _results.Rows[activeRow].Cells[0];
        ShowSelectedResult();
    }

    private void ShowSelectedResult()
    {
        if (_results.CurrentRow?.Tag is not Outcome outcome)
        {
            _plot.ShowPartitions(null);
            _selectionNote.Text = "";
            return;
        }

        _selectedMethod = outcome.Method;
        _plot.ShowPartitions(outcome.Result);
        _selectionNote.ForeColor = Color.DimGray;
        if (outcome.Error is not null)
        {
            _selectionNote.ForeColor = ErrorColor;
            _selectionNote.Text = outcome.Error;
        }
        else if (outcome.Result is { } result && ResultWarning(result) is string warning)
        {
            _selectionNote.ForeColor = WarningColor;
            _selectionNote.Text = warning;
        }
        else
        {
            _selectionNote.Text = "Выберите строку, чтобы увидеть разбиения метода.";
        }
    }

    private static string? ResultWarning(IntegrationResult result) => !result.ReachedTolerance
        ? $"Точность не подтверждена при предельном n = {result.Partitions:N0}. Число приблизительное."
        : result.Warning;

    private void SetBusy(bool busy, bool allowEditing = false)
    {
        _busy = busy;
        _parameters.Enabled = !busy || allowEditing;
        _calculate.Enabled = !busy;
        _calculateMenu.Enabled = !busy;
        _clearMenu.Enabled = !busy;
        UseWaitCursor = busy && !allowEditing;
    }

    private void UpdateMode()
    {
        _partitions.Enabled = _manual.Checked;
        _tolerance.Enabled = !_manual.Checked;
        InputsChanged();
    }

    private void InputsChanged(bool refresh = false)
    {
        _inputVersion++;
        _refreshTimer.Stop();
        ResetOutputs();
        SetStatus(refresh ? "Ожидается обновление…" : "Нажмите «Рассчитать».", Color.DimGray);
        if (refresh)
            _refreshTimer.Start();
    }

    private void ResetOutputs()
    {
        _sharpChange = null;
        foreach (var field in new[] { _formula, _lower, _upper, _partitions, _tolerance })
            field.BackColor = field.Enabled ? SystemColors.Window : SystemColors.Control;
        _results.Rows.Clear();
        _selectionNote.Text = "";
        _plot.SetFunction(null);
    }

    private void Clear()
    {
        _formula.Clear();
        _lower.Clear();
        _upper.Clear();
        _manual.Checked = true;
        _partitions.Text = "8";
        _tolerance.Text = "0,0001";
        foreach (var box in _methodBoxes)
            box.Checked = true;
        InputsChanged();
        _selectedMethod = null;
        _formula.Focus();
    }

    private void ShowInputError(TextBox field, string message, bool focus)
    {
        field.BackColor = Color.MistyRose;
        if (focus)
        {
            field.Focus();
            field.SelectAll();
        }
        SetStatus(message, ErrorColor);
    }

    private void SetStatus(string text, Color color)
    {
        _status.Text = text;
        _status.ForeColor = color;
    }

    private static GroupBox CreateGroup(string title, Padding margin) => new()
    {
        Text = $" {title} ",
        Dock = DockStyle.Fill,
        Margin = margin,
        Padding = new Padding(10, 12, 10, 10),
        ForeColor = Color.FromArgb(60, 60, 60)
    };

    private static Label FieldLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static void PrepareField(TextBox field, string name)
    {
        field.AccessibleName = name;
        field.Dock = DockStyle.Fill;
        field.Margin = new Padding(0, 3, 0, 2);
    }

    private static void AddField(TableLayoutPanel layout, string caption, TextBox field, int row)
    {
        PrepareField(field, caption);
        layout.Controls.Add(FieldLabel(caption), 0, row);
        layout.Controls.Add(field, 1, row);
    }

    private void AddColumn(string caption, float weight, string? hint = null)
    {
        _results.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = caption,
            FillWeight = weight,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            ToolTipText = hint
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshTimer.Dispose();
            _help.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed record Outcome(IntegrationMethod Method, IntegrationResult? Result, string? Error);
}

