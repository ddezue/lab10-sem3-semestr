using System.Diagnostics;

namespace SortingLab
{
  public class QuickSort : SortBase
  {
    public QuickSort()
    {
      Name = "Быстрая";
    }

    private readonly Random _random = new Random();
    private const int InsertionCutoff = 16;

    public override SortResult Sort(double[] input, bool ascending, Action<SortStep> onStep)
    {
      Iterations = 0;
      var workingArray = Copy(input);
      var stopwatch = Stopwatch.StartNew();

      var stack = new Stack<(int left, int right)>();
      stack.Push((0, workingArray.Length - 1));

      while (stack.Count > 0)
      {
        var (left, right) = stack.Pop();
        if (left >= right)
        {
          continue;
        }

        ++Iterations;

        if (right - left < InsertionCutoff)
        {
          for (int currentIndex = left + 1; currentIndex <= right; ++currentIndex)
          {
            double currentValue = workingArray[currentIndex];
            int scanIndex = currentIndex - 1;
            while (scanIndex >= left &&
                   (ascending ? workingArray[scanIndex] > currentValue
                              : workingArray[scanIndex] < currentValue))
            {
              workingArray[scanIndex + 1] = workingArray[scanIndex];
              --scanIndex;
            }
            workingArray[scanIndex + 1] = currentValue;
          }

          EmitStep(onStep, stopwatch, workingArray, left, right);
          continue;
        }

        int pivotIndex = Partition(workingArray, left, right, ascending, onStep, stopwatch);

        if (pivotIndex - left < right - pivotIndex)
        {
          stack.Push((pivotIndex + 1, right));
          stack.Push((left, pivotIndex - 1));
        }
        else
        {
          stack.Push((left, pivotIndex - 1));
          stack.Push((pivotIndex + 1, right));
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

    private int Partition(double[] workingArray, int leftBoundary, int rightBoundary, bool ascending,
        Action<SortStep> onStep, Stopwatch stopwatch)
    {
      int randomIndex = _random.Next(leftBoundary, rightBoundary + 1);
      (workingArray[randomIndex], workingArray[rightBoundary]) =
          (workingArray[rightBoundary], workingArray[randomIndex]);

      double pivotValue = workingArray[rightBoundary];
      int smallerElementIndex = leftBoundary - 1;

      for (int scanIndex = leftBoundary; scanIndex < rightBoundary; ++scanIndex)
      {
        bool needSwap = ascending
            ? workingArray[scanIndex] <= pivotValue
            : workingArray[scanIndex] >= pivotValue;

        if (needSwap)
        {
          ++smallerElementIndex;
          (workingArray[smallerElementIndex], workingArray[scanIndex]) =
              (workingArray[scanIndex], workingArray[smallerElementIndex]);
        }
      }

      (workingArray[smallerElementIndex + 1], workingArray[rightBoundary]) =
          (workingArray[rightBoundary], workingArray[smallerElementIndex + 1]);

      int resultIndex = smallerElementIndex + 1;
      EmitStep(onStep, stopwatch, workingArray, resultIndex, -1, $"pivot={pivotValue:F4}");

      return resultIndex;
    }
  }
}
