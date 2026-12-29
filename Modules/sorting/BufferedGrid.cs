namespace SortingLab;

internal sealed class BufferedGrid : DataGridView
{
  public BufferedGrid()
  {
    DoubleBuffered = true;
  }
}
