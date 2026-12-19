// Ritsu の動作確認用サンプル。dotnet build すると各行に警告が出る。

var shop = new Shop();
Console.WriteLine(shop.IsOpen(DateTime.Now));

class Shop
{
    const int OpenHour = 10;
    const string CloseTime = "18:00";                                      // TIME003
    static readonly DateTime CampaignStart = new(2025, 1, 1);              // TIME001

    public bool IsOpen(DateTime now)
    {
        if (now.DayOfWeek == DayOfWeek.Sunday) return false;               // TIME002
        if (now.Hour < OpenHour) return false;                             // TIME002

        var close = DateTime.Today.AddHours(18);                           // TIME004
        var close2 = DateTime.Parse(CloseTime);                            // （CloseTime 側で TIME003）
        return now < close && now < close2 && now >= CampaignStart;
    }
}

class Master
{
    public int OpenHour { get; init; }

    // マスタの値と比較しているので警告は出ない
    public bool IsOpen(DateTime now) => now.Hour >= OpenHour;
}
