namespace NewtonMethod
{
  internal readonly record struct ValueRange(double Min, double Max)
  {
    public bool IsFinite => double.IsFinite(Min) && double.IsFinite(Max);
    public bool ContainsZero => Min <= 0 && Max >= 0;
    public static ValueRange Entire => new(double.NegativeInfinity, double.PositiveInfinity);

    public static ValueRange Between(double leftEndpoint, double rightEndpoint) => new(Math.Min(leftEndpoint, rightEndpoint), Math.Max(leftEndpoint, rightEndpoint));

    public static ValueRange operator +(ValueRange leftEndpoint, ValueRange rightEndpoint) => new(leftEndpoint.Min + rightEndpoint.Min, leftEndpoint.Max + rightEndpoint.Max);
    public static ValueRange operator -(ValueRange leftEndpoint, ValueRange rightEndpoint) => leftEndpoint + -rightEndpoint;
    public static ValueRange operator -(ValueRange leftEndpoint) => new(-leftEndpoint.Max, -leftEndpoint.Min);
    public static ValueRange operator *(ValueRange leftEndpoint, ValueRange rightEndpoint) => leftEndpoint.Apply(rightEndpoint, Multiply);

    private static double Multiply(double leftEndpoint, double rightEndpoint) => leftEndpoint == 0 || rightEndpoint == 0 ? 0 : leftEndpoint * rightEndpoint;

    public ValueRange? Divide(ValueRange divisor)
    {
      if (!divisor.ContainsZero && IsFinite && divisor.IsFinite)
      {
        return Apply(divisor, (leftEndpoint, rightEndpoint) => leftEndpoint / rightEndpoint);
      }

      if (divisor.Min == 0 && divisor.Max == 0)
      {
        return null;
      }

      if (divisor.Min < 0 && divisor.Max > 0)
      {
        return Min == 0 && Max == 0 ? this : Entire;
      }

      var reciprocal = new ValueRange(divisor.Max == 0 ? double.NegativeInfinity : 1 / divisor.Max,
                                           divisor.Min == 0 ? double.PositiveInfinity : 1 / divisor.Min);
      return this * reciprocal;
    }

    public ValueRange Apply(Func<double, double> operation) => Between(operation(Min), operation(Max));

    public ValueRange Apply(ValueRange other, Func<double, double, double> operation)
    {
      var low = Between(operation(Min, other.Min), operation(Min, other.Max));
      var high = Between(operation(Max, other.Min), operation(Max, other.Max));
      return new ValueRange(Math.Min(low.Min, high.Min), Math.Max(low.Max, high.Max));
    }

    public bool ContainsPhase(double phase, double period)
    {
      if (Min == Max)
      {
        return IsAtPhase(Min, phase, period);
      }

      return Math.Ceiling((Min - phase) / period) <= Math.Floor((Max - phase) / period);
    }

    public static bool IsAtPhase(double value, double phase, double period)
    {
      double cycle = Math.Round((value - phase) / period);
      return value == phase + cycle * period;
    }

    public ValueRange Periodic(double peakPhase, Func<double, double> operation)
    {
      var edges = Apply(operation);
      if (Min == Max)
      {
        return edges;
      }

      return new ValueRange(ContainsPhase(peakPhase - Math.PI, Math.Tau) ? -1 : edges.Min,
                                  ContainsPhase(peakPhase, Math.Tau) ? 1 : edges.Max);
    }

    public ValueRange? Power(ValueRange exponent, bool partial = false)
    {
      if (exponent.Min == exponent.Max)
      {
        double power = exponent.Min;
        if (power == 0)
        {
          return new ValueRange(1, 1);
        }

        bool integer = Math.Truncate(power) == power;
        if (Min < 0 && !integer)
        {
          return partial && Max >= 0 ? new ValueRange(0, Max).Power(exponent, true) : null;
        }

        if (power < 0 && ContainsZero)
        {
          if (!partial || Min == Max)
          {
            return null;
          }

          if (Min < 0 && power % 2 != 0)
          {
            return new ValueRange(double.NegativeInfinity, Max > 0 ? double.PositiveInfinity : Math.Pow(Min, power));
          }

          return new ValueRange(Math.Pow(Math.Max(-Min, Max), power), double.PositiveInfinity);
        }

        var edges = Apply(value => Math.Pow(value, power));
        return ContainsZero ? new ValueRange(Math.Min(0, edges.Min), edges.Max) : edges;
      }

      if (partial && Min == 0 && Max == 0)
      {
        if (exponent.Max < 0)
        {
          return null;
        }

        if (exponent.Max == 0)
        {
          return new ValueRange(1, 1);
        }

        return new ValueRange(0, exponent.Min <= 0 ? 1 : 0);
      }

      if (Min < 0)
      {
        return partial && Max < 0 ? IntegerPowers(exponent) : partial ? Entire : null;
      }

      if (Min == 0 && (exponent.Min < 0 || !partial && exponent.Min == 0))
      {
        return partial ? Entire : null;
      }

      return Apply(exponent, Math.Pow);
    }

    private ValueRange? IntegerPowers(ValueRange exponent)
    {
      double first = Math.Ceiling(exponent.Min);
      double last = Math.Floor(exponent.Max);
      if (last < first)
      {
        return null;
      }

      if (!double.IsFinite(last - first) || last - first > 64)
      {
        return Entire;
      }

      ValueRange range = new(double.PositiveInfinity, double.NegativeInfinity);
      for (int itemIndex = 0; itemIndex <= last - first; ++itemIndex)
      {
        double power = first + itemIndex;
        ValueRange values = Apply(value => Math.Pow(value, power));
        range = new ValueRange(Math.Min(range.Min, values.Min), Math.Max(range.Max, values.Max));
      }

      return range;
    }
  }
}
