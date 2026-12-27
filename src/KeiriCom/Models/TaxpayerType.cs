namespace KeiriCom.Models;
public enum TaxpayerType { Individual, SoleProprietor, Corporation, Enterprise }
public static class TaxpayerTypeExtensions
{
    public static string ToJapanese(this TaxpayerType type) => type switch
    {
        TaxpayerType.Individual => "個人",
        TaxpayerType.SoleProprietor => "個人事業主",
        TaxpayerType.Corporation => "法人",
        TaxpayerType.Enterprise => "企業",
        _ => "未設定"
    };
}
