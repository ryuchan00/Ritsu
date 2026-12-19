// A sample to see Ritsu at work. Run dotnet build to get a warning on each marked line.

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
        var close2 = DateTime.Parse(CloseTime);                            // (reported as TIME003 on CloseTime)
        return now < close && now < close2 && now >= CampaignStart;
    }
}

class Master
{
    public int OpenHour { get; init; }

    // Compared with a master data value, so nothing is reported
    public bool IsOpen(DateTime now) => now.Hour >= OpenHour;
}
