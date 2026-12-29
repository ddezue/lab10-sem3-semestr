using System.Diagnostics;

namespace SortingLab
{
  public class BubbleSort : SortBase
  {
    public BubbleSort()
    {
      Name = "Пузырьковая";
    }

    public override SortResult Sort(double[] input, bool ascending, Action<SortStep> onStep)
    {
      Iterations = 0;
      var workingArray = Copy(input);
      var stopwatch = Stopwatch.StartNew();
      int arrayLength = workingArray.Length;

      for (int outerPass = 0; outerPass < arrayLength - 1; ++outerPass)
      {
        ++Iterations;
        bool swapped = false;

        for (int innerIndex = 0; innerIndex < arrayLength - 1 - outerPass; ++innerIndex)
        {
          bool needSwap = ascending
              ? workingArray[innerIndex] > workingArray[innerIndex + 1]
              : workingArray[innerIndex] < workingArray[innerIndex + 1];

          if (needSwap)
          {
            (workingArray[innerIndex], workingArray[innerIndex + 1]) =
                (workingArray[innerIndex + 1], workingArray[innerIndex]);
            swapped = true;
          }
        }

        EmitStep(onStep, stopwatch, workingArray);

        if (!swapped)
        {
          break;
        }
      }

      stopwatch.Stop();
      return new SortResult
      {
        Name = Name,
        ElapsedMs = stopwatch.Elapsed.TotalMilliseconds,
        Iterations = Iterations,
        LimitReached = false,
        Result = workingArray
      };
    }
  }
}
