using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using KeiriCom.Models;
using KeiriCom.Services;
namespace KeiriCom;
public partial class MainWindow : Window
{
    private readonly AccountingDatabase _db = new();
    private TaxpayerType _profile = TaxpayerType.Individual;
    public MainWindow() { InitializeComponent(); Dashboard(); }
    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ProfileCombo.SelectedItem is not ComboBoxItem item ||
            !Enum.TryParse<TaxpayerType>(item.Tag?.ToString(), out var value)) return;
        _profile = value; Dashboard();
    }
    private void SetPage(string title, string subtitle, UIElement view)
    { PageTitle.Text=title; PageSubtitle.Text=subtitle; PageContent.Content=view; }
    private Border Card(string title, long yen) => new()
    {
        Background=Brushes.White, CornerRadius=new CornerRadius(10), Padding=new Thickness(18), Margin=new Thickness(0,0,12,0),
        Child=new StackPanel { Children={
            new TextBlock { Text=title, Foreground=Brushes.Gray },
            new TextBlock { Text=yen.ToString("N0")+" 円", FontSize=23, FontWeight=FontWeights.Bold, Margin=new Thickness(0,8,0,0) }
        }}
    };
    private void Dashboard()
    {
        var rows=_db.Recent();
        long income=rows.Where(x=>x.EntryType=="収入").Sum(x=>x.AmountYen);
        long expense=rows.Where(x=>x.EntryType=="支出").Sum(x=>x.AmountYen);
        var panel=new StackPanel();
        var metrics=new UniformGrid { Columns=3, Margin=new Thickness(0,0,0,20) };
        metrics.Children.Add(Card("収入合計",income)); metrics.Children.Add(Card("支出合計",expense)); metrics.Children.Add(Card("差引",income-expense));
        panel.Children.Add(metrics);
        panel.Children.Add(new TextBlock { Text=$"{_profile.ToJapanese()}向けワークスペース", FontSize=18, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,8,0,12) });
        panel.Children.Add(new TextBlock { Text="左側のメニューから取引記録や税務タスクを開けます。", Foreground=Brushes.DimGray });
        SetPage("ダッシュボード","会計状況の概要",panel);
    }
    private void Entries()
    {
        var root=new DockPanel();
        var form=new StackPanel { Orientation=Orientation.Horizontal };
        var type=new ComboBox { Width=90 }; type.Items.Add("支出"); type.Items.Add("収入"); type.SelectedIndex=0;
        var date=new DatePicker { SelectedDate=DateTime.Today, Width=135, Margin=new Thickness(0,5,10,10) };
        var category=new TextBox { Width=120, Text="その他" };
        var desc=new TextBox { Width=180, ToolTip="取引内容" };
        var amount=new TextBox { Width=120, ToolTip="金額（円）" };
        var add=new Button { Content="登録" };
        foreach (var c in new Control[]{type,date,category,desc,amount,add}) form.Children.Add(c);
        DockPanel.SetDock(form,Dock.Top); root.Children.Add(form);
        var table=new DataGrid { IsReadOnly=true, AutoGenerateColumns=true, CanUserAddRows=false };
        root.Children.Add(table);
        void Refresh() => table.ItemsSource=_db.Recent();
        add.Click += (_,_) =>
        {
            if (!long.TryParse(amount.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var yen) || yen<0)
            { MessageBox.Show("金額は0以上の整数で入力してください。"); return; }
            if (string.IsNullOrWhiteSpace(desc.Text))
            { MessageBox.Show("取引内容を入力してください。"); return; }
            _db.Add(new AccountingEntry { EntryDate=date.SelectedDate??DateTime.Today, EntryType=type.SelectedItem?.ToString()??"支出", Category=category.Text.Trim(), Description=desc.Text.Trim(), AmountYen=yen });
            amount.Clear(); desc.Clear(); Refresh();
        };
        Refresh(); SetPage("収入・支出","取引を登録します。データはこのPC内に保存されます。",root);
    }
    private void Planned(string title,string description)
    {
        var panel=new StackPanel();
        panel.Children.Add(new TextBlock { Text="この機能は開発対象です", FontSize=20, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,12) });
        panel.Children.Add(new TextBlock { Text=description, TextWrapping=TextWrapping.Wrap, Foreground=Brushes.DimGray });
        panel.Children.Add(new TextBlock { Text="税制・申告書様式は対象年度ごとに更新し、計算ロジックと検証テストを実装してから提供します。現在は税額を確定する機能ではありません。", TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,16,0,0) });
        SetPage(title,$"{_profile.ToJapanese()}向け",panel);
    }
    private void Dashboard_Click(object s,RoutedEventArgs e)=>Dashboard();
    private void Entries_Click(object s,RoutedEventArgs e)=>Entries();
    private void YearEnd_Click(object s,RoutedEventArgs e)=>Planned("年末調整","給与・扶養・保険料控除・申告書類の管理を実装予定です。");
    private void Tax_Click(object s,RoutedEventArgs e)=>Planned("確定申告・法人税","個人の確定申告、個人事業主の青色・白色申告、法人税等の申告準備を対象にします。");
    private void Reports_Click(object s,RoutedEventArgs e)=>Planned("帳簿・レポート","仕訳帳、総勘定元帳、試算表、収支レポート、CSV/PDF出力を実装予定です。");
    private void Backup_Click(object s,RoutedEventArgs e)=>Planned("バックアップ","データベースのバックアップ・復元を実装予定です。");
}
