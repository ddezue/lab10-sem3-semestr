internal sealed partial class Semester
{
    private readonly HashSet<string> issues = [];
    private void InspectLayout(Control parent)
    {
        if (parent == current)
        {
            InspectLayout(header);
            if (menu.Visible) InspectLayout(menu);
            if (current.Width > workspace.ClientSize.Width && !workspace.HorizontalScroll.Visible) issues.Add("Horizontal scroll missing");
            if (current.Height > workspace.ClientSize.Height && !workspace.VerticalScroll.Visible) issues.Add("Vertical scroll missing");
            if (menu.Visible && toggle.Width != menu.Width) issues.Add($"Toggle {toggle.Width} menu {menu.Width}");
            if (current.MainMenuStrip.Parent != header || current.MainMenuStrip.Left != toggle.Right) issues.Add("Commands misplaced");
        }
        var children = parent.Controls.Cast<Control>().Where(child => child.Visible).ToArray();
        foreach (var child in children)
        {
            void Report(string issue) => issues.Add($"{selected.Text} {child.GetType().Name} {child.Text.ReplaceLineEndings(" ")} {issue}");
            if (parent is not ScrollableControl { AutoScroll: true } && !parent.ClientRectangle.Contains(child.Bounds))
                Report($"outside {parent.GetType().Name} {parent.ClientSize} {child.Bounds}");
            if (child is Label or Button or CheckBox or RadioButton && child.Text.Length > 0)
            {
                var wanted = child.GetPreferredSize(new Size(child.Width, 0));
                if (wanted.Height > child.Height + 2 || wanted.Width > child.Width + 2)
                    Report($"text {wanted} in {child.Size}");
            }
            foreach (var other in children.TakeWhile(item => item != child))
            {
                var overlap = Rectangle.Intersect(child.Bounds, other.Bounds);
                if (overlap.Width > 1 && overlap.Height > 1)
                    Report($"overlap {other.GetType().Name} {other.Text} {overlap.Size}");
            }
            if (child is Panel or GroupBox) InspectLayout(child);
        }
    }
}


