using KeiriCom.Models;
using Microsoft.Data.Sqlite;
using System.IO;

namespace KeiriCom.Services;

public sealed record JournalReportRow(
    DateTime Date, long EntryId, string Description, string DebitAccount,
    string CreditAccount, long AmountYen, string Counterparty, string Memo);

public sealed record LedgerReportRow(
    DateTime Date, long EntryId, string Description, string DebitAccount,
    string CreditAccount, long DebitYen, long CreditYen, long BalanceYen,
    string Counterparty);

public sealed record TrialBalanceRow(
    string Account, long DebitTotal, long CreditTotal,
    long DebitBalance, long CreditBalance);

public sealed class AccountingDatabase
{
    private readonly string _connectionString;
    private static readonly string[] DefaultCategories =
    {
        "売上", "給与", "仕入", "消耗品費", "通信費", "交通費",
        "水道光熱費", "地代家賃", "交際費", "会議費", "雑費", "その他"
    };

    public AccountingDatabase()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeiriCom");
        Directory.CreateDirectory(dir);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dir, "accounting.db")
        }.ToString();

        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Entries (
              Id INTEGER PRIMARY KEY AUTOINCREMENT,
              EntryDate TEXT NOT NULL,
              EntryType TEXT NOT NULL,
              Category TEXT NOT NULL,
              Description TEXT NOT NULL,
              AmountYen INTEGER NOT NULL CHECK(AmountYen >= 0),
              Counterparty TEXT NOT NULL DEFAULT '',
              Memo TEXT NOT NULL DEFAULT ''
            );
            CREATE TABLE IF NOT EXISTS Categories (Name TEXT PRIMARY KEY);
            """;
        cmd.ExecuteNonQuery();
        foreach (var category in DefaultCategories)
            AddCategoryIfMissing(category);
    }

    private void AddCategoryIfMissing(string name)
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT OR IGNORE INTO Categories(Name) VALUES($name)";
        cmd.Parameters.AddWithValue("$name", name);
        cmd.ExecuteNonQuery();
    }

    public void Add(AccountingEntry entry)
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Entries
            (EntryDate, EntryType, Category, Description, AmountYen, Counterparty, Memo)
            VALUES ($date, $type, $category, $description, $amount, $counterparty, $memo)
            """;
        BindEntry(cmd, entry);
        cmd.ExecuteNonQuery();
    }

    public void Update(AccountingEntry entry)
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE Entries SET EntryDate=$date, EntryType=$type, Category=$category,
              Description=$description, AmountYen=$amount,
              Counterparty=$counterparty, Memo=$memo WHERE Id=$id
            """;
        BindEntry(cmd, entry);
        cmd.Parameters.AddWithValue("$id", entry.Id);
        if (cmd.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("編集対象の取引が見つかりません。");
    }

    private static void BindEntry(SqliteCommand cmd, AccountingEntry entry)
    {
        cmd.Parameters.AddWithValue("$date", entry.EntryDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$type", entry.EntryType);
        cmd.Parameters.AddWithValue("$category", entry.Category);
        cmd.Parameters.AddWithValue("$description", entry.Description);
        cmd.Parameters.AddWithValue("$amount", entry.AmountYen);
        cmd.Parameters.AddWithValue("$counterparty", entry.Counterparty ?? "");
        cmd.Parameters.AddWithValue("$memo", entry.Memo ?? "");
    }

    public void Delete(long id)
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM Entries WHERE Id=$id";
        cmd.Parameters.AddWithValue("$id", id);
        if (cmd.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("削除対象の取引が見つかりません。");
    }

    public IReadOnlyList<AccountingEntry> Recent(int limit = 1000)
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT Id, EntryDate, EntryType, Category, Description, AmountYen, Counterparty, Memo
            FROM Entries ORDER BY EntryDate DESC, Id DESC LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 10000));
        using var reader = cmd.ExecuteReader();
        var entries = new List<AccountingEntry>();
        while (reader.Read())
        {
            entries.Add(new AccountingEntry
            {
                Id = reader.GetInt64(0), EntryDate = DateTime.Parse(reader.GetString(1)),
                EntryType = reader.GetString(2), Category = reader.GetString(3),
                Description = reader.GetString(4), AmountYen = reader.GetInt64(5),
                Counterparty = reader.GetString(6), Memo = reader.GetString(7)
            });
        }
        return entries;
    }

    public IReadOnlyList<string> GetCategories()
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Name FROM Categories ORDER BY Name";
        using var reader = cmd.ExecuteReader();
        var result = new List<string>();
        while (reader.Read()) result.Add(reader.GetString(0));
        return result;
    }

    public void AddCategory(string name)
    {
        name = name.Trim();
        if (name.Length == 0) throw new ArgumentException("勘定科目名を入力してください。");
        if (name.Length > 40) throw new ArgumentException("勘定科目名は40文字以内にしてください。");
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO Categories(Name) VALUES($name)";
        cmd.Parameters.AddWithValue("$name", name);
        try { cmd.ExecuteNonQuery(); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        { throw new InvalidOperationException("同じ勘定科目が既に登録されています。"); }
    }

    public bool DeleteCategory(string name)
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var check = db.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM Entries WHERE Category=$name";
        check.Parameters.AddWithValue("$name", name);
        if (Convert.ToInt64(check.ExecuteScalar()) > 0) return false;
        using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM Categories WHERE Name=$name";
        cmd.Parameters.AddWithValue("$name", name);
        return cmd.ExecuteNonQuery() > 0;
    }

    private List<AccountingEntry> EntriesBetween(DateTime from, DateTime to)
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT Id, EntryDate, EntryType, Category, Description, AmountYen, Counterparty, Memo
            FROM Entries WHERE EntryDate >= $from AND EntryDate <= $to
            ORDER BY EntryDate, Id
            """;
        cmd.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));
        using var reader = cmd.ExecuteReader();
        var list = new List<AccountingEntry>();
        while (reader.Read())
        {
            list.Add(new AccountingEntry
            {
                Id = reader.GetInt64(0), EntryDate = DateTime.Parse(reader.GetString(1)),
                EntryType = reader.GetString(2), Category = reader.GetString(3),
                Description = reader.GetString(4), AmountYen = reader.GetInt64(5),
                Counterparty = reader.GetString(6), Memo = reader.GetString(7)
            });
        }
        return list;
    }

    private static (string Debit, string Credit) Accounts(AccountingEntry e) =>
        e.EntryType == "収入" ? ("現金", e.Category) : (e.Category, "現金");

    public IReadOnlyList<JournalReportRow> GetJournal(DateTime from, DateTime to)
    {
        return EntriesBetween(from, to).Select(e =>
        {
            var (debit, credit) = Accounts(e);
            return new JournalReportRow(e.EntryDate, e.Id, e.Description, debit, credit,
                e.AmountYen, e.Counterparty, e.Memo);
        }).ToList();
    }

    public IReadOnlyList<LedgerReportRow> GetLedger(DateTime from, DateTime to, string account)
    {
        var rows = new List<LedgerReportRow>();
        long balance = 0;
        foreach (var e in EntriesBetween(from, to))
        {
            var (debit, credit) = Accounts(e);
            if (debit != account && credit != account) continue;
            var debitYen = debit == account ? e.AmountYen : 0;
            var creditYen = credit == account ? e.AmountYen : 0;
            balance = checked(balance + debitYen - creditYen);
            rows.Add(new LedgerReportRow(e.EntryDate, e.Id, e.Description, debit, credit,
                debitYen, creditYen, balance, e.Counterparty));
        }
        return rows;
    }

    public IReadOnlyList<TrialBalanceRow> GetTrialBalance(DateTime from, DateTime to)
    {
        var totals = new Dictionary<string, (long Debit, long Credit)>(StringComparer.Ordinal);
        foreach (var e in EntriesBetween(from, to))
        {
            var (debit, credit) = Accounts(e);
            var d = totals.GetValueOrDefault(debit);
            totals[debit] = (checked(d.Debit + e.AmountYen), d.Credit);
            var c = totals.GetValueOrDefault(credit);
            totals[credit] = (c.Debit, checked(c.Credit + e.AmountYen));
        }

        return totals.OrderBy(x => x.Key).Select(x =>
        {
            var debitBalance = Math.Max(0, x.Value.Debit - x.Value.Credit);
            var creditBalance = Math.Max(0, x.Value.Credit - x.Value.Debit);
            return new TrialBalanceRow(x.Key, x.Value.Debit, x.Value.Credit,
                debitBalance, creditBalance);
        }).ToList();
    }
}
