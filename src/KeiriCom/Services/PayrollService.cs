using Microsoft.Data.Sqlite;
using System.IO;

namespace KeiriCom.Services;

public sealed record EmployeeRecord(long Id, string Name, string Department, long MonthlySalaryYen, bool IsActive);
public sealed record PayrollRecord(long Id, long EmployeeId, string EmployeeName, string PayPeriod, DateTime PaymentDate,
    long GrossYen, long SocialInsuranceYen, long WithholdingTaxYen, long OtherDeductionsYen, long NetYen);
public sealed record PayrollAnnualTotals(long EmployeeId, int TaxYear, int PayrollCount, long GrossYen, long SocialInsuranceYen, long WithholdingTaxYen, long OtherDeductionsYen, long NetYen);
public sealed record PayrollMonthSummary(string PayPeriod, int Count, long GrossYen, long SocialInsuranceYen, long WithholdingTaxYen, long OtherDeductionsYen, long NetYen);
public sealed record YearEndRecord(long Id, long EmployeeId, string EmployeeName, int TaxYear, long AnnualSalaryYen,
    long ConfirmedAnnualTaxYen, long TotalWithheldYen, long InsuranceDeductionYen, int DependentCount,
    long AdjustmentYen, string Note);

public sealed class PayrollService
{
    private readonly string _connectionString;

    public PayrollService()
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeiriCom");
        Directory.CreateDirectory(directory);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(directory, "accounting.db") }.ToString();
        using var db = new SqliteConnection(_connectionString);
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Employees (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Department TEXT NOT NULL DEFAULT '',
                MonthlySalaryYen INTEGER NOT NULL CHECK(MonthlySalaryYen >= 0),
                IsActive INTEGER NOT NULL DEFAULT 1
            );
            CREATE TABLE IF NOT EXISTS Payrolls (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EmployeeId INTEGER NOT NULL,
                PayPeriod TEXT NOT NULL,
                PaymentDate TEXT NOT NULL,
                GrossYen INTEGER NOT NULL CHECK(GrossYen >= 0),
                SocialInsuranceYen INTEGER NOT NULL CHECK(SocialInsuranceYen >= 0),
                WithholdingTaxYen INTEGER NOT NULL CHECK(WithholdingTaxYen >= 0),
                OtherDeductionsYen INTEGER NOT NULL CHECK(OtherDeductionsYen >= 0),
                NetYen INTEGER NOT NULL CHECK(NetYen >= 0),
                FOREIGN KEY(EmployeeId) REFERENCES Employees(Id)
            );
            CREATE TABLE IF NOT EXISTS YearEndAdjustments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EmployeeId INTEGER NOT NULL,
                TaxYear INTEGER NOT NULL,
                AnnualSalaryYen INTEGER NOT NULL CHECK(AnnualSalaryYen >= 0),
                ConfirmedAnnualTaxYen INTEGER NOT NULL CHECK(ConfirmedAnnualTaxYen >= 0),
                TotalWithheldYen INTEGER NOT NULL CHECK(TotalWithheldYen >= 0),
                InsuranceDeductionYen INTEGER NOT NULL CHECK(InsuranceDeductionYen >= 0),
                DependentCount INTEGER NOT NULL CHECK(DependentCount >= 0),
                AdjustmentYen INTEGER NOT NULL,
                Note TEXT NOT NULL DEFAULT '',
                UNIQUE(EmployeeId, TaxYear),
                FOREIGN KEY(EmployeeId) REFERENCES Employees(Id)
            );
            """;
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<EmployeeRecord> GetEmployees(bool includeInactive = true)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT Id,Name,Department,MonthlySalaryYen,IsActive FROM Employees " +
            (includeInactive ? "" : "WHERE IsActive=1 ") + "ORDER BY Name";
        using var reader = command.ExecuteReader();
        var rows = new List<EmployeeRecord>();
        while (reader.Read()) rows.Add(new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
            reader.GetInt64(3), reader.GetInt64(4) != 0));
        return rows;
    }

    public void AddEmployee(string name, string department, long monthlySalaryYen)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("従業員名を入力してください。");
        if (monthlySalaryYen < 0) throw new ArgumentOutOfRangeException(nameof(monthlySalaryYen));
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "INSERT INTO Employees(Name,Department,MonthlySalaryYen) VALUES($name,$department,$salary)";
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$department", department.Trim());
        command.Parameters.AddWithValue("$salary", monthlySalaryYen);
        command.ExecuteNonQuery();
    }

    public void SetEmployeeActive(long id, bool active)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "UPDATE Employees SET IsActive=$active WHERE Id=$id";
        command.Parameters.AddWithValue("$active", active ? 1 : 0);
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() == 0) throw new InvalidOperationException("従業員が見つかりません。");
    }

    public IReadOnlyList<PayrollRecord> GetPayrolls(int year)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            SELECT p.Id,p.EmployeeId,e.Name,p.PayPeriod,p.PaymentDate,p.GrossYen,p.SocialInsuranceYen,
                   p.WithholdingTaxYen,p.OtherDeductionsYen,p.NetYen
            FROM Payrolls p JOIN Employees e ON e.Id=p.EmployeeId
            WHERE p.PayPeriod LIKE $year || '%' ORDER BY p.PaymentDate DESC,p.Id DESC
            """;
        command.Parameters.AddWithValue("$year", year.ToString());
        using var reader = command.ExecuteReader();
        var rows = new List<PayrollRecord>();
        while (reader.Read()) rows.Add(new(reader.GetInt64(0),reader.GetInt64(1),reader.GetString(2),
            reader.GetString(3),DateTime.Parse(reader.GetString(4)),reader.GetInt64(5),reader.GetInt64(6),
            reader.GetInt64(7),reader.GetInt64(8),reader.GetInt64(9)));
        return rows;
    }

    public void AddPayroll(long employeeId, string payPeriod, DateTime paymentDate, long gross,
        long socialInsurance, long withholdingTax, long otherDeductions)
    {
        ValidatePayroll(payPeriod, gross, socialInsurance, withholdingTax, otherDeductions, out var net);
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO Payrolls(EmployeeId,PayPeriod,PaymentDate,GrossYen,SocialInsuranceYen,
                WithholdingTaxYen,OtherDeductionsYen,NetYen)
            VALUES($employee,$period,$date,$gross,$insurance,$tax,$other,$net)
            """;
        command.Parameters.AddWithValue("$employee", employeeId);
        command.Parameters.AddWithValue("$period", payPeriod);
        command.Parameters.AddWithValue("$date", paymentDate.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$gross", gross);
        command.Parameters.AddWithValue("$insurance", socialInsurance);
        command.Parameters.AddWithValue("$tax", withholdingTax);
        command.Parameters.AddWithValue("$other", otherDeductions);
        command.Parameters.AddWithValue("$net", net);
        command.ExecuteNonQuery();
    }


    public void UpdatePayroll(long id, long employeeId, string payPeriod, DateTime paymentDate, long gross,
        long socialInsurance, long withholdingTax, long otherDeductions)
    {
        ValidatePayroll(payPeriod, gross, socialInsurance, withholdingTax, otherDeductions, out var net);
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            UPDATE Payrolls SET EmployeeId=$employee,PayPeriod=$period,PaymentDate=$date,
                GrossYen=$gross,SocialInsuranceYen=$insurance,WithholdingTaxYen=$tax,
                OtherDeductionsYen=$other,NetYen=$net WHERE Id=$id
            """;
        BindPayroll(command, employeeId, payPeriod, paymentDate, gross, socialInsurance, withholdingTax, otherDeductions, net);
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() == 0) throw new InvalidOperationException("編集対象の給与明細が見つかりません。");
    }

    public void DeletePayroll(long id)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "DELETE FROM Payrolls WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() == 0) throw new InvalidOperationException("削除対象の給与明細が見つかりません。");
    }

    public IReadOnlyList<PayrollMonthSummary> GetPayrollMonthlySummary(int year)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            SELECT PayPeriod,COUNT(*),SUM(GrossYen),SUM(SocialInsuranceYen),
                   SUM(WithholdingTaxYen),SUM(OtherDeductionsYen),SUM(NetYen)
            FROM Payrolls WHERE PayPeriod >= $start AND PayPeriod <= $end
            GROUP BY PayPeriod ORDER BY PayPeriod
            """;
        command.Parameters.AddWithValue("$start", $"{year:D4}-01");
        command.Parameters.AddWithValue("$end", $"{year:D4}-12");
        using var reader = command.ExecuteReader();
        var rows = new List<PayrollMonthSummary>();
        while (reader.Read())
            rows.Add(new(reader.GetString(0), reader.GetInt32(1), reader.GetInt64(2), reader.GetInt64(3),
                reader.GetInt64(4), reader.GetInt64(5), reader.GetInt64(6)));
        return rows;
    }

    private static void ValidatePayroll(string payPeriod, long gross, long socialInsurance,
        long withholdingTax, long otherDeductions, out long net)
    {
        if (!DateTime.TryParseExact(payPeriod, "yyyy-MM", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out _))
            throw new ArgumentException("対象月は YYYY-MM 形式で指定してください。");
        if (new[] { gross, socialInsurance, withholdingTax, otherDeductions }.Any(x => x < 0))
            throw new ArgumentException("金額にマイナスは指定できません。");
        net = checked(gross - socialInsurance - withholdingTax - otherDeductions);
        if (net < 0) throw new ArgumentException("控除合計が総支給額を超えています。");
    }

    private static void BindPayroll(SqliteCommand command, long employeeId, string payPeriod,
        DateTime paymentDate, long gross, long socialInsurance, long withholdingTax,
        long otherDeductions, long net)
    {
        command.Parameters.AddWithValue("$employee", employeeId);
        command.Parameters.AddWithValue("$period", payPeriod);
        command.Parameters.AddWithValue("$date", paymentDate.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$gross", gross);
        command.Parameters.AddWithValue("$insurance", socialInsurance);
        command.Parameters.AddWithValue("$tax", withholdingTax);
        command.Parameters.AddWithValue("$other", otherDeductions);
        command.Parameters.AddWithValue("$net", net);
    }


    public PayrollAnnualTotals GetPayrollAnnualTotals(long employeeId, int year)
    {
        if (year < 2000 || year > 2100) throw new ArgumentOutOfRangeException(nameof(year));
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*),COALESCE(SUM(GrossYen),0),COALESCE(SUM(SocialInsuranceYen),0),
                   COALESCE(SUM(WithholdingTaxYen),0),COALESCE(SUM(OtherDeductionsYen),0),
                   COALESCE(SUM(NetYen),0)
            FROM Payrolls
            WHERE EmployeeId=$employee AND PayPeriod >= $start AND PayPeriod <= $end
            """;
        command.Parameters.AddWithValue("$employee", employeeId);
        command.Parameters.AddWithValue("$start", $"{year:D4}-01");
        command.Parameters.AddWithValue("$end", $"{year:D4}-12");
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new InvalidOperationException("給与データを集計できませんでした。");
        return new PayrollAnnualTotals(employeeId, year, reader.GetInt32(0), reader.GetInt64(1),
            reader.GetInt64(2), reader.GetInt64(3), reader.GetInt64(4), reader.GetInt64(5));
    }

    public IReadOnlyList<YearEndRecord> GetYearEndRecords(int year)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            SELECT y.Id,y.EmployeeId,e.Name,y.TaxYear,y.AnnualSalaryYen,y.ConfirmedAnnualTaxYen,
                y.TotalWithheldYen,y.InsuranceDeductionYen,y.DependentCount,y.AdjustmentYen,y.Note
            FROM YearEndAdjustments y JOIN Employees e ON e.Id=y.EmployeeId
            WHERE y.TaxYear=$year ORDER BY e.Name
            """;
        command.Parameters.AddWithValue("$year", year);
        using var reader = command.ExecuteReader();
        var rows = new List<YearEndRecord>();
        while (reader.Read()) rows.Add(new(reader.GetInt64(0),reader.GetInt64(1),reader.GetString(2),
            reader.GetInt32(3),reader.GetInt64(4),reader.GetInt64(5),reader.GetInt64(6),reader.GetInt64(7),
            reader.GetInt32(8),reader.GetInt64(9),reader.GetString(10)));
        return rows;
    }

    public YearEndRecord? GetYearEndRecord(long employeeId, int taxYear)
    {
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            SELECT y.Id,y.EmployeeId,e.Name,y.TaxYear,y.AnnualSalaryYen,y.ConfirmedAnnualTaxYen,
                y.TotalWithheldYen,y.InsuranceDeductionYen,y.DependentCount,y.AdjustmentYen,y.Note
            FROM YearEndAdjustments y JOIN Employees e ON e.Id=y.EmployeeId
            WHERE y.EmployeeId=$employee AND y.TaxYear=$year
            """;
        command.Parameters.AddWithValue("$employee", employeeId);
        command.Parameters.AddWithValue("$year", taxYear);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return new YearEndRecord(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
            reader.GetInt32(3), reader.GetInt64(4), reader.GetInt64(5), reader.GetInt64(6),
            reader.GetInt64(7), reader.GetInt32(8), reader.GetInt64(9), reader.GetString(10));
    }

    public void SaveYearEnd(long employeeId, int taxYear, long annualSalary, long confirmedAnnualTax,
        long totalWithheld, long insuranceDeduction, int dependentCount, string note)
    {
        if (new[] { annualSalary, confirmedAnnualTax, totalWithheld, insuranceDeduction }.Any(x => x < 0) || dependentCount < 0)
            throw new ArgumentException("金額・扶養人数は0以上で入力してください。");
        var adjustment = checked(confirmedAnnualTax - totalWithheld);
        using var db = new SqliteConnection(_connectionString); db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO YearEndAdjustments(EmployeeId,TaxYear,AnnualSalaryYen,ConfirmedAnnualTaxYen,
                TotalWithheldYen,InsuranceDeductionYen,DependentCount,AdjustmentYen,Note)
            VALUES($employee,$year,$salary,$tax,$withheld,$insurance,$dependents,$adjustment,$note)
            ON CONFLICT(EmployeeId,TaxYear) DO UPDATE SET
                AnnualSalaryYen=excluded.AnnualSalaryYen,ConfirmedAnnualTaxYen=excluded.ConfirmedAnnualTaxYen,
                TotalWithheldYen=excluded.TotalWithheldYen,InsuranceDeductionYen=excluded.InsuranceDeductionYen,
                DependentCount=excluded.DependentCount,AdjustmentYen=excluded.AdjustmentYen,Note=excluded.Note
            """;
        command.Parameters.AddWithValue("$employee", employeeId);
        command.Parameters.AddWithValue("$year", taxYear);
        command.Parameters.AddWithValue("$salary", annualSalary);
        command.Parameters.AddWithValue("$tax", confirmedAnnualTax);
        command.Parameters.AddWithValue("$withheld", totalWithheld);
        command.Parameters.AddWithValue("$insurance", insuranceDeduction);
        command.Parameters.AddWithValue("$dependents", dependentCount);
        command.Parameters.AddWithValue("$adjustment", adjustment);
        command.Parameters.AddWithValue("$note", note.Trim());
        command.ExecuteNonQuery();
    }
}
