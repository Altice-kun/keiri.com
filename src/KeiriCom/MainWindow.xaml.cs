using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
using KeiriCom.Models;
using KeiriCom.Services;

namespace KeiriCom;

public partial class MainWindow : Window
{
    private readonly AccountingDatabase _db = new();
    private readonly PayrollService _payroll = new();
    private TaxpayerType _profile = TaxpayerType.Individual;

    public MainWindow()
    {
        InitializeComponent();
        Dashboard();
    }

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ProfileCombo.SelectedItem is not ComboBoxItem item ||
            !Enum.TryParse<TaxpayerType>(item.Tag?.ToString(), out var value)) return;
        _profile = value;
        Dashboard();
    }

    private void SetPage(string title, string subtitle, UIElement view)
    {
        PageTitle.Text = title;
        PageSubtitle.Text = subtitle;
        PageContent.Content = view;
    }

    private Border Card(string title, long yen)
    {
        return new Border
        {
            Background = Brushes.White, CornerRadius = new CornerRadius(10),
            Padding = new Thickness(18), Margin = new Thickness(0, 0, 12, 0),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = title, Foreground = Brushes.Gray },
                    new TextBlock { Text = yen.ToString("N0") + " 円", FontSize = 23,
                        FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 0) }
                }
            }
        };
    }

    private void Dashboard()
    {
        var rows = _db.Recent();
        long income = rows.Where(x => x.EntryType == "収入").Sum(x => x.AmountYen);
        long expense = rows.Where(x => x.EntryType == "支出").Sum(x => x.AmountYen);
        var panel = new StackPanel();
        var metrics = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 20) };
        metrics.Children.Add(Card("収入合計", income));
        metrics.Children.Add(Card("支出合計", expense));
        metrics.Children.Add(Card("差引", income - expense));
        panel.Children.Add(metrics);
        panel.Children.Add(new TextBlock { Text = $"{_profile.ToJapanese()}向けワークスペース",
            FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 12) });
        panel.Children.Add(new TextBlock { Text = "左側のメニューから取引記録や税務タスクを開けます。",
            Foreground = Brushes.DimGray });
        SetPage("ダッシュボード", "会計状況の概要", panel);
    }

    private void Entries()
    {
        var root = new DockPanel();
        var editor = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        var firstRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 7) };
        var type = new ComboBox { Width = 95, Margin = new Thickness(0, 0, 8, 0) };
        type.Items.Add("支出"); type.Items.Add("収入"); type.SelectedIndex = 0;
        var date = new DatePicker { SelectedDate = DateTime.Today, Width = 135, Margin = new Thickness(0, 0, 8, 0) };
        var category = new ComboBox { Width = 145, IsEditable = true, IsTextSearchEnabled = true, Margin = new Thickness(0, 0, 8, 0) };
        LoadCategories(category);
        var description = new TextBox { Width = 190, Height = 28, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "取引内容", Margin = new Thickness(0, 0, 8, 0) };
        var amount = new TextBox { Width = 120, Height = 28, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "金額（円）", Margin = new Thickness(0, 0, 8, 0) };
        firstRow.Children.Add(type); firstRow.Children.Add(date); firstRow.Children.Add(category);
        firstRow.Children.Add(description); firstRow.Children.Add(amount);
        var secondRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 7) };
        var counterparty = new TextBox { Width = 210, Height = 28, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "取引先（任意）", Margin = new Thickness(0, 0, 8, 0) };
        var memo = new TextBox { Width = 280, Height = 28, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "メモ（任意）", Margin = new Thickness(0, 0, 8, 0) };
        secondRow.Children.Add(counterparty); secondRow.Children.Add(memo);
        var actions = new WrapPanel();
        var save = new Button { Content = "新規登録", MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        var clear = new Button { Content = "入力クリア", MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        var edit = new Button { Content = "選択行を編集", MinWidth = 110, Margin = new Thickness(0, 0, 8, 0) };
        var delete = new Button { Content = "選択行を削除", MinWidth = 110, Margin = new Thickness(0, 0, 8, 0) };
        var manageCategories = new Button { Content = "勘定科目管理", MinWidth = 110 };
        actions.Children.Add(save); actions.Children.Add(clear); actions.Children.Add(edit);
        actions.Children.Add(delete); actions.Children.Add(manageCategories);
        editor.Children.Add(firstRow); editor.Children.Add(secondRow); editor.Children.Add(actions);
        DockPanel.SetDock(editor, Dock.Top); root.Children.Add(editor);

        var table = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false,
            SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow,
            AlternationCount = 2, HeadersVisibility = DataGridHeadersVisibility.Column };
        table.Columns.Add(new DataGridTextColumn { Header = "日付", Binding = new System.Windows.Data.Binding("EntryDate") { StringFormat = "yyyy/MM/dd" }, Width = 105 });
        table.Columns.Add(new DataGridTextColumn { Header = "区分", Binding = new System.Windows.Data.Binding("EntryType"), Width = 65 });
        table.Columns.Add(new DataGridTextColumn { Header = "勘定科目", Binding = new System.Windows.Data.Binding("Category"), Width = 115 });
        table.Columns.Add(new DataGridTextColumn { Header = "取引内容", Binding = new System.Windows.Data.Binding("Description"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        table.Columns.Add(new DataGridTextColumn { Header = "金額", Binding = new System.Windows.Data.Binding("AmountYen") { StringFormat = "N0 円" }, Width = 120 });
        table.Columns.Add(new DataGridTextColumn { Header = "取引先", Binding = new System.Windows.Data.Binding("Counterparty"), Width = 130 });
        table.Columns.Add(new DataGridTextColumn { Header = "メモ", Binding = new System.Windows.Data.Binding("Memo"), Width = 150 });
        root.Children.Add(table);
        long? editingId = null;
        void Refresh() => table.ItemsSource = _db.Recent();
        void ResetForm()
        {
            editingId = null; type.SelectedIndex = 0; date.SelectedDate = DateTime.Today;
            category.Text = "その他"; description.Clear(); amount.Clear(); counterparty.Clear();
            memo.Clear(); save.Content = "新規登録"; table.SelectedItem = null;
        }

        save.Click += (_, _) =>
        {
            if (!long.TryParse(amount.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var yen) || yen <= 0)
            { MessageBox.Show("金額は1以上の整数で入力してください。", "入力エラー", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            if (string.IsNullOrWhiteSpace(description.Text))
            { MessageBox.Show("取引内容を入力してください。", "入力エラー", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var categoryName = category.Text.Trim();
            if (categoryName.Length == 0)
            { MessageBox.Show("勘定科目を選択または入力してください。", "入力エラー", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            try
            {
                if (!_db.GetCategories().Contains(categoryName)) _db.AddCategory(categoryName);
                var entry = new AccountingEntry { Id = editingId ?? 0, EntryDate = date.SelectedDate ?? DateTime.Today,
                    EntryType = type.SelectedItem?.ToString() ?? "支出", Category = categoryName,
                    Description = description.Text.Trim(), AmountYen = yen,
                    Counterparty = counterparty.Text.Trim(), Memo = memo.Text.Trim() };
                if (editingId.HasValue) _db.Update(entry); else _db.Add(entry);
                LoadCategories(category); Refresh(); ResetForm();
            }
            catch (Exception ex) { MessageBox.Show($"保存に失敗しました。\n{ex.Message}", "保存エラー", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        clear.Click += (_, _) => ResetForm();
        edit.Click += (_, _) =>
        {
            if (table.SelectedItem is not AccountingEntry selected) { MessageBox.Show("編集する取引を一覧から選択してください。"); return; }
            editingId = selected.Id; type.SelectedItem = selected.EntryType; date.SelectedDate = selected.EntryDate;
            category.Text = selected.Category; description.Text = selected.Description;
            amount.Text = selected.AmountYen.ToString(CultureInfo.InvariantCulture);
            counterparty.Text = selected.Counterparty; memo.Text = selected.Memo; save.Content = "変更を保存";
        };
        delete.Click += (_, _) =>
        {
            if (table.SelectedItem is not AccountingEntry selected) { MessageBox.Show("削除する取引を一覧から選択してください。"); return; }
            if (MessageBox.Show($"「{selected.Description}」を削除しますか？この操作は取り消せません。",
                "取引の削除", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { _db.Delete(selected.Id); ResetForm(); Refresh(); }
            catch (Exception ex) { MessageBox.Show($"削除に失敗しました。\n{ex.Message}"); }
        };
        manageCategories.Click += (_, _) => { ShowCategoryManager(); LoadCategories(category); };
        Refresh(); SetPage("収入・支出", "取引の登録・編集・削除と勘定科目管理", root);
    }

    private void LoadCategories(ComboBox combo)
    {
        var current = combo.Text; combo.ItemsSource = _db.GetCategories(); combo.Text = current;
        if (string.IsNullOrWhiteSpace(combo.Text)) combo.Text = "その他";
    }

    private void ShowCategoryManager()
    {
        var window = new Window { Title = "勘定科目管理", Width = 420, Height = 500, MinWidth = 360,
            MinHeight = 400, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
            Background = Brushes.White, ResizeMode = ResizeMode.CanResize };
        var panel = new DockPanel { Margin = new Thickness(18) };
        var top = new StackPanel();
        var input = new TextBox { Height = 32, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "新しい勘定科目名" };
        var add = new Button { Content = "勘定科目を追加", Height = 32, Margin = new Thickness(0, 8, 0, 12) };
        top.Children.Add(new TextBlock { Text = "勘定科目", FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 12) });
        top.Children.Add(input); top.Children.Add(add); DockPanel.SetDock(top, Dock.Top); panel.Children.Add(top);
        var bottom = new Button { Content = "選択した科目を削除", Height = 34, Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(bottom, Dock.Bottom); panel.Children.Add(bottom);
        var list = new ListBox(); panel.Children.Add(list);
        void Refresh() => list.ItemsSource = _db.GetCategories();
        add.Click += (_, _) => { try { _db.AddCategory(input.Text); input.Clear(); Refresh(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "追加できません", MessageBoxButton.OK, MessageBoxImage.Warning); } };
        bottom.Click += (_, _) =>
        {
            if (list.SelectedItem is not string selected) { MessageBox.Show("削除する勘定科目を選択してください。"); return; }
            if (!_db.DeleteCategory(selected)) { MessageBox.Show("この科目を使用している取引があるため削除できません。"); return; }
            Refresh();
        };
        Refresh(); window.Content = panel; window.ShowDialog();
    }

    private void LedgerReports()
    {
        var root = new DockPanel();
        var controls = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        var from = new DatePicker { SelectedDate = new DateTime(DateTime.Today.Year, 1, 1), Width = 135, Margin = new Thickness(0, 0, 8, 0) };
        var to = new DatePicker { SelectedDate = DateTime.Today, Width = 135, Margin = new Thickness(0, 0, 8, 0) };
        var account = new ComboBox { Width = 170, Margin = new Thickness(0, 0, 8, 0) };
        var refresh = new Button { Content = "表示を更新", MinWidth = 100 };
        controls.Children.Add(new TextBlock { Text = "期間：", VerticalAlignment = VerticalAlignment.Center });
        controls.Children.Add(from); controls.Children.Add(new TextBlock { Text = "～", VerticalAlignment = VerticalAlignment.Center });
        controls.Children.Add(to); controls.Children.Add(new TextBlock { Text = "勘定科目：", VerticalAlignment = VerticalAlignment.Center });
        controls.Children.Add(account); controls.Children.Add(refresh);
        DockPanel.SetDock(controls, Dock.Top); root.Children.Add(controls);

        var tabs = new TabControl();
        var journalGrid = CreateReportGrid(
            ("日付", "Date", "yyyy/MM/dd"), ("No.", "EntryId", "N0"),
            ("取引内容", "Description", null), ("借方", "DebitAccount", null),
            ("貸方", "CreditAccount", null), ("金額", "AmountYen", "N0 円"),
            ("取引先", "Counterparty", null), ("メモ", "Memo", null));
        var ledgerGrid = CreateReportGrid(
            ("日付", "Date", "yyyy/MM/dd"), ("No.", "EntryId", "N0"),
            ("取引内容", "Description", null), ("相手科目（借方）", "DebitAccount", null),
            ("相手科目（貸方）", "CreditAccount", null), ("借方金額", "DebitYen", "N0 円"),
            ("貸方金額", "CreditYen", "N0 円"), ("残高", "BalanceYen", "N0 円"));
        var trialGrid = CreateReportGrid(
            ("勘定科目", "Account", null), ("借方合計", "DebitTotal", "N0 円"),
            ("貸方合計", "CreditTotal", "N0 円"), ("借方残高", "DebitBalance", "N0 円"),
            ("貸方残高", "CreditBalance", "N0 円"));

        tabs.Items.Add(new TabItem { Header = "仕訳帳", Content = journalGrid });
        tabs.Items.Add(new TabItem { Header = "総勘定元帳", Content = ledgerGrid });
        tabs.Items.Add(new TabItem { Header = "試算表", Content = trialGrid });
        root.Children.Add(tabs);

        void Refresh()
        {
            if (from.SelectedDate is not DateTime start || to.SelectedDate is not DateTime end || start > end)
            { MessageBox.Show("期間を正しく指定してください。", "期間エラー", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var accounts = _db.GetCategories().Concat(new[] { "現金" }).Distinct().OrderBy(x => x).ToList();
            var selected = account.SelectedItem?.ToString();
            account.ItemsSource = accounts;
            account.SelectedItem = selected != null && accounts.Contains(selected) ? selected : "現金";
            journalGrid.ItemsSource = _db.GetJournal(start, end);
            ledgerGrid.ItemsSource = _db.GetLedger(start, end, account.SelectedItem?.ToString() ?? "現金");
            trialGrid.ItemsSource = _db.GetTrialBalance(start, end);
        }
        refresh.Click += (_, _) => Refresh();
        account.SelectionChanged += (_, _) =>
        {
            if (from.SelectedDate is DateTime start && to.SelectedDate is DateTime end && start <= end && account.SelectedItem is string selected)
                ledgerGrid.ItemsSource = _db.GetLedger(start, end, selected);
        };
        Refresh();
        SetPage("帳簿・レポート", "仕訳帳・総勘定元帳・試算表", root);
    }

    private static DataGrid CreateReportGrid(params (string Header, string Path, string? Format)[] columns)
    {
        var grid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false,
            SelectionMode = DataGridSelectionMode.Single, HeadersVisibility = DataGridHeadersVisibility.Column,
            AlternationCount = 2 };
        foreach (var column in columns)
            grid.Columns.Add(new DataGridTextColumn { Header = column.Header,
                Binding = new System.Windows.Data.Binding(column.Path) { StringFormat = column.Format },
                Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        return grid;
    }

    private void PayrollManagement()
    {
        var year = DateTime.Today.Year;
        var tabs = new TabControl();

        // 従業員管理
        var employeePanel = new DockPanel { Margin = new Thickness(8) };
        var employeeEditor = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        employeeEditor.Children.Add(new TextBlock { Text = "従業員の登録", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        var employeeInputs = new WrapPanel();
        var employeeName = new TextBox { Width = 180, Height = 30, Margin = new Thickness(0, 0, 8, 8), ToolTip = "氏名" };
        var department = new TextBox { Width = 150, Height = 30, Margin = new Thickness(0, 0, 8, 8), ToolTip = "部署・所属（任意）" };
        var monthlySalary = new TextBox { Width = 140, Height = 30, Margin = new Thickness(0, 0, 8, 8), ToolTip = "月額基本給（円）" };
        var addEmployee = new Button { Content = "従業員を登録", MinWidth = 110, Height = 30, Margin = new Thickness(0, 0, 8, 8) };
        employeeInputs.Children.Add(employeeName); employeeInputs.Children.Add(department);
        employeeInputs.Children.Add(monthlySalary); employeeInputs.Children.Add(addEmployee);
        employeeEditor.Children.Add(employeeInputs);
        DockPanel.SetDock(employeeEditor, Dock.Top); employeePanel.Children.Add(employeeEditor);
        var employeeGrid = CreateReportGrid(("ID", "Id", "N0"), ("氏名", "Name", null),
            ("部署", "Department", null), ("月額基本給", "MonthlySalaryYen", "N0 円"), ("在籍", "IsActive", null));
        employeePanel.Children.Add(employeeGrid);
        void RefreshEmployees()
        {
            employeeGrid.ItemsSource = _payroll.GetEmployees();
        }
        addEmployee.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(employeeName.Text) ||
                !long.TryParse(monthlySalary.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var salary) || salary < 0)
            {
                MessageBox.Show("氏名と0以上の月額基本給を入力してください。", "入力エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                _payroll.AddEmployee(employeeName.Text, department.Text, salary);
                employeeName.Clear(); department.Clear(); monthlySalary.Clear(); RefreshEmployees();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "登録失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        var employeeActions = new Button { Content = "選択従業員の在籍／退職を切替", Height = 32, Margin = new Thickness(0, 10, 0, 0) };
        employeeActions.Click += (_, _) =>
        {
            if (employeeGrid.SelectedItem is not EmployeeRecord selected)
            { MessageBox.Show("従業員を選択してください。"); return; }
            try { _payroll.SetEmployeeActive(selected.Id, !selected.IsActive); RefreshEmployees(); }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        };
        DockPanel.SetDock(employeeActions, Dock.Bottom); employeePanel.Children.Add(employeeActions);
        RefreshEmployees();
        tabs.Items.Add(new TabItem { Header = "従業員管理", Content = employeePanel });

        // 給与計算・明細
        var payrollPanel = new DockPanel { Margin = new Thickness(8) };
        var payrollEditor = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        payrollEditor.Children.Add(new TextBlock { Text = "給与明細の登録", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        var payrollInputs = new WrapPanel();
        var employeeSelect = new ComboBox { Width = 180, Height = 30, Margin = new Thickness(0, 0, 8, 8), DisplayMemberPath = "Name", SelectedValuePath = "Id" };
        var payPeriod = new TextBox { Width = 95, Height = 30, Text = DateTime.Today.ToString("yyyy-MM"), Margin = new Thickness(0, 0, 8, 8), ToolTip = "対象月 YYYY-MM" };
        var paymentDate = new DatePicker { Width = 135, SelectedDate = DateTime.Today, Margin = new Thickness(0, 0, 8, 8) };
        TextBox AmountBox(string tip) => new() { Width = 115, Height = 30, Margin = new Thickness(0, 0, 8, 8), ToolTip = tip };
        var gross = AmountBox("総支給額（円）");
        var socialInsurance = AmountBox("社会保険料（円）");
        var withholding = AmountBox("源泉徴収税額（円・確認値）");
        var otherDeductions = AmountBox("その他控除（円）");
        var addPayroll = new Button { Content = "給与明細を保存", MinWidth = 120, Height = 30, Margin = new Thickness(0, 0, 8, 8) };
        foreach (var control in new UIElement[] { employeeSelect, payPeriod, paymentDate, gross, socialInsurance, withholding, otherDeductions, addPayroll })
            payrollInputs.Children.Add(control);
        payrollEditor.Children.Add(payrollInputs);
        payrollEditor.Children.Add(new TextBlock { Text = "手取り額は総支給額から各控除を差し引いて算出します。源泉徴収税額・社会保険料は法定額を自動推定せず、給与計算資料で確認した金額を入力してください。",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8) });
        DockPanel.SetDock(payrollEditor, Dock.Top); payrollPanel.Children.Add(payrollEditor);
        var payrollGrid = CreateReportGrid(("支給日", "PaymentDate", "yyyy/MM/dd"), ("対象月", "PayPeriod", null),
            ("従業員", "EmployeeName", null), ("総支給", "GrossYen", "N0 円"),
            ("社会保険", "SocialInsuranceYen", "N0 円"), ("源泉税", "WithholdingTaxYen", "N0 円"),
            ("その他控除", "OtherDeductionsYen", "N0 円"), ("差引支給", "NetYen", "N0 円"));
        var payrollActions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        var updatePayroll = new Button { Content = "選択明細を編集内容で更新", Height = 32, Margin = new Thickness(0, 0, 8, 0) };
        var deletePayroll = new Button { Content = "選択明細を削除", Height = 32, Margin = new Thickness(0, 0, 8, 0) };
        var payrollSummary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), Foreground = Brushes.DimGray };
        payrollPanel.Children.Add(payrollSummary);
        DockPanel.SetDock(payrollSummary, Dock.Top);
        payrollActions.Children.Add(updatePayroll);
        payrollActions.Children.Add(deletePayroll);
        DockPanel.SetDock(payrollActions, Dock.Bottom);
        payrollPanel.Children.Add(payrollActions);
        payrollPanel.Children.Add(payrollGrid);
        void RefreshPayroll()
        {
            employeeSelect.ItemsSource = _payroll.GetEmployees(false);
            payrollGrid.ItemsSource = _payroll.GetPayrolls(year);
            var summaries = _payroll.GetPayrollMonthlySummary(year);
            var grossTotal = summaries.Sum(x => x.GrossYen);
            var netTotal = summaries.Sum(x => x.NetYen);
            payrollSummary.Text = $"{year}年集計：総支給 {grossTotal:N0}円 ／ 差引支給 {netTotal:N0}円 ／ {summaries.Sum(x => x.Count)}件" +
                (summaries.Count == 0 ? "（データなし）" : Environment.NewLine + string.Join("　", summaries.Select(x => $"{x.PayPeriod}: {x.GrossYen:N0}円 / 手取り{x.NetYen:N0}円")));
        }
        void FillPayrollEditor(PayrollRecord selected)
        {
            employeeSelect.SelectedValue = selected.EmployeeId;
            payPeriod.Text = selected.PayPeriod;
            paymentDate.SelectedDate = selected.PaymentDate;
            gross.Text = selected.GrossYen.ToString(CultureInfo.InvariantCulture);
            socialInsurance.Text = selected.SocialInsuranceYen.ToString(CultureInfo.InvariantCulture);
            withholding.Text = selected.WithholdingTaxYen.ToString(CultureInfo.InvariantCulture);
            otherDeductions.Text = selected.OtherDeductionsYen.ToString(CultureInfo.InvariantCulture);
        }
        payrollGrid.SelectionChanged += (_, _) =>
        {
            if (payrollGrid.SelectedItem is PayrollRecord selected) FillPayrollEditor(selected);
        };
        updatePayroll.Click += (_, _) =>
        {
            if (payrollGrid.SelectedItem is not PayrollRecord selected ||
                employeeSelect.SelectedValue is not long employeeId || paymentDate.SelectedDate is not DateTime paid ||
                !long.TryParse(gross.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var g) ||
                !long.TryParse(socialInsurance.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var si) ||
                !long.TryParse(withholding.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tax) ||
                !long.TryParse(otherDeductions.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var other))
            { MessageBox.Show("一覧から給与明細を選択し、各項目を正しく入力してください。"); return; }
            try { _payroll.UpdatePayroll(selected.Id, employeeId, payPeriod.Text.Trim(), paid, g, si, tax, other); RefreshPayroll(); MessageBox.Show("給与明細を更新しました。"); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "更新失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        deletePayroll.Click += (_, _) =>
        {
            if (payrollGrid.SelectedItem is not PayrollRecord selected) { MessageBox.Show("削除する給与明細を選択してください。"); return; }
            if (MessageBox.Show($"{selected.EmployeeName}・{selected.PayPeriod}の給与明細を削除しますか？", "削除確認",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { _payroll.DeletePayroll(selected.Id); RefreshPayroll(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "削除失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        addPayroll.Click += (_, _) =>
        {
            if (employeeSelect.SelectedValue is not long employeeId ||
                paymentDate.SelectedDate is not DateTime paid ||
                !long.TryParse(gross.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var g) ||
                !long.TryParse(socialInsurance.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var si) ||
                !long.TryParse(withholding.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tax) ||
                !long.TryParse(otherDeductions.Text.Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var other))
            {
                MessageBox.Show("従業員・支給日・各金額を正しく入力してください。金額欄は0以上の整数です。", "入力エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                _payroll.AddPayroll(employeeId, payPeriod.Text.Trim(), paid, g, si, tax, other);
                gross.Clear(); socialInsurance.Clear(); withholding.Clear(); otherDeductions.Clear();
                RefreshPayroll();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "給与登録失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        RefreshPayroll();
        tabs.Items.Add(new TabItem { Header = "給与明細", Content = payrollPanel });

        // 年末調整の入力・精算記録
        var yearEndPanel = new DockPanel { Margin = new Thickness(8) };
        var yearEndEditor = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        yearEndEditor.Children.Add(new TextBlock { Text = "年末調整データ", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        var yearEndInputs = new WrapPanel();
        var yearEndEmployee = new ComboBox { Width = 180, Height = 30, Margin = new Thickness(0, 0, 8, 8), DisplayMemberPath = "Name", SelectedValuePath = "Id" };
        var taxYear = new TextBox { Width = 75, Height = 30, Text = year.ToString(), Margin = new Thickness(0, 0, 8, 8), ToolTip = "対象年" };
        TextBox YearEndAmount(string tip) => new() { Width = 125, Height = 30, Margin = new Thickness(0, 0, 8, 8), ToolTip = tip };
        var annualSalary = YearEndAmount("年間給与収入（円）");
        var confirmedAnnualTax = YearEndAmount("確認済み年税額（円）");
        var totalWithheld = YearEndAmount("年間源泉徴収合計（円）");
        var insuranceDeduction = YearEndAmount("保険料控除額（円）");
        var dependents = new TextBox { Width = 75, Height = 30, Margin = new Thickness(0, 0, 8, 8), ToolTip = "扶養人数" };
        var yearEndNote = new TextBox { Width = 180, Height = 30, Margin = new Thickness(0, 0, 8, 8), ToolTip = "確認メモ（任意）" };
        var importPayrollTotals = new Button { Content = "給与データから年間金額を集計", MinWidth = 190, Height = 30, Margin = new Thickness(0, 0, 8, 8) };
        var saveYearEnd = new Button { Content = "年末調整データを保存", MinWidth = 150, Height = 30, Margin = new Thickness(0, 0, 8, 8) };
        var previewWithholding = new Button { Content = "源泉徴収票プレビュー", MinWidth = 155, Height = 30, Margin = new Thickness(0, 0, 8, 8) };
        foreach (var control in new UIElement[] { yearEndEmployee, taxYear, annualSalary, confirmedAnnualTax, totalWithheld, insuranceDeduction, dependents, yearEndNote, importPayrollTotals, saveYearEnd, previewWithholding })
            yearEndInputs.Children.Add(control);
        yearEndEditor.Children.Add(yearEndInputs);
        yearEndEditor.Children.Add(new TextBlock { Text = "確認済み年税額を入力して、年間源泉徴収額との差額を記録します。正の差額は追加徴収、負の差額は還付方向です。税額自体の算出・控除判定・申告書作成はこの段階では行いません。",
            TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8) });
        DockPanel.SetDock(yearEndEditor, Dock.Top); yearEndPanel.Children.Add(yearEndEditor);
        var yearEndGrid = CreateReportGrid(("従業員", "EmployeeName", null), ("対象年", "TaxYear", null),
            ("年間給与", "AnnualSalaryYen", "N0 円"), ("確認済み年税額", "ConfirmedAnnualTaxYen", "N0 円"),
            ("源泉徴収合計", "TotalWithheldYen", "N0 円"), ("保険料控除", "InsuranceDeductionYen", "N0 円"),
            ("扶養人数", "DependentCount", "N0"), ("精算差額", "AdjustmentYen", "N0 円"), ("メモ", "Note", null));
        yearEndPanel.Children.Add(yearEndGrid);
        void RefreshYearEnd()
        {
            yearEndEmployee.ItemsSource = _payroll.GetEmployees(false);
            if (int.TryParse(taxYear.Text, out var selectedYear))
                yearEndGrid.ItemsSource = _payroll.GetYearEndRecords(selectedYear);
        }
        importPayrollTotals.Click += (_, _) =>
        {
            if (yearEndEmployee.SelectedValue is not long employeeId ||
                !int.TryParse(taxYear.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var selectedYear) ||
                selectedYear < 2000 || selectedYear > 2100)
            {
                MessageBox.Show("従業員と対象年を選択してください。", "入力確認", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                var totals = _payroll.GetPayrollAnnualTotals(employeeId, selectedYear);
                if (totals.PayrollCount == 0)
                {
                    MessageBox.Show($"{selectedYear}年の給与明細は登録されていません。", "集計結果", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                annualSalary.Text = totals.GrossYen.ToString(CultureInfo.InvariantCulture);
                totalWithheld.Text = totals.WithholdingTaxYen.ToString(CultureInfo.InvariantCulture);
                MessageBox.Show($"{selectedYear}年の給与明細 {totals.PayrollCount}件を集計しました。\\n年間給与収入：{totals.GrossYen:N0}円\\n源泉徴収税額合計：{totals.WithholdingTaxYen:N0}円\\n社会保険料控除の入力欄は自動変更していません。別途、控除証明書等で確認してください。",
                    "給与データ集計", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "集計失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        previewWithholding.Click += (_, _) =>
        {
            if (yearEndEmployee.SelectedValue is not long employeeId ||
                !int.TryParse(taxYear.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var selectedYear) ||
                selectedYear < 2000 || selectedYear > 2100)
            {
                MessageBox.Show("従業員と対象年を選択してください。", "入力確認", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var employee = _payroll.GetEmployees().FirstOrDefault(x => x.Id == employeeId);
                var record = _payroll.GetYearEndRecord(employeeId, selectedYear);
                if (employee is null || record is null)
                {
                    MessageBox.Show("先に年末調整データを保存してください。", "プレビュー不可", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var missing = new[]
                {
                    "支払者の所在地・名称・法人番号",
                    "受給者の住所・生年月日・個人番号",
                    "職種・役職、支払を受ける者の区分",
                    "給与所得控除後の金額・所得控除の額の合計額",
                    "配偶者・扶養親族の氏名、個人番号、生年月日、区分",
                    "社会保険料等の金額の内訳、生命保険料・地震保険料等の内訳",
                    "住宅借入金等特別控除の額・摘要・支払者確認情報"
                };
                var adjustmentText = record.AdjustmentYen > 0
                    ? $"追加徴収方向 {record.AdjustmentYen:N0} 円"
                    : record.AdjustmentYen < 0
                        ? $"還付方向 {Math.Abs(record.AdjustmentYen):N0} 円"
                        : "差額なし";
                var previewText =
                    $"源泉徴収票 作成準備プレビュー（{selectedYear}年分）\n" +
                    $"【受給者情報】\n氏名：{record.EmployeeName}\n所属：{employee.Department}\n" +
                    $"【年末調整・給与集計】\n年間給与収入：{record.AnnualSalaryYen:N0} 円\n" +
                    $"年間源泉徴収税額：{record.TotalWithheldYen:N0} 円\n" +
                    $"確認済み年税額：{record.ConfirmedAnnualTaxYen:N0} 円\n" +
                    $"年末調整差額：{adjustmentText}\n" +
                    $"保険料控除入力額：{record.InsuranceDeductionYen:N0} 円\n扶養人数入力値：{record.DependentCount} 人\n" +
                    $"確認メモ：{(string.IsNullOrWhiteSpace(record.Note) ? "（なし）" : record.Note)}\n\n" +
                    "【未登録・未確認の項目】\n" + string.Join("\n", missing.Select(x => "・" + x)) +
                    "\n\n注意：これは登録済みデータの確認用プレビューです。国税庁の法定様式そのものではなく、税額計算・控除判定・提出用帳票としての正確性を保証しません。";
                var previewWindow = new Window
                {
                    Title = $"源泉徴収票プレビュー - {record.EmployeeName} ({selectedYear}年)",
                    Owner = this,
                    Width = 720,
                    Height = 760,
                    MinWidth = 560,
                    MinHeight = 500,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Content = new StackPanel { Orientation = Orientation.Vertical
                    {
                        Margin = new Thickness(16),
                        Children =
                        {
                            new TextBlock
                            {
                                Text = "作成準備用・未提出",
                                FontSize = 16,
                                FontWeight = FontWeights.Bold,
                                Foreground = Brushes.DarkOrange,
                                Margin = new Thickness(0, 0, 0, 12)
                            },
                            new TextBox
                            {
                                Text = previewText,
                                IsReadOnly = true,
                                AcceptsReturn = true,
                                TextWrapping = TextWrapping.Wrap,
                                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                                FontFamily = new System.Windows.Media.FontFamily("Yu Gothic UI"),
                                FontSize = 14,
                                Padding = new Thickness(12)
                            }
                        }
                    }
                };
                previewWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "プレビュー作成失敗", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };

        saveYearEnd.Click += (_, _) =>
        {
            if (yearEndEmployee.SelectedValue is not long employeeId ||
                !int.TryParse(taxYear.Text.Trim(), out var selectedYear) || selectedYear < 2000 || selectedYear > 2100 ||
                !long.TryParse(annualSalary.Text.Replace(",", "").Trim(), out var salary) ||
                !long.TryParse(confirmedAnnualTax.Text.Replace(",", "").Trim(), out var tax) ||
                !long.TryParse(totalWithheld.Text.Replace(",", "").Trim(), out var withheld) ||
                !long.TryParse(insuranceDeduction.Text.Replace(",", "").Trim(), out var insurance) ||
                !int.TryParse(dependents.Text.Trim(), out var dependentCount))
            {
                MessageBox.Show("対象従業員・対象年・金額・扶養人数を正しく入力してください。", "入力エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                _payroll.SaveYearEnd(employeeId, selectedYear, salary, tax, withheld, insurance, dependentCount, yearEndNote.Text);
                RefreshYearEnd();
                MessageBox.Show("年末調整データを保存しました。税額の正確性は入力元資料で確認してください。", "保存完了", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "保存失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        taxYear.TextChanged += (_, _) => RefreshYearEnd();
        RefreshYearEnd();
        tabs.Items.Add(new TabItem { Header = "年末調整", Content = yearEndPanel });

        SetPage("給与・年末調整", $"{_profile.ToJapanese()}向け｜従業員・給与明細・年末調整データ", tabs);
    }

    private void Planned(string title, string description)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = "この機能は開発対象です", FontSize = 20,
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) });
        panel.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray });
        panel.Children.Add(new TextBlock { Text = "税制・申告書様式は対象年度ごとに更新し、計算ロジックと検証テストを実装してから提供します。現在は税額を確定する機能ではありません。",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 0) });
        SetPage(title, $"{_profile.ToJapanese()}向け", panel);
    }

    private void Dashboard_Click(object s, RoutedEventArgs e) => Dashboard();
    private void Entries_Click(object s, RoutedEventArgs e) => Entries();
    private void YearEnd_Click(object s, RoutedEventArgs e) => PayrollManagement();
    private void Tax_Click(object s, RoutedEventArgs e) => Planned("確定申告・法人税", "個人の確定申告、個人事業主の青色・白色申告、法人税等の申告準備を対象にします。");
    private void Reports_Click(object s, RoutedEventArgs e) => LedgerReports();
    private void Backup_Click(object s, RoutedEventArgs e) => DataManagement();

    private void DataManagement()
    {
        var panel = new StackPanel { MaxWidth = 620 };
        var info = new TextBlock
        {
            Text = "データベースはこのPCのユーザーデータ領域に保存されています。バックアップは別の場所に保存し、復元前には現在のデータも自動退避します。",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16)
        };
        panel.Children.Add(info);
        var backup = new Button { Content = "今すぐバックアップ", Height = 36, Margin = new Thickness(0, 0, 0, 8) };
        var restore = new Button { Content = "バックアップから復元", Height = 36, Margin = new Thickness(0, 0, 0, 18) };
        var csv = new Button { Content = "CSVにエクスポート", Height = 36, Margin = new Thickness(0, 0, 0, 8) };
        var excel = new Button { Content = "Excel（.xlsx）にエクスポート", Height = 36, Margin = new Thickness(0, 0, 0, 8) };
        var pdf = new Button { Content = "PDFにエクスポート", Height = 36 };
        panel.Children.Add(backup); panel.Children.Add(restore);
        panel.Children.Add(new TextBlock { Text = "取引データの出力", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 10) });
        panel.Children.Add(csv); panel.Children.Add(excel); panel.Children.Add(pdf);

        backup.Click += (_, _) =>
        {
            var dialog = new SaveFileDialog { Title = "バックアップを保存", Filter = "SQLiteデータベース (*.db)|*.db", FileName = $"keiri-backup-{DateTime.Now:yyyyMMdd-HHmmss}.db" };
            if (dialog.ShowDialog(this) != true) return;
            try { DataManagementService.CreateBackup(dialog.FileName); MessageBox.Show("バックアップを保存しました。", "完了", MessageBoxButton.OK, MessageBoxImage.Information); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "バックアップ失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        restore.Click += (_, _) =>
        {
            var dialog = new OpenFileDialog { Title = "復元するバックアップを選択", Filter = "SQLiteデータベース (*.db)|*.db|すべてのファイル (*.*)|*.*" };
            if (dialog.ShowDialog(this) != true) return;
            if (MessageBox.Show("現在の会計データをバックアップファイルの内容で置き換えます。復元前のデータは自動退避されます。続行しますか？",
                "復元の確認", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                var safety = DataManagementService.RestoreBackup(dialog.FileName);
                MessageBox.Show($"復元が完了しました。\n復元前データの退避先：\n{safety}", "復元完了", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "復元失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        };
        void Export(string extension, string filter, Action<IEnumerable<AccountingEntry>, string> action)
        {
            var dialog = new SaveFileDialog { Filter = filter, FileName = $"keiri-entries-{DateTime.Now:yyyyMMdd}.{extension}" };
            if (dialog.ShowDialog(this) != true) return;
            try { action(_db.Recent(10000).OrderBy(x => x.EntryDate).ThenBy(x => x.Id), dialog.FileName); MessageBox.Show("エクスポートが完了しました。", "完了", MessageBoxButton.OK, MessageBoxImage.Information); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "出力失敗", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
        csv.Click += (_, _) => Export("csv", "CSVファイル (*.csv)|*.csv", DataManagementService.ExportCsv);
        excel.Click += (_, _) => Export("xlsx", "Excelブック (*.xlsx)|*.xlsx", DataManagementService.ExportExcel);
        pdf.Click += (_, _) => Export("pdf", "PDFファイル (*.pdf)|*.pdf", DataManagementService.ExportPdf);
        SetPage("バックアップ・データ出力", "バックアップ・復元・CSV／Excel／PDF出力", panel);
    }
}
