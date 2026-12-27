using System.IO;
using KeiriCom.Models;
using Microsoft.Data.Sqlite;

namespace KeiriCom.Services;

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
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KeiriCom");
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

            CREATE TABLE IF NOT EXISTS Categories (
              Name TEXT PRIMARY KEY
            );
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
            UPDATE Entries SET
              EntryDate=$date, EntryType=$type, Category=$category,
              Description=$description, AmountYen=$amount,
              Counterparty=$counterparty, Memo=$memo
            WHERE Id=$id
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
            SELECT Id, EntryDate, EntryType, Category, Description,
                   AmountYen, Counterparty, Memo
            FROM Entries
            ORDER BY EntryDate DESC, Id DESC
            LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 10000));

        using var reader = cmd.ExecuteReader();
        var entries = new List<AccountingEntry>();
        while (reader.Read())
        {
            entries.Add(new AccountingEntry
            {
                Id = reader.GetInt64(0),
                EntryDate = DateTime.Parse(reader.GetString(1)),
                EntryType = reader.GetString(2),
                Category = reader.GetString(3),
                Description = reader.GetString(4),
                AmountYen = reader.GetInt64(5),
                Counterparty = reader.GetString(6),
                Memo = reader.GetString(7)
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
        var categories = new List<string>();
        while (reader.Read())
            categories.Add(reader.GetString(0));
        return categories;
    }

    public void AddCategory(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
            throw new ArgumentException("勘定科目名を入力してください。");
        if (name.Length > 40)
            throw new ArgumentException("勘定科目名は40文字以内にしてください。");

        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO Categories(Name) VALUES($name)";
        cmd.Parameters.AddWithValue("$name", name);
        try
        {
            cmd.ExecuteNonQuery();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new InvalidOperationException("同じ勘定科目が既に登録されています。");
        }
    }

    public bool DeleteCategory(string name)
    {
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var check = db.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM Entries WHERE Category=$name";
        check.Parameters.AddWithValue("$name", name);
        if (Convert.ToInt64(check.ExecuteScalar()) > 0)
            return false;

        using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM Categories WHERE Name=$name";
        cmd.Parameters.AddWithValue("$name", name);
        return cmd.ExecuteNonQuery() > 0;
    }
}
