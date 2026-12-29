namespace Shared;

internal sealed class NumberRange
{
  public const long Limit = 1_000_000_000_000;
  private const int FractionScale = 10_000;
  private readonly long _first;
  private readonly long _last;
  private readonly int _scale;

  public NumberRange(decimal minimum, decimal maximum, bool fractional)
  {
    if (minimum < -Limit || maximum > Limit || minimum >= maximum)
    {
      throw new ArgumentOutOfRangeException(nameof(minimum));
    }

    _scale = fractional ? FractionScale : 1;
    _first = (long)decimal.Ceiling(minimum * _scale);
    _last = (long)decimal.Floor(maximum * _scale);
    if (_first > _last)
    {
      throw new ArgumentException("В диапазоне нет подходящих чисел.");
    }
  }

  public decimal Next() => Random.Shared.NextInt64(_first, _last + 1) / (decimal)_scale;
}
