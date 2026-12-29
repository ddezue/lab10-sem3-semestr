namespace PopulationFit;

internal static class LeastSquares
{
  public static Fit[] FitModels(IReadOnlyList<Observation> observations)
  {
    if (observations.Count < 2 || observations.Any(point => point.Population < 0 || point.Year is < 1 or > 9999)
        || observations.DistinctBy(point => point.Year).Count() != observations.Count)
    {
      throw new ArgumentException("Нужны данные за разные годы с неотрицательной численностью.", nameof(observations));
    }

    int[] recentYears = observations.Select(point => point.Year).OrderDescending().Take(2).ToArray();
    int lastYear = recentYears[0];
    int forecastYear = lastYear + (lastYear - recentYears[1]);
    Fit[] fits =
    [
        FitModel(observations, ModelKind.Linear, lastYear, forecastYear)
    ];

    if (observations.All(point => point.Population > 0))
    {
      Fit exponential = FitModel(observations, ModelKind.Exponential, lastYear, forecastYear);
      if (exponential.Intercept > 0 && double.IsFinite(exponential.Rmse) && double.IsFinite(exponential.ForecastPopulation))
      {
        fits = [.. fits, exponential];
      }
    }

    if (observations.Count >= 4)
    {
      fits = [.. fits, FitModel(observations, ModelKind.Quadratic, lastYear, forecastYear)];
    }

    return fits;
  }

  public static Fit SelectBest(IReadOnlyList<Fit> fits)
  {
    Fit best = fits[0];
    foreach (Fit fit in fits)
    {
      double score = fit.AdjustedR2 ?? fit.R2 ?? 0;
      double bestScore = best.AdjustedR2 ?? best.R2 ?? 0;
      if (score > bestScore + 1e-12)
      {
        best = fit;
      }
    }

    return best;
  }

  private static Fit FitModel(IReadOnlyList<Observation> observations, ModelKind kind, int lastYear, int forecastYear)
  {
    int firstYear = observations.Min(point => point.Year);
    bool exponential = kind == ModelKind.Exponential;
    bool quadratic = kind == ModelKind.Quadratic;

    long baseline = observations[0].Population;
    double[] populationChanges = observations.Select(point => (double)(point.Population - baseline)).ToArray();
    double[] responses = exponential
        ? observations.Select(point => Math.Log((double)point.Population / baseline)).ToArray()
        : populationChanges;
    double[] yearOffsets = observations.Select(point => (double)(point.Year - firstYear)).ToArray();
    double meanX = yearOffsets.Average();
    double meanY = responses.Average();
    double[] centeredX = yearOffsets.Select(value => value - meanX).ToArray();
    double[] centeredY = responses.Select(value => value - meanY).ToArray();
    double sumX2 = Dot(centeredX, centeredX);
    double linear = Dot(centeredX, centeredY) / sumX2;

    double meanSquare = 0;
    double squareSlope = 0;
    double quadraticTerm = 0;
    if (quadratic)
    {
      double[] squares = centeredX.Select(value => value * value).ToArray();
      meanSquare = squares.Average();
      squareSlope = Dot(centeredX, squares) / sumX2;

      double[] orthogonal = centeredX.Select((value, itemIndex) =>
          squares[itemIndex] - meanSquare - squareSlope * value).ToArray();
      quadraticTerm = Dot(orthogonal, centeredY) / Dot(orthogonal, orthogonal);
    }

    double PredictResponse(double year)
    {
      double centeredYear = year - firstYear - meanX;
      return meanY + linear * centeredYear + quadraticTerm * (centeredYear * centeredYear - meanSquare - squareSlope * centeredYear);
    }

    double PredictPopulation(double year) => exponential
        ? baseline * Math.Exp(PredictResponse(year))
        : baseline + PredictResponse(year);

    double linearTerm = linear - quadraticTerm * (2 * meanX + squareSlope);
    double intercept = PredictPopulation(firstYear);

    double residualSumOfSquares = observations.Select((point, itemIndex) => exponential
            ? point.Population - PredictPopulation(point.Year)
            : populationChanges[itemIndex] - PredictResponse(point.Year))
        .Sum(error => error * error);
    double populationMean = exponential ? populationChanges.Average() : meanY;
    double totalSumOfSquares = populationChanges.Sum(change => (change - populationMean) * (change - populationMean));
    double? r2 = totalSumOfSquares > 0 ? 1 - residualSumOfSquares / totalSumOfSquares : null;
    int degreesOfFreedom = observations.Count - (quadratic ? 3 : 2);
    double? adjusted = degreesOfFreedom > 0 && totalSumOfSquares > 0
        ? 1 - (residualSumOfSquares / degreesOfFreedom) / (totalSumOfSquares / (observations.Count - 1))
        : null;

    return new Fit(kind, firstYear, lastYear, forecastYear, intercept, linearTerm, quadratic ? quadraticTerm : null, r2, adjusted,
        Math.Sqrt(residualSumOfSquares / observations.Count), PredictPopulation);
  }

  private static double Dot(double[] left, double[] right)
  {
    double sum = 0;
    for (int itemIndex = 0; itemIndex < left.Length; ++itemIndex)
    {
      sum += left[itemIndex] * right[itemIndex];
    }

    return sum;
  }
}
