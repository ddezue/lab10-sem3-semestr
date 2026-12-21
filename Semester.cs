internal sealed partial class Semester : Form
{
    private readonly FlowLayoutPanel menu = new()
    {
        Dock = DockStyle.Left,
        Width = 254,
        AutoScroll = true,
        WrapContents = false,
        FlowDirection = FlowDirection.TopDown,
        BackColor = Color.FromArgb(22, 32, 54),
        Padding = new Padding(12, 14, 0, 10)
    };
    private readonly Panel header = new() { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
    private readonly Button toggle = new()
    {
        Dock = DockStyle.Left, Text = "☰  Разделы", TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(12, 0, 0, 0), FlatStyle = FlatStyle.Flat,
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = AppTheme.Accent,
        Cursor = Cursors.Hand, AccessibleDescription = "Показать или скрыть меню (Ctrl+B)"
    };
    private readonly Panel workspace = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly List<Button> entries = [];
    private Form current;
    private Button selected;

    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var window = new Semester();
        if (args.Contains("--check")) return window.Check();
        Application.Run(window);
        return 0;
    }

    public Semester()
    {
        Text = "Семестровая";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(800, 540);
        Controls.Add(workspace);
        Controls.Add(menu);
        Controls.Add(header);
        toggle.FlatAppearance.BorderSize = 0;
        toggle.Width = menu.Width;
        toggle.Click += (_, _) => ToggleMenu();
        header.Controls.Add(toggle);
        Heading("Семестровая", 16);
        Heading("АЛГЕБРА");
        Add("Решение СЛАУ", () => new SlaeSolver.MainForm());
        Add("Квадратные уравнения", () => new vieta_method_and_discriminant.Form1());
        Heading("ЧИСЛЕННЫЕ МЕТОДЫ");
        Add("Метод дихотомии", () => new DichotomyApp.Form1());
        Add("Золотое сечение", () => new GoldenSectionMethod.Form1());
        Add("Метод Ньютона", () => new NewtonMethod.Form1());
        Add("Интегрирование", () => new Integral.MainForm());
        Heading("ОБРАБОТКА ДАННЫХ");
        Add("Сортировка", () => new SortingLab.MainForm());
        workspace.Resize += (_, _) => FitPage();
        Shown += (_, _) => entries[0].PerformClick();
    }

    private void Heading(string title, int size = 9) => menu.Controls.Add(new Label
    {
        Text = title,
        AutoSize = true,
        Margin = new Padding(9, 18, 0, 9),
        Font = new Font("Segoe UI", size, FontStyle.Bold),
        ForeColor = size > 9 ? Color.White : Color.FromArgb(148, 176, 208)
    });

    private void Add(string title, Func<Form> create)
    {
        var button = new Button
        {
            Text = "  " + title,
            TextAlign = ContentAlignment.MiddleLeft,
            Size = new Size(220, 41),
            Margin = new Padding(0, 1, 0, 1),
            Font = new Font("Segoe UI", 10),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            BackColor = menu.BackColor
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(49, 73, 110);
        menu.Controls.Add(button);
        entries.Add(button);
        Form page = null;
        button.Click += (_, _) =>
        {
            if (selected == button && !page.IsDisposed) return;
            if (page == null || page.IsDisposed)
            {
                page = create();
                AppTheme.Apply(page);
                page.TopLevel = false;
                page.FormBorderStyle = FormBorderStyle.None;
                workspace.Controls.Add(page);
            }
            if (current is { IsDisposed: false }) current.Hide();
            if (selected != null) selected.BackColor = menu.BackColor;
            selected = button;
            selected.BackColor = AppTheme.Accent;
            workspace.AutoScrollPosition = Point.Empty;
            if (current != null)
            {
                var previous = current.MainMenuStrip;
                current.Controls.Add(previous);
                previous.Dock = DockStyle.Top;
                previous.SendToBack();
            }
            current = page;
            var commands = page.MainMenuStrip;
            commands.Dock = DockStyle.Fill;
            header.Controls.Add(commands);
            commands.BringToFront();
            MainMenuStrip = commands;
            FitPage();
            page.Show();
        };
    }

    private void ToggleMenu()
    {
        workspace.AutoScrollPosition = Point.Empty;
        menu.Visible = !menu.Visible;
        toggle.Width = menu.Visible ? menu.Width : TextRenderer.MeasureText(toggle.Text, toggle.Font).Width + 40;
        FitPage();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keys)
    {
        if (keys != (Keys.Control | Keys.B)) return base.ProcessCmdKey(ref message, keys);
        ToggleMenu();
        return true;
    }

    private void FitPage()
    {
        if (current == null) return;
        var available = workspace.ClientSize;
        current.Size = new Size(Math.Max(available.Width, current.MinimumSize.Width),
            Math.Max(available.Height, current.MinimumSize.Height));
    }
}





