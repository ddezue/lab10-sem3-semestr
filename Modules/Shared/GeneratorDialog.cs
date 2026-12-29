using System.Globalization;

namespace Shared;

internal sealed class GeneratorDialog : Form
{
  private readonly NumericUpDown _count = new() { Dock = DockStyle.Fill };
  private readonly TextBox _minimum = new() { Dock = DockStyle.Fill };
  private readonly TextBox _maximum = new() { Dock = DockStyle.Fill };
  private readonly CheckBox _fractional = new() { Text = "Дробные числа", AutoSize = true };
  private readonly Label _error = new() { ForeColor = AppTheme.s_error, Dock = DockStyle.Fill };
  private readonly decimal _lowerBound;
  private readonly decimal _upperBound;

  public int Count => (int)_count.Value;
  public NumberRange Range { get; private set; } = null!;
  public bool UseKnownSolution
  {
    get; private set;
  }

  public GeneratorDialog(string title, string countLabel, int count, int minimumCount, int maximumCount,
      decimal minimum, decimal maximum, decimal lowerBound = -NumberRange.Limit,
      decimal upperBound = NumberRange.Limit, bool integersOnly = false, bool offerKnownSolution = false)
  {
    Text = title;
    Font = AppTheme.s_body;
    ForeColor = AppTheme.s_ink;
    BackColor = AppTheme.s_background;
    StartPosition = FormStartPosition.CenterParent;
    FormBorderStyle = FormBorderStyle.FixedDialog;
    ShowInTaskbar = false;
    MaximizeBox = MinimizeBox = false;
    const int ColumnWidth = 212;
    Padding = new Padding(18);
    _lowerBound = lowerBound;
    _upperBound = upperBound;
    _count.Minimum = minimumCount;
    _count.Maximum = maximumCount;
    _count.Value = count;
    _minimum.Text = minimum.ToString();
    _maximum.Text = maximum.ToString();
    _fractional.Checked = !integersOnly;

    var layout = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ColumnWidth));
    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ColumnWidth));
    Controls.Add(layout);

    void AddRow(Control first, Control? second = null, int height = 42)
    {
      int row = layout.RowCount;
      ++layout.RowCount;
      layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
      layout.Controls.Add(first, 0, row);
      if (second == null)
      {
        layout.SetColumnSpan(first, 2);
      }
      else
      {
        layout.Controls.Add(second, 1, row);
      }
    }

    if (minimumCount != maximumCount)
    {
      AddRow(AppTheme.ParameterLabel(countLabel), _count);
    }

    if (offerKnownSolution)
    {
      var known = new CheckBox { Text = "Гарантировать решение (свои границы)", AutoSize = true };
      known.CheckedChanged += (_, _) =>
      {
        UseKnownSolution = known.Checked;
        _minimum.Enabled = _maximum.Enabled = _fractional.Enabled = !known.Checked;
        _error.Text = "";
      };
      AddRow(known);
    }

    AddRow(AppTheme.ParameterLabel("Минимум"), AppTheme.ParameterLabel("Максимум"), 30);
    AddRow(_minimum, _maximum);
    if (!integersOnly)
    {
      AddRow(_fractional, height: 34);
    }

    AddRow(_error, height: 50);
    var generate = new Button
    {
      Text = "Сгенерировать",
      Dock = DockStyle.Fill,
      BackColor = AppTheme.s_accent,
      ForeColor = Color.White,
      FlatStyle = FlatStyle.Flat
    };
    var cancel = new Button { Text = "Отмена", Dock = DockStyle.Fill, DialogResult = DialogResult.Cancel };
    AddRow(generate, cancel, 46);
    generate.Click += (_, _) => Confirm();
    AcceptButton = generate;
    CancelButton = cancel;
    int contentHeight = layout.RowStyles.Cast<RowStyle>().Sum(style => (int)style.Height);
    ClientSize = new Size(2 * ColumnWidth + Padding.Horizontal, contentHeight + Padding.Vertical);
  }

  private void Confirm()
  {
    if (!UseKnownSolution)
    {
      if (!TryRead(_minimum.Text, out decimal minimum) || !TryRead(_maximum.Text, out decimal maximum)
          || minimum < _lowerBound || maximum > _upperBound || minimum >= maximum)
      {
        _error.Text = $"Укажите границы от {_lowerBound} до {_upperBound}. Минимум должен быть меньше максимума.";
        return;
      }

      try
      {
        Range = new NumberRange(minimum, maximum, _fractional.Checked);
      }
      catch (ArgumentException)
      {
        _error.Text = _fractional.Checked
            ? "В диапазоне нет чисел с точностью до четырёх знаков."
            : "В диапазоне нет целых чисел.";
        return;
      }
    }

    DialogResult = DialogResult.OK;
  }

  private static bool TryRead(string text, out decimal value) =>
      decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
          CultureInfo.InvariantCulture, out value);
}
