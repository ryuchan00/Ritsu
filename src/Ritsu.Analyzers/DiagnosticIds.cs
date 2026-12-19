namespace Ritsu.Analyzers;

/// <summary>
/// 診断 ID の一覧。ルールを追加したらここに足す。
/// 接頭辞でカテゴリを分ける（TIME = 時刻関連）。
/// </summary>
public static class DiagnosticIds
{
    /// <summary>時刻型を定数で生成している（new DateTime(2022, 2, 2) など）。</summary>
    public const string HardcodedTime = "TIME001";

    /// <summary>現在時刻の時・分・曜日などを定数と比較している（マスタデータで持つべき値）。</summary>
    public const string TimeCompareWithLiteral = "TIME002";

    /// <summary>時刻・日付の形をした文字列リテラル（"18:00", "2025/1/1" など）。</summary>
    public const string TimeStringLiteral = "TIME003";

    /// <summary>「その日の◯時」を定数で組み立てている（DateTime.Today.AddHours(18) など）。</summary>
    public const string TimeOfDayFromConstant = "TIME004";
}

internal static class Categories
{
    public const string Maintainability = "Maintainability";
}
