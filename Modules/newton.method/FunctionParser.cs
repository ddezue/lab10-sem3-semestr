using System.Globalization;

namespace NewtonMethod
{
  public class FunctionParser
  {
    private abstract record Node
    {
      public int Depth
      {
        get;
      }

      protected Node(int depth = 1)
      {
        if (depth > MaxDepth)
        {
          throw new FormatException("Формула слишком сложная");
        }

        Depth = depth;
      }

      public abstract double Eval(double argument);
      protected abstract ValueRange? GetRange(ValueRange argument, bool partial);
      public abstract ValueRange? Slope(ValueRange argument);
      public virtual (double Offset, double Slope)? Affine => null;
      public virtual void AddDomainPoints(ValueRange argument, SortedSet<double> points)
      {
      }

      public virtual double Limit(double argument, int direction) => Eval(argument);
      public virtual double? ClosedBoundaryValue(ValueRange argument) => null;

      public ValueRange? Range(ValueRange argument, bool partial = false)
      {
        var range = GetRange(argument, partial);
        if (range is not { } values)
        {
          return null;
        }

        if (!partial)
        {
          return values.IsFinite ? values : null;
        }

        return double.IsNaN(values.Min) || double.IsNaN(values.Max) ? ValueRange.Entire : values;
      }

      public virtual void AddZeros(ValueRange argument, SortedSet<double> points)
      {
        if (Affine is { } line && line.Slope != 0)
        {
          AddPoint(-line.Offset / line.Slope, argument, points);
        }
      }

      public virtual int ApproachSign(double argument, int direction)
      {
        double value = Limit(argument, direction);
        if (value != 0 && !double.IsNaN(value))
        {
          return Math.Sign(value);
        }

        return Slope(new ValueRange(argument, argument)) is { IsFinite: true } slope ? Math.Sign(slope.Min) * direction : 0;
      }
    }

    private sealed record ConstNode : Node
    {
      private readonly double _value;
      public ConstNode(double value)
      {
        _value = value;
      }

      public override double Eval(double argument)
      {
        return _value;
      }

      protected override ValueRange? GetRange(ValueRange argument, bool partial) => new ValueRange(_value, _value);
      public override ValueRange? Slope(ValueRange argument) => new ValueRange(0, 0);
      public override (double, double)? Affine => (_value, 0);
    }

    private sealed record VarNode : Node
    {
      public override double Eval(double argument)
      {
        return argument;
      }

      protected override ValueRange? GetRange(ValueRange argument, bool partial) => argument;
      public override ValueRange? Slope(ValueRange argument) => new ValueRange(1, 1);
      public override (double, double)? Affine => (0, 1);
    }

    private sealed record UnaryNode : Node
    {
      private readonly Node _operand;

      public UnaryNode(Node operand) : base(operand.Depth + 1)
      {
        _operand = operand;
      }

      public override double Eval(double argument) => -_operand.Eval(argument);

      protected override ValueRange? GetRange(ValueRange argument, bool partial)
      {
        return _operand.Range(argument, partial) is { } range ? -range : null;
      }

      public override ValueRange? Slope(ValueRange argument) => _operand.Slope(argument) is { } slope ? -slope : null;
      public override (double, double)? Affine => _operand.Affine is { } line ? (-line.Offset, -line.Slope) : null;
      public override void AddDomainPoints(ValueRange argument, SortedSet<double> points) => _operand.AddDomainPoints(argument, points);
      public override void AddZeros(ValueRange argument, SortedSet<double> points) => _operand.AddZeros(argument, points);
      public override double Limit(double argument, int direction) => -_operand.Limit(argument, direction);
      public override int ApproachSign(double argument, int direction) => -_operand.ApproachSign(argument, direction);
      public override double? ClosedBoundaryValue(ValueRange argument) => -_operand.ClosedBoundaryValue(argument);
    }

    private sealed record BinaryNode : Node
    {
      private readonly char _operator;
      private readonly Node _leftNode;
      private readonly Node _rightNode;
      private readonly bool _sameOperand;
      private readonly bool _unitCircle;

      public BinaryNode(char op, Node leftNode, Node rightNode)
          : base(Math.Max(leftNode.Depth, rightNode.Depth) + 1)
      {
        _operator = op;
        _leftNode = leftNode;
        _rightNode = rightNode;
        _sameOperand = (op == '*' || op == '-' || op == '/' || op == '^') && leftNode.Equals(rightNode);
        _unitCircle = op == '+' && SquareOfFunction(leftNode) is { } leftFunction &&
                      SquareOfFunction(rightNode) is { } rightFunction && leftFunction.IsComplementOf(rightFunction);
      }

      private static FuncNode? SquareOfFunction(Node node) => node switch
      {
        BinaryNode { _operator: '^', _leftNode: FuncNode function, _rightNode.Affine: { Offset: 2, Slope: 0 } } => function,
        BinaryNode { _operator: '*', _sameOperand: true, _leftNode: FuncNode function } => function,
        _ => null
      };

      public override double Eval(double argument)
      {
        double leftValue = _leftNode.Eval(argument);
        double rightValue = _rightNode.Eval(argument);
        EnsureFinite(leftValue);
        EnsureFinite(rightValue);
        if (_unitCircle)
        {
          return 1;
        }

        switch (_operator)
        {
          case '+':
            return leftValue + rightValue;
          case '-':
            return leftValue - rightValue;
          case '*':
            return leftValue * rightValue;
          case '/':
            if (rightValue == 0.0)
            {
              throw new DivideByZeroException("Деление на ноль");
            }

            return leftValue / rightValue;
          case '^':
            return Math.Pow(leftValue, rightValue);
          default:
            throw new InvalidOperationException("Неизвестный оператор " + _operator);
        }
      }

      protected override ValueRange? GetRange(ValueRange argument, bool partial)
      {
        if (_leftNode.Range(argument, partial) is not { } left || _rightNode.Range(argument, partial) is not { } right)
        {
          return null;
        }

        if (_unitCircle)
        {
          return new ValueRange(1, 1);
        }

        return _operator switch
        {
          '+' => left + right,
          '-' => _sameOperand ? new ValueRange(0, 0) : left - right,
          '*' => _sameOperand ? left.Power(new ValueRange(2, 2)) : left * right,
          '/' => Divide(argument, left, right, partial),
          '^' => _sameOperand && left.Min >= 0 ? SelfPower(left) : left.Power(right, partial),
          _ => throw new InvalidOperationException("Неизвестный оператор " + _operator)
        };
      }

      private ValueRange? Divide(ValueRange argument, ValueRange left, ValueRange right, bool partial)
      {
        if (right.Min == 0 && right.Max == 0 || !partial && right.ContainsZero)
        {
          return null;
        }

        if (_sameOperand)
        {
          return new ValueRange(1, 1);
        }

        if (_leftNode is BinaryNode { _operator: '*' } product)
        {
          if (product._leftNode.Equals(_rightNode))
          {
            return product._rightNode.Range(argument, partial);
          }

          if (product._rightNode.Equals(_rightNode))
          {
            return product._leftNode.Range(argument, partial);
          }
        }

        if (!partial)
        {
          return left.Apply(right, (leftEndpoint, rightEndpoint) => leftEndpoint / rightEndpoint);
        }

        var quotient = left.Divide(right);
        if (quotient is not { } range || LinearDenominatorBound(argument) is not { } tighter)
        {
          return quotient;
        }

        double min = Math.Max(range.Min, tighter.Min);
        double max = Math.Min(range.Max, tighter.Max);
        return min <= max ? new ValueRange(min, max) : range;
      }

      private ValueRange? LinearDenominatorBound(ValueRange argument)
      {
        if (_rightNode.Affine is not { } line || line.Slope == 0 || !double.IsFinite(line.Slope))
        {
          return null;
        }

        double root = -line.Offset / line.Slope;
        if (!double.IsFinite(root) || Math.FusedMultiplyAdd(line.Slope, root, line.Offset) != 0 ||
            !NewtonSolver.TryEvaluate(_leftNode.Eval, root, out double atRoot) || atRoot != 0)
        {
          return null;
        }

        var span = new ValueRange(Math.Min(argument.Min, root), Math.Max(argument.Max, root));
        return _leftNode.Range(span).HasValue && _leftNode.Slope(span) is { IsFinite: true } slope
            ? slope.Divide(new ValueRange(line.Slope, line.Slope)) : null;
      }

      private static ValueRange SelfPower(ValueRange arg)
      {
        var edges = arg.Apply(value => Math.Pow(value, value));
        double stationary = 1 / Math.E;
        return arg.Min <= stationary && arg.Max >= stationary
            ? new ValueRange(Math.Pow(stationary, stationary), edges.Max) : edges;
      }

      public override ValueRange? Slope(ValueRange argument)
      {
        if (_unitCircle)
        {
          return Range(argument).HasValue ? new ValueRange(0, 0) : null;
        }

        if (_leftNode.Range(argument) is not { } left || _rightNode.Range(argument) is not { } right ||
                    _leftNode.Slope(argument) is not { } dl || _rightNode.Slope(argument) is not { } dr)
        {
          return null;
        }

        return _operator switch
        {
          '+' => dl + dr,
          '-' => _sameOperand ? new ValueRange(0, 0) : dl - dr,
          '*' => dl * right + left * dr,
          '/' => _sameOperand && !right.ContainsZero ? new ValueRange(0, 0) :
                    ((dl - (left.Divide(right) ?? ValueRange.Entire) * dr).Divide(right)),
          '^' => PowerSlope(left, right, dl, dr),
          _ => null
        };
      }

      private static ValueRange? PowerSlope(ValueRange left, ValueRange right, ValueRange dl, ValueRange dr)
      {
        if (right.Min == right.Max && dr.Min == 0 && dr.Max == 0)
        {
          if (right.Min == 0)
          {
            return new ValueRange(0, 0);
          }

          if (right.Min == 1)
          {
            return dl;
          }

          return left.Power(new ValueRange(right.Min - 1, right.Min - 1)) is { } power ? right * power * dl : null;
        }

        if (left.Min <= 0 || left.Power(right) is not { } value || dl.Divide(left) is not { } ratio)
        {
          return null;
        }

        return value * (dr * left.Apply(Math.Log) + right * ratio);
      }

      public override (double, double)? Affine
      {
        get
        {
          if (_leftNode.Affine is not { } leftBound || _rightNode.Affine is not { } rightBound)
          {
            return null;
          }

          return _operator switch
          {
            '+' => (leftBound.Offset + rightBound.Offset, leftBound.Slope + rightBound.Slope),
            '-' => (leftBound.Offset - rightBound.Offset, leftBound.Slope - rightBound.Slope),
            '*' when leftBound.Slope == 0 || rightBound.Slope == 0 => (leftBound.Offset * rightBound.Offset, leftBound.Offset * rightBound.Slope + rightBound.Offset * leftBound.Slope),
            '/' when rightBound.Slope == 0 && rightBound.Offset != 0 => (leftBound.Offset / rightBound.Offset, leftBound.Slope / rightBound.Offset),
            _ => null
          };
        }
      }

      public override void AddDomainPoints(ValueRange argument, SortedSet<double> points)
      {
        _leftNode.AddDomainPoints(argument, points);
        _rightNode.AddDomainPoints(argument, points);
        if (_operator == '/')
        {
          _rightNode.AddZeros(argument, points);
        }

        if (_operator == '^')
        {
          _leftNode.AddZeros(argument, points);
          if (_leftNode.Range(argument, true) is { Min: < 0 } && _rightNode.Affine is { } line &&
              line.Slope != 0 && _rightNode.Range(argument) is { } exponent)
          {
            double first = Math.Ceiling(exponent.Min);
            double last = Math.Floor(exponent.Max);
            for (int itemIndex = 0; itemIndex <= 64 && itemIndex <= last - first; ++itemIndex)
            {
              AddPoint((first + itemIndex - line.Offset) / line.Slope, argument, points);
            }

            if (last - first > 64)
            {
              AddPoint((last - line.Offset) / line.Slope, argument, points);
            }
          }
        }
      }

      public override void AddZeros(ValueRange argument, SortedSet<double> points)
      {
        base.AddZeros(argument, points);
        if (_operator is '*' or '/' or '^')
        {
          _leftNode.AddZeros(argument, points);
        }

        if (_operator == '*')
        {
          _rightNode.AddZeros(argument, points);
        }
      }

      public override double Limit(double argument, int direction)
      {
        double left = _leftNode.Limit(argument, direction);
        double right = _rightNode.Limit(argument, direction);
        if (_unitCircle && double.IsFinite(left) && double.IsFinite(right))
        {
          return 1;
        }

        return _operator switch
        {
          '+' => left + right,
          '-' => left - right,
          '*' => left * right,
          '/' => DivisionLimit(argument, direction, left, right),
          '^' => PowerLimit(argument, direction, left, right),
          _ => double.NaN
        };
      }

      private double DivisionLimit(double argument, int direction, double left, double right)
      {
        if (right != 0)
        {
          return left / right;
        }

        int sign = _rightNode.ApproachSign(argument, direction);
        if (sign == 0 || double.IsNaN(left))
        {
          return double.NaN;
        }

        if (left != 0)
        {
          return Math.CopySign(double.PositiveInfinity, left * sign);
        }

        if (_sameOperand)
        {
          return 1;
        }

        var point = new ValueRange(argument, argument);
        if (_leftNode.Slope(point) is { IsFinite: true } dl && _rightNode.Slope(point) is { IsFinite: true } dr && dr.Min != 0)
        {
          return dl.Min / dr.Min;
        }

        return double.NaN;
      }

      private double PowerLimit(double argument, int direction, double left, double right)
      {
        if (left != 0 || right > 0)
        {
          return Math.Pow(left, right);
        }

        if (right == 0)
        {
          return _sameOperand && _leftNode.ApproachSign(argument, direction) > 0 ? 1 : double.NaN;
        }

        if (_rightNode.Affine is not { Slope: 0 } || !(right < 0))
        {
          return double.NaN;
        }

        int sign = _leftNode.ApproachSign(argument, direction);
        if (sign > 0)
        {
          return double.PositiveInfinity;
        }

        return sign < 0 && Math.Truncate(right) == right
                    ? (right % 2 == 0 ? double.PositiveInfinity : double.NegativeInfinity) : double.NaN;
      }

      public override int ApproachSign(double argument, int direction)
      {
        if (_operator == '*')
        {
          return _leftNode.ApproachSign(argument, direction) * _rightNode.ApproachSign(argument, direction);
        }

        if (_operator == '^' && _rightNode.Affine is { Slope: 0 } power && power.Offset > 0)
        {
          int sign = _leftNode.ApproachSign(argument, direction);
          if (sign < 0 && Math.Truncate(power.Offset) != power.Offset)
          {
            return 0;
          }

          return power.Offset % 2 == 0 ? Math.Abs(sign) : sign;
        }

        return base.ApproachSign(argument, direction);
      }
    }

    private sealed record FuncNode : Node
    {
      private readonly string _functionName;
      private readonly Node _argument;

      public FuncNode(string functionName, Node argument) : base(argument.Depth + 1)
      {
        _functionName = functionName;
        _argument = argument;
      }

      public bool IsComplementOf(FuncNode other) => _argument.Equals(other._argument) &&
          ((_functionName == "sin" && other._functionName == "cos") || (_functionName == "cos" && other._functionName == "sin"));

      public override double? ClosedBoundaryValue(ValueRange argument)
      {
        if (_functionName == "sqrt" && _argument.Range(argument).HasValue &&
            NewtonSolver.TryEvaluate(_argument.Eval, argument.Min, out double left) &&
            NewtonSolver.TryEvaluate(_argument.Eval, argument.Max, out double right) && Math.Sign(left) != Math.Sign(right))
        {
          return 0;
        }

        return null;
      }

      public override double Eval(double argument)
      {
        double value = _argument.Eval(argument);
        EnsureFinite(value);

        switch (_functionName)
        {
          case "sin":
            return Sin(value);
          case "cos":
            return Cos(value);
          case "tan":
            if (Cos(value) == 0)
            {
              throw new ArithmeticException("Тангенс не определён в этой точке");
            }

            return Math.Tan(value);
          case "exp":
            double exponential = Math.Exp(value);
            if (exponential == 0)
            {
              throw new ArithmeticException("Значение exp меньше доступного числового диапазона");
            }

            return exponential;
          case "ln":
            if (value <= 0)
            {
              throw new ArgumentException("ln от неположительного числа");
            }

            return Math.Log(value);
          case "log":
            if (value <= 0)
            {
              throw new ArgumentException("log от неположительного числа");
            }

            return Math.Log10(value);
          case "sqrt":
            if (value < 0)
            {
              throw new ArgumentException("sqrt от отрицательного числа");
            }

            return Math.Sqrt(value);
          case "abs":
            return Math.Abs(value);
          default:
            throw new FormatException("Неизвестная функция " + _functionName);
        }
      }

      protected override ValueRange? GetRange(ValueRange argument, bool partial)
      {
        if (_argument.Range(argument, partial) is not { } arg)
        {
          return null;
        }

        return _functionName switch
        {
          "sin" => arg.Periodic(Math.PI / 2, Sin),
          "cos" => arg.Periodic(0, Cos),
          "tan" => TanRange(arg, partial),
          "exp" => arg.Apply(Math.Exp),
          "ln" => LogRange(arg, Math.Log, partial),
          "log" => LogRange(arg, Math.Log10, partial),
          "sqrt" => (partial ? arg.Max >= 0 : arg.Min >= 0) ?
                      new ValueRange(Math.Sqrt(Math.Max(0, arg.Min)), Math.Sqrt(arg.Max)) : null,
          "abs" => arg.ContainsZero ? new ValueRange(0, Math.Max(-arg.Min, arg.Max)) : arg.Apply(Math.Abs),
          _ => throw new InvalidOperationException("Неизвестная функция " + _functionName)
        };
      }

      private static ValueRange? LogRange(ValueRange arg, Func<double, double> log, bool partial)
      {
        if (arg.Min > 0)
        {
          return arg.Apply(log);
        }

        return partial && arg.Max > 0 ? new ValueRange(double.NegativeInfinity, log(arg.Max)) : null;
      }

      private static ValueRange? TanRange(ValueRange arg, bool partial)
      {
        bool lowPole = double.IsFinite(arg.Min) && Cos(arg.Min) == 0;
        bool highPole = double.IsFinite(arg.Max) && Cos(arg.Max) == 0;
        if (arg.Min == arg.Max)
        {
          return lowPole ? null : arg.Apply(Math.Tan);
        }

        if (!arg.IsFinite || arg.Max - arg.Min >= Math.PI ||
                    new ValueRange(Math.BitIncrement(arg.Min), Math.BitDecrement(arg.Max)).ContainsPhase(Math.PI / 2, Math.PI))
        {
          return partial ? ValueRange.Entire : null;
        }

        if (!lowPole && !highPole)
        {
          return arg.Apply(Math.Tan);
        }

        return partial ? new ValueRange(lowPole ? double.NegativeInfinity : Math.Tan(arg.Min),
                                                highPole ? double.PositiveInfinity : Math.Tan(arg.Max)) : null;
      }

      public override ValueRange? Slope(ValueRange argument)
      {
        if (_argument.Range(argument) is not { } arg || _argument.Slope(argument) is not { } slope)
        {
          return null;
        }

        ValueRange? factor = _functionName switch
        {
          "sin" => arg.Periodic(0, Cos),
          "cos" => -arg.Periodic(Math.PI / 2, Sin),
          "tan" when TanRange(arg, false) is { } tangent => new ValueRange(1, 1) +
                     (tangent.Power(new ValueRange(2, 2)) ?? ValueRange.Entire),
          "exp" => arg.Apply(Math.Exp),
          "ln" when arg.Min > 0 => new ValueRange(1, 1).Divide(arg),
          "log" when arg.Min > 0 => new ValueRange(1, 1).Divide(arg * new ValueRange(Math.Log(10), Math.Log(10))),
          "sqrt" when arg.Min > 0 => new ValueRange(0.5, 0.5).Divide(arg.Apply(Math.Sqrt)),
          "abs" when !arg.ContainsZero => arg.Min > 0 ? new ValueRange(1, 1) : new ValueRange(-1, -1),
          _ => null
        };
        return factor is { } multiplier ? slope * multiplier : null;
      }

      public override void AddDomainPoints(ValueRange argument, SortedSet<double> points)
      {
        _argument.AddDomainPoints(argument, points);
        if (_functionName == "tan")
        {
          AddPhases(Math.PI / 2, argument, points);
        }

        if (_functionName is "ln" or "log" or "sqrt" or "abs")
        {
          _argument.AddZeros(argument, points);
        }
      }

      public override void AddZeros(ValueRange argument, SortedSet<double> points)
      {
        switch (_functionName)
        {
          case "sin":
          case "tan":
            AddPhases(0, argument, points);
            break;
          case "cos":
            AddPhases(Math.PI / 2, argument, points);
            break;
          case "sqrt":
          case "abs":
            _argument.AddZeros(argument, points);
            break;
          case "ln":
          case "log":
            if (_argument.Affine is { } line && line.Slope != 0)
            {
              AddPoint((1 - line.Offset) / line.Slope, argument, points);
            }

            break;
        }
      }

      private void AddPhases(double phase, ValueRange argument, SortedSet<double> points)
      {
        if (_argument.Affine is not { } line || line.Slope == 0 || _argument.Range(argument) is not { } arg)
        {
          return;
        }

        double first = Math.Ceiling((arg.Min - phase) / Math.PI);
        double last = Math.Floor((arg.Max - phase) / Math.PI);
        if (Math.Abs(first) > 1e15 || Math.Abs(last) > 1e15)
        {
          return;
        }

        for (int itemIndex = 0; itemIndex < 64 && first + itemIndex <= last; ++itemIndex)
        {
          AddPoint((phase + (first + itemIndex) * Math.PI - line.Offset) / line.Slope, argument, points);
        }

        if (last >= first + 64)
        {
          AddPoint((phase + last * Math.PI - line.Offset) / line.Slope, argument, points);
        }
      }

      public override double Limit(double argument, int direction)
      {
        double value = _argument.Limit(argument, direction);
        return _functionName switch
        {
          "sin" => double.IsFinite(value) ? Sin(value) : double.NaN,
          "cos" => double.IsFinite(value) ? Cos(value) : double.NaN,
          "tan" when double.IsFinite(value) && Cos(value) != 0 => Math.Tan(value),
          "tan" when double.IsFinite(value) && _argument.Slope(new ValueRange(argument, argument)) is { IsFinite: true } slope && slope.Min != 0 =>
                      Math.CopySign(double.PositiveInfinity, -slope.Min * direction),
          "exp" => Math.Exp(value),
          "ln" or "log" when value == 0 && _argument.ApproachSign(argument, direction) > 0 => double.NegativeInfinity,
          "ln" when value > 0 => Math.Log(value),
          "log" when value > 0 => Math.Log10(value),
          "sqrt" when value > 0 || value == 0 && _argument.ApproachSign(argument, direction) > 0 => Math.Sqrt(value),
          "abs" => Math.Abs(value),
          _ => double.NaN
        };
      }

      public override int ApproachSign(double argument, int direction)
      {
        if (_functionName == "abs")
        {
          return Math.Abs(_argument.ApproachSign(argument, direction));
        }

        return base.ApproachSign(argument, direction);
      }

      private static double Sin(double value)
      {
        double sine = Math.Sin(value);
        return Math.Abs(sine) < 1e-14 && ValueRange.IsAtPhase(value, 0, Math.PI) ? 0 : sine;
      }

      private static double Cos(double value)
      {
        double cosine = Math.Cos(value);
        return Math.Abs(cosine) < 1e-14 && ValueRange.IsAtPhase(value, Math.PI / 2, Math.PI) ? 0 : cosine;
      }
    }

    private const int MaxDepth = 256;
    private readonly Node _rootNode;
    private readonly string _expression;
    private int _position;
    private int _parseDepth;

    public FunctionParser(string expression)
    {
      if (string.IsNullOrWhiteSpace(expression))
      {
        throw new ArgumentException("Формула пустая");
      }

      _expression = expression.Replace(',', '.').ToLowerInvariant();

      _position = 0;
      _rootNode = ParseExpression();
      SkipWhitespace();

      if (_position < _expression.Length)
      {
        throw new FormatException(
                    "Неожиданный символ '" + _expression[_position] +
                    "' в позиции " + _position);
      }
    }

    public double Evaluate(double argument)
    {
      EnsureFinite(argument);
      double value = _rootNode.Eval(argument);
      EnsureFinite(value);
      return value;
    }

    private static void EnsureFinite(double value)
    {
      if (!double.IsFinite(value))
      {
        throw new ArithmeticException("Результат вычисления не является конечным числом");
      }
    }

    internal ValueRange? SearchRange(double leftEndpoint, double rightEndpoint) => _rootNode.Range(new ValueRange(leftEndpoint, rightEndpoint), true);

    internal ValueRange? SlopeRange(double leftEndpoint, double rightEndpoint)
    {
      var argument = new ValueRange(leftEndpoint, rightEndpoint);
      return _rootNode.Range(argument).HasValue && _rootNode.Slope(argument) is { IsFinite: true } slope ? slope : null;
    }

    internal double Slope(double argument) => SlopeRange(argument, argument)?.Min ?? double.NaN;

    internal double Limit(double argument, int direction) => _rootNode.Limit(argument, direction);
    internal double? ClosedBoundaryValue(double leftEndpoint, double rightEndpoint) => _rootNode.ClosedBoundaryValue(new ValueRange(leftEndpoint, rightEndpoint));

    internal SortedSet<double> DomainPoints(double leftEndpoint, double rightEndpoint)
    {
      var points = new SortedSet<double> { leftEndpoint, rightEndpoint };
      var range = new ValueRange(leftEndpoint, rightEndpoint);
      AddPoint(0, range, points);
      _rootNode.AddDomainPoints(range, points);
      return points;
    }

    private static void AddPoint(double point, ValueRange argument, SortedSet<double> points)
    {
      if (double.IsFinite(point) && point >= argument.Min && point <= argument.Max)
      {
        points.Add(point);
      }
    }

    internal bool IsContinuousBetween(double leftEndpoint, double rightEndpoint)
    {
      return IsContinuousBetween(leftEndpoint, rightEndpoint, 8);
    }

    private bool IsContinuousBetween(double leftEndpoint, double rightEndpoint, int subdivisions)
    {
      if (_rootNode.Range(new ValueRange(leftEndpoint, rightEndpoint)).HasValue)
      {
        return true;
      }

      double midpoint = leftEndpoint + (rightEndpoint - leftEndpoint) * 0.5;
      return subdivisions > 0 && midpoint > leftEndpoint && midpoint < rightEndpoint &&
             IsContinuousBetween(leftEndpoint, midpoint, subdivisions - 1) &&
             IsContinuousBetween(midpoint, rightEndpoint, subdivisions - 1);
    }

    private void SkipWhitespace()
    {
      while (_position < _expression.Length && char.IsWhiteSpace(_expression[_position]))
      {
        ++_position;
      }
    }

    private Node ParseExpression()
    {
      Node leftNode = ParseTerm();
      SkipWhitespace();

      while (_position < _expression.Length)
      {
        char currentChar = _expression[_position];
        if (currentChar == '+')
        {
          ++_position;
          leftNode = new BinaryNode('+', leftNode, ParseTerm());
        }
        else if (currentChar == '-')
        {
          ++_position;
          leftNode = new BinaryNode('-', leftNode, ParseTerm());
        }
        else
        {
          break;
        }

        SkipWhitespace();
      }

      return leftNode;
    }

    private Node ParseTerm()
    {
      Node leftNode = ParseUnary();
      SkipWhitespace();

      while (_position < _expression.Length)
      {
        char currentChar = _expression[_position];
        if (currentChar == '*')
        {
          ++_position;
          leftNode = new BinaryNode('*', leftNode, ParseUnary());
        }
        else if (currentChar == '/')
        {
          ++_position;
          leftNode = new BinaryNode('/', leftNode, ParseUnary());
        }
        else
        {
          break;
        }

        SkipWhitespace();
      }

      return leftNode;
    }

    private Node ParseUnary()
    {
      if (++_parseDepth > MaxDepth)
      {
        throw new FormatException("Формула слишком сложная");
      }

      SkipWhitespace();
      Node node;
      if (_position < _expression.Length && (_expression[_position] == '+' || _expression[_position] == '-'))
      {
        char sign = _expression[_position];
        ++_position;
        var operand = ParseUnary();
        node = sign == '-' ? new UnaryNode(operand) : operand;
      }
      else
      {
        node = ParsePower();
      }

      --_parseDepth;
      return node;
    }

    private Node ParsePower()
    {
      Node baseNode = ParsePrimary();
      SkipWhitespace();

      if (_position < _expression.Length && _expression[_position] == '^')
      {
        ++_position;
        Node exponentNode = ParseUnary();
        return new BinaryNode('^', baseNode, exponentNode);
      }

      return baseNode;
    }

    private Node ParsePrimary()
    {
      if (_position >= _expression.Length)
      {
        throw new FormatException("Неожиданный конец выражения");
      }

      char currentChar = _expression[_position];

      if (currentChar == '(')
      {
        ++_position;
        Node insideNode = ParseExpression();

        if (_position >= _expression.Length || _expression[_position] != ')')
        {
          throw new FormatException("Не закрыта скобка");
        }

        ++_position;
        return insideNode;
      }

      if (char.IsDigit(currentChar) || currentChar == '.')
      {
        return new ConstNode(ParseNumber());
      }

      if (char.IsLetter(currentChar))
      {
        return ParseIdentifier();
      }

      throw new FormatException("Недопустимый символ '" + currentChar + "'");
    }

    private double ParseNumber()
    {
      int numberStart = _position;
      bool hasDigit = false;

      while (_position < _expression.Length && char.IsDigit(_expression[_position]))
      {
        hasDigit = true;
        ++_position;
      }

      if (_position < _expression.Length && _expression[_position] == '.')
      {
        ++_position;
        while (_position < _expression.Length && char.IsDigit(_expression[_position]))
        {
          hasDigit = true;
          ++_position;
        }
      }

      if (!hasDigit)
      {
        throw new FormatException("Некорректное число");
      }

      if (_position < _expression.Length && _expression[_position] == 'e')
      {
        int exponentPosition = _position;
        ++_position;
        if (_position < _expression.Length &&
            (_expression[_position] == '+' || _expression[_position] == '-'))
        {
          ++_position;
        }

        int exponentDigits = _position;
        while (_position < _expression.Length && char.IsDigit(_expression[_position]))
        {
          ++_position;
        }

        if (exponentDigits == _position)
        {
          _position = exponentPosition;
        }
      }

      string numberText = _expression.Substring(numberStart, _position - numberStart);
      double parsedValue;

      if (!double.TryParse(numberText, NumberStyles.Float,
                           CultureInfo.InvariantCulture, out parsedValue) ||
          double.IsNaN(parsedValue) || double.IsInfinity(parsedValue))
      {
        throw new FormatException("Некорректное число '" + numberText + "'");
      }

      return parsedValue;
    }

    private Node ParseIdentifier()
    {
      int identifierStart = _position;

      while (_position < _expression.Length && char.IsLetter(_expression[_position]))
      {
        ++_position;
      }

      string identifierName = _expression.Substring(
                identifierStart, _position - identifierStart);

      SkipWhitespace();
      if (_position < _expression.Length && _expression[_position] == '(')
      {
        ++_position;
        Node argumentNode = ParseExpression();

        if (_position >= _expression.Length || _expression[_position] != ')')
        {
          throw new FormatException("Не закрыта скобка после " + identifierName + "(...)");
        }

        ++_position;

        switch (identifierName)
        {
          case "sin":
          case "cos":
          case "tan":
          case "exp":
          case "ln":
          case "log":
          case "sqrt":
          case "abs":
            return new FuncNode(identifierName, argumentNode);
          default:
            throw new FormatException($"Неизвестная функция '{identifierName}'");
        }
      }

      switch (identifierName)
      {
        case "x":
          return new VarNode();
        case "pi":
          return new ConstNode(Math.PI);
        case "e":
          return new ConstNode(Math.E);
        default:
          throw new FormatException($"Неизвестный идентификатор '{identifierName}'");
      }
    }
  }
}
