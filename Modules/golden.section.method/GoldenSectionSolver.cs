namespace GoldenSectionMethod
{
  public static class GoldenSectionSolver
  {
    private const double InvPhi = 0.6180339887498949;
    private const int MaxIterations = 10000;
    private const double DiscontinuityThreshold = 1e5;

    public static GoldenSectionResult Solve(
        Func<double, double> function,
        double leftEndpoint, double rightEndpoint, double tolerance,
        OptimizationMode mode)
    {
      var result = new GoldenSectionResult { Mode = mode };

      if (!double.IsFinite(rightEndpoint - leftEndpoint) || !double.IsFinite(tolerance))
      {
        result.Error = "Длина интервала и точность должны быть конечными числами";
        return result;
      }

      if (leftEndpoint >= rightEndpoint)
      {
        result.Error = "Требуется a < b";
        return result;
      }

      if (tolerance <= 0)
      {
        result.Error = "Точность e должна быть > 0";
        return result;
      }

      if (tolerance >= (rightEndpoint - leftEndpoint))
      {
        result.Error = "Точность e больше длины интервала";
        return result;
      }

      Func<double, double> target;
      switch (mode)
      {
        case OptimizationMode.Minimum:
          target = function;
          break;
        case OptimizationMode.Maximum:
          target = argument => -function(argument);
          break;
        case OptimizationMode.Root:
          target = argument => Math.Abs(function(argument));
          break;
        default:
          result.Error = "Неизвестный режим поиска";
          return result;
      }

      double tmp;
      if (!TryEvaluate(target, leftEndpoint, out tmp) || !TryEvaluate(target, rightEndpoint, out tmp))
      {
        result.Error = "Функция не вычислима на границах интервала";
        return result;
      }

      if (mode == OptimizationMode.Minimum || mode == OptimizationMode.Maximum)
      {
        result.Warning = CheckUnimodality(function, leftEndpoint, rightEndpoint, mode);
        if (result.Warning != null && result.Warning.Contains("разрыв"))
        {
          result.Error = result.Warning;
          return result;
        }
      }

      double left = leftEndpoint, right = rightEndpoint;
      double x1 = right - InvPhi * (right - left);
      double x2 = left + InvPhi * (right - left);

      double f1, f2;
      if (!TryEvaluate(target, x1, out f1) || !TryEvaluate(target, x2, out f2))
      {
        result.Error = "Функция не вычислима внутри интервала";
        return result;
      }

      int iterationCount = 0;

      while ((right - left) > tolerance && iterationCount < MaxIterations)
      {
        ++iterationCount;

        if (f1 < f2)
        {
          right = x2;
          x2 = x1;
          f2 = f1;
          x1 = right - InvPhi * (right - left);

          if (!TryEvaluate(target, x1, out f1))
          {
            result.Error = "Функция не вычислима внутри интервала (возможно, разрыв)";
            return result;
          }
        }
        else
        {
          left = x1;
          x1 = x2;
          f1 = f2;
          x2 = left + InvPhi * (right - left);

          if (!TryEvaluate(target, x2, out f2))
          {
            result.Error = "Функция не вычислима внутри интервала (возможно, разрыв)";
            return result;
          }
        }
      }

      if (iterationCount >= MaxIterations)
      {
        result.Error = "Превышено максимальное число итераций";
        return result;
      }

      double point = (left + right) * 0.5;
      double edgeTol = Math.Max(tolerance * 2.0, 1e-7);
      if (point - leftEndpoint < edgeTol)
      {
        point = leftEndpoint;
      }
      else if (rightEndpoint - point < edgeTol)
      {
        point = rightEndpoint;
      }

      double fPoint;
      if (!TryEvaluate(function, point, out fPoint))
      {
        result.Error = "Функция не вычислима в найденной точке";
        return result;
      }

      if (mode != OptimizationMode.Root && Math.Abs(fPoint) > DiscontinuityThreshold)
      {
        result.Error = "Обнаружен разрыв (полюс). Метод золотого сечения неприменим для поиска экстремума на этом интервале.";
        return result;
      }

      result.Point = point;
      result.Value = fPoint;
      result.FinalIntervalLeft = left;
      result.FinalIntervalRight = right;

      if (mode == OptimizationMode.Root)
      {
        double residualTolerance = Math.Max(1e-6, tolerance);
        if (Math.Abs(fPoint) > residualTolerance)
        {
          result.Error =
              $"Минимум |f(x)| = {Math.Abs(fPoint):G4} не близок к нулю. " +
              $"Корень не найден на [{leftEndpoint:G6}; {rightEndpoint:G6}].";
          return result;
        }
      }

      if ((point == leftEndpoint || point == rightEndpoint) && string.IsNullOrEmpty(result.Warning))
      {
        string kind = (mode == OptimizationMode.Minimum) ? "минимум" : "максимум";
        result.Warning = $"Найденный {kind} лежит на границе интервала.";
      }

      result.Success = true;
      return result;
    }

    private static string CheckUnimodality(
        Func<double, double> targetFunction, double leftEndpoint, double rightEndpoint, OptimizationMode mode)
    {
      const int samples = 200;
      double stepSize = Math.Max((rightEndpoint - leftEndpoint) * 1e-6, 1e-9);

      int signChanges = 0;
      int previousSign = 0;
      int validPoints = 0;

      for (int itemIndex = 0; itemIndex <= samples; ++itemIndex)
      {
        double argument = leftEndpoint + (rightEndpoint - leftEndpoint) * itemIndex / samples;
        double xPlus = argument + stepSize;
        double xMinus = argument - stepSize;
        if (xPlus > rightEndpoint || xMinus < leftEndpoint)
        {
          continue;
        }

        double fPlus, fMinus;
        if (!TryEvaluate(targetFunction, xPlus, out fPlus))
        {
          continue;
        }

        if (!TryEvaluate(targetFunction, xMinus, out fMinus))
        {
          continue;
        }

        if (Math.Abs(fPlus - fMinus) > DiscontinuityThreshold)
        {
          return "На интервале обнаружен разрыв (полюс). Метод неприменим для поиска экстремума.";
        }

        double derivative = (fPlus - fMinus) / (2.0 * stepSize);
        if (Math.Abs(derivative) < 1e-12)
        {
          continue;
        }

        ++validPoints;
        int sign = Math.Sign(derivative);
        if (previousSign != 0 && sign != previousSign)
        {
          ++signChanges;
        }

        previousSign = sign;
      }

      if (validPoints < samples / 4)
      {
        return null;
      }

      string kind = (mode == OptimizationMode.Minimum) ? "минимум" : "максимум";

      if (signChanges > 1)
      {
        return $"Функция, возможно, неунимодальна: производная меняет знак {signChanges} раз(а). " +
               $"Найденный {kind} может быть локальным, а не глобальным.";
      }

      if (signChanges == 0)
      {
        return "Функция монотонна на отрезке. Внутри экстремума нет, он будет на границе.";
      }

      return null;
    }

    private static bool TryEvaluate(Func<double, double> targetFunction, double argument, out double numericValue)
    {
      try
      {
        numericValue = targetFunction(argument);
        return !double.IsNaN(numericValue) && !double.IsInfinity(numericValue);
      }
      catch
      {
        numericValue = double.NaN;
        return false;
      }
    }
  }
}
