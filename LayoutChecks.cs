internal sealed partial class Semester
{
  private readonly HashSet<string> _issues = [];
  private void InspectLayout(Control parent)
  {
    if (parent == _current)
    {
      InspectLayout(_header);
      if (_menu.Visible)
      {
        InspectLayout(_menu);
      }

      if (_current.Width > _workspace.ClientSize.Width && !_workspace.HorizontalScroll.Visible)
      {
        _issues.Add("Horizontal scroll missing");
      }

      if (_current.Height > _workspace.ClientSize.Height && !_workspace.VerticalScroll.Visible)
      {
        _issues.Add("Vertical scroll missing");
      }

      if (_menu.Visible && _toggle.Width != _menu.Width)
      {
        _issues.Add($"Toggle {_toggle.Width} menu {_menu.Width}");
      }

      if (_workspace.Controls.OfType<Form>().Count(page => page.Visible) != 1 ||
          _header.Controls.OfType<MenuStrip>().Count(commands => commands.Visible) != 1)
      {
        _issues.Add("Ожидалась одна видимая страница и одна панель команд.");
      }

      if (_current.MainMenuStrip.Parent != _header || _current.MainMenuStrip.Left != _toggle.Right)
      {
        _issues.Add("Commands misplaced");
      }
    }

    if (parent is TableLayoutPanel { Name: "AlgorithmChoices" or "SortOptions" } choices)
    {
      int maximumHeight = 3 * choices.Font.Height;
      if (choices.GetRowHeights().Any(height => height > maximumHeight))
      {
        _issues.Add($"Слишком большой интервал между строками в блоке «{choices.Parent.Text}».");
      }
    }

    var children = parent.Controls.Cast<Control>().Where(child => child.Visible).ToArray();
    foreach (var child in children)
    {
      void Report(string issue) => _issues.Add($"{_selected.Text} {child.GetType().Name} {child.Text.ReplaceLineEndings(" ")} {issue}");
      if (parent is not ScrollableControl { AutoScroll: true } && !parent.ClientRectangle.Contains(child.Bounds))
      {
        Report($"outside {parent.GetType().Name} {parent.ClientSize} {child.Bounds}");
      }

      if (child is FormulaHelpButton help)
      {
        var field = help.FormulaField;
        if (field.Parent is TableLayoutPanel table &&
            table.GetControlFromPosition(0, table.GetRow(field)) is Label caption &&
            Math.Abs(caption.Top + caption.Height / 2 - field.Top - field.Height / 2) > 1)
        {
          Report("Подпись формулы смещена относительно поля.");
        }
        if (help.Width != field.Height || help.Height != field.Height || help.Top != field.Top)
        {
          Report($"Размер справки {help.Bounds}, поле {field.Bounds}");
        }
      }
      else if (child is Label or Button or CheckBox or RadioButton && child.Text.Length > 0)
      {
        var wanted = child.GetPreferredSize(new Size(child.Width, 0));
        if (wanted.Height > child.Height + 2 || wanted.Width > child.Width + 2)
        {
          Report($"text {wanted} in {child.Size}");
        }
      }
      foreach (var other in children.TakeWhile(item => item != child))
      {
        var overlap = Rectangle.Intersect(child.Bounds, other.Bounds);
        if (overlap.Width > 1 && overlap.Height > 1)
        {
          Report($"overlap {other.GetType().Name} {other.Text} {overlap.Size}");
        }
      }
      if (child is Panel or GroupBox)
      {
        InspectLayout(child);
      }
    }
  }
}
