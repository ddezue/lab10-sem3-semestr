namespace Descent;

internal readonly record struct Point2(decimal CoordinateX, decimal CoordinateY)
{
  public decimal DistanceTo(Point2 other)
  {
    double differenceX = (double)(CoordinateX - other.CoordinateX);
    double differenceY = (double)(CoordinateY - other.CoordinateY);
    return (decimal)Math.Sqrt(differenceX * differenceX + differenceY * differenceY);
  }
}
