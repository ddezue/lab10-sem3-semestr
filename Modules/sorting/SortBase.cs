using System.Diagnostics;

namespace SortingLab
{
  public abstract class SortBase
  {
    public string Name
    {
      get; protected set;
    }

    public long Iterations
    {
      get; protected set;
    }

    public abstract SortResult Sort(double[] input, bool ascending, Action<SortStep> onStep = null);
    protected static double[] Copy(double[] source) => (double[])source.Clone();

    protected static void EmitStep(Action<SortStep> onStep, Stopwatch stopwatch, double[] array,
        int index1 = -1, int index2 = -1, string comment = "")
    {
      if (onStep == null)
      {
        return;
      }

      stopwatch.Stop();
      var step = new SortStep
      {
        Array = Copy(array),
        Index1 = index1,
        Index2 = index2,
        Comment = comment
      };
      onStep(step);
      stopwatch.Start();
    }
  }
}
