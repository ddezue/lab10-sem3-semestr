using SlaeSolver;

namespace SortingLab;

public partial class MainForm
{
  private async Task ExportAsync(bool google)
  {
    const string Title = "Сортировки";
    MainMenuStrip.Enabled = false;
    _settings.Enabled = false;
    _dataInputGrid.ReadOnly = true;
    try
    {
      if (google)
      {
        string address = Microsoft.VisualBasic.Interaction.InputBox("Вставьте ссылку на таблицу Google.", "Экспорт");
        if (string.IsNullOrWhiteSpace(address))
        {
          return;
        }

        if (!GoogleSheetLink.TryParse(address, out var link) || link == null)
        {
          ShowInputError("Укажите ссылку на Google Таблицы.");
          return;
        }

        using var credentials = new OpenFileDialog { Filter = "JSON OAuth-клиента Google|*.json" };
        if (credentials.ShowDialog(this) != DialogResult.OK)
        {
          return;
        }

        using var client = new System.Net.Http.HttpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var sheets = new GoogleSheets(client);
        var token = await sheets.AuthorizeAsync(credentials.FileName, timeout.Token);
        await sheets.ExportAsync(link, token, ExportRows(), timeout.Token, Title);
      }
      else
      {
        using var picker = new SaveFileDialog
        {
          Filter = "Excel|*.xlsx",
          Title = "Добавить новый лист в книгу Excel",
          FileName = "Сортировки.xlsx",
          OverwritePrompt = false
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
        {
          return;
        }

        var rows = ExportRows();
        await Task.Run(() => ExcelSheets.Export(picker.FileName, rows, Title));
      }

      _statusLabel.Text = "Данные и результаты записаны на новый лист.";
    }
    catch (Exception exception)
    {
      ShowInputError(exception.Message, "Ошибка экспорта");
    }
    finally
    {
      if (!IsDisposed)
      {
        _dataInputGrid.ReadOnly = false;
        _settings.Enabled = true;
        MainMenuStrip.Enabled = true;
      }
    }
  }

  internal object[][] ExportRows()
  {
    var headers = _dataInputGrid.Columns.Cast<DataGridViewColumn>()
        .Select(column => (object)column.HeaderText).ToArray();
    var rows = new List<object[]> { headers };
    foreach (DataGridViewRow row in _dataInputGrid.Rows)
    {
      if (!row.IsNewRow)
      {
        var values = row.Cells.Cast<DataGridViewCell>().Select(cell => cell.Value ?? "").ToArray();
        values[0] = _currentData[row.Index];
        rows.Add(values);
      }
    }
    return rows.ToArray();
  }
}
