namespace SlaeSolver;

internal sealed record Solution(SolutionKind Kind, Fraction[] Roots)
{
  public static Solution Unique(Fraction[] roots) => new(SolutionKind.Unique, roots);
  public static Solution WithoutRoots(SolutionKind kind) => new(kind, []);
}
