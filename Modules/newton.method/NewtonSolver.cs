namespace NewtonMethod
{
  public static class NewtonSolver
  {
    private const int MaxIterations = 100;
    private const int ScanSteps = 50;

    public static NewtonResult Solve(
        Func<double, double> function, double leftEndpoint, double rightEndpoint, double tolerance, OptimizationMode mode)
    {
      if (function?.Target is FunctionParser parser && function == parser.Evaluate)
      {
        return Solve(parser, leftEndpoint, rightEndpoint, tolerance, mode);
      }

      return SolveBySampling(function, leftEndpoint, rightEndpoint, tolerance, mode);
    }

    internal static NewtonResult Solve(FunctionParser parser, double leftEndpoint, double rightEndpoint, double tolerance, OptimizationMode mode)
    {
      string? error = ValidateInputs(leftEndpoint, rightEndpoint, tolerance, mode);
      if (error != null)
      {
        return new NewtonResult { Mode = mode, Error = error };
      }

      if (leftEndpoint == rightEndpoint)
      {
        return SolveSinglePoint(parser.Evaluate, leftEndpoint, mode, parser.Slope(leftEndpoint));
      }

      return new GlobalExtremumSearch(parser, leftEndpoint, rightEndpoint, tolerance, mode).Find();
    }

    private static NewtonResult SolveBySampling(
        Func<double, double>? function, double leftEndpoint, double rightEndpoint, double tolerance, OptimizationMode mode)
    {
      var result = new NewtonResult { Mode = mode };

      if (function == null)
      {
        result.Error = "Функция не задана";
        return result;
      }

      if (ValidateInputs(leftEndpoint, rightEndpoint, tolerance, mode) is { } error)
      {
        result.Error = error;
        return result;
      }

      if (leftEndpoint == rightEndpoint)
      {
        return SolveSinglePoint(function, leftEndpoint, mode, double.NaN);
      }

      var samples = new NewtonStep[ScanSteps + 1];
      for (int itemIndex = 0; itemIndex <= ScanSteps; ++itemIndex)
      {
        double argument = itemIndex == ScanSteps ? rightEndpoint : leftEndpoint + (rightEndpoint - leftEndpoint) * (itemIndex / (double)ScanSteps);
        if (!TryEvaluate(function, argument, out double functionValue))
        {
          result.Error = "Функция не определена на всём интервале [a; b]";
          return result;
        }
        samples[itemIndex] = new NewtonStep { CoordinateX = argument, CoordinateY = functionValue };
      }

      result.Steps.Add(IsBetter(samples[^1].CoordinateY, samples[0].CoordinateY, mode) ? samples[^1] : samples[0]);

      for (int itemIndex = 1; itemIndex < ScanSteps; ++itemIndex)
      {
        var steps = FindLocalExtremum(function, samples[itemIndex], leftEndpoint, rightEndpoint, tolerance);
        if (steps != null && IsBetter(steps[^1].CoordinateY, result.Steps[^1].CoordinateY, mode))
        {
          result.Steps = steps;
        }
      }

      for (int itemIndex = 0; itemIndex <= ScanSteps; ++itemIndex)
      {
        var left = samples[Math.Max(0, itemIndex - 1)];
        var middle = samples[itemIndex];
        var right = samples[Math.Min(ScanSteps, itemIndex + 1)];
        if (IsBetter(left.CoordinateY, middle.CoordinateY, mode) || IsBetter(right.CoordinateY, middle.CoordinateY, mode) ||
            (left.CoordinateY == middle.CoordinateY && right.CoordinateY == middle.CoordinateY))
        {
          continue;
        }

        var best = RefineExtremum(function, left.CoordinateX, right.CoordinateX, middle, tolerance, mode);
        var current = result.Steps[^1];
        if (IsBetter(best.CoordinateY, current.CoordinateY, mode) &&
            (result.Steps.Count == 1 || Math.Abs(best.CoordinateX - current.CoordinateX) > tolerance))
        {
          result.Steps = new List<NewtonStep> { best };
        }
      }

      result.Point = result.Steps[^1].CoordinateX;
      result.Value = result.Steps[^1].CoordinateY;
      if (result.Point == leftEndpoint || result.Point == rightEndpoint)
      {
        string kind = mode == OptimizationMode.Minimum ? "минимум" : "максимум";
        result.Warning = $"Глобальный {kind} находится на границе интервала [a; b].";
      }

      result.Success = true;
      return result;
    }

    private static string? ValidateInputs(double leftEndpoint, double rightEndpoint, double tolerance, OptimizationMode mode)
    {
      if (!double.IsFinite(leftEndpoint) || !double.IsFinite(rightEndpoint) || leftEndpoint > rightEndpoint)
      {
        return "Требуется конечный отрезок с a ≤ b";
      }

      if (!double.IsFinite(rightEndpoint - leftEndpoint))
      {
        return "Длина отрезка превышает доступный числовой диапазон.";
      }

      if (!double.IsFinite(tolerance) || tolerance <= 0)
      {
        return "Точность e должна быть конечной и > 0";
      }

      if (mode != OptimizationMode.Minimum && mode != OptimizationMode.Maximum)
      {
        return "Выберите минимум или максимум";
      }

      return null;
    }

    private static NewtonResult SolveSinglePoint(Func<double, double> function, double argument, OptimizationMode mode, double slope)
    {
      var result = new NewtonResult { Mode = mode };
      if (TryEvaluate(function, argument, out double functionValue))
      {
        result.Point = argument;
        result.Value = functionValue;
        result.Steps.Add(new NewtonStep { CoordinateX = argument, CoordinateY = functionValue, Slope = slope });
        result.Success = true;
        result.Warning = "На отрезке задана одна точка. Её значение является минимумом и максимумом.";
      }
      else
      {
        result.Error = "В единственной точке отрезка значение функции не определено или не представимо.";
      }

      return result;
    }

    private static List<NewtonStep>? FindLocalExtremum(
        Func<double, double> function, NewtonStep start, double leftEndpoint, double rightEndpoint, double tolerance)
    {
      var steps = new List<NewtonStep> { start };
      var current = start;
      for (int itemIndex = 0; itemIndex < MaxIterations; ++itemIndex)
      {
        double argument = current.CoordinateX;
        double stepSize = Math.Min(1e-4 * Math.Max(1, Math.Abs(argument)), Math.Min(argument - leftEndpoint, rightEndpoint - argument));
        double leftX = Math.Max(leftEndpoint, argument - stepSize);
        double rightX = Math.Min(rightEndpoint, argument + stepSize);
        if (leftX >= argument || rightX <= argument ||
            !TryEvaluate(function, leftX, out double left) || !TryEvaluate(function, rightX, out double right))
        {
          return null;
        }

        double scale = Math.Max(Math.Abs(current.CoordinateY), Math.Max(Math.Abs(left), Math.Abs(right)));
        double leftChange = ScaledDifference(left, current.CoordinateY, scale);
        double rightChange = ScaledDifference(right, current.CoordinateY, scale);
        double curvature = leftChange + rightChange;
        if (curvature == 0 || !double.IsFinite(curvature))
        {
          return null;
        }

        double nextX = argument - stepSize * (rightChange - leftChange) / (2 * curvature);
        if (!double.IsFinite(nextX) || nextX <= leftEndpoint || nextX >= rightEndpoint ||
            !TryEvaluate(function, nextX, out double nextY))
        {
          return null;
        }

        if (nextX != argument)
        {
          current = new NewtonStep { CoordinateX = nextX, CoordinateY = nextY };
          steps.Add(current);
        }

        if (Math.Abs(nextX - argument) <= tolerance)
        {
          return steps;
        }
      }

      return null;
    }

    private static double ScaledDifference(double value, double center, double scale)
    {
      double difference = value - center;
      return double.IsFinite(difference) ? difference / scale : value / scale - center / scale;
    }

    private static NewtonStep RefineExtremum(
        Func<double, double> function, double leftEndpoint, double rightEndpoint, NewtonStep best, double tolerance, OptimizationMode mode)
    {
      for (int itemIndex = 0; itemIndex < MaxIterations && rightEndpoint - leftEndpoint > tolerance; ++itemIndex)
      {
        double third = (rightEndpoint - leftEndpoint) / 3;
        double left = leftEndpoint + third;
        double right = rightEndpoint - third;
        if (left <= leftEndpoint || right >= rightEndpoint || left >= right ||
            !TryEvaluate(function, left, out double leftValue) || !TryEvaluate(function, right, out double rightValue))
        {
          break;
        }

        if (IsBetter(leftValue, best.CoordinateY, mode))
        {
          best = new NewtonStep { CoordinateX = left, CoordinateY = leftValue };
        }

        if (IsBetter(rightValue, best.CoordinateY, mode))
        {
          best = new NewtonStep { CoordinateX = right, CoordinateY = rightValue };
        }

        if (IsBetter(leftValue, rightValue, mode))
        {
          rightEndpoint = right;
        }
        else if (IsBetter(rightValue, leftValue, mode))
        {
          leftEndpoint = left;
        }
        else
        {
          leftEndpoint = left;
          rightEndpoint = right;
        }
      }

      return best;
    }

    private static bool IsBetter(double candidate, double current, OptimizationMode mode) =>
        mode == OptimizationMode.Minimum ? candidate < current : candidate > current;

    internal static bool TryEvaluate(Func<double, double> function, double argument, out double functionValue)
    {
      try
      {
        functionValue = function(argument);
        return double.IsFinite(functionValue);
      }
      catch
      {
        functionValue = double.NaN;
        return false;
      }
    }
  }
}
