using System.Diagnostics;

namespace SortingLab
{
  public class ShakerSort : SortBase
  {
    public ShakerSort()
    {
      Name = "Шейкерная";
    }

    public override SortResult Sort(double[] input, bool ascending, Action<SortStep> onStep)
    {
      Iterations = 0;
      var workingArray = Copy(input);
      var stopwatch = Stopwatch.StartNew();
      int leftBoundary = 0;
      int rightBoundary = workingArray.Length - 1;

      while (leftBoundary < rightBoundary)
      {
        ++Iterations;
        bool swapped = false;

        for (int forwardIndex = leftBoundary; forwardIndex < rightBoundary; ++forwardIndex)
        {
          bool needSwap = ascending
              ? workingArray[forwardIndex] > workingArray[forwardIndex + 1]
              : workingArray[forwardIndex] < workingArray[forwardIndex + 1];

          if (needSwap)
          {
            (workingArray[forwardIndex], workingArray[forwardIndex + 1]) =
                (workingArray[forwardIndex + 1], workingArray[forwardIndex]);
            swapped = true;
          }
        }
        --rightBoundary;

        for (int backwardIndex = rightBoundary; backwardIndex > leftBoundary; --backwardIndex)
        {
          bool needSwap = ascending
              ? workingArray[backwardIndex - 1] > workingArray[backwardIndex]
              : workingArray[backwardIndex - 1] < workingArray[backwardIndex];

          if (needSwap)
          {
            (workingArray[backwardIndex - 1], workingArray[backwardIndex]) =
                (workingArray[backwardIndex], workingArray[backwardIndex - 1]);
            swapped = true;
          }
        }
        ++leftBoundary;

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
