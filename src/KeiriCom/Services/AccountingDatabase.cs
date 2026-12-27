using System.IO;
using KeiriCom.Models;
using Microsoft.Data.Sqlite;
namespace KeiriCom.Services;
public sealed class AccountingDatabase
{
    private readonly string _connectionString;
    public AccountingDatabase()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeiriCom");
        Directory.CreateDirectory(dir);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dir, "accounting.db") }.ToString();
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Entries (
              Id INTEGER PRIMARY KEY AUTOINCREMENT,
              EntryDate TEXT NOT NULL, EntryType TEXT NOT NULL, Category TEXT NOT NULL,
              Description TEXT NOT NULL, AmountYen INTEGER NOT NULL CHECK(AmountYen >= 0),
              Counterparty TEXT NOT NULL DEFAULT '', Memo TEXT NOT NULL DEFAULT ''
            );
            """;
        cmd.ExecuteNonQuery();
    }
    public void Add(AccountingEntry e)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO Entries(EntryDate,EntryType,Category,Description,AmountYen,Counterparty,Memo) VALUES($d,$t,$c,$s,$a,$p,$m)";
        cmd.Parameters.AddWithValue("$d", e.EntryDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$t", e.EntryType);
        cmd.Parameters.AddWithValue("$c", e.Category);
        cmd.Parameters.AddWithValue("$s", e.Description);
        cmd.Parameters.AddWithValue("$a", e.AmountYen);
        cmd.Parameters.AddWithValue("$p", e.Counterparty);
        cmd.Parameters.AddWithValue("$m", e.Memo);
        cmd.ExecuteNonQuery();
    }
    public IReadOnlyList<AccountingEntry> Recent(int limit = 250)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT Id,EntryDate,EntryType,Category,Description,AmountYen,Counterparty,Memo FROM Entries ORDER BY EntryDate DESC,Id DESC LIMIT $n";
        cmd.Parameters.AddWithValue("$n", limit);
        using var r = cmd.ExecuteReader();
        var list = new List<AccountingEntry>();
        while (r.Read()) list.Add(new AccountingEntry {
            Id=r.GetInt64(0), EntryDate=DateTime.Parse(r.GetString(1)), EntryType=r.GetString(2),
            Category=r.GetString(3), Description=r.GetString(4), AmountYen=r.GetInt64(5),
            Counterparty=r.GetString(6), Memo=r.GetString(7)
        });
        return list;
    }
}
