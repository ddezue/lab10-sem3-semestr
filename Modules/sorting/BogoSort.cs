using System.Diagnostics;

namespace SortingLab
{
  public class BogoSort : SortBase
  {
    public BogoSort()
    {
      Name = "BOGO";
    }

    public long MaxIterations { get; set; } = long.MaxValue;
    public bool LimitReached { get; private set; } = false;

    private readonly Random _random = new Random();

    public override SortResult Sort(double[] input, bool ascending, Action<SortStep> onStep)
    {
      Iterations = 0;
      LimitReached = false;
      var workingArray = Copy(input);
      var stopwatch = Stopwatch.StartNew();

      while (!IsSorted(workingArray, ascending))
      {
        if (Iterations >= MaxIterations)
        {
          LimitReached = true;
          break;
        }
        ++Iterations;

        for (int shuffleIndex = workingArray.Length - 1; shuffleIndex > 0; --shuffleIndex)
        {
          int randomIndex = _random.Next(shuffleIndex + 1);
          (workingArray[shuffleIndex], workingArray[randomIndex]) =
              (workingArray[randomIndex], workingArray[shuffleIndex]);
        }

        EmitStep(onStep, stopwatch, workingArray);
      }

      stopwatch.Stop();
      return new SortResult
      {
        Name = Name,
        ElapsedMs = stopwatch.Elapsed.TotalMilliseconds,
        Iterations = Iterations,
        LimitReached = LimitReached,
        Result = workingArray
      };
    }

    private bool IsSorted(double[] workingArray, bool ascending)
    {
      for (int checkIndex = 0; checkIndex < workingArray.Length - 1; ++checkIndex)
      {
        if (ascending && workingArray[checkIndex] > workingArray[checkIndex + 1])
        {
          return false;
        }

        if (!ascending && workingArray[checkIndex] < workingArray[checkIndex + 1])
        {
          return false;
        }
      }

      return true;
    }
  }
}
