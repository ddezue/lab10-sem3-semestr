namespace SlaeSolver;

[Flags]
internal enum SolverMethods
{
  Gauss = 1,
  GaussJordan = 2,
  Cramer = 4,
  All = Gauss | GaussJordan | Cramer
}
