using SlaeSolver;
using SortingLab;
using Integral;
using PopulationFit;
using DichotomyApp;
using GoldenSolver = GoldenSectionMethod.GoldenSectionSolver;
using GoldenMode = GoldenSectionMethod.OptimizationMode;
using NewtonSolver = NewtonMethod.NewtonSolver;
using NewtonMode = NewtonMethod.OptimizationMode;

internal static class CalculationChecks
{
  private const double Tolerance = 1e-6;

  internal static int Run()
  {
    var failed = 0;
    var total = 0;
    void Check(string name, Func<bool> test)
    {
      ++total;
      try
      {
        if (test())
        {
          return;
        }
      }
      catch (Exception exception)
      {
        Console.Error.WriteLine(exception.Message);
      }

      ++failed;
      Console.Error.WriteLine(name);
    }

    Check(nameof(Sort_RepeatedValues_OrdersBothWays), Sort_RepeatedValues_OrdersBothWays);
    Check("Sort_DescendingSequence_Ascending", () =>
        SortsCorrectly(Enumerable.Range(1, 100).Reverse().Select(value => (double)value).ToArray()));
    Check("Sort_EmptyArray_Empty", () =>
        SortsCorrectly([]));
    Check("Sort_ExtremeValues_Ordered", () =>
        SortsCorrectly([double.MaxValue, 0, double.MinValue, double.Epsilon]));
    Check(nameof(Sort_ZeroLimit_StopsBeforeShuffle), Sort_ZeroLimit_StopsBeforeShuffle);

    Check(nameof(Solve_SignChange_FindsRoot), Solve_SignChange_FindsRoot);
    Check("Dichotomy_Linear_FindsNegativeRoot", () =>
        Near(DichotomySolver.Solve(value => value + 3, -5, 0, Tolerance).Root, -3));
    Check("Dichotomy_NoRoots_Fails", () =>
        !DichotomySolver.Solve(value => value * value + 1, -2, 2, Tolerance).Success);
    Check("Dichotomy_InfiniteInterval_Fails", () =>
        !DichotomySolver.Solve(Parabola, 0, double.PositiveInfinity, Tolerance).Success);
    Check("Dichotomy_ZeroTolerance_Fails", () =>
        !DichotomySolver.Solve(Parabola, 0, 3, 0).Success);

    Check(nameof(Solve_ConvexFunction_GoldenSectionFindsMinimum), Solve_ConvexFunction_GoldenSectionFindsMinimum);
    Check("GoldenSection_Concave_FindsMaximum", () =>
        Near(GoldenSolver.Solve(value => -Parabola(value), 0, 5, Tolerance, GoldenMode.Maximum).Point, 2));
    Check("GoldenSection_ReversedInterval_Fails", () =>
        !GoldenMinimum(4, -4, Tolerance));
    Check("GoldenSection_NaN_Fails", () =>
        !GoldenMinimum(double.NaN, 5, Tolerance));
    Check("GoldenSection_NegativeTolerance_Fails", () =>
        !GoldenMinimum(0, 5, -1));

    Check(nameof(Solve_ConvexFunction_NewtonFindsMinimum), Solve_ConvexFunction_NewtonFindsMinimum);
    Check("Newton_Concave_FindsMaximum", () =>
        Near(NewtonSolver.Solve(value => -Parabola(value), 0, 5, Tolerance, NewtonMode.Maximum).Point, 2));
    Check("Newton_OverflowingInterval_Fails", () =>
        !NewtonMinimum(double.MinValue, double.MaxValue, Tolerance));
    Check("Newton_InfiniteTolerance_Fails", () =>
        !NewtonMinimum(0, 4, double.PositiveInfinity));
    Check("Newton_ReversedInterval_Fails", () =>
        !NewtonMinimum(5, 1, Tolerance));

    Check(nameof(Calculate_Quadratic_SimpsonIsExact), Calculate_Quadratic_SimpsonIsExact);
    Check("Calculate_Linear_TrapezoidIsExact", () =>
        Near(Integration.Calculate(value => value, 0, 4, IntegrationMethod.Trapezoids, 8, Tolerance).Value, 8));
    Check("Calculate_OddSimpsonCount_Throws", () =>
        Rejects(() => Integration.Calculate(Parabola, 0, 1, IntegrationMethod.Simpson, 3, Tolerance)));
    Check("Calculate_ZeroPartitions_Throws", () =>
        Rejects(() => Integration.Calculate(Parabola, 0, 1, IntegrationMethod.Trapezoids, 0, Tolerance)));
    Check("Calculate_NaNTolerance_Throws", () =>
        Rejects(() => Integration.Calculate(Parabola, 0, 1, IntegrationMethod.Trapezoids, null, double.NaN)));

    Check(nameof(FitModels_LinearData_PredictsNextYear), FitModels_LinearData_PredictsNextYear);
    Check(nameof(FitModels_Squares_Predicts25), FitModels_Squares_Predicts25);
    Check("FitModels_Empty_Throws", () =>
        Rejects(() => LeastSquares.FitModels([])));
    Check("FitModels_DuplicateYears_Throws", () =>
        Rejects(() => LeastSquares.FitModels([new(2000, 1), new(2000, 2)])));
    Check("FitModels_NegativePopulation_Throws", () =>
        Rejects(() => LeastSquares.FitModels([new(2000, -1), new(2001, 2)])));

    Check(nameof(SolveAsync_UniqueSolution_AllMethodsAgree), SolveAsync_UniqueSolution_AllMethodsAgree);
    Check(nameof(SolveAsync_Decimals_ExactRoots), SolveAsync_Decimals_ExactRoots);
    Check("SolveAsync_ZeroMatrix_Infinite", () =>
        Classify(new decimal[2, 3], SolutionKind.Infinite));
    Check("SolveAsync_Contradiction_Inconsistent", () =>
        Classify(new decimal[,] { { 1, 1, 1 }, { 1, 1, 2 } }, SolutionKind.Inconsistent));
    Check("SolveAsync_WrongDimensions_Throws", () =>
        Rejects(() => LinearSolver.SolveAsync(new decimal[2, 2])));

    Check(nameof(Solve_ValidStart_ConvergesToMinimum), Solve_ValidStart_ConvergesToMinimum);
    Check("Descent_NegativeStart_Converges", () =>
        Descent.Solver.Solve(new(-10, -5), 0.00001m)[^1].Position.DistanceTo(new(2, 2)) < 0.0001m);
    Check(nameof(Solve_ZeroTolerance_RejectsInput), Solve_ZeroTolerance_RejectsInput);
    Check("Descent_HugeCoordinate_Throws", () =>
        Rejects(() => Descent.Solver.Solve(new(decimal.MaxValue, 0), 0.01m)));
    Check("Descent_TinyTolerance_Throws", () =>
        Rejects(() => Descent.Solver.Solve(default, 1e-20m)));

    Console.WriteLine($"Проверки вычислений: {total - failed}/{total}");
    return failed == 0 ? 0 : 57;
  }

  private static bool SolveAsync_Decimals_ExactRoots()
  {
    decimal[,] equations = { { 0.5m, 0, -1 }, { 0, 2, 6 } };
    var results = LinearSolver.SolveAsync(equations).GetAwaiter().GetResult();
    Fraction[] expected = [new(2, 1), new(-3, 1)];
    return results.Length == 3 && results.All(result => result.Solution.Roots.SequenceEqual(expected));
  }

  private static bool FitModels_Squares_Predicts25()
  {
    Observation[] observations = [new(1, 1), new(2, 4), new(3, 9), new(4, 16)];
    var models = LeastSquares.FitModels(observations);
    return Near(models.Single(fit => fit.Kind == ModelKind.Quadratic).ForecastPopulation, 25);
  }

  private static bool Rejects(Action action)
  {
    try
    {
      action();
      return false;
    }
    catch (ArgumentException)
    {
      return true;
    }
  }

  private static bool SortsCorrectly(double[] numbers)
  {
    SortBase[] algorithms = [new BubbleSort(), new InsertionSort(), new ShakerSort(), new QuickSort()];
    return algorithms.All(algorithm => algorithm.Sort(numbers, true).Result.SequenceEqual(numbers.Order()));
  }

  private static bool Near(double actual, double expected) => Math.Abs(actual - expected) < 2 * Tolerance;

  private static bool GoldenMinimum(double left, double right, double tolerance) =>
      GoldenSectionMethod.GoldenSectionSolver.Solve(Parabola, left, right, tolerance, GoldenSectionMethod.OptimizationMode.Minimum).Success;

  private static bool NewtonMinimum(double left, double right, double tolerance) =>
      NewtonMethod.NewtonSolver.Solve(Parabola, left, right, tolerance, NewtonMethod.OptimizationMode.Minimum).Success;

  private static bool Classify(decimal[,] equations, SolutionKind expected) =>
      LinearSolver.SolveAsync(equations, SolverMethods.Gauss | SolverMethods.GaussJordan)
          .GetAwaiter().GetResult().All(result => result.Solution.Kind == expected);

  private static bool SolveAsync_UniqueSolution_AllMethodsAgree()
  {
    decimal[,] equations = { { 1, 1, -3 }, { 1, -1, -1 } };
    var results = LinearSolver.SolveAsync(equations).GetAwaiter().GetResult();
    Fraction[] expected = [new(2, 1), new(1, 1)];
    return results.Length == 3 && results.All(result =>
      result.Solution.Kind == SolutionKind.Unique && result.Solution.Roots.SequenceEqual(expected));
  }

  private static bool Solve_ValidStart_ConvergesToMinimum()
  {
    var steps = Descent.Solver.Solve(new Descent.Point2(10, 10), 0.00001m);
    return steps[^1].Position.DistanceTo(new Descent.Point2(2, 2)) < 0.0001m;
  }

  private static bool Solve_ZeroTolerance_RejectsInput()
  {
    try
    {
      Descent.Solver.Solve(default, 0);
      return false;
    }
    catch (ArgumentOutOfRangeException)
    {
      return true;
    }
  }

  private static bool FitModels_LinearData_PredictsNextYear()
  {
    PopulationFit.Observation[] observations = [new(2020, 100), new(2021, 120), new(2022, 140), new(2023, 160)];
    var models = PopulationFit.LeastSquares.FitModels(observations);
    var linear = models.Single(model => model.Kind == PopulationFit.ModelKind.Linear);
    return models.Length == 3 && Math.Abs(linear.ForecastPopulation - 180) < Tolerance;
  }
  private static bool Solve_SignChange_FindsRoot()
  {
    var result = DichotomyApp.DichotomySolver.Solve(new Shared.FunctionParser("x^2-2").Evaluate, 0, 2, Tolerance);
    return result.Success && Math.Abs(result.Root - Math.Sqrt(2)) < 2 * Tolerance;
  }

  private static double Parabola(double argument) => (argument - 2) * (argument - 2);

  private static bool Solve_ConvexFunction_GoldenSectionFindsMinimum()
  {
    var result = GoldenSectionMethod.GoldenSectionSolver.Solve(Parabola, 0, 5, Tolerance, GoldenSectionMethod.OptimizationMode.Minimum);
    return result.Success && Math.Abs(result.Point - 2) < Tolerance;
  }

  private static bool Solve_ConvexFunction_NewtonFindsMinimum()
  {
    var result = NewtonMethod.NewtonSolver.Solve(Parabola, 0, 5, Tolerance, NewtonMethod.OptimizationMode.Minimum);
    return result.Success && Math.Abs(result.Point - 2) < Tolerance;
  }

  private static bool Calculate_Quadratic_SimpsonIsExact()
  {
    var result = Integration.Calculate(Formula.Parse("x^2").Evaluate, 0, 3, IntegrationMethod.Simpson, 20, Tolerance);
    return Math.Abs(result.Value - 9) < Tolerance;
  }

  private static bool Sort_ZeroLimit_StopsBeforeShuffle()
  {
    var algorithm = new BogoSort { MaxIterations = 0 };
    var result = algorithm.Sort([2, 1], true, null);
    return algorithm.LimitReached && result.Iterations == 0;
  }

  private static bool Sort_RepeatedValues_OrdersBothWays()
  {
    SortBase[] algorithms = [new BubbleSort(), new InsertionSort(), new ShakerSort(), new QuickSort()];
    double[] input = [3, -1, 3, 0];
    return algorithms.All(algorithm =>
      algorithm.Sort(input, true).Result.SequenceEqual(input.Order()) &&
      algorithm.Sort(input, false).Result.SequenceEqual(input.OrderDescending()));
  }
}
