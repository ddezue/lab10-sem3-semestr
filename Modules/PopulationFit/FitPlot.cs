using System.Drawing.Drawing2D;
using System.Globalization;

namespace PopulationFit;

internal sealed class FitPlot : Control, IMessageFilter
{
  private static readonly CultureInfo s_russian = CultureInfo.GetCultureInfo("ru-RU");
  public static readonly Color CurveColor = Color.FromArgb(0, 120, 215);
  public static readonly Color PointColor = Color.FromArgb(166, 77, 16);
  public static readonly Color ForecastColor = Color.FromArgb(104, 62, 146);
  public static Color ColorFor(ModelKind kind) => kind switch
  {
    ModelKind.Linear => CurveColor,
    ModelKind.Quadratic => Color.FromArgb(0, 126, 78),
    ModelKind.Exponential => Color.FromArgb(184, 44, 79),
    _ => throw new ArgumentOutOfRangeException(nameof(kind))
  };
  private static readonly Color s_labelColor = Color.FromArgb(65, 73, 81);
  private const int CurveSegments = 240;
  private const int MouseWheelMessage = 0x020A;
  private const double WheelDelta = 120;
  private const double ZoomStep = 1.6;
  private const double SmallestViewport = 1d / 32;

  private IReadOnlyList<Observation> _observations = [];
  private Fit? _fit;
  private Fit[] _visibleFits = [];
  private double _minYear;
  private double _maxYear;
  private double _minPopulation;
  private double _maxPopulation;
  private double _viewLeft;
  private double _viewTop;
  private double _viewSize = 1;
  private Point? _dragPoint;

  public FitPlot()
  {
    BackColor = Color.White;
    DoubleBuffered = true;
    ResizeRedraw = true;
    SetStyle(ControlStyles.Selectable, true);
    TabStop = true;
    AccessibleName = "График наблюдений, аппроксимации и прогноза";
  }

  public void SetData(IReadOnlyList<Observation> points, Fit? model)
  {
    _observations = points;
    _fit = null;
    ShowFit(model, []);
  }

  public void ShowFit(Fit? model, Fit[] curves)
  {
    if (model is not null && _fit == model && _visibleFits.SequenceEqual(curves))
    {
      return;
    }

    _fit = model;
    _visibleFits = curves;
    if (model is not null)
    {
      double firstYear = model.FirstYear;
      double yearSpan = model.ForecastYear - firstYear;
      double yearPadding = yearSpan * 0.035;
      _minYear = firstYear - yearPadding;
      _maxYear = model.ForecastYear + yearPadding;

      double low = _observations.Min(point => (double)point.Population);
      double high = _observations.Max(point => (double)point.Population);
      foreach (Fit curve in curves)
      {
        int endYear = curve == model ? curve.ForecastYear : curve.LastYear;
        for (int itemIndex = 0; itemIndex <= CurveSegments; ++itemIndex)
        {
          double prediction = curve.Predict(firstYear + (endYear - firstYear) * itemIndex / CurveSegments);
          low = Math.Min(low, prediction);
          high = Math.Max(high, prediction);
        }
      }

      double padding = high == low ? Math.Abs(high) * 0.05 : (high - low) * 0.07;
      padding = Math.Max(padding, Math.Max(1, Math.Max(Math.Abs(low), Math.Abs(high)) * 1e-13));
      _minPopulation = low >= 0 ? Math.Max(0, low - padding) : low - padding;
      _maxPopulation = high + padding;
    }

    ResetZoom();
  }

  public void ResetZoom()
  {
    Capture = false;
    _viewLeft = 0;
    _viewTop = 0;
    _viewSize = 1;
    Invalidate();
  }

  public void ChangeZoom(int steps) => Zoom(steps, 0.5, 0.5);

  protected override void OnHandleCreated(EventArgs eventArgs)
  {
    base.OnHandleCreated(eventArgs);
    Application.AddMessageFilter(this);
  }

  protected override void OnHandleDestroyed(EventArgs eventArgs)
  {
    Application.RemoveMessageFilter(this);
    base.OnHandleDestroyed(eventArgs);
  }

  bool IMessageFilter.PreFilterMessage(ref Message message)
  {

    if (message.Msg != MouseWheelMessage || message.HWnd == Handle || !Visible ||
        Form.ActiveForm is not Form activeForm || activeForm != FindForm())
    {
      return false;
    }

    long coordinates = message.LParam.ToInt64();
    var screenPoint = new Point(unchecked((short)coordinates), unchecked((short)(coordinates >> 16)));
    int delta = unchecked((short)(message.WParam.ToInt64() >> 16));
    return TryWheelZoom(PointToClient(screenPoint), delta);
  }

  protected override void OnMouseWheel(MouseEventArgs eventArgs)
  {
    base.OnMouseWheel(eventArgs);
    if (TryWheelZoom(eventArgs.Location, eventArgs.Delta) && eventArgs is HandledMouseEventArgs handled)
    {
      handled.Handled = true;
    }
  }

  private bool TryWheelZoom(Point location, int delta)
  {
    RectangleF area = PlotArea;
    if (_fit is null || !area.Contains(location))
    {
      return false;
    }

    Zoom(delta / WheelDelta, (location.X - area.Left) / area.Width, (location.Y - area.Top) / area.Height);
    return true;
  }

  protected override void OnMouseDown(MouseEventArgs eventArgs)
  {
    base.OnMouseDown(eventArgs);
    if (eventArgs.Button != MouseButtons.Left || _fit is null || !PlotArea.Contains(eventArgs.Location))
    {
      return;
    }

    Focus();
    if (_viewSize < 1)
    {
      _dragPoint = eventArgs.Location;
      Capture = true;
      Cursor = Cursors.Hand;
    }
  }

  protected override void OnMouseMove(MouseEventArgs eventArgs)
  {
    base.OnMouseMove(eventArgs);
    RectangleF area = PlotArea;
    if (_dragPoint is not Point previous || area.Width <= 0 || area.Height <= 0)
    {
      return;
    }

    MoveViewport(_viewLeft + (previous.X - eventArgs.X) * _viewSize / area.Width,
            _viewTop + (previous.Y - eventArgs.Y) * _viewSize / area.Height);
    _dragPoint = eventArgs.Location;
  }

  protected override void OnMouseUp(MouseEventArgs eventArgs)
  {
    base.OnMouseUp(eventArgs);
    if (eventArgs.Button == MouseButtons.Left)
    {
      Capture = false;
    }
  }

  protected override void OnMouseCaptureChanged(EventArgs eventArgs)
  {
    base.OnMouseCaptureChanged(eventArgs);
    _dragPoint = null;
    Cursor = Cursors.Default;
  }

  private void Zoom(double steps, double anchorX, double anchorY)
  {
    if (_fit is null)
    {
      return;
    }

    double nextSize = Math.Clamp(_viewSize * Math.Pow(ZoomStep, -steps), SmallestViewport, 1);
    double shift = _viewSize - nextSize;
    _viewSize = nextSize;
    MoveViewport(_viewLeft + shift * anchorX, _viewTop + shift * anchorY);
  }

  private void MoveViewport(double left, double top)
  {
    _viewLeft = Math.Clamp(left, 0, 1 - _viewSize);
    _viewTop = Math.Clamp(top, 0, 1 - _viewSize);
    Invalidate();
  }

  private RectangleF PlotArea
  {
    get
    {
      float scale = DeviceDpi / 96f;
      return RectangleF.FromLTRB(82 * scale, 25 * scale,
          ClientSize.Width - 20 * scale, ClientSize.Height - 41 * scale);
    }
  }

  protected override void OnPaint(PaintEventArgs eventArgs)
  {
    base.OnPaint(eventArgs);
    Graphics graphics = eventArgs.Graphics;
    graphics.SmoothingMode = SmoothingMode.AntiAlias;
    using var labelFont = new Font("Segoe UI", 9);
    using var textBrush = new SolidBrush(s_labelColor);
    using var dotBrush = new SolidBrush(PointColor);
    float scale = DeviceDpi / 96f;

    if (_fit is null)
    {
      using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
      graphics.DrawString("График появится после расчёта.", labelFont, textBrush, ClientRectangle, center);
      return;
    }

    RectangleF area = PlotArea;
    if (area.Width <= 0 || area.Height <= 0)
    {
      return;
    }

    graphics.DrawString("Число жителей", labelFont, textBrush, area.Left, 4 * scale);
    double rangeX = (_maxYear - _minYear) * _viewSize;
    double rangeY = (_maxPopulation - _minPopulation) * _viewSize;
    double left = _minYear + (_maxYear - _minYear) * _viewLeft;
    double top = _maxPopulation - (_maxPopulation - _minPopulation) * _viewTop;
    float MapYear(double year) => area.Left + (float)((year - left) / rangeX * area.Width);
    float MapPopulation(double population) => area.Top + (float)((top - population) / rangeY * area.Height);

    using var gridPen = new Pen(Color.FromArgb(232, 235, 238), scale);
    using var axisPen = new Pen(Color.FromArgb(185, 192, 199), scale);
    using var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
    using var centerTop = new StringFormat { Alignment = StringAlignment.Center };
    double yStep = NiceStep(rangeY / Math.Clamp(area.Height / (38 * scale), 2, 9));
    for (double tick = Math.Ceiling((top - rangeY) / yStep); tick * yStep <= top; ++tick)
    {
      double value = tick * yStep;
      float verticalPosition = MapPopulation(value);
      graphics.DrawLine(gridPen, area.Left, verticalPosition, area.Right, verticalPosition);
      graphics.DrawString(FormatTick(value, yStep), labelFont, textBrush, area.Left - 6 * scale, verticalPosition, right);
    }

    double tickWidth = (rangeX < 6 ? 58 : 36) * scale;
    double xStep = NiceStep(rangeX / Math.Clamp(area.Width / tickWidth, 2, 14));
    for (double tick = Math.Ceiling(left / xStep); tick * xStep <= left + rangeX; ++tick)
    {
      double value = tick * xStep;
      float horizontalPosition = MapYear(value);
      graphics.DrawLine(gridPen, horizontalPosition, area.Top, horizontalPosition, area.Bottom);
      int decimals = Math.Clamp((int)Math.Ceiling(-Math.Log10(xStep)), 0, 4);
      graphics.DrawString(value.ToString($"F{decimals}", s_russian), labelFont, textBrush,
          horizontalPosition, area.Bottom + 4 * scale, centerTop);
    }

    graphics.DrawString("Год", labelFont, textBrush, (area.Left + area.Right) / 2,
        area.Bottom + 21 * scale, centerTop);
    GraphicsState state = graphics.Save();
    graphics.SetClip(area);
    Fit model = _fit;
    foreach (Fit curve in _visibleFits)
    {
      using var pen = new Pen(ColorFor(curve.Kind), 2.3f * scale);
      pen.DashStyle = curve.Kind switch
      {
        ModelKind.Quadratic => DashStyle.Dash,
        ModelKind.Exponential => DashStyle.Dot,
        _ => DashStyle.Solid
      };
      DrawCurve(curve, pen, curve.FirstYear, curve.LastYear);
    }

    void DrawCurve(Fit curveFit, Pen pen, int startYear, int endYear)
    {
      double from = Math.Max(left, startYear);
      double to = Math.Min(left + rangeX, endYear);
      if (from >= to)
      {
        return;
      }

      var curve = new PointF[CurveSegments + 1];
      for (int itemIndex = 0; itemIndex <= CurveSegments; ++itemIndex)
      {
        double year = from + (to - from) * itemIndex / CurveSegments;
        curve[itemIndex] = new PointF(MapYear(year), MapPopulation(curveFit.Predict(year)));
      }
      graphics.DrawLines(pen, curve);
    }

    float radius = 4 * scale;
    foreach (Observation point in _observations)
    {
      graphics.FillEllipse(dotBrush, MapYear(point.Year) - radius, MapPopulation(point.Population) - radius,
          radius * 2, radius * 2);
    }

    if (_visibleFits.Contains(model))
    {
      using var forecastPen = new Pen(ForecastColor, 2.3f * scale) { DashStyle = DashStyle.Dash };
      DrawCurve(model, forecastPen, model.LastYear, model.ForecastYear);
      using var forecastBrush = new SolidBrush(ForecastColor);
      float forecastX = MapYear(model.ForecastYear);
      float forecastY = MapPopulation(model.ForecastPopulation);
      float marker = 6 * scale;
      graphics.FillPolygon(forecastBrush,
      [
          new PointF(forecastX, forecastY - marker),
                new PointF(forecastX + marker, forecastY),
                new PointF(forecastX, forecastY + marker),
                new PointF(forecastX - marker, forecastY)
      ]);
    }

    graphics.Restore(state);
    graphics.DrawRectangle(axisPen, area.X, area.Y, area.Width, area.Height);
  }

  private static string FormatTick(double value, double step) => Math.Abs(value) >= 1e9
      ? value.ToString("0.##E+0", s_russian)
      : value.ToString($"N{Math.Clamp((int)Math.Ceiling(-Math.Log10(step)), 0, 4)}", s_russian);

  private static double NiceStep(double step)
  {
    double magnitude = Math.Pow(10, Math.Floor(Math.Log10(step)));
    double normalized = step / magnitude;
    double multiplier = normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10;
    return multiplier * magnitude;
  }
}
