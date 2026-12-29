namespace NewtonMethod
{
  public class NewtonResult
  {
    public List<NewtonStep> Steps = new List<NewtonStep>();
    public double Point;
    public double Value;
    public bool Success;
    public string Error = string.Empty;
    public string Warning = string.Empty;
    public OptimizationMode Mode;
  }
}
