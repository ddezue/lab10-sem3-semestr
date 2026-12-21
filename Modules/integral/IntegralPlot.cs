using System.Drawing.Drawing2D;

namespace Integral;

internal sealed class IntegralPlot : Control
{
    private const double FullIntervalWidth = 1.08;
    private const double MaxViewportWidth = 3;
    public static readonly Color CurveColor = Color.FromArgb(0, 120, 215);
    public static readonly Color PartitionColor = Color.FromArgb(178, 91, 15);

    private Formula.Parsed? _formula;
    private IntegrationResult? _result;
    private double _lower;
    private double _upper;
    private double _start;
    private double _width = 1;
    private Rectangle _area;
    private int? _dragX;

    public IntegralPlot()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.White;
        TabStop = true;
        AccessibleName = "График функции и разбиений";
    }

    public void SetFunction(Formula.Parsed? formula, double lower = 0, double upper = 1)
    {
        _formula = formula;
        _result = null;
        _lower = lower;
        _upper = upper;
        if (formula is null)
            Invalidate();
        else
            ResetZoom();
    }

    public void ShowPartitions(IntegrationResult? result)
    {
        _result = result;
        Invalidate();
    }

    public void ResetZoom()
    {
        SetViewport(FullIntervalWidth, 0.5);
    }

    public void Zoom(double factor) => SetViewport(_width * factor, 0.5);

    private void SetViewport(double width, double anchor)
    {
        if (_formula is null)
            return;
        var next = Math.Clamp(width, 1d / Integration.MaxPartitions, MaxViewportWidth);
        _start = next >= 1 ? (1 - next) / 2 : Math.Clamp(_start + (_width - next) * anchor, 0, 1 - next);
        _width = next;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_formula is null || !_area.Contains(e.Location))
            return;

        var anchor = (e.X - _area.Left) / (double)_area.Width;
        SetViewport(_width * Math.Pow(1.6, -e.Delta / 120d), anchor);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !_area.Contains(e.Location))
            return;

        Focus();
        if (_formula is not null && _width < 1)
        {
            _dragX = e.X;
            Capture = true;
            Cursor = Cursors.Hand;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragX is int previous && _area.Width > 0)
        {
            _start = Math.Clamp(_start + (previous - e.X) * _width / _area.Width, 0, 1 - _width);
            _dragX = e.X;
            Invalidate();
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        _dragX = null;
        Cursor = Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var graphics = e.Graphics;
        var unit = DeviceDpi / 96f;
        _area = Rectangle.FromLTRB((int)(78 * unit), (int)(25 * unit),
            ClientSize.Width - (int)(21 * unit), ClientSize.Height - (int)(36 * unit));
        if (_area.Width <= 1 || _area.Height <= 1)
            return;
        if (_formula is null)
        {
            TextRenderer.DrawText(graphics, "Введите параметры и нажмите «Рассчитать»",
                Font, ClientRectangle, Color.DimGray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var span = _upper - _lower;
        double At(double t) => t == 1 ? _upper : _lower + span * t;
        var visibleStart = Math.Max(0, _start);
        var visibleEnd = Math.Min(1, _start + _width);
        var samples = new double[Math.Clamp(_area.Width, 300, 1_200) + 1];
        double SamplePosition(int itemIndex) => visibleStart + (visibleEnd - visibleStart) * (itemIndex / (double)(samples.Length - 1));
        for (var itemIndex = 0; itemIndex < samples.Length; itemIndex++)
            samples[itemIndex] = _formula.Evaluate(At(SamplePosition(itemIndex)));

        var gaps = new bool[samples.Length];
        var visiblePixels = _area.Width * (visibleEnd - visibleStart) / _width;
        var gapPadding = (int)Math.Ceiling(2.5 * unit * (samples.Length - 1) / visiblePixels);
        for (var itemIndex = 1; itemIndex < samples.Length; itemIndex++)
        {
            var left = At(SamplePosition(itemIndex - 1));
            var right = At(SamplePosition(itemIndex));
            var middle = left + (right - left) / 2;
            if (!double.IsFinite(samples[itemIndex - 1]) || !double.IsFinite(samples[itemIndex])
                || !double.IsFinite(_formula.Evaluate(middle)) || _formula.HasBreak(left, right))
            {
                var first = Math.Max(1, itemIndex - gapPadding);
                var last = Math.Min(samples.Length - 1, itemIndex + gapPadding);
                Array.Fill(gaps, true, first, last - first + 1);
            }
        }

        double min = 0;
        double max = 0;
        for (var itemIndex = 1; itemIndex < samples.Length; itemIndex++)
        {
            if (!gaps[itemIndex])
            {
                min = Math.Min(min, Math.Min(samples[itemIndex - 1], samples[itemIndex]));
                max = Math.Max(max, Math.Max(samples[itemIndex - 1], samples[itemIndex]));
            }
        }

        var scale = Math.Max(Math.Abs(min), Math.Abs(max));
        if (scale == 0)
        {
            scale = 1;
            min = -1;
            max = 1;
        }
        var low = Math.Clamp(min / scale - 0.08, -1.08, 0);
        var high = Math.Clamp(max / scale + 0.08, 0, 1.08);
        var range = high - low;
        float X(double t) => _area.Left + (float)((t - _start) / _width * _area.Width);
        float Y(double value) => !double.IsFinite(value)
            ? float.NaN
            : _area.Bottom - (float)(Math.Clamp((value / scale - low) / range, -4, 5) * _area.Height);

        using var border = new Pen(Color.FromArgb(185, 192, 199));
        using var grid = new Pen(Color.FromArgb(232, 235, 238));
        using var axis = new Pen(Color.FromArgb(130, 140, 150));
        using var curve = new Pen(CurveColor, 2 * unit);
        using var xLabelFormat = new StringFormat { Alignment = StringAlignment.Center };
        using var lastXLabelFormat = new StringFormat { Alignment = StringAlignment.Far };
        using var yLabelFormat = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using var labels = new SolidBrush(Color.FromArgb(65, 73, 81));
        const int ticks = 5;
        for (var itemIndex = 0; itemIndex <= ticks; itemIndex++)
        {
            var x = _area.Left + _area.Width * itemIndex / (float)ticks;
            var y = _area.Bottom - _area.Height * itemIndex / (float)ticks;
            graphics.DrawLine(grid, x, _area.Top, x, _area.Bottom);
            graphics.DrawLine(grid, _area.Left, y, _area.Right, y);
            var tickValue = low + range * itemIndex / ticks;
            if (Math.Abs(tickValue) <= double.MaxValue / scale)
                graphics.DrawString((tickValue * scale).ToString("G4"), Font, labels,
                    _area.Left - 5 * unit, y, yLabelFormat);
            var xValue = At(_start + _width * itemIndex / ticks);
            if (double.IsFinite(xValue))
                graphics.DrawString(xValue.ToString("G5"), Font, labels,
                    x, _area.Bottom + 4 * unit, itemIndex == ticks ? lastXLabelFormat : xLabelFormat);
        }
        graphics.DrawString("f(x)", Font, labels, _area.Left, 4 * unit);
        graphics.DrawString("x", Font, labels, _area.Right + 5 * unit, _area.Bottom + 4 * unit);

        var state = graphics.Save();
        graphics.SetClip(_area);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.DrawLine(axis, _area.Left, Y(0), _area.Right, Y(0));
        if (_lower < 0 && _upper > 0)
        {
            var t = -_lower / span;
            if (t >= _start && t <= _start + _width)
                graphics.DrawLine(axis, X(t), _area.Top, X(t), _area.Bottom);
        }
        var isDense = _result is not null && _result.Partitions * _width > _area.Width;
        if (_result is not null)
            DrawPartitions(graphics, _result, At, X, Y, isDense);

        for (var itemIndex = 1; itemIndex < samples.Length; itemIndex++)
        {
            if (!gaps[itemIndex])
                graphics.DrawLine(curve, X(SamplePosition(itemIndex - 1)), Y(samples[itemIndex - 1]),
                    X(SamplePosition(itemIndex)), Y(samples[itemIndex]));
        }

        graphics.Restore(state);
        graphics.DrawRectangle(border, _area);
        if (isDense)
        {
            const string hint = "Показана часть разбиений. Увеличьте масштаб для просмотра всех.";
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            var width = Math.Min(TextRenderer.MeasureText(hint, Font).Width + 10, _area.Width - 16);
            var note = new Rectangle(_area.Left + 8, _area.Top + 8, width, Font.Height + 6);
            graphics.FillRectangle(Brushes.White, note);
            TextRenderer.DrawText(graphics, hint, Font, note, PartitionColor, flags | TextFormatFlags.VerticalCenter);
        }
    }

    private void DrawPartitions(
        Graphics graphics, IntegrationResult result, Func<double, double> at,
        Func<double, float> x, Func<double, float> y, bool isDense)
    {
        var count = result.Partitions;
        var size = result.Method == IntegrationMethod.Simpson ? 2 : 1;
        var start = Math.Max(0, (int)(_start * count / size) * size);
        var end = Math.Min(count, (int)Math.Ceiling((_start + _width) * count / size) * size);
        using var fill = new SolidBrush(Color.FromArgb(42, 238, 150, 57));
        using var outline = new Pen(Color.FromArgb(isDense ? 125 : 235, PartitionColor));
        using var boundary = new Pen(Color.FromArgb(140, PartitionColor)) { DashStyle = DashStyle.Dash };
        using var marker = new SolidBrush(PartitionColor);
        var stride = isDense ? size * (int)Math.Ceiling(3d * (end - start) / (size * _area.Width)) : size;

        var zero = y(0);
        Span<PointF> points = stackalloc PointF[19];
        for (var itemIndex = start; itemIndex < end; itemIndex += stride)
        {
            var left = itemIndex / (double)count;
            var right = (itemIndex + size) / (double)count;
            var pixelsLeft = x(left);
            var pixelsRight = x(right);
            if (size == 2)
            {
                var leftValue = _formula!.Evaluate(at(left));
                var middleValue = _formula.Evaluate(at((itemIndex + 1d) / count));
                var rightValue = _formula.Evaluate(at(right));
                for (var columnIndex = 0; columnIndex <= 16; columnIndex++)
                {
                    var t = columnIndex / 16d;
                    var value = (2 * t - 1) * (t - 1) * leftValue
                        + 4 * t * (1 - t) * middleValue + t * (2 * t - 1) * rightValue;
                    points[columnIndex + 1] = new(x(left + (right - left) * t), y(value));
                }
                DrawPiece(points, pixelsLeft, pixelsRight);
                var middlePixel = x((itemIndex + 1d) / count);
                var middleHeight = y(middleValue);
                if (pixelsRight - pixelsLeft >= 6 && float.IsFinite(middleHeight))
                    graphics.DrawLine(boundary, middlePixel, zero, middlePixel, middleHeight);
            }
            else
            {
                var sample = result.Method switch
                {
                    IntegrationMethod.LeftRectangles => left,
                    IntegrationMethod.RightRectangles => right,
                    _ => (itemIndex + 0.5) / count
                };
                var trapezoid = result.Method == IntegrationMethod.Trapezoids;
                points[1] = new(pixelsLeft, y(_formula!.Evaluate(at(trapezoid ? left : sample))));
                points[2] = new(pixelsRight, trapezoid ? y(_formula.Evaluate(at(right))) : points[1].Y);
                DrawPiece(points[..4], pixelsLeft, pixelsRight);
                if (!trapezoid && pixelsRight - pixelsLeft >= 8 && float.IsFinite(points[1].Y))
                    graphics.FillEllipse(marker, x(sample) - 2.5f, points[1].Y - 2.5f, 5, 5);
            }
        }

        void DrawPiece(Span<PointF> piece, float left, float right)
        {
            piece[0] = new(left, zero);
            piece[^1] = new(right, zero);
            foreach (var point in piece)
            {
                if (!float.IsFinite(point.Y))
                    return;
            }
            graphics.FillPolygon(fill, piece);
            graphics.DrawLines(outline, piece);
        }
    }
}

