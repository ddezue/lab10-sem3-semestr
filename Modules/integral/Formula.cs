using System.Globalization;
using System.Linq.Expressions;

namespace Integral;

internal sealed class Formula(string source)
{
    public const int MaxLength = 512;
    public const string Help =
        "Введите выражение с x, например x^2 + 2*x - 6 или sin(x).\n" +
        "Операции: +, -, *, /, ^ и круглые скобки. Умножение пишется как 2*x.\n" +
        "Функции: sin, cos, tan, exp, ln, log, sqrt, abs. Углы вводятся в радианах.\n" +
        "Константы: pi и e. Дроби можно писать через точку или запятую: 0.5*x или 0,5*x.";

    private readonly ParameterExpression _x = Expression.Parameter(typeof(double), "x");
    private readonly List<DomainProbe> _domainProbes = [];
    private int _position;

    public static Parsed Parse(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new FormatException("Введите формулу функции.");
        if (source.Length > MaxLength)
            throw new FormatException($"В формуле допускается до {MaxLength} символов.");

        var parser = new Formula(source.ToLowerInvariant().Replace(',', '.'));
        var expression = parser.ReadSum();
        parser.Peek();
        if (parser._position < source.Length)
            throw new FormatException($"Лишний символ в позиции {parser._position + 1}. Проверьте знаки операций.");
        return new(parser.Compile(expression), parser._domainProbes);
    }

    private Func<double, double> Compile(Expression expression) =>
        Expression.Lambda<Func<double, double>>(expression, _x).Compile();

    internal sealed class Parsed(Func<double, double> evaluate, IReadOnlyList<DomainProbe> probes)
    {
        public Func<double, double> Evaluate { get; } = evaluate;

        public bool HasBreak(double left, double right)
        {
            foreach (var probe in probes)
            {
                var a = probe.Evaluate(left);
                var b = probe.Evaluate(right);
                var middle = left + (right - left) / 2;
                var m = probe.Evaluate(middle);
                if (InvalidInterval(probe.Rule, a, m) || InvalidInterval(probe.Rule, m, b))
                    return true;

                if ((probe.Rule is ProbeRule.NonZero or ProbeRule.NonNegative or ProbeRule.Positive)
                    && (a != b || a != m))
                {
                    var scale = Math.Max(Math.Abs(m), Math.Max(Math.Abs(a), Math.Abs(b)));
                    var curvature = (a / scale - m / scale) + (b / scale - m / scale);
                    var position = 0.5 + 0.25 * (a / scale - b / scale) / curvature;
                    if (position > 0 && position < 1
                        && InvalidInterval(probe.Rule, m, probe.Evaluate(left + (right - left) * position)))
                        return true;
                }
            }
            return false;
        }
    }

    private static bool InvalidInterval(ProbeRule rule, double a, double b)
    {
        if (!double.IsFinite(a) || !double.IsFinite(b))
            return true;
        return rule switch
        {
            ProbeRule.Positive => a <= 0 || b <= 0,
            ProbeRule.NonNegative => a < 0 || b < 0,
            ProbeRule.CosineNonZero => AtTangentPole(a) || AtTangentPole(b)
                || Math.Abs(a - b) >= Math.PI || Math.Sign(Math.Cos(a)) != Math.Sign(Math.Cos(b)),
            ProbeRule.SineNonZero => Math.IEEERemainder(a, Math.PI) == 0 || Math.IEEERemainder(b, Math.PI) == 0
                || Math.Abs(a - b) >= Math.PI || Math.Sign(Math.Sin(a)) != Math.Sign(Math.Sin(b)),
            _ => a == 0 || b == 0 || Math.Sign(a) != Math.Sign(b)
        };
    }

    internal enum ProbeRule
    {
        NonZero, NonNegative, Positive, CosineNonZero, SineNonZero
    }

    internal sealed record DomainProbe(Func<double, double> Evaluate, ProbeRule Rule = ProbeRule.NonZero);

    public static bool TryReadNumber(string text, out double value) =>
        double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && double.IsFinite(value);

    private Expression ReadSum()
    {
        var value = ReadProduct();
        while (Peek() is '+' or '-')
        {
            var operation = source[_position++];
            var next = ReadProduct();
            value = operation == '+' ? Expression.Add(value, next) : Expression.Subtract(value, next);
        }
        return value;
    }

    private Expression ReadProduct()
    {
        var value = ReadSigned();
        while (Peek() is '*' or '/')
        {
            var operation = source[_position++];
            var next = ReadSigned();
            if (operation == '/')
                TrackZeros(next);
            value = operation == '*'
                ? Expression.Multiply(value, next)
                : Expression.Call(typeof(Formula), nameof(Divide), Type.EmptyTypes, value, next);
        }
        return value;
    }

    private Expression ReadSigned()
    {
        if (Take('+'))
            return ReadSigned();
        if (Take('-'))
            return Expression.Negate(ReadSigned());

        var value = ReadAtom();
        if (!Take('^'))
            return value;

        var exponent = ReadSigned();
        if (exponent is UnaryExpression { NodeType: ExpressionType.Negate, Operand: ConstantExpression { Value: double magnitude } }
            && magnitude > 0)
            TrackZeros(value);
        return Expression.Call(typeof(Formula), nameof(Power), Type.EmptyTypes, value, exponent);
    }

    private Expression ReadAtom()
    {
        var token = Peek();
        if (Take('('))
        {
            var value = ReadSum();
            if (!Take(')'))
                throw new FormatException("Пропущена закрывающая скобка.");
            return value;
        }

        if (char.IsAsciiDigit(token) || token == '.')
            return Expression.Constant(ReadNumber());

        if (!char.IsLetter(token))
            throw new FormatException($"Ожидалось число, x или выражение в скобках в позиции {_position + 1}.");

        var start = _position;
        while (_position < source.Length && char.IsLetter(source[_position]))
            _position++;
        var name = source[start.._position];
        if (name == "x")
            return _x;
        if (name is "pi" or "e")
            return Expression.Constant(name == "pi" ? Math.PI : Math.E);

        var mathName = name switch
        {
            "sin" => nameof(Math.Sin),
            "cos" => nameof(Math.Cos),
            "tan" => nameof(Math.Tan),
            "exp" => nameof(Math.Exp),
            "ln" => nameof(Math.Log),
            "log" => nameof(Math.Log10),
            "sqrt" => nameof(Math.Sqrt),
            "abs" => nameof(Math.Abs),
            _ => throw new FormatException($"Неизвестное имя «{name}».")
        };
        if (Peek() != '(')
            throw new FormatException($"Запишите аргумент {name} в скобках.");
        var argument = ReadAtom();
        if (name == "tan")
        {
            _domainProbes.Add(new(Compile(argument), ProbeRule.CosineNonZero));
            return Expression.Call(typeof(Formula), nameof(Tangent), Type.EmptyTypes, argument);
        }
        if (name is "ln" or "log")
            _domainProbes.Add(new(Compile(argument), ProbeRule.Positive));
        if (name == "sqrt")
            _domainProbes.Add(new(Compile(argument), ProbeRule.NonNegative));
        return Expression.Call(typeof(Math), mathName, Type.EmptyTypes, argument);
    }

    private void TrackZeros(Expression expression)
    {
        switch (expression)
        {
            case BinaryExpression { NodeType: ExpressionType.Multiply } product:
                TrackZeros(product.Left);
                TrackZeros(product.Right);
                break;
            case MethodCallExpression { Arguments: [var basis, ConstantExpression { Value: double exponent }] } power
                when power.Method.DeclaringType == typeof(Formula) && power.Method.Name == nameof(Power) && exponent > 0:
                TrackZeros(basis);
                break;
            case UnaryExpression { NodeType: ExpressionType.Negate, Operand: var operand }:
                TrackZeros(operand);
                break;
            case MethodCallExpression call when call.Method.DeclaringType == typeof(Math)
                && call.Method.Name is nameof(Math.Abs) or nameof(Math.Sqrt):
                TrackZeros(call.Arguments[0]);
                break;
            case MethodCallExpression call when call.Method.DeclaringType == typeof(Math) && call.Method.Name == nameof(Math.Cos):
                _domainProbes.Add(new(Compile(call.Arguments[0]), ProbeRule.CosineNonZero));
                break;
            case MethodCallExpression call when call.Method.DeclaringType == typeof(Math) && call.Method.Name == nameof(Math.Sin):
                _domainProbes.Add(new(Compile(call.Arguments[0]), ProbeRule.SineNonZero));
                break;
            default:
                _domainProbes.Add(new(Compile(expression)));
                break;
        }
    }

    private double ReadNumber()
    {
        var start = _position;
        SkipDigits();
        if (_position < source.Length && source[_position] == '.')
        {
            _position++;
            SkipDigits();
        }
        if (_position < source.Length && source[_position] == 'e')
        {
            _position++;
            if (_position < source.Length && source[_position] is '+' or '-')
                _position++;
            SkipDigits();
        }

        if (!TryReadNumber(source[start.._position], out var value))
            throw new FormatException($"Некорректное число в позиции {start + 1}.");
        return value;
    }

    private void SkipDigits()
    {
        while (_position < source.Length && char.IsAsciiDigit(source[_position]))
            _position++;
    }

    private char Peek()
    {
        while (_position < source.Length && char.IsWhiteSpace(source[_position]))
            _position++;
        return _position < source.Length ? source[_position] : '\0';
    }

    private bool Take(char token)
    {
        if (Peek() != token)
            return false;
        _position++;
        return true;
    }

    private static double Divide(double numerator, double denominator) =>
        denominator == 0 || !double.IsFinite(denominator) ? double.NaN : numerator / denominator;

    private static double Power(double basis, double exponent) =>
        double.IsFinite(basis) && double.IsFinite(exponent) ? Math.Pow(basis, exponent) : double.NaN;

    private static bool AtTangentPole(double angle) =>
        Math.Abs(Math.IEEERemainder(angle, Math.PI)) == Math.PI / 2;

    private static double Tangent(double angle) =>
        AtTangentPole(angle) ? double.NaN : Math.Tan(angle);
}

