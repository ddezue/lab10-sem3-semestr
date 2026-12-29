using System.Drawing.Drawing2D;

namespace SortingLab
{
  public partial class MainForm
  {
    private void DrawArray(double[] arrayToDraw, int firstHighlight, int secondHighlight)
    {
      _displayedArray = arrayToDraw;
      _highlightedIndex1 = firstHighlight;
      _highlightedIndex2 = secondHighlight;

      if (arrayToDraw != null && arrayToDraw.Length > 0)
      {
        double minimumValue = arrayToDraw[0];
        double maximumValue = arrayToDraw[0];
        for (int itemIndex = 1; itemIndex < arrayToDraw.Length; ++itemIndex)
        {
          if (arrayToDraw[itemIndex] < minimumValue)
          {
            minimumValue = arrayToDraw[itemIndex];
          }

          if (arrayToDraw[itemIndex] > maximumValue)
          {
            maximumValue = arrayToDraw[itemIndex];
          }
        }
        _cachedMin = minimumValue;
        _cachedMax = maximumValue;
      }

      _visualizationPanel.Invalidate();
    }

    private void PaintVisualization(object sender, PaintEventArgs paintArgs)
    {
      if (_displayedArray == null || _displayedArray.Length == 0)
      {
        return;
      }

      var graphics = paintArgs.Graphics;

      graphics.SmoothingMode = SmoothingMode.None;

      int panelWidth = _visualizationPanel.Width;
      int panelHeight = _visualizationPanel.Height;
      int elementCount = _displayedArray.Length;

      if (elementCount > HistogramLimit)
      {
        string message = $"Элементов больше {HistogramLimit}, гистограмма не отображается";
        var textSize = graphics.MeasureString(message, _infoFont);
        graphics.DrawString(message, _infoFont, _infoBrush,
            (panelWidth - textSize.Width) / 2,
            (panelHeight - textSize.Height) / 2);
        return;
      }

      int step = Math.Max(1, elementCount / MaxRenderedBars);
      int shownCount = (elementCount + step - 1) / step;
      int barWidth = Math.Max(1, panelWidth / shownCount);

      double valueRange = Math.Max(0.0001, _cachedMax - _cachedMin);

      int drawIndex = 0;
      for (int elementIndex = 0; elementIndex < elementCount; elementIndex += step)
      {
        int barHeight = (int)((_displayedArray[elementIndex] - _cachedMin) / valueRange * Math.Max(1, panelHeight - 12)) + 5;
        int barX = drawIndex * barWidth;
        int barY = panelHeight - barHeight;

        var barBrush = _normalBrush;
        if (elementIndex == _highlightedIndex1)
        {
          barBrush = _highlightBrush1;
        }
        else if (elementIndex == _highlightedIndex2)
        {
          barBrush = _highlightBrush2;
        }

        graphics.FillRectangle(barBrush, barX, barY, Math.Max(1, barWidth - 1), barHeight);

        ++drawIndex;
      }
    }

    private void ToggleVisualization()
    {
      _detailedVisualization = _detailCheckBox.Checked;
    }
  }
}
