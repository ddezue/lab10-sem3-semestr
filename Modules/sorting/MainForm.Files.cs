using System.Text;
using ClosedXML.Excel;

namespace SortingLab
{
  public partial class MainForm
  {
    private void LoadFromExcel()
    {
      using (var openDialog = new OpenFileDialog { Filter = "Excel|*.xlsx;*.xlsm|Все файлы|*.*" })
      {
        if (openDialog.ShowDialog() != DialogResult.OK)
        {
          return;
        }

        try
        {
          var parsedNumbers = new List<double>();
          using (var workbook = new XLWorkbook(openDialog.FileName))
          {
            var worksheet = workbook.Worksheet(1);
            var firstColumn = worksheet.Column(1);
            foreach (var cell in firstColumn.CellsUsed())
            {
              if (cell.DataType == XLDataType.Number)
              {
                parsedNumbers.Add(cell.GetDouble());
                continue;
              }
              string cellText = cell.GetString().Trim();
              if (string.IsNullOrEmpty(cellText))
              {
                continue;
              }

              if (TryParseNumber(cellText, out double value))
              {
                parsedNumbers.Add(value);
              }
            }
          }

          if (parsedNumbers.Count == 0)
          {
            ShowInputError("В первом столбце Excel не найдено ни одного числа.", "Нет чисел");
            return;
          }

          SetData(parsedNumbers, openDialog.FileName);
          _statusLabel.Text = $"Загружено {parsedNumbers.Count} чисел из Excel";
        }
        catch (FileNotFoundException) { ShowInputError("Файл не найден.", "Ошибка"); }
        catch (IOException) { ShowInputError("Не удалось открыть файл. Возможно, он занят Excel.", "Файл занят"); }
        catch (Exception exception) { ShowInputError("Ошибка загрузки Excel:\n\n" + exception.Message, "Ошибка"); }
      }
    }

    private async void LoadFromGoogle()
    {
      string googleUrl = Microsoft.VisualBasic.Interaction.InputBox(
          "Вставьте ссылку на доступную таблицу Google или опубликованный CSV.",
          "Импорт из Google Таблиц", "");
      if (string.IsNullOrWhiteSpace(googleUrl))
      {
        return;
      }

      if (SlaeSolver.GoogleSheetLink.TryParse(googleUrl, out var link) && link != null)
      {
        googleUrl = $"https://docs.google.com/spreadsheets/d/{link.SpreadsheetId}/export?format=csv";
        if (link.SheetId.HasValue)
        {
          googleUrl += $"&gid={link.SheetId.Value}";
        }
      }

      if (!googleUrl.StartsWith("http://") && !googleUrl.StartsWith("https://"))
      {
        ShowInputError("Ссылка должна начинаться с http:// или https://", "Неверная ссылка");
        return;
      }

      try
      {
        using (var webClient = new System.Net.Http.HttpClient())
        {
          string downloadedContent = await webClient.GetStringAsync(googleUrl);
          var parsedNumbers = new List<double>();

          foreach (var contentLine in downloadedContent.Split('\n'))
          {
            if (string.IsNullOrWhiteSpace(contentLine))
            {
              continue;
            }

            var csvCells = ParseCsvLine(contentLine);
            if (csvCells.Count == 0)
            {
              continue;
            }

            string firstCell = csvCells[0].Trim();
            if (string.IsNullOrWhiteSpace(firstCell))
            {
              continue;
            }

            if (TryParseNumber(firstCell, out double parsedValue))
            {
              parsedNumbers.Add(parsedValue);
            }
          }

          if (parsedNumbers.Count == 0)
          {
            ShowInputError(
                "По ссылке не найдено ни одного числа в первом столбце.\n\n" +
                "Проверьте:\n" +
                "  • Таблица доступна по ссылке или опубликована в CSV\n" +
                "  • В 1-м столбце таблицы есть числа",
                "Нет чисел");
            return;
          }

          SetData(parsedNumbers);
          _statusLabel.Text = $"Загружено {parsedNumbers.Count} чисел из Google Таблиц";
        }
      }
      catch (Exception exception)
      {
        ShowInputError("Ошибка загрузки Google Таблиц:\n\n" + exception.Message, "Ошибка");
      }
    }

    private static List<string> ParseCsvLine(string line)
    {
      var result = new List<string>();
      var builder = new StringBuilder();
      bool inQuotes = false;

      for (int itemIndex = 0; itemIndex < line.Length; ++itemIndex)
      {
        char character = line[itemIndex];
        if (inQuotes)
        {
          if (character == '"')
          {
            if (itemIndex + 1 < line.Length && line[itemIndex + 1] == '"')
            {
              builder.Append('"');
              ++itemIndex;
            }
            else
            {
              inQuotes = false;
            }
          }
          else
          {
            builder.Append(character);
          }
        }
        else
        {
          if (character == '"')
          {
            inQuotes = true;
          }
          else if (character == ',')
          {
            result.Add(builder.ToString());
            builder.Clear();
          }
          else
          {
            builder.Append(character);
          }
        }
      }
      result.Add(builder.ToString());
      return result;
    }

    private void SaveSortedToExcel()
    {
      if (string.IsNullOrEmpty(_lastExcelFilePath) || !File.Exists(_lastExcelFilePath))
      {
        MessageBox.Show("Excel-файл не загружен.\n\nПорядок: 1) Загрузить Excel, 2) Рассчитать, 3) Сохранить.",
            "Нет Excel-файла", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      if (_lastSortedResult == null || _lastSortedResult.Length == 0)
      {
        MessageBox.Show("Нет отсортированных данных. Нажмите «Рассчитать».",
            "Нет данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      var sortedNumbers = _lastSortedResult.ToList();

      var answer = MessageBox.Show(
          $"Отсортировано чисел: {sortedNumbers.Count}\n\nИсходный файл:\n{_lastExcelFilePath}\n\n" +
          "Перезаписать исходный файл?\n  • Да - перезаписать\n  • Нет - сохранить как новый",
          "Сохранение в Excel", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
      if (answer == DialogResult.Cancel)
      {
        return;
      }

      string targetPath;
      if (answer == DialogResult.Yes)
      {
        targetPath = _lastExcelFilePath;
      }
      else
      {
        using (var saveDialog = new SaveFileDialog
        {
          Filter = "Excel|*.xlsx",
          FileName = Path.GetFileNameWithoutExtension(_lastExcelFilePath) + "_sorted.xlsx"
        })
        {
          if (saveDialog.ShowDialog() != DialogResult.OK)
          {
            return;
          }

          targetPath = saveDialog.FileName;
        }
      }

      try
      {
        if (answer == DialogResult.No)
        {
          File.Copy(_lastExcelFilePath, targetPath, overwrite: true);
        }

        using (var workbook = new XLWorkbook(targetPath))
        {
          var worksheet = workbook.Worksheet(1);

          int startRow = 1;
          if (!TryParseNumber(worksheet.Cell(1, 1).GetString(), out _))
          {
            worksheet.Cell(1, 2).Value = "Отсортировано";
            startRow = 2;
          }

          for (int index = 0; index < sortedNumbers.Count; ++index)
          {
            worksheet.Cell(startRow + index, 2).Value = sortedNumbers[index];
          }

          workbook.Save();
        }

        _statusLabel.Text = $"Сохранено {sortedNumbers.Count} чисел в Excel";
        MessageBox.Show($"Готово. Данные записаны во 2-й столбец:\n\n{targetPath}",
            "Сохранено", MessageBoxButtons.OK, MessageBoxIcon.Information);
      }
      catch (IOException ioEx)
      {
        MessageBox.Show($"Не удалось сохранить: {ioEx.Message}\n\nЗакройте файл в Excel.",
            "Файл занят", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
      catch (Exception exception)
      {
        MessageBox.Show("Ошибка сохранения Excel:\n\n" + exception.Message, "Ошибка",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }
  }
}
