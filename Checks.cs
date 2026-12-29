internal sealed partial class Semester
{
  private int Check()
  {
    Opacity = 0;
    ShowInTaskbar = false;
    Show();
    if (_entries.Count != 8)
    {
      return 1;
    }

    if (!Generate_ValidSettings_ProducesExpectedValues())
    {
      return 56;
    }

    _workspace.ControlAdded += (_, change) => ObservePage(change.Control);
    ObservePage(_current);
    WindowState = FormWindowState.Normal;
    foreach (var size in new Size[] { new(800, 540), new(1024, 640), new(1280, 720), new(1366, 768), new(1600, 900), new(1920, 1080) })
    {
      foreach (var button in _entries)
      {
        Size = size;
        if (Size != size)
        {
          _issues.Add($"Requested {size}, actual {Size}");
        }

        button.PerformClick();
        Application.DoEvents();
        if (_selected != button || !_current.Visible || Text != "Семестровая")
        {
          Console.Error.WriteLine($"{size} {button.Text} {_selected.Text} {_current.Visible} {Text}");
          return 10 + _entries.IndexOf(button);
        }

        var page = _current;
        int width = _workspace.Width;
        if (page.BackColor != AppTheme.s_background || !page.Font.Equals(AppTheme.s_body))
        {
          return 20 + _entries.IndexOf(button);
        }

        if (size.Width == 1600 && _menu.Visible)
        {
          using var capture = new Bitmap(page.Width, page.Height);
          page.DrawToBitmap(capture, page.ClientRectangle);
          using var preview = capture.Clone(new Rectangle(0, 0, 480, 252), capture.PixelFormat);
          preview.Save($"obj/check{_entries.IndexOf(button)}.png");
        }
        InspectLayout(page);
        _toggle.PerformClick();
        Application.DoEvents();
        if (size.Width == 1600 && _menu.Visible)
        {
          using var capture = new Bitmap(page.Width, page.Height);
          page.DrawToBitmap(capture, page.ClientRectangle);
          using var preview = capture.Clone(new Rectangle(0, 0, 480, 252), capture.PixelFormat);
          preview.Save($"obj/check{_entries.IndexOf(button)}.png");
        }
        InspectLayout(page);
        if (_menu.Visible || _workspace.Width <= width || page != _current)
        {
          return 30 + _entries.IndexOf(button);
        }

        _toggle.PerformClick();
        if (!_menu.Visible || _workspace.Width != width || page != _current)
        {
          return 40 + _entries.IndexOf(button);
        }
      }
    }

    if (_issues.Count > 0)
    {
      foreach (string issue in _issues)
      {
        Console.Error.WriteLine(issue);
      }

      return 5;
    }

    _entries[0].PerformClick();
    if (!RunSorts_EditedCell_UsesNewValue())
    {
      return 55;
    }

    if (!Export_ExistingWorkbook_PreservesFirstSheet())
    {
      return 58;
    }

    return CalculationChecks.Run();
  }

  private bool Export_ExistingWorkbook_PreservesFirstSheet()
  {
    var sorting = (SortingLab.MainForm)_current;
    var menu = sorting.MainMenuStrip.Items.OfType<ToolStripMenuItem>().Single(item => item.Text == "Экспорт");
    if (!menu.Enabled)
    {
      return false;
    }

    string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xlsx");
    try
    {
      SlaeSolver.ExcelSheets.Export(path, [["Пример"], [15d]], "Сортировки");
      SlaeSolver.ExcelSheets.Export(path, sorting.ExportRows(), "Сортировки");
      using var workbook = new ClosedXML.Excel.XLWorkbook(path);
      var output = workbook.Worksheet("Сортировки 2");
      return workbook.Worksheet("Сортировки").Cell(2, 1).GetDouble() == 15 &&
          output.Cell(2, 1).GetDouble() == -42 && output.Cell(2, 5).GetDouble() == -42;
    }
    finally
    {
      File.Delete(path);
    }
  }

  private void ObservePage(Control page)
  {
    page.VisibleChanged += (_, _) =>
    {
      if (Visible && !page.Visible && !_workspace.Controls.Cast<Control>().Any(child => child.Visible))
      {
        _issues.Add("При переключении скрыты все страницы.");
      }
    };
  }

  private bool Generate_ValidSettings_ProducesExpectedValues()
  {
    using var dialog = new Shared.GeneratorDialog("Генерация СЛАУ", "Число неизвестных",
        3, 2, 50, -10, 10, offerKnownSolution: true);
    dialog.Opacity = 0;
    dialog.Shown += (_, _) =>
    {
      InspectLayout(dialog);
      var fields = dialog.Controls[0].Controls.OfType<TextBox>().ToArray();
      string initialValue = fields[0].Text;
      fields[0].Text = fields[1].Text;
      dialog.AcceptButton.PerformClick();
      if (dialog.DialogResult != DialogResult.None)
      {
        dialog.DialogResult = DialogResult.Cancel;
        return;
      }

      fields[0].Text = initialValue;
      dialog.AcceptButton.PerformClick();
    };
    if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Count != 3)
    {
      return false;
    }

    var integers = new Shared.NumberRange(1.1m, 2.4m, false);
    var fractions = new Shared.NumberRange(-0.00015m, -0.00005m, true);
    return integers.Next() == 2 && fractions.Next() == -0.0001m && dialog.Range.Next() is >= -10 and <= 10;
  }

  private bool RunSorts_EditedCell_UsesNewValue()
  {
    var previousContext = SynchronizationContext.Current;
    using var context = new WindowsFormsSynchronizationContext();
    SynchronizationContext.SetSynchronizationContext(context);
    try
    {
      var grid = (DataGridView)_current.Controls.Find("InputGrid", true).Single();
      var details = (CheckBox)_current.Controls.Find("ShowSteps", true).Single();
      details.Checked = false;
      grid.Rows[0].Cells[0].Value = "-42";
      var commands = _current.MainMenuStrip;
      commands.Items[0].PerformClick();
      var timer = System.Diagnostics.Stopwatch.StartNew();
      while (!commands.Enabled && timer.Elapsed < TimeSpan.FromSeconds(10))
      {
        Application.DoEvents();
        Thread.Sleep(10);
      }

      return commands.Enabled && details.Enabled && !grid.ReadOnly && grid.Columns.Count == 5 &&
        Enumerable.Range(1, 4).All(column => Convert.ToDouble(grid.Rows[0].Cells[column].Value) == -42);
    }
    finally
    {
      SynchronizationContext.SetSynchronizationContext(previousContext);
    }
  }
}
