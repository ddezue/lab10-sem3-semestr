using System;
using System.Collections.Generic;

namespace NewtonMethod
{
    public enum OptimizationMode
    {
        Minimum, Maximum, Root
    }

    public class NewtonStep
    {
        public double X;
        public double Y;
        public double Slope = double.NaN;
    }

    public class NewtonResult
    {
        public List<NewtonStep> Steps = new List<NewtonStep>();
        public double Point;
        public double Value;
        public bool Success;
        public string Error = string.Empty;
        public string Warning = string.Empty;
        public OptimizationMode Mode;
    }

    public static class NewtonSolver
    {
        private const int MaxIterations = 100;
        private const int ScanSteps = 50;

        public static NewtonResult Solve(
            Func<double, double> function, double a, double b, double eps, OptimizationMode mode)
        {
            if (function?.Target is FunctionParser parser && function == parser.Evaluate) return Solve(parser, a, b, eps, mode);
            return SolveBySampling(function, a, b, eps, mode);
        }

        internal static NewtonResult Solve(FunctionParser parser, double a, double b, double eps, OptimizationMode mode)
        {
            string? error = ValidateInputs(a, b, eps, mode);
            if (error != null) return new NewtonResult { Mode = mode, Error = error };
            if (a == b) return SolveSinglePoint(parser.Evaluate, a, mode, parser.Slope(a));
            return new GlobalExtremumSearch(parser, a, b, eps, mode).Find();
        }

        private static NewtonResult SolveBySampling(
            Func<double, double>? function, double a, double b, double eps, OptimizationMode mode)
        {
            var result = new NewtonResult { Mode = mode };

            if (function == null) { result.Error = "Функция не задана"; return result; }
            if (ValidateInputs(a, b, eps, mode) is { } error) { result.Error = error; return result; }
            if (a == b) return SolveSinglePoint(function, a, mode, double.NaN);

            var samples = new NewtonStep[ScanSteps + 1];
            for (int itemIndex = 0; itemIndex <= ScanSteps; itemIndex++)
            {
                double x = itemIndex == ScanSteps ? b : a + (b - a) * (itemIndex / (double)ScanSteps);
                if (!TryEvaluate(function, x, out double y))
                {
                    result.Error = "Функция не определена на всём интервале [a; b]";
                    return result;
                }
                samples[itemIndex] = new NewtonStep { X = x, Y = y };
            }

            result.Steps.Add(IsBetter(samples[^1].Y, samples[0].Y, mode) ? samples[^1] : samples[0]);

            for (int itemIndex = 1; itemIndex < ScanSteps; itemIndex++)
            {
                var steps = FindLocalExtremum(function, samples[itemIndex], a, b, eps);
                if (steps != null && IsBetter(steps[^1].Y, result.Steps[^1].Y, mode))
                    result.Steps = steps;
            }

            for (int itemIndex = 0; itemIndex <= ScanSteps; itemIndex++)
            {
                var left = samples[Math.Max(0, itemIndex - 1)];
                var middle = samples[itemIndex];
                var right = samples[Math.Min(ScanSteps, itemIndex + 1)];
                if (IsBetter(left.Y, middle.Y, mode) || IsBetter(right.Y, middle.Y, mode) ||
                    (left.Y == middle.Y && right.Y == middle.Y))
                    continue;

                var best = RefineExtremum(function, left.X, right.X, middle, eps, mode);
                var current = result.Steps[^1];
                if (IsBetter(best.Y, current.Y, mode) &&
                    (result.Steps.Count == 1 || Math.Abs(best.X - current.X) > eps))
                    result.Steps = new List<NewtonStep> { best };
            }

            result.Point = result.Steps[^1].X;
            result.Value = result.Steps[^1].Y;
            if (result.Point == a || result.Point == b)
            {
                string kind = mode == OptimizationMode.Minimum ? "минимум" : "максимум";
                result.Warning = $"Глобальный {kind} находится на границе интервала [a; b].";
            }

            result.Success = true;
            return result;
        }

        private static string? ValidateInputs(double a, double b, double eps, OptimizationMode mode)
        {
            if (!double.IsFinite(a) || !double.IsFinite(b) || a > b)
                return "Требуется конечный отрезок с a ≤ b";
            if (!double.IsFinite(b - a)) return "Длина отрезка превышает доступный числовой диапазон.";
            if (!double.IsFinite(eps) || eps <= 0) return "Точность e должна быть конечной и > 0";
            if (mode != OptimizationMode.Minimum && mode != OptimizationMode.Maximum) return "Выберите минимум или максимум";
            return null;
        }

        private static NewtonResult SolveSinglePoint(Func<double, double> function, double x, OptimizationMode mode, double slope)
        {
            var result = new NewtonResult { Mode = mode };
            if (TryEvaluate(function, x, out double y))
            {
                result.Point = x;
                result.Value = y;
                result.Steps.Add(new NewtonStep { X = x, Y = y, Slope = slope });
                result.Success = true;
                result.Warning = "На отрезке задана одна точка. Её значение является минимумом и максимумом.";
            }
            else result.Error = "В единственной точке отрезка значение функции не определено или не представимо.";
            return result;
        }

        private static List<NewtonStep>? FindLocalExtremum(
            Func<double, double> function, NewtonStep start, double a, double b, double eps)
        {
            var steps = new List<NewtonStep> { start };
            var current = start;
            for (int itemIndex = 0; itemIndex < MaxIterations; itemIndex++)
            {
                double x = current.X;
                double h = Math.Min(1e-4 * Math.Max(1, Math.Abs(x)), Math.Min(x - a, b - x));
                double leftX = Math.Max(a, x - h);
                double rightX = Math.Min(b, x + h);
                if (leftX >= x || rightX <= x ||
                    !TryEvaluate(function, leftX, out double left) || !TryEvaluate(function, rightX, out double right))
                    return null;

                double scale = Math.Max(Math.Abs(current.Y), Math.Max(Math.Abs(left), Math.Abs(right)));
                double leftChange = ScaledDifference(left, current.Y, scale);
                double rightChange = ScaledDifference(right, current.Y, scale);
                double curvature = leftChange + rightChange;
                if (curvature == 0 || !double.IsFinite(curvature)) return null;

                double nextX = x - h * (rightChange - leftChange) / (2 * curvature);
                if (!double.IsFinite(nextX) || nextX <= a || nextX >= b ||
                    !TryEvaluate(function, nextX, out double nextY))
                    return null;

                if (nextX != x)
                {
                    current = new NewtonStep { X = nextX, Y = nextY };
                    steps.Add(current);
                }

                if (Math.Abs(nextX - x) <= eps) return steps;
            }

            return null;
        }

        private static double ScaledDifference(double value, double center, double scale)
        {
            double difference = value - center;
            return double.IsFinite(difference) ? difference / scale : value / scale - center / scale;
        }

        private static NewtonStep RefineExtremum(
            Func<double, double> function, double a, double b, NewtonStep best, double eps, OptimizationMode mode)
        {
            for (int itemIndex = 0; itemIndex < MaxIterations && b - a > eps; itemIndex++)
            {
                double third = (b - a) / 3;
                double left = a + third;
                double right = b - third;
                if (left <= a || right >= b || left >= right ||
                    !TryEvaluate(function, left, out double leftValue) || !TryEvaluate(function, right, out double rightValue))
                    break;

                if (IsBetter(leftValue, best.Y, mode)) best = new NewtonStep { X = left, Y = leftValue };
                if (IsBetter(rightValue, best.Y, mode)) best = new NewtonStep { X = right, Y = rightValue };

                if (IsBetter(leftValue, rightValue, mode)) b = right;
                else if (IsBetter(rightValue, leftValue, mode)) a = left;
                else { a = left; b = right; }
            }

            return best;
        }

        private static bool IsBetter(double candidate, double current, OptimizationMode mode) =>
            mode == OptimizationMode.Minimum ? candidate < current : candidate > current;

        internal static bool TryEvaluate(Func<double, double> function, double x, out double y)
        {
            try
            {
                y = function(x);
                return double.IsFinite(y);
            }
            catch
            {
                y = double.NaN;
                return false;
            }
        }
    }
}

