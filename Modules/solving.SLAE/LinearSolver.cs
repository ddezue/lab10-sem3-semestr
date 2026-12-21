using System.Diagnostics;
using System.Globalization;
using System.Numerics;

namespace SlaeSolver;

internal enum SolutionKind
{
    Unique, Infinite, Inconsistent, CramerUnavailable, CramerTooLarge
}

internal sealed record Solution(SolutionKind Kind, Fraction[] Roots)
{
    public static Solution Unique(Fraction[] roots) => new(SolutionKind.Unique, roots);
    public static Solution WithoutRoots(SolutionKind kind) => new(kind, []);
}

internal sealed record MethodResult(string Name, Solution Solution, TimeSpan Elapsed);

internal readonly record struct Fraction
{
    private readonly BigInteger numerator;
    private readonly BigInteger denominator;
    public bool IsZero => numerator.IsZero;

    public Fraction(BigInteger numerator, BigInteger denominator)
    {
        BigInteger divisor = BigInteger.GreatestCommonDivisor(numerator, denominator) * denominator.Sign;
        this.numerator = numerator / divisor;
        this.denominator = denominator / divisor;
    }

    public static Fraction operator -(Fraction left, Fraction right) =>
        new(left.numerator * right.denominator - right.numerator * left.denominator,
            left.denominator * right.denominator);

    public static Fraction operator *(Fraction left, Fraction right) =>
        new(left.numerator * right.numerator, left.denominator * right.denominator);

    public static Fraction operator /(Fraction left, Fraction right) =>
        new(left.numerator * right.denominator, left.denominator * right.numerator);

    public string Format(CultureInfo culture)
    {
        if (denominator.IsOne && BigInteger.Abs(numerator) < 1_000_000_000_000L)
            return numerator.ToString(culture);

        double estimate = Approximate();
        return double.IsFinite(estimate) && estimate != 0
            ? estimate.ToString("G12", culture)
            : ToString();
    }

    public double Approximate()
    {
        BigInteger magnitude = BigInteger.Abs(numerator);
        int numeratorShift = (int)Math.Max(0, magnitude.GetBitLength() - 53);
        int denominatorShift = (int)Math.Max(0, denominator.GetBitLength() - 53);
        return numerator.Sign * Math.ScaleB(
            (double)(magnitude >> numeratorShift) / (double)(denominator >> denominatorShift),
            numeratorShift - denominatorShift);
    }

    public override string ToString() => denominator.IsOne ? $"{numerator}" : $"{numerator}/{denominator}";
}

[Flags]
internal enum SolverMethods
{
    Gauss = 1,
    GaussJordan = 2,
    Cramer = 4,
    All = Gauss | GaussJordan | Cramer
}

internal static class LinearSolver
{
    public const int MinSize = 2;
    public const int MaxSize = 50;
    public const int MaxCramerSize = 8;

    public static Task<MethodResult[]> SolveAsync(decimal[,] augmented, SolverMethods methods = SolverMethods.All)
    {
        int size = augmented.GetLength(0);
        if (size is < MinSize or > MaxSize || augmented.GetLength(1) != size + 1)
            throw new ArgumentException("Ожидается квадратная система с 2–50 переменными.", nameof(augmented));

        if (methods == 0 || (methods & ~SolverMethods.All) != 0)
            throw new ArgumentOutOfRangeException(nameof(methods));

        BigInteger[,] matrix = ToIntegerRows(augmented, size);
        var tasks = new List<Task<MethodResult>>();
        if (methods.HasFlag(SolverMethods.Gauss))
            tasks.Add(Task.Run(() => Measure("Гаусса", () => Gauss(ToFractions(matrix, size), size))));
        if (methods.HasFlag(SolverMethods.GaussJordan))
            tasks.Add(Task.Run(() => Measure("Жордана — Гаусса", () => GaussJordan(ToFractions(matrix, size), size))));
        if (methods.HasFlag(SolverMethods.Cramer))
            tasks.Add(size > MaxCramerSize
                ? Task.FromResult(new MethodResult("Крамера", Solution.WithoutRoots(SolutionKind.CramerTooLarge), TimeSpan.Zero))
                : Task.Run(() => Measure("Крамера", () => Cramer(matrix, size))));
        return Task.WhenAll(tasks);
    }

    private static Fraction[,] ToFractions(BigInteger[,] source, int size)
    {
        var matrix = new Fraction[size, size + 1];
        for (int row = 0; row < size; row++)
            for (int column = 0; column <= size; column++)
                matrix[row, column] = new Fraction(source[row, column], 1);
        return matrix;
    }

    private static Solution Gauss(Fraction[,] matrix, int size)
    {

        int rank = 0;
        for (int column = 0; column < size; column++)
        {
            if (!FindPivot(matrix, size, rank, column))
                continue;
            for (int row = rank + 1; row < size; row++)
            {
                Fraction factor = matrix[row, column] / matrix[rank, column];
                for (int columnIndex = column; columnIndex <= size; columnIndex++)
                    matrix[row, columnIndex] -= factor * matrix[rank, columnIndex];
            }
            rank++;
        }
        if (rank < size)
            return ClassifySingular(matrix, size, rank);

        var roots = new Fraction[size];
        for (int row = size - 1; row >= 0; row--)
        {
            Fraction value = matrix[row, size];
            for (int column = row + 1; column < size; column++)
                value -= roots[column] * matrix[row, column];
            roots[row] = value / matrix[row, row];
        }

        return Solution.Unique(roots);
    }

    private static Solution GaussJordan(Fraction[,] matrix, int size)
    {
        int rank = 0;
        for (int column = 0; column < size; column++)
        {
            if (!FindPivot(matrix, size, rank, column))
                continue;
            Fraction pivot = matrix[rank, column];
            for (int columnIndex = column; columnIndex <= size; columnIndex++)
                matrix[rank, columnIndex] /= pivot;
            for (int row = 0; row < size; row++)
            {
                if (row == rank)
                    continue;
                Fraction factor = matrix[row, column];
                for (int columnIndex = column; columnIndex <= size; columnIndex++)
                    matrix[row, columnIndex] -= factor * matrix[rank, columnIndex];
            }
            rank++;
        }
        if (rank < size)
            return ClassifySingular(matrix, size, rank);

        var roots = new Fraction[size];
        for (int row = 0; row < size; row++)
            roots[row] = matrix[row, size];
        return Solution.Unique(roots);
    }

    private static Solution Cramer(BigInteger[,] augmented, int size)
    {
        var coefficients = new BigInteger[size, size];
        for (int row = 0; row < size; row++)
            for (int column = 0; column < size; column++)
                coefficients[row, column] = augmented[row, column];

        BigInteger determinant = Determinant((BigInteger[,])coefficients.Clone(), size);
        if (determinant.IsZero)
            return Solution.WithoutRoots(SolutionKind.CramerUnavailable);

        var roots = new Fraction[size];
        for (int variable = 0; variable < size; variable++)
        {
            var replaced = (BigInteger[,])coefficients.Clone();
            for (int row = 0; row < size; row++)
                replaced[row, variable] = augmented[row, size];
            roots[variable] = new Fraction(Determinant(replaced, size), determinant);
        }

        return Solution.Unique(roots);
    }

    private static BigInteger Determinant(BigInteger[,] matrix, int size)
    {
        if (size == 1)
            return matrix[0, 0];
        if (size == 2)
            return matrix[0, 0] * matrix[1, 1] - matrix[0, 1] * matrix[1, 0];

        BigInteger sum = 0;
        for (int column = 0; column < size; column++)
        {
            var minor = new BigInteger[size - 1, size - 1];
            for (int row = 1; row < size; row++)
            {
                int target = 0;
                for (int columnIndex = 0; columnIndex < size; columnIndex++)
                    if (columnIndex != column)
                        minor[row - 1, target++] = matrix[row, columnIndex];
            }
            BigInteger term = matrix[0, column] * Determinant(minor, size - 1);
            sum += column % 2 == 0 ? term : -term;
        }
        return sum;
    }

    private static bool FindPivot(Fraction[,] matrix, int size, int rank, int column)
    {
        int pivot = rank;
        while (pivot < size && matrix[pivot, column].IsZero)
            pivot++;
        if (pivot == size)
            return false;
        if (pivot != rank)
            for (int columnIndex = 0; columnIndex <= size; columnIndex++)
                (matrix[rank, columnIndex], matrix[pivot, columnIndex]) = (matrix[pivot, columnIndex], matrix[rank, columnIndex]);
        return true;
    }

    private static Solution ClassifySingular(Fraction[,] matrix, int size, int rank)
    {
        for (int row = rank; row < size; row++)
            if (!matrix[row, size].IsZero)
                return Solution.WithoutRoots(SolutionKind.Inconsistent);

        return Solution.WithoutRoots(SolutionKind.Infinite);
    }

    private static BigInteger[,] ToIntegerRows(decimal[,] augmented, int size)
    {
        var result = new BigInteger[size, size + 1];
        for (int row = 0; row < size; row++)
        {
            int[] scales = new int[size + 1];
            for (int column = 0; column <= size; column++)
            {
                int[] bits = decimal.GetBits(augmented[row, column]);
                scales[column] = (bits[3] >> 16) & 0xFF;
                BigInteger magnitude = ((BigInteger)(uint)bits[2] << 64)
                    | ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
                bool negative = bits[3] < 0;

                result[row, column] = negative != (column == size) ? -magnitude : magnitude;
            }

            int scale = scales.Max();
            BigInteger divisor = BigInteger.Zero;
            for (int column = 0; column <= size; column++)
            {
                result[row, column] *= BigInteger.Pow(10, scale - scales[column]);
                divisor = BigInteger.GreatestCommonDivisor(divisor, result[row, column]);
            }

            if (divisor > BigInteger.One)
                for (int column = 0; column <= size; column++)
                    result[row, column] /= divisor;
        }

        return result;
    }

    private static MethodResult Measure(string name, Func<Solution> solve)
    {
        var stopwatch = Stopwatch.StartNew();
        Solution solution = solve();
        stopwatch.Stop();
        return new MethodResult(name, solution, stopwatch.Elapsed);
    }
}

