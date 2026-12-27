using System.Globalization;
using System.IO;
using System.Text;
using ClosedXML.Excel;
using KeiriCom.Models;
using Microsoft.Data.Sqlite;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace KeiriCom.Services;

public static class DataManagementService
{
    public static string DatabasePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KeiriCom", "accounting.db");

    public static void CreateBackup(string destination)
    {
        var sourcePath = DatabasePath;
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("データベースが見つかりません。", sourcePath);
        using var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = sourcePath }.ToString());
        using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destination }.ToString());
        source.Open();
        target.Open();
        source.BackupDatabase(target);
    }

    public static string RestoreBackup(string backupPath)
    {
        if (!File.Exists(backupPath)) throw new FileNotFoundException("バックアップファイルが見つかりません。", backupPath);
        ValidateDatabase(backupPath);
        var current = DatabasePath;
        Directory.CreateDirectory(Path.GetDirectoryName(current)!);
        var safetyPath = current + ".before-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        if (File.Exists(current)) File.Copy(current, safetyPath, false);
        try
        {
            using var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Mode = SqliteOpenMode.ReadOnly }.ToString());
            using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = current }.ToString());
            source.Open();
            target.Open();
            source.BackupDatabase(target);
            ValidateDatabase(current);
            return safetyPath;
        }
        catch
        {
            if (File.Exists(safetyPath)) File.Copy(safetyPath, current, true);
            throw;
        }
    }

    private static void ValidateDatabase(string path)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly
        }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "PRAGMA integrity_check";
        var result = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("SQLiteデータベースの整合性検査に失敗しました。");
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Entries'";
        if (Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
            throw new InvalidDataException("会計データベースとして認識できないファイルです。");
    }

    public static void ExportCsv(IEnumerable<AccountingEntry> entries, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ID,日付,区分,勘定科目,取引内容,金額(円),取引先,メモ");
        foreach (var e in entries)
            sb.AppendLine(string.Join(",", new[]
            {
                e.Id.ToString(CultureInfo.InvariantCulture), e.EntryDate.ToString("yyyy-MM-dd"),
                e.EntryType, e.Category, e.Description, e.AmountYen.ToString(CultureInfo.InvariantCulture),
                e.Counterparty, e.Memo
            }.Select(CsvEscape)));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string CsvEscape(string? value)
    {
        value ??= "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public static void ExportExcel(IEnumerable<AccountingEntry> entries, string path)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("取引一覧");
        var headers = new[] { "ID", "日付", "区分", "勘定科目", "取引内容", "金額（円）", "取引先", "メモ" };
        for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
        var row = 2;
        foreach (var e in entries)
        {
            sheet.Cell(row, 1).Value = e.Id;
            sheet.Cell(row, 2).Value = e.EntryDate;
            sheet.Cell(row, 2).Style.DateFormat.Format = "yyyy/mm/dd";
            sheet.Cell(row, 3).Value = e.EntryType;
            sheet.Cell(row, 4).Value = e.Category;
            sheet.Cell(row, 5).Value = e.Description;
            sheet.Cell(row, 6).Value = e.AmountYen;
            sheet.Cell(row, 7).Value = e.Counterparty;
            sheet.Cell(row, 8).Value = e.Memo;
            row++;
        }
        var range = sheet.Range(1, 1, Math.Max(1, row - 1), headers.Length);
        range.CreateTable();
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
    }

    public static void ExportPdf(IEnumerable<AccountingEntry> entries, string path)
    {
        var data = entries.ToList();
        var document = new PdfDocument();
        document.Info.Title = "keiri.com 取引一覧";
        var page = document.AddPage();
        page.Size = PdfSharp.PageSize.A4;
        var gfx = XGraphics.FromPdfPage(page);
        var font = new XFont("Yu Gothic", 8);
        var titleFont = new XFont("Yu Gothic", 15, XFontStyleEx.Bold);
        gfx.DrawString("keiri.com 取引一覧", titleFont, XBrushes.Black,
            new XRect(35, 25, page.Width - 70, 25), XStringFormats.TopLeft);
        var y = 62.0;
        gfx.DrawString("日付       区分   勘定科目          取引内容                         金額（円）",
            font, XBrushes.Black, new XPoint(35, y));
        y += 16;
        foreach (var e in data)
        {
            if (y > page.Height - 45)
            {
                page = document.AddPage();
                page.Size = PdfSharp.PageSize.A4;
                gfx = XGraphics.FromPdfPage(page);
                y = 40;
            }
            var line = $"{e.EntryDate:yyyy/MM/dd}  {e.EntryType}  {e.Category}  {e.Description}  {e.AmountYen:N0}";
            gfx.DrawString(line, font, XBrushes.Black, new XRect(35, y, page.Width - 70, 14), XStringFormats.TopLeft);
            y += 14;
        }
        document.Save(path);
    }
}
