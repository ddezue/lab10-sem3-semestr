using System.Globalization;

namespace Descent;

internal sealed partial class MainForm : Form
{
  private readonly TextBox _startX = CreateInput("x₀");
  private readonly TextBox _startY = CreateInput("y₀");
  private readonly TextBox _tolerance = CreateInput("Точность ε");
  private readonly Label _result = CreateLabel("", s_ink, true, 11);
  private readonly Label _status = CreateLabel("", Color.DimGray);
  private readonly DataGridView _grid = CreateGrid();
  private readonly Plot _plot = new() { Dock = DockStyle.Fill };
  private List<Step> _steps = [];

  public MainForm()
  {
    _startX.TextChanged += (_, _) => ResetResults();
    _startY.TextChanged += (_, _) => ResetResults();
    _tolerance.TextChanged += (_, _) => ResetResults();
    BuildLayout();
    ConfigureGrid();
    LoadExample();
  }

  private static TextBox CreateInput(string name) => new()
  {
    AccessibleName = name,
    Anchor = AnchorStyles.Left | AnchorStyles.Right
  };

  private void GenerateStart()
  {
    using var dialog = new Shared.GeneratorDialog("Начальная точка (x₀, y₀)", "", 2, 2, 2,
        -10, 10, -Solver.SearchBound, Solver.SearchBound);
    if (dialog.ShowDialog(this) == DialogResult.OK)
    {
      _startX.Text = dialog.Range.Next().ToString();
      _startY.Text = dialog.Range.Next().ToString();
      if (string.IsNullOrWhiteSpace(_tolerance.Text))
      {
        _tolerance.Text = "0,00001";
      }
      Calculate();
    }
  }

  private void LoadExample()
  {
    _startX.Text = "10";
    _startY.Text = "10";
    _tolerance.Text = "0,00001";
    Calculate();
  }

  private void ClearInput()
  {
    _startX.Clear();
    _startY.Clear();
    _tolerance.Clear();
    ResetResults();
  }

  private void ResetResults()
  {
    _grid.RowCount = 0;
    _steps = [];
    _plot.ShowSteps(_steps);
    _result.Text = "";
    _status.Text = "";
    _startX.BackColor = _startY.BackColor = _tolerance.BackColor = Color.White;
  }

  private bool TryReadNumber(TextBox field, decimal minimum, decimal maximum, out decimal value)
  {
    const NumberStyles Styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
    string input = field.Text.Trim().Replace(',', '.');

    if (!decimal.TryParse(input, Styles, CultureInfo.InvariantCulture, out value))
    {
      _status.Text = $"Введите число в поле «{field.AccessibleName}».";
    }
    else if (value < minimum || value > maximum)
    {
      _status.Text = $"Поле «{field.AccessibleName}» допускает значения от {minimum} до {maximum}.";
    }
    else
    {
      return true;
    }

    _status.ForeColor = Color.Firebrick;
    field.BackColor = Color.MistyRose;
    field.Focus();
    field.SelectAll();
    return false;
  }

  private static string FormatNumber(decimal value) => value.ToString("G7");

  private void Calculate()
  {
    ResetResults();
    if (!TryReadNumber(_startX, -Solver.SearchBound, Solver.SearchBound, out decimal startX)
      || !TryReadNumber(_startY, -Solver.SearchBound, Solver.SearchBound, out decimal startY)
      || !TryReadNumber(_tolerance, Solver.MinimumTolerance, Solver.MaximumTolerance, out decimal tolerance))
    {
      return;
    }

    _steps = Solver.Solve(new Point2(startX, startY), tolerance);
    var lastStep = _steps[^1];
    bool converged = lastStep.Distance <= tolerance;

    _result.Text = $"X = {FormatNumber(lastStep.Position.CoordinateX)}\n"
      + $"Y = {FormatNumber(lastStep.Position.CoordinateY)}\n"
      + $"F(x, y) = {FormatNumber(lastStep.Value)}\nЦиклов: {lastStep.Cycle}";
    _status.ForeColor = converged ? Color.DarkGreen : Color.Firebrick;
    _status.Text = converged ? "Минимум найден"
      : $"За {Solver.CycleLimit} циклов точность не достигнута. Показано последнее приближение.";

    _grid.RowCount = _steps.Count;
    _plot.ShowSteps(_steps);
    _plot.SelectStep(_grid.CurrentCell?.RowIndex ?? -1);
  }
}
