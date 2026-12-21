namespace Integral;

internal enum IntegrationMethod
{
    LeftRectangles,
    RightRectangles,
    MidpointRectangles,
    Trapezoids,
    Simpson
}

internal sealed record IntegrationResult(
    IntegrationMethod Method,
    int Partitions,
    double Value,
    double? EstimatedError,
    int Checks,
    bool ReachedTolerance,
    string? Warning = null);

internal static class Integration
{
    public const int MaxPartitions = 262_144;

    public static string Name(IntegrationMethod method) => method switch
    {
        IntegrationMethod.LeftRectangles => "Левые прямоугольники",
        IntegrationMethod.RightRectangles => "Правые прямоугольники",
        IntegrationMethod.MidpointRectangles => "Средние прямоугольники",
        IntegrationMethod.Trapezoids => "Трапеции",
        IntegrationMethod.Simpson => "Симпсон",
        _ => throw new ArgumentOutOfRangeException(nameof(method))
    };

    public static double? FindSharpChange(Formula.Parsed formula, double lower, double upper)
    {
        const int segments = 4096;
        double Node(int itemIndex) => itemIndex == segments ? upper : lower + (upper - lower) * (itemIndex / (double)segments);
        var values = new double[segments + 1];
        values[0] = Evaluate(formula.Evaluate, lower);
        var scale = Math.Abs(values[0]);
        for (var itemIndex = 1; itemIndex <= segments; itemIndex++)
        {
            var x = Node(itemIndex);
            var previous = Node(itemIndex - 1);
            values[itemIndex] = Evaluate(formula.Evaluate, x);
            if (formula.HasBreak(previous, x))
                throw new ArithmeticException($"Обнаружен разрыв между x = {previous:G8} и x = {x:G8}.");
            scale = Math.Max(scale, Math.Abs(values[itemIndex]));
        }

        if (scale == 0)
            return null;

        for (var itemIndex = 1; itemIndex < segments; itemIndex++)
        {
            var left = values[itemIndex - 1] / scale;
            var middle = values[itemIndex] / scale;
            var right = values[itemIndex + 1] / scale;

            if (Math.Abs(middle) > 0.05 && Math.Abs(middle) > 32 * Math.Max(Math.Abs(left), Math.Abs(right)))
                return Node(itemIndex);
            if (itemIndex + 2 <= segments)
            {
                var jump = Math.Abs(right - middle);
                var nearby = Math.Max(Math.Abs(middle - left), Math.Abs(values[itemIndex + 2] / scale - right));
                if (jump > 0.05 && jump > 32 * nearby)
                    return Node(itemIndex) + (Node(itemIndex + 1) - Node(itemIndex)) / 2;
            }
        }
        return null;
    }

    public static IntegrationResult Calculate(
        Func<double, double> function, double lower, double upper, IntegrationMethod method,
        int? partitions, double tolerance)
    {
        if (partitions is int count)
        {
            var value = Approximate(function, lower, upper, method, count);
            if (count > MaxPartitions / 2)
                return new(method, count, value, null, 0, true, "Проверка на 2n превышает предел разбиений.");

            var finer = Approximate(function, lower, upper, method, 2 * count);
            var comparisonScale = Math.Max(Math.Abs(value), Math.Abs(finer));
            var unstable = Math.Abs(value - finer) > Math.Max(1e-12, 0.01 * comparisonScale);
            var warning = (count == 1, unstable) switch
            {
                (true, true) => "Одно разбиение. Результат меняется при 2n. Увеличьте n.",
                (true, false) => "Одно разбиение может дать грубое приближение.",
                (false, true) => "Результаты при n и 2n заметно различаются. Увеличьте n.",
                _ => null
            };
            return new(method, count, value, EstimateError(value, finer, method), 0, true, warning);
        }

        var stride = method == IntegrationMethod.Simpson ? 2 : 1;
        var order = method switch
        {
            IntegrationMethod.Simpson => 4,
            IntegrationMethod.LeftRectangles or IntegrationMethod.RightRectangles => 1,
            _ => 2
        };


        var endpointDifference = order == 1 ? Evaluate(function, upper) / 2 - Evaluate(function, lower) / 2 : 0;
        if (method == IntegrationMethod.LeftRectangles)
            endpointDifference = -endpointDifference;

        var (referenceValue, referenceUncertainty) = RefineReference(function, lower, upper, tolerance);
        var checks = 0;
        IntegrationResult Check(int n)
        {
            var value = Approximate(function, lower, upper, method, n);
            var bias = endpointDifference * ((upper - lower) / n);
            double ErrorAgainst(int m)
            {
                var fine = Approximate(function, lower, upper, method, m);
                var ratio = (double)n / m;
                var factor = 1 - Math.Pow(ratio, Math.Max(2, order));
                var error = (value - bias) - (fine - bias * ratio);
                var estimate = Math.Abs(error / factor + bias);
                return double.IsFinite(estimate) ? estimate : double.PositiveInfinity;
            }

            var estimate = Math.Max(ErrorAgainst(2 * n), Math.Abs(value - referenceValue) + referenceUncertainty);

            if (estimate <= tolerance)
                estimate = Math.Max(estimate, ErrorAgainst(2 * n + stride));
            if (estimate <= tolerance)
                estimate = Math.Max(estimate, ErrorAgainst(2 * n + 3 * stride));
            checks++;
            return new(method, n, value, estimate, checks, estimate <= tolerance);
        }

        var lastFailure = 0;
        var best = Check(stride);

        while (!best.ReachedTolerance && best.Partitions < 8)
        {
            lastFailure = best.Partitions;
            best = Check(lastFailure + stride);
        }
        while (!best.ReachedTolerance && best.Partitions < MaxPartitions)
        {
            lastFailure = best.Partitions;
            var factor = Math.Clamp(Math.Pow(best.EstimatedError!.Value / tolerance, 1d / order), 1.25, 4);
            var next = (int)Math.Ceiling(lastFailure * factor / stride) * stride;
            best = Check(Math.Min(next, MaxPartitions));
        }

        if (best.ReachedTolerance)
        {
            while (best.Partitions - lastFailure > stride)
            {
                var middle = lastFailure + (best.Partitions - lastFailure) / stride / 2 * stride;
                var trial = Check(middle);
                if (trial.ReachedTolerance)
                    best = trial;
                else
                    lastFailure = middle;
            }
        }

        return best with { Checks = checks };
    }

    private static (double Value, double Uncertainty) RefineReference(
        Func<double, double> function, double lower, double upper, double tolerance)
    {

        var count = 2048;
        var span = upper - lower;
        while (count > 2 && (lower + span / (2 * count) == lower || upper - span / (2 * count) == upper))
            count /= 2;

        var coarse = Approximate(function, lower, upper, IntegrationMethod.Simpson, count);
        var value = coarse;
        var uncertainty = double.PositiveInfinity;
        while (count < MaxPartitions)
        {
            count *= 2;
            var step = span / count;
            if (step / 3 == 0 || lower + step == lower || upper - step == upper)
                break;

            value = Approximate(function, lower, upper, IntegrationMethod.Simpson, count);

            var alternate = Approximate(function, lower, upper, IntegrationMethod.Simpson, count - 2);
            uncertainty = Math.Max(Math.Abs(value - coarse), Math.Abs(value - alternate));
            if (uncertainty <= tolerance / 100)
                break;
            coarse = value;
        }
        return (value, uncertainty);
    }

    private static double EstimateError(double coarse, double fine, IntegrationMethod method)
    {
        var divisor = method switch
        {
            IntegrationMethod.LeftRectangles or IntegrationMethod.RightRectangles => 1,
            IntegrationMethod.Simpson => 15,
            _ => 3
        };
        var difference = fine - coarse;
        return double.IsFinite(difference)
            ? Math.Abs(difference) / divisor
            : Math.Abs(fine / divisor - coarse / divisor);
    }

    private static double Approximate(
        Func<double, double> function, double lower, double upper, IntegrationMethod method, int count)
    {
        var step = (upper - lower) / count;
        if (step == 0 || lower + step == lower || upper - step == upper)
            throw new ArithmeticException("Разбиение слишком мелкое для заданных границ.");
        if (method == IntegrationMethod.MidpointRectangles && (lower + step / 2 == lower || upper - step / 2 == upper))
            throw new ArithmeticException("Середины разбиений слишком близки к границам для численного расчёта.");

        double sum = 0;
        double correction = 0;
        void Add(double term)
        {
            var adjusted = term - correction;
            var next = sum + adjusted;
            if (!double.IsFinite(next))
                throw new ArithmeticException("Переполнение при суммировании. Проверьте функцию и границы.");
            correction = (next - sum) - adjusted;
            sum = next;
        }

        if (method is IntegrationMethod.Trapezoids or IntegrationMethod.Simpson)
        {
            var unit = method == IntegrationMethod.Trapezoids ? step / 2 : step / 3;
            if (unit == 0)
                throw new ArithmeticException("Шаг слишком мал для применения весов метода.");
            Add(Evaluate(function, lower) * unit);
            for (var itemIndex = 1; itemIndex < count; itemIndex++)
            {
                var weight = method == IntegrationMethod.Trapezoids ? 2 : itemIndex % 2 == 0 ? 2 : 4;
                Add(Evaluate(function, lower + itemIndex * step) * (weight * unit));
            }
            Add(Evaluate(function, upper) * unit);
        }
        else
        {
            var offset = method switch
            {
                IntegrationMethod.LeftRectangles => 0d,
                IntegrationMethod.RightRectangles => 1d,
                _ => 0.5
            };
            for (var itemIndex = 0; itemIndex < count; itemIndex++)
            {
                var x = itemIndex + offset == count ? upper : lower + (itemIndex + offset) * step;
                Add(Evaluate(function, x) * step);
            }
        }

        if (!double.IsFinite(sum))
            throw new ArithmeticException("Значение интеграла выходит за допустимый числовой диапазон.");

        return sum;
    }

    public static double Evaluate(Func<double, double> function, double x)
    {
        var value = function(x);
        if (!double.IsFinite(value))
            throw new ArithmeticException($"Функция не определена или выходит за числовой диапазон при x = {x:G10}.");
        return value;
    }
}

