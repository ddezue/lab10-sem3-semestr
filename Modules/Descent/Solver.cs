namespace Descent;

internal static class Solver
{
  public const decimal SearchBound = 5000m;
  public const decimal MinimumTolerance = 0.000000000001m;
  public const decimal MaximumTolerance = 1m;
  public const int CycleLimit = 10_000;

  private static decimal Evaluate(decimal coordinateX, decimal coordinateY)
  {
    return (coordinateX - 1) * (coordinateX - 1)
      + (coordinateY - 1) * (coordinateY - 1) - coordinateX * coordinateY;
  }

  public static List<Step> Solve(Point2 start, decimal tolerance)
  {
    if (start.CoordinateX is < -SearchBound or > SearchBound || start.CoordinateY is < -SearchBound or > SearchBound)
    {
      throw new ArgumentOutOfRangeException(nameof(start));
    }

    if (tolerance is < MinimumTolerance or > MaximumTolerance)
    {
      throw new ArgumentOutOfRangeException(nameof(tolerance));
    }

    var (coordinateX, coordinateY) = start;
    var steps = new List<Step> { new Step(0, start, Evaluate(coordinateX, coordinateY), 0) };

    for (int cycle = 1; cycle <= CycleLimit; ++cycle)
    {
      coordinateX = GoldenSection(candidate => Evaluate(candidate, coordinateY), tolerance);
      coordinateY = GoldenSection(candidate => Evaluate(coordinateX, candidate), tolerance);

      var position = new Point2(coordinateX, coordinateY);
      decimal distance = position.DistanceTo(steps[^1].Position);
      steps.Add(new Step(cycle, position, Evaluate(coordinateX, coordinateY), distance));

      if (distance <= tolerance)
      {
        break;
      }
    }

    return steps;
  }

  private static decimal GoldenSection(Func<decimal, decimal> function, decimal tolerance)
  {
    const decimal InverseGoldenRatio = 0.6180339887498948482045868344m;
    decimal left = -SearchBound;
    decimal right = SearchBound;
    decimal leftPoint = right - InverseGoldenRatio * (right - left);
    decimal rightPoint = left + InverseGoldenRatio * (right - left);
    decimal leftValue = function(leftPoint);
    decimal rightValue = function(rightPoint);

    while (right - left > tolerance)
    {
      if (leftValue < rightValue)
      {
        right = rightPoint;
        rightPoint = leftPoint;
        rightValue = leftValue;
        leftPoint = right - InverseGoldenRatio * (right - left);
        leftValue = function(leftPoint);
      }
      else
      {
        left = leftPoint;
        leftPoint = rightPoint;
        leftValue = rightValue;
        rightPoint = left + InverseGoldenRatio * (right - left);
        rightValue = function(rightPoint);
      }
    }

    return (left + right) / 2;
  }
}
