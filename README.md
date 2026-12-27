# keiri.com

個人・個人事業主・法人・企業向けのWindows会計・税務デスクトップアプリです。

## 技術構成
- C# / .NET 8 / WPF
- SQLiteによるローカルデータ保存
- Windows x64向けEXEインストーラー（Inno Setup）
- GitHub ActionsによるビルドとGitHub Releasesへの配布

## 現在の実装
- 4種類の利用者区分の切り替え
- 収入・支出の登録
- SQLiteへのローカル保存
- ダッシュボードでの収入・支出集計
- Windows向けCIビルド定義とインストーラー定義

年末調整、確定申告・法人税、帳簿・レポート、バックアップは順次実装します。税額計算や申告書作成は、対象年度の法令・国税庁様式に基づく検証を行ってから有効化します。

## ローカルビルド
    dotnet restore src/KeiriCom/KeiriCom.csproj
    dotnet build src/KeiriCom/KeiriCom.csproj -c Release
    dotnet run --project src/KeiriCom/KeiriCom.csproj

## リリース
v* タグをpushすると、Windows x64向けアプリをpublishし、EXEインストーラー・更新ZIP・SHA256SUMSをGitHub Releaseへ添付します。

## データ保存先
%LOCALAPPDATA%\KeiriCom\accounting.db

## 注意
本アプリは開発中です。初期版は取引記録と集計を提供するもので、税額の確定、税務判断、e-Tax送信には対応していません。正式な税務用途に使う前に、対象年度の制度・計算式・帳票との照合と専門家レビューが必要です。
