namespace PopulationFit;

internal sealed record Fit(
    ModelKind Kind, int FirstYear, int LastYear, int ForecastYear, double Intercept, double LinearTerm, double? QuadraticTerm,
    double? R2, double? AdjustedR2, double Rmse, Func<double, double> Predict)
{
  public double ForecastPopulation => Predict(ForecastYear);

  public string Name => Kind switch
  {
    ModelKind.Linear => "Линейная",
    ModelKind.Quadratic => "Квадратичная",
    ModelKind.Exponential => "Экспоненциальная",
    _ => throw new ArgumentOutOfRangeException(nameof(Kind))
  };
}
