namespace KeiriCom.Models;
public sealed class AccountingEntry
{
    public long Id { get; set; }
    public DateTime EntryDate { get; set; } = DateTime.Today;
    public string EntryType { get; set; } = "支出";
    public string Category { get; set; } = "その他";
    public string Description { get; set; } = "";
    public long AmountYen { get; set; }
    public string Counterparty { get; set; } = "";
    public string Memo { get; set; } = "";
}
