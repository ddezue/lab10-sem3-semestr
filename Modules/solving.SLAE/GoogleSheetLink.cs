using System.Text.RegularExpressions;
using System.Web;

namespace SlaeSolver;

internal sealed record GoogleSheetLink(string SpreadsheetId, int? SheetId)
{
  public static bool TryParse(string text, out GoogleSheetLink? link)
  {
    link = null;
    if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out Uri? uri) ||
        uri.Scheme != Uri.UriSchemeHttps || uri.Host != "docs.google.com")
    {
      return false;
    }

    Match path = Regex.Match(uri.AbsolutePath, @"^/spreadsheets/(?:u/\d+/)?d/([A-Za-z0-9_-]+)(?:/|$)");
    if (!path.Success)
    {
      return false;
    }

    string? gid = HttpUtility.ParseQueryString(uri.Fragment.TrimStart('#'))["gid"]
            ?? HttpUtility.ParseQueryString(uri.Query)["gid"];
    int? sheetId = null;
    if (gid is not null)
    {
      if (!int.TryParse(gid, out int id) || id < 0)
      {
        return false;
      }

      sheetId = id;
    }

    link = new GoogleSheetLink(path.Groups[1].Value, sheetId);
    return true;
  }
}
