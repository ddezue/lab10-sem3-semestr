internal sealed partial class Semester : Form
{
  private readonly FlowLayoutPanel _menu = new()
  {
    Dock = DockStyle.Left,
    Width = 278,
    AutoScroll = true,
    WrapContents = false,
    FlowDirection = FlowDirection.TopDown,
    BackColor = Color.FromArgb(22, 32, 54),
    Padding = new Padding(12, 8, 0, 8)
  };
  private readonly Panel _header = new() { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
  private readonly Button _toggle = new()
  {
    Dock = DockStyle.Left,
    Text = "☰  Разделы",
    TextAlign = ContentAlignment.MiddleLeft,
    Padding = new Padding(12, 0, 0, 0),
    FlatStyle = FlatStyle.Flat,
    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
    ForeColor = AppTheme.s_accent,
    Cursor = Cursors.Hand,
    AccessibleDescription = "Показать или скрыть меню (Ctrl+B)"
  };
  private readonly Panel _workspace = new() { Dock = DockStyle.Fill, AutoScroll = true };
  private readonly List<Button> _entries = [];
  private Form _current;
  private Button _selected;

  [STAThread]
  static int Main(string[] args)
  {
    ApplicationConfiguration.Initialize();
    using var window = new Semester();
    if (args.Contains("--check"))
    {
      return window.Check();
    }

    Application.Run(window);
    return 0;
  }

  public Semester()
  {
    DoubleBuffered = true;
    BackColor = AppTheme.s_background;
    _workspace.BackColor = BackColor;
    Text = "Семестровая";
    WindowState = FormWindowState.Maximized;
    MinimumSize = new Size(800, 540);
    Controls.Add(_workspace);
    Controls.Add(_menu);
    Controls.Add(_header);
    _toggle.FlatAppearance.BorderSize = 0;
    _toggle.Width = _menu.Width;
    _toggle.Click += (_, _) => ToggleMenu();
    _header.Controls.Add(_toggle);
    Add("Олимпиадные сортировки", () => new SortingLab.MainForm());
    Add("Метод дихотомии", () => new DichotomyApp.MainForm());
    Add("Метод золотого сечения", () => new GoldenSectionMethod.MainForm());
    Add("Метод Ньютона", () => new NewtonMethod.MainForm());
    Add("Вычисление\nопределённого интеграла", () => new Integral.MainForm());
    Add("Метод наименьших\nквадратов", () => new PopulationFit.MainForm());
    Add("Методы решения СЛАУ", () => new SlaeSolver.MainForm());
    Add("Метод покоординатного\nспуска", () => new Descent.MainForm());
    _workspace.Resize += (_, _) => FitPage();
    Shown += (_, _) => _entries[0].PerformClick();
  }

  private void Add(string title, Func<Form> create)
  {
    var button = new Button
    {
      Text = title,
      Padding = new Padding(10, 0, 6, 0),
      TextAlign = ContentAlignment.MiddleLeft,
      Size = new Size(244, 60),
      Margin = new Padding(0, 1, 0, 1),
      Font = new Font("Segoe UI", 9.5f),
      ForeColor = Color.White,
      FlatStyle = FlatStyle.Flat,
      Cursor = Cursors.Hand,
      BackColor = _menu.BackColor
    };
    button.FlatAppearance.BorderSize = 0;
    button.FlatAppearance.MouseOverBackColor = Color.FromArgb(49, 73, 110);
    _menu.Controls.Add(button);
    _entries.Add(button);
    Form page = null;
    button.Click += (_, _) =>
    {
      if (_selected == button && page is { IsDisposed: false })
      {
        return;
      }

      if (page == null || page.IsDisposed)
      {
        page = CreatePage(create);
      }

      SelectPage(button, page);
    };
  }

  private Form CreatePage(Func<Form> create)
  {
    var page = create();
    AppTheme.Apply(page);
    page.TopLevel = false;
    page.FormBorderStyle = FormBorderStyle.None;
    var commands = page.MainMenuStrip;
    commands.Visible = false;
    commands.Dock = DockStyle.Fill;
    _header.Controls.Add(commands);
    commands.BringToFront();
    _workspace.Controls.Add(page);
    return page;
  }

  private void SelectPage(Button button, Form page)
  {
    var previous = _current;
    _workspace.SuspendLayout();
    _header.SuspendLayout();
    try
    {
      if (_selected != null)
      {
        _selected.BackColor = _menu.BackColor;
      }

      _selected = button;
      _selected.BackColor = AppTheme.s_accent;
      _workspace.AutoScrollPosition = Point.Empty;
      _current = page;
      FitPage();
      page.BringToFront();
      page.Show();
      MainMenuStrip = page.MainMenuStrip;
      MainMenuStrip.Visible = true;
      if (previous is { IsDisposed: false })
      {
        previous.MainMenuStrip.Visible = false;
        previous.Hide();
      }
    }
    finally
    {
      _header.ResumeLayout(true);
      _workspace.ResumeLayout(true);
    }
  }

  private void ToggleMenu()
  {
    SuspendLayout();
    _header.SuspendLayout();
    try
    {
      _workspace.AutoScrollPosition = Point.Empty;
      _menu.Visible = !_menu.Visible;
      _toggle.Width = _menu.Visible ? _menu.Width : TextRenderer.MeasureText(_toggle.Text, _toggle.Font).Width + 40;
    }
    finally
    {
      _header.ResumeLayout(true);
      ResumeLayout(true);
    }
  }

  protected override bool ProcessCmdKey(ref Message message, Keys keys)
  {
    if (keys != (Keys.Control | Keys.B))
    {
      if (keys == Keys.Enter && _current is (Descent.MainForm or Integral.MainForm) && _current.ActiveControl is TextBox)
      {
        _current.MainMenuStrip.Items[0].PerformClick();
        return true;
      }

      return base.ProcessCmdKey(ref message, keys);
    }

    ToggleMenu();
    return true;
  }

  private void FitPage()
  {
    if (_current == null)
    {
      return;
    }

    var available = _workspace.ClientSize;
    _current.Size = new Size(Math.Max(available.Width, _current.MinimumSize.Width),
        Math.Max(available.Height, _current.MinimumSize.Height));
  }
}
