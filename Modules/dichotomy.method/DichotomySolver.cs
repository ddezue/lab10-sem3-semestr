namespace DichotomyApp
{
  public static class DichotomySolver
  {
    public static DichotomyResult Solve(
        Func<double, double> function,
        double leftEndpoint, double rightEndpoint, double tolerance,
        int signScanSegments = 400)
    {
      var result = new DichotomyResult();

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

      double leftEndpointValue, rightEndpointValue;
      if (!TryEvaluate(function, leftEndpoint, out leftEndpointValue))
      {
        result.Error = "f(a) не вычислима";
        return result;
      }

      if (!TryEvaluate(function, rightEndpoint, out rightEndpointValue))
      {
        result.Error = "f(b) не вычислима";
        return result;
      }

      if (Math.Abs(leftEndpointValue) < 1e-15)
      {
        result.Root = leftEndpoint;
        result.FunctionValueAtRoot = leftEndpointValue;
        result.Success = true;
        result.Iterations = 0;
        result.FoundLeft = result.FoundRight = leftEndpoint;
        return result;
      }

      if (Math.Abs(rightEndpointValue) < 1e-15)
      {
        result.Root = rightEndpoint;
        result.FunctionValueAtRoot = rightEndpointValue;
        result.Success = true;
        result.Iterations = 0;
        result.FoundLeft = result.FoundRight = rightEndpoint;
        return result;
      }

      var candidates = new List<(double Left, double Right)>();
      double step = (rightEndpoint - leftEndpoint) / signScanSegments;
      double previousX = leftEndpoint;
      double previousValue = leftEndpointValue;
      bool hadDiscontinuity = false;

      for (int itemIndex = 1; itemIndex <= signScanSegments; ++itemIndex)
      {
        double currentX = (itemIndex == signScanSegments) ? rightEndpoint : leftEndpoint + itemIndex * step;
        double currentValue;

        if (!TryEvaluate(function, currentX, out currentValue))
        {
          hadDiscontinuity = true;
          previousX = currentX;
          previousValue = double.NaN;
          continue;
        }

        if (currentValue == 0)
        {
          candidates.Add((currentX, currentX));
        }
        else if (double.IsFinite(previousValue) && previousValue != 0 && Math.Sign(previousValue) != Math.Sign(currentValue))
        {
          candidates.Add((previousX, currentX));
        }

        previousX = currentX;
        previousValue = currentValue;
      }

      if (candidates.Count == 0)
      {
        result.Error = hadDiscontinuity
          ? "На интервале есть разрыв, но корень не обнаружен."
          : "Корень не обнаружен: функция не меняет знак на заданном интервале.";
        return result;
      }

      var realRoots = new List<(double Left, double Right)>();
      foreach (var candidateInterval in candidates)
      {
        if (candidateInterval.Left == candidateInterval.Right)
        {
          realRoots.Add(candidateInterval);
          continue;
        }

        double refinedLeft, refinedRight;
        if (ProbeCandidate(function, candidateInterval.Left, candidateInterval.Right, out refinedLeft, out refinedRight, out _))
        {
          realRoots.Add((refinedLeft, refinedRight));
        }
        else
        {
          hadDiscontinuity = true;
        }
      }

      if (realRoots.Count == 0)
      {
        result.Error = "На интервале найден разрыв (полюс), а не корень функции. f(x) не обращается в ноль.";
        return result;
      }

      if (realRoots.Count > 1)
      {
        result.Error = $"У вас несколько корней на выбранном интервале ({realRoots.Count} шт.). Уточните [a,b].";
        return result;
      }

      double left = realRoots[0].Left;
      double right = realRoots[0].Right;
      double leftValue;
      if (!TryEvaluate(function, left, out leftValue))
      {
        result.Error = "f(left) не вычислима";
        return result;
      }

      int iterationCount = 0;
      const int MaxIterations = 10000;

      while ((right - left) > tolerance && iterationCount < MaxIterations)
      {
        ++iterationCount;
        double midpoint = left + (right - left) * 0.5;
        double midValue;

        if (!TryEvaluate(function, midpoint, out midValue))
        {
          result.HasDiscontinuity = true;
          result.Error = "Функция не вычислима внутри интервала. Возможно, присутствует разрыв.";
          return result;
        }

        if (Math.Abs(midValue) < 1e-15)
        {
          left = right = midpoint;
          break;
        }

        if (leftValue * midValue < 0)
        {
          right = midpoint;
        }
        else
        {
          left = midpoint;
          leftValue = midValue;
        }
      }

      if (iterationCount >= MaxIterations)
      {
        result.Error = "Превышено максимальное число итераций";
        return result;
      }

      double root = left + (right - left) * 0.5;
      double fRoot;
      if (!TryEvaluate(function, root, out fRoot))
      {
        result.HasDiscontinuity = true;
        result.Error = "На интервале полюс, а не корень";
        return result;
      }

      result.Root = root;
      result.FunctionValueAtRoot = fRoot;
      result.Iterations = iterationCount;
      result.FoundLeft = realRoots[0].Left;
      result.FoundRight = realRoots[0].Right;
      result.Success = true;
      return result;
    }

    private static bool ProbeCandidate(
        Func<double, double> targetFunction,
        double leftBound, double rightBound,
        out double refinedLeft, out double refinedRight,
        out double rootEstimate)
    {
      refinedLeft = leftBound;
      refinedRight = rightBound;
      rootEstimate = (leftBound + rightBound) * 0.5;

      double leftSample, rightSample;
      if (!TryEvaluate(targetFunction, leftBound, out leftSample))
      {
        return false;
      }

      if (!TryEvaluate(targetFunction, rightBound, out rightSample))
      {
        return false;
      }

      if (Math.Sign(leftSample) == Math.Sign(rightSample))
      {
        return false;
      }

      double left = leftBound, right = rightBound, leftValue = leftSample;
      double minAbsMid = double.MaxValue;
      const int ProbeIterations = 60;

      for (int itemIndex = 0; itemIndex < ProbeIterations; ++itemIndex)
      {
        double midpoint = left + (right - left) * 0.5;
        double midpointValue;
        if (!TryEvaluate(targetFunction, midpoint, out midpointValue))
        {
          return false;
        }

        if (midpointValue == 0)
        {
          refinedLeft = refinedRight = rootEstimate = midpoint;
          return true;
        }

        double absMid = Math.Abs(midpointValue);
        if (absMid < minAbsMid)
        {
          minAbsMid = absMid;
        }

        if (leftValue * midpointValue < 0)
        {
          right = midpoint;
        }
        else
        {
          left = midpoint;
          leftValue = midpointValue;
        }

        if (right - left < 1e-15)
        {
          break;
        }
      }

      double minEnd = Math.Min(Math.Abs(leftSample), Math.Abs(rightSample));
      if (minEnd < 1e-15)
      {
        minEnd = 1e-15;
      }

      if (minAbsMid > minEnd)
      {
        return false;
      }

      refinedLeft = left;
      refinedRight = right;
      rootEstimate = left + (right - left) * 0.5;
      return true;
    }

    private static bool TryEvaluate(Func<double, double> targetFunction, double argument, out double numericValue)
    {
      try
      {
        numericValue = targetFunction(argument);
        if (double.IsNaN(numericValue) || double.IsInfinity(numericValue))
        {
          return false;
        }

        return true;
      }
      catch (Exception error) when (error is ArithmeticException or ArgumentException or FormatException or InvalidOperationException)
      {
        numericValue = double.NaN;
        return false;
      }
    }
  }
}
