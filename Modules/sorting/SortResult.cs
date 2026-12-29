namespace SortingLab
{
  public class SortResult
  {
    public string Name
    {
      get; set;
    }

    public double ElapsedMs
    {
      get; set;
    }

    public long Iterations
    {
      get; set;
    }

    public bool LimitReached
    {
      get; set;
    }

    public double[] Result
    {
      get; set;
    }
  }
}
