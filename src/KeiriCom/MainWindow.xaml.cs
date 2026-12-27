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
    private void YearEnd_Click(object s, RoutedEventArgs e) => Planned("年末調整", "給与・扶養・保険料控除・申告書類の管理を実装予定です。");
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
