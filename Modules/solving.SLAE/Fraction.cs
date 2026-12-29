using System.Globalization;
using System.Numerics;

namespace SlaeSolver;

internal readonly record struct Fraction
{
  private readonly BigInteger _numerator;
  private readonly BigInteger _denominator;
  public bool IsZero => _numerator.IsZero;

  public Fraction(BigInteger numerator, BigInteger denominator)
  {
    BigInteger divisor = BigInteger.GreatestCommonDivisor(numerator, denominator) * denominator.Sign;
    this._numerator = numerator / divisor;
    this._denominator = denominator / divisor;
  }

  public static Fraction operator -(Fraction left, Fraction right) =>
      new(left._numerator * right._denominator - right._numerator * left._denominator,
          left._denominator * right._denominator);

  public static Fraction operator *(Fraction left, Fraction right) =>
      new(left._numerator * right._numerator, left._denominator * right._denominator);

  public static Fraction operator /(Fraction left, Fraction right) =>
      new(left._numerator * right._denominator, left._denominator * right._numerator);

  public string Format(CultureInfo culture)
  {
    if (_denominator.IsOne && BigInteger.Abs(_numerator) < 1_000_000_000_000L)
    {
      return _numerator.ToString(culture);
    }

    double estimate = Approximate();
    return double.IsFinite(estimate) && estimate != 0
        ? estimate.ToString("G12", culture)
        : ToString();
  }

  public double Approximate()
  {
    BigInteger magnitude = BigInteger.Abs(_numerator);
    int numeratorShift = (int)Math.Max(0, magnitude.GetBitLength() - 53);
    int denominatorShift = (int)Math.Max(0, _denominator.GetBitLength() - 53);
    return _numerator.Sign * Math.ScaleB(
        (double)(magnitude >> numeratorShift) / (double)(_denominator >> denominatorShift),
        numeratorShift - denominatorShift);
  }

  public override string ToString() => _denominator.IsOne ? $"{_numerator}" : $"{_numerator}/{_denominator}";
}
