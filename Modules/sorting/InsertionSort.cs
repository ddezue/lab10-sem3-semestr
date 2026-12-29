using System.Diagnostics;

namespace SortingLab
{
  public class InsertionSort : SortBase
  {
    public InsertionSort()
    {
      Name = "Вставками";
    }

    public override SortResult Sort(double[] input, bool ascending, Action<SortStep> onStep)
    {
      Iterations = 0;
      var workingArray = Copy(input);
      var stopwatch = Stopwatch.StartNew();
      int arrayLength = workingArray.Length;

      for (int currentIndex = 1; currentIndex < arrayLength; ++currentIndex)
      {
        ++Iterations;
        double currentValue = workingArray[currentIndex];
        int scanIndex = currentIndex - 1;

        while (scanIndex >= 0)
        {
          bool needShift = ascending
              ? workingArray[scanIndex] > currentValue
              : workingArray[scanIndex] < currentValue;
          if (!needShift)
          {
            break;
          }

          workingArray[scanIndex + 1] = workingArray[scanIndex];
          --scanIndex;
        }
        workingArray[scanIndex + 1] = currentValue;

        EmitStep(onStep, stopwatch, workingArray, scanIndex + 1, currentIndex);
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
