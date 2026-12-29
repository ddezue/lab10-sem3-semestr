using System.Drawing.Drawing2D;

namespace Descent;

internal sealed class Plot : Control
{
  private List<Step> _steps = [];

  private double _zoom = 1;
  private double _offsetX;
  private double _offsetY;
  private double _scale;
  private double _centerX;
  private double _centerY;
  private const double MaximumZoom = 10000;
  private const double ZoomFactor = 1.25;

  private Point? _dragStart;
  private int _selectedIndex = -1;
  private bool _revealSelection;

  public void SelectStep(int row)
  {
    _selectedIndex = row >= 0 && row < _steps.Count ? row : -1;
    _revealSelection = _selectedIndex >= 0;
    Invalidate();
  }

  public Plot()
  {
    DoubleBuffered = ResizeRedraw = true;
    BackColor = Color.White;
    var hint = new ToolTip { InitialDelay = 900, AutoPopDelay = 2500 };
    hint.SetToolTip(this, "Перетаскивайте график левой кнопкой. Колесо меняет масштаб, двойной щелчок сбрасывает вид.");
    Disposed += (_, _) => hint.Dispose();
    Cursor = Cursors.Hand;

    MouseDown += (_, eventArgs) =>
    {
      Focus();
      if (eventArgs.Button != MouseButtons.Left || _steps.Count == 0 || eventArgs.Clicks > 1)
      {
        return;
      }
      _dragStart = eventArgs.Location;
      Capture = true;
      hint.Active = false;
      Cursor = Cursors.SizeAll;
    };

    MouseMove += (_, eventArgs) =>
    {
      if (_dragStart is not Point last || _scale <= 0)
      {
        return;
      }
      _offsetX -= (eventArgs.X - last.X) / _scale;
      _offsetY += (eventArgs.Y - last.Y) / _scale;
      _dragStart = eventArgs.Location;
      Invalidate();
    };

    MouseUp += (_, _) => Capture = false;

    MouseCaptureChanged += (_, _) =>
    {
      if (Capture)
      {
        return;
      }
      _dragStart = null;
      Cursor = Cursors.Hand;
      if (!IsDisposed && !Disposing)
      {
        hint.Active = true;
      }
    };

    MouseDoubleClick += (_, _) => ResetView();

    MouseWheel += (_, eventArgs) =>
    {
      if (_steps.Count == 0 || _scale <= 0)
      {
        return;
      }
      double wheelSteps = eventArgs.Delta / (double)SystemInformation.MouseWheelScrollDelta;
      double next = Math.Clamp(_zoom * Math.Pow(ZoomFactor, wheelSteps), 1, MaximumZoom);
      if (next == _zoom)
      {
        return;
      }
      double shift = (1 - _zoom / next) / _scale;
      _offsetX += (eventArgs.X - Width / 2.0) * shift;
      _offsetY -= (eventArgs.Y - Height / 2.0) * shift;
      _scale *= next / _zoom;
      _zoom = next;
      Invalidate();
    };
  }

  public void ShowSteps(List<Step> data)
  {
    _selectedIndex = -1;
    _revealSelection = false;
    _steps = data;

    ResetView();
  }

  private void ResetView()
  {
    _zoom = 1;
    _offsetX = _offsetY = 0;
    Invalidate();
  }

  protected override void OnPaint(PaintEventArgs eventArgs)
  {
    base.OnPaint(eventArgs);
    if (_steps.Count == 0 || Width < 200 || Height < 150)
    {
      return;
    }

    var graphics = eventArgs.Graphics;
    graphics.SmoothingMode = SmoothingMode.AntiAlias;
    int padding = Font.Height * 2;
    var area = new Rectangle(padding + 20, padding, Width - 2 * padding - 40, Height - 2 * padding);
    if (area.Width <= 0 || area.Height <= 0)
    {
      return;
    }

    UpdateView(area);
    using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    using var border = new Pen(Color.FromArgb(153, 164, 175));
    area = DrawAxes(graphics, area, padding, center, border);

    var state = graphics.Save();
    graphics.SetClip(area);
    DrawContours(graphics, area);
    DrawPath(graphics, area);
    graphics.Restore(state);
    graphics.DrawRectangle(border, area);
    graphics.DrawString("● Старт", Font, Brushes.MidnightBlue, area.Right - 125, 16, center);
    graphics.DrawString("● Итог", Font, Brushes.Crimson, area.Right - 48, 16, center);
  }

  private float ScreenX(double coordinate) => (float)(Width * .5 + (coordinate - _centerX) * _scale);
  private float ScreenY(double coordinate) => (float)(Height * .5 - (coordinate - _centerY) * _scale);
  private PointF Map(Point2 point) => new(ScreenX((double)point.CoordinateX), ScreenY((double)point.CoordinateY));

  private void UpdateView(Rectangle area)
  {
    const double PlotFraction = 0.78;
    double left = (double)_steps.Min(step => step.Position.CoordinateX);
    double right = (double)_steps.Max(step => step.Position.CoordinateX);
    double low = (double)_steps.Min(step => step.Position.CoordinateY);
    double high = (double)_steps.Max(step => step.Position.CoordinateY);
    left = Math.Min(left, 0);
    right = Math.Max(right, 0);
    low = Math.Min(low, 0);
    high = Math.Max(high, 0);
    double range = Math.Max(right - left, high - low);
    if (range < 1e-10)
    {
      left = low = -1;
      right = high = 1;
      range = 2;
    }
    _scale = _zoom * PlotFraction * Math.Min(area.Width / Math.Max(range * .01, right - left),
                             area.Height / Math.Max(range * .01, high - low));
    _centerX = (left + right) / 2 + _offsetX;
    _centerY = (low + high) / 2 + _offsetY;
    if (_revealSelection && _selectedIndex >= 0)
    {
      var point = _steps[_selectedIndex].Position;
      var bounds = Rectangle.Inflate(area, -12, -12);
      if ((_zoom > 1 || _offsetX != 0 || _offsetY != 0) && !bounds.Contains(Point.Round(Map(point))))
      {
        _offsetX += (double)point.CoordinateX - _centerX;
        _offsetY += (double)point.CoordinateY - _centerY;
        _centerX = (double)point.CoordinateX;
        _centerY = (double)point.CoordinateY;
      }
      _revealSelection = false;
    }
  }

  private Rectangle DrawAxes(Graphics graphics, Rectangle area, int padding, StringFormat center, Pen border)
  {
    const int Divisions = 5;
    using var grid = new Pen(Color.FromArgb(220, 226, 232));
    using var axis = new Pen(Color.FromArgb(78, 92, 107), 1.5f);
    using var labels = new SolidBrush(Color.FromArgb(65, 73, 81));
    using var rightAlign = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
    double desired = Font.Height * 1.95 / _scale;
    double power = Math.Pow(10, Math.Floor(Math.Log10(desired)));
    double tick = power * ((desired / power) switch
    {
      <= 1 => 1,
      <= 2 => 2,
      <= 5 => 5,
      _ => 10
    });
    double pixels = tick * _scale;
    string labelSample = (Math.Abs(_centerY) + area.Height / _scale).ToString("G9");
    int margin = (int)Math.Ceiling(graphics.MeasureString(labelSample, Font).Width) + 12;
    if (_zoom > 1 && margin > area.Left && Width > 2 * margin + 100)
    {
      area = new Rectangle(margin, padding, Width - 2 * margin, Height - 2 * padding);
    }
    float verticalAxis = ScreenX(0), horizontalAxis = ScreenY(0);
    bool showVerticalAxis = verticalAxis >= area.Left && verticalAxis <= area.Right;
    bool showHorizontalAxis = horizontalAxis >= area.Top && horizontalAxis <= area.Bottom;
    if (showVerticalAxis)
    {
      graphics.DrawLine(axis, verticalAxis, area.Top, verticalAxis, area.Bottom);
    }

    if (showHorizontalAxis)
    {
      graphics.DrawLine(axis, area.Left, horizontalAxis, area.Right, horizontalAxis);
    }
    int count = (int)(Math.Max(area.Width, area.Height) / pixels) + 2;
    float lastLabel = float.NegativeInfinity;
    for (int tickIndex = -count; tickIndex <= count; ++tickIndex)
    {
      double tickX = (Math.Round(_centerX / tick) + tickIndex) * tick;
      double tickY = (Math.Round(_centerY / tick) + tickIndex) * tick;
      float pixelX = ScreenX(tickX), pixelY = ScreenY(tickY);
      if (pixelX >= area.Left && pixelX <= area.Right)
      {
        if (tickX != 0)
        {
          graphics.DrawLine(grid, pixelX, area.Top, pixelX, area.Bottom);
        }
        graphics.DrawLine(axis, pixelX, area.Bottom, pixelX, area.Bottom + 5);
        if (showHorizontalAxis)
        {
          graphics.DrawLine(axis, pixelX, horizontalAxis - 4, pixelX, horizontalAxis + 4);
        }
        string text = tickX.ToString("G9");
        float half = graphics.MeasureString(text, Font).Width / 2;
        if (pixelX - half > lastLabel + 4)
        {
          graphics.DrawString(text, Font, labels, pixelX, area.Bottom + Font.Height, center);
          lastLabel = pixelX + half;
        }
      }

      if (pixelY >= area.Top && pixelY <= area.Bottom)
      {
        if (tickY != 0)
        {
          graphics.DrawLine(grid, area.Left, pixelY, area.Right, pixelY);
        }
        graphics.DrawLine(axis, area.Left - 5, pixelY, area.Left, pixelY);
        if (showVerticalAxis)
        {
          graphics.DrawLine(axis, verticalAxis - 4, pixelY, verticalAxis + 4, pixelY);
        }
        graphics.DrawString(tickY.ToString("G9"), Font, labels, area.Left - 7, pixelY, rightAlign);
      }

      for (int division = 1; division < Divisions; ++division)
      {
        float divisionX = pixelX + (float)(pixels * division / Divisions);
        float divisionY = pixelY - (float)(pixels * division / Divisions);
        if (divisionX > area.Left && divisionX < area.Right)
        {
          graphics.DrawLine(border, divisionX, area.Bottom, divisionX, area.Bottom + 3);
        }

        if (divisionY > area.Top && divisionY < area.Bottom)
        {
          graphics.DrawLine(border, area.Left - 3, divisionY, area.Left, divisionY);
        }
      }
    }
    graphics.DrawString("X", Font, labels, area.Right + 16, showHorizontalAxis ? horizontalAxis : area.Bottom, center);
    graphics.DrawString("Y", Font, labels, area.Left, area.Top - 13, center);
    return area;
  }

  private void DrawContours(Graphics graphics, Rectangle area)
  {
    const int SegmentCount = 240;
    const int ContourCount = 32;
    var (rotationSine, rotationCosine) = Math.SinCos(-Math.PI / 4);
    double ratio = Math.Sqrt(3);
    var origin = Map(new Point2(2, 2));
    using var contour = new Pen(Color.FromArgb(158, 202, 214), 1f);
    var points = new PointF[SegmentCount + 1];
    double spacing = Math.Min(area.Width, area.Height) / 9.0;
    double distance = Math.Abs((origin.X - Width * .5) * rotationCosine - (origin.Y - Height * .5) * rotationSine);
    int first = Math.Max(1, (int)((distance - area.Width - area.Height) / spacing));
    for (int level = first; level < first + ContourCount; ++level)
    {
      double radius = level * spacing;
      for (int vertex = 0; vertex < points.Length; ++vertex)
      {
        var (sine, cosine) = Math.SinCos(Math.Tau * vertex / SegmentCount);
        points[vertex] = new(origin.X + (float)(radius * (cosine * rotationCosine - ratio * sine * rotationSine)),
                      origin.Y - (float)(radius * (cosine * rotationSine + ratio * sine * rotationCosine)));
      }
      graphics.DrawLines(contour, points);
    }
  }

  private void DrawPath(Graphics graphics, Rectangle area)
  {
    const int PointRadius = 5;
    const int EndpointRadius = 6;
    const int SelectedRadius = 9;
    const int MinimumArrowLength = 30;

    using var route = new Pen(Color.FromArgb(32, 75, 170), 3);
    using var arrow = new Pen(route.Color, 3) { EndCap = LineCap.ArrowAnchor };

    void Segment(PointF from, PointF to)
    {
      graphics.DrawLine(route, from, to);
      if (Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) > MinimumArrowLength)
      {
        graphics.DrawLine(arrow, from, new PointF((from.X + to.X) / 2, (from.Y + to.Y) / 2));
      }
    }

    var start = Map(_steps[0].Position);
    using var dot = new SolidBrush(route.Color);
    var lastDot = start;

    void Mark(PointF point)
    {
      if (!area.Contains(Point.Round(point)) ||
          Math.Abs(point.X - lastDot.X) + Math.Abs(point.Y - lastDot.Y) < 2 * PointRadius + 1)
      {
        return;
      }

      DrawPoint(point, dot, PointRadius);
      lastDot = point;
    }

    var previous = start;
    foreach (var step in _steps.Skip(1))
    {
      var next = Map(step.Position);
      var corner = new PointF(next.X, previous.Y);
      Segment(previous, corner);
      Segment(corner, next);
      Mark(corner);
      Mark(next);
      previous = next;
    }

    void DrawPoint(PointF from, Brush brush, int radius)
    {
      graphics.FillEllipse(brush, from.X - radius, from.Y - radius, 2 * radius, 2 * radius);
    }

    DrawPoint(start, Brushes.MidnightBlue, EndpointRadius);
    DrawPoint(previous, Brushes.Crimson, EndpointRadius);
    if (_selectedIndex >= 0)
    {
      Brush color = _selectedIndex == 0 ? Brushes.MidnightBlue :
          _selectedIndex == _steps.Count - 1 ? Brushes.Crimson : dot;
      DrawPoint(Map(_steps[_selectedIndex].Position), color, SelectedRadius);
    }
  }
}
