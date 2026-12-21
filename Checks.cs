using SlaeSolver;


internal sealed partial class Semester
{
    private int Check()
    {
        Opacity = 0;
        ShowInTaskbar = false;
        Show();
        if (entries.Count != 7) return 1;
        WindowState = FormWindowState.Normal;
        foreach (var size in new Size[] { new(800,540), new(1024,640), new(1280,720), new(1366,768), new(1600,900), new(1920,1080) })
        foreach (var button in entries)
        {
            Size = size;
            if (Size != size) issues.Add($"Requested {size}, actual {Size}");
            button.PerformClick();
            Application.DoEvents();
            if (selected != button || !current.Visible || Text != "Семестровая") return 10 + entries.IndexOf(button);
            var page = current;
            int width = workspace.Width;
            if (page.BackColor != AppTheme.Background || !page.Font.Equals(AppTheme.Body)) return 20 + entries.IndexOf(button);
            InspectLayout(page);
            toggle.PerformClick();
            Application.DoEvents();
            InspectLayout(page);
            if (menu.Visible || workspace.Width <= width || page != current) return 30 + entries.IndexOf(button);
            toggle.PerformClick();
            if (!menu.Visible || workspace.Width != width || page != current) return 40 + entries.IndexOf(button);
        }
        if (issues.Count > 0)
        {
            foreach (string issue in issues) Console.Error.WriteLine(issue);
            return 5;
        }
        // Последний столбец содержит свободные члены уравнений Ax + b = 0.
        var results = LinearSolver.SolveAsync(new decimal[,] { { 1, 1, -3 }, { 1, -1, -1 } }).GetAwaiter().GetResult();
        if (results.Length == 0 || results.Any(result => result.Solution.Kind != SolutionKind.Unique ||
            !result.Solution.Roots.SequenceEqual(new Fraction[] { new(2, 1), new(1, 1) }))) return 4;
        return 0;
    }
}






