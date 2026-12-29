namespace NewtonMethod
{
  internal sealed class GlobalExtremumSearch(FunctionParser parser, double leftEndpoint, double rightEndpoint, double tolerance, OptimizationMode mode)
  {
    private const int MaxIntervals = 20_000;
    private readonly NewtonResult _result = new() { Mode = mode };
    private readonly PriorityQueue<(double Left, double Right), double> _intervals = new();
    private readonly List<NewtonStep> _excludedLimits = new();
    private readonly double _sign = mode == OptimizationMode.Minimum ? 1 : -1;
    private string Name => mode == OptimizationMode.Minimum ? "минимум" : "максимум";
    private double _limitScore = double.PositiveInfinity;
    private double _unresolvedScore = double.PositiveInfinity;
    private double _bestSlope = double.PositiveInfinity;
    private bool _domainPossible;
    private bool _outsideNumericRange;
    private bool _roundedBoundary;

    public NewtonResult Find()
    {
      var boundaries = parser.DomainPoints(leftEndpoint, rightEndpoint).ToArray();
      for (int itemIndex = 0; itemIndex < boundaries.Length; ++itemIndex)
      {
        double argument = boundaries[itemIndex];
        if (NewtonSolver.TryEvaluate(parser.Evaluate, argument, out _) || parser.SearchRange(argument, argument).HasValue)
        {
          continue;
        }

        if (itemIndex > 0)
        {
          CheckLimit(argument, boundaries[itemIndex - 1], -1);
        }

        if (itemIndex + 1 < boundaries.Length)
        {
          CheckLimit(argument, boundaries[itemIndex + 1], 1);
        }
      }

      if (double.IsNegativeInfinity(_limitScore))
      {
        string direction = mode == OptimizationMode.Minimum ? "снизу" : "сверху";
        return Fail($"На [a; b] функция не ограничена {direction} вблизи разрыва.");
      }

      foreach (double argument in boundaries)
      {
        Consider(argument);
      }

      for (int itemIndex = 1; itemIndex < boundaries.Length; ++itemIndex)
      {
        double left = boundaries[itemIndex - 1];
        double right = boundaries[itemIndex];
        double center = Midpoint(left, right);
        Consider(center);
        RunNewton(center, left, right);
        Enqueue(left, right);
      }

      for (int visited = 0; visited < MaxIntervals && _intervals.TryPeek(out var interval, out double bound); ++visited)
      {
        if (!CanImprove(bound))
        {
          break;
        }

        _intervals.Dequeue();
        var (left, right) = interval;
        double center = Midpoint(left, right);
        if (center <= left || center >= right)
        {
          if (!ConsiderClosedBoundary(left, right, bound))
          {
            _unresolvedScore = Math.Min(_unresolvedScore, bound);
          }

          continue;
        }

        double previous = BestScore;
        Consider(center);
        if (BestScore < previous || right - left <= tolerance)
        {
          RunNewton(center, left, right);
        }

        Enqueue(left, center);
        Enqueue(center, right);
      }

      if (_intervals.TryPeek(out _, out double pending))
      {
        _unresolvedScore = Math.Min(_unresolvedScore, pending);
      }

      if (CanImprove(_unresolvedScore))
      {
        string reason = _outsideNumericRange ? "Возможное экстремальное значение выходит за пределы числового диапазона." :
            double.IsNegativeInfinity(_unresolvedScore)
            ? "Не удалось установить конечную границу значений вблизи разрыва или предела числового диапазона."
            : $"Не удалось подтвердить глобальный {Name} с заданной точностью.";
        return Fail(reason);
      }

      if (_limitScore < BestScore)
      {
        return Fail($"Глобальный {Name} не достигается. Функция лишь стремится к предельному значению.");
      }

      if (_result.Steps.Count == 0)
      {
        return Fail(_domainPossible ? "Не удалось вычислить конечное значение функции на [a; b]."
                                           : "На [a; b] нет точек области определения функции.");
      }

      NewtonStep best = _result.Steps[^1];
      foreach (NewtonStep step in _result.Steps)
      {
        step.Slope = parser.Slope(step.CoordinateX);
      }

      _result.Success = true;
      _result.Point = best.CoordinateX;
      _result.Value = best.CoordinateY;
      if (best.CoordinateX == leftEndpoint || best.CoordinateX == rightEndpoint)
      {
        _result.Warning = $"Глобальный {Name} находится на границе интервала [a; b].";
      }

      if (_roundedBoundary)
      {
        _result.Warning = "Координата на границе области определения показана приближённо.";
      }

      return _result;
    }

    private void CheckLimit(double argument, double neighbor, int direction)
    {
      double limit = parser.Limit(argument, direction);
      double score = _sign * limit;
      if (!(score <= _limitScore))
      {
        return;
      }

      double delta = (neighbor - argument) * 0.0009765625;
      double near = argument + delta;
      double far = argument + 2 * delta;
      if (near == argument || near == far || !parser.IsContinuousBetween(Math.Min(near, far), Math.Max(near, far)))
      {
        return;
      }

      _limitScore = score;
      _excludedLimits.Add(new NewtonStep { CoordinateX = argument, CoordinateY = limit });
    }

    private double BestScore => _result.Steps.Count == 0 ? double.PositiveInfinity : _sign * _result.Steps[^1].CoordinateY;

    private bool CanImprove(double bound)
    {
      double target = Math.Min(BestScore, _limitScore);
      return double.IsNormal(target) ? bound < Math.BitDecrement(target) : bound < target;
    }

    private void Enqueue(double left, double right)
    {
      if (parser.SearchRange(left, right) is not { } range)
      {
        return;
      }

      _domainPossible = true;
      double bound = _sign > 0 ? range.Min : -range.Max;
      if (!CanImprove(bound))
      {
        return;
      }

      if (parser.SlopeRange(left, right) is { } derivative)
      {
        var slope = _sign > 0 ? derivative : -derivative;
        if (slope.Min >= 0 || slope.Max <= 0)
        {
          double endpoint = slope.Min >= 0 ? left : right;
          if (!Consider(endpoint))
          {
            _unresolvedScore = Math.Min(_unresolvedScore, bound);
          }

          return;
        }

        double center = Midpoint(left, right);
        if (NewtonSolver.TryEvaluate(parser.Evaluate, center, out double functionValue))
        {
          double linearBound = _sign * functionValue + (slope * new ValueRange(left - center, right - center)).Min;
          if (!double.IsNaN(linearBound))
          {
            bound = Math.Max(bound, linearBound);
          }
        }
      }

      if (CanImprove(bound))
      {
        _intervals.Enqueue((left, right), bound);
      }
    }

    private bool Consider(double argument, List<NewtonStep>? steps = null)
    {
      if (!NewtonSolver.TryEvaluate(parser.Evaluate, argument, out double functionValue))
      {
        _outsideNumericRange |= parser.SearchRange(argument, argument).HasValue;
        return false;
      }
      double score = _sign * functionValue;
      if (score > BestScore)
      {
        return true;
      }

      double slope = Math.Abs(parser.Slope(argument));
      if (double.IsNaN(slope))
      {
        slope = double.PositiveInfinity;
      }

      if (score == BestScore && !(slope < _bestSlope) && !(slope == _bestSlope && steps?.Count > _result.Steps.Count))
      {
        return true;
      }

      if (slope != 0 && _excludedLimits.Any(limit => limit.CoordinateY == functionValue && Math.Abs(argument - limit.CoordinateX) <= tolerance))
      {
        return true;
      }

      _bestSlope = slope;
      _roundedBoundary = false;
      _result.Steps = steps ?? new List<NewtonStep> { new NewtonStep { CoordinateX = argument, CoordinateY = functionValue } };
      return true;
    }

    private bool ConsiderClosedBoundary(double left, double right, double bound)
    {
      if (right - left > tolerance || parser.ClosedBoundaryValue(left, right) is not double value || _sign * value > bound)
      {
        return false;
      }

      double point = NewtonSolver.TryEvaluate(parser.Evaluate, left, out _) ? left : right;
      if (_sign * value < BestScore)
      {
        _result.Steps = new List<NewtonStep> { new NewtonStep { CoordinateX = point, CoordinateY = value } };
        _bestSlope = double.PositiveInfinity;
        _roundedBoundary = true;
      }

      return true;
    }

    private void RunNewton(double start, double left, double right)
    {
      if (!NewtonSolver.TryEvaluate(parser.Evaluate, start, out double functionValue))
      {
        return;
      }

      var steps = new List<NewtonStep> { new NewtonStep { CoordinateX = start, CoordinateY = functionValue } };
      double argument = start;
      for (int itemIndex = 0; itemIndex < 64; ++itemIndex)
      {
        double slope = parser.Slope(argument);
        if (!double.IsFinite(slope))
        {
          return;
        }

        if (slope == 0)
        {
          Consider(argument, steps);
          return;
        }

        double margin = Math.Min(argument - left, right - argument);
        double stepSize = Math.Min(margin, 1e-6 * Math.Max(1, Math.Abs(argument)));
        double xl = Math.Max(left, argument - stepSize);
        double xr = Math.Min(right, argument + stepSize);
        if (xl >= argument || xr <= argument)
        {
          return;
        }

        double change = parser.Slope(xr) - parser.Slope(xl);
        double next = argument - (slope / change) * (xr - xl);
        if (!double.IsFinite(next) || next <= left || next >= right ||
            !parser.IsContinuousBetween(Math.Min(argument, next), Math.Max(argument, next)) ||
            !NewtonSolver.TryEvaluate(parser.Evaluate, next, out functionValue))
        {
          return;
        }

        if (next != argument)
        {
          steps.Add(new NewtonStep { CoordinateX = next, CoordinateY = functionValue });
        }

        if (Math.Abs(next - argument) <= tolerance)
        {
          Consider(next, steps);
          return;
        }
        argument = next;
      }
    }

    private NewtonResult Fail(string reason)
    {
      _result.Error = reason;
      _result.Steps.Clear();
      return _result;
    }

    private static double Midpoint(double left, double right) => left + (right - left) * 0.5;
  }
}
