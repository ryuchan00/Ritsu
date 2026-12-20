// A sample to see Ritsu at work. Run dotnet build to get a warning on each marked line.

var shop = new Shop();
Console.WriteLine(shop.IsOpen(DateTime.Now));                              // TIME005

class Shop
{
    const int OpenHour = 10;
    const string CloseTime = "18:00";                                      // TIME003
    static readonly DateTime CampaignStart = new(2025, 1, 1);              // TIME001

    public bool IsOpen(DateTime now)
    {
        if (now.DayOfWeek == DayOfWeek.Sunday) return false;               // TIME002
        if (now.Hour < OpenHour) return false;                             // TIME002

        var close = DateTime.Today.AddHours(18);                           // TIME004, TIME005
        var close2 = DateTime.Parse(CloseTime);                            // (reported as TIME003 on CloseTime)
        return now < close && now < close2 && now >= CampaignStart;
    }
}

// AI rules: habits that AI assistants leave behind.
// Expected: AI002 on the first comment, AI001 on the omitted-code comment, AI006 on name!,
// AI007 on the catch, AI004 on the pragma, AI005 on SuppressMessage, AI003 on the throw.
#nullable enable
class OrderService
{
    // In a real application, read the limit from configuration.
    const int Limit = 100;

    public int Count(string? name)
    {
        // ... existing code ...
        return name!.Length;
    }

    public int? Parse(string text)
    {
        try { return int.Parse(text); }
        catch (FormatException) { return null; }
    }

#pragma warning disable CS0168
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2201")]
    public void Cancel() => throw new NotImplementedException();
#pragma warning restore CS0168
}

// DOC001 twice on the next line: write <see cref="List{T}"/> instead.
/// <summary>Holds a List&lt;int&gt; of IDs.</summary>
class Ids
{
    public List<int> Values { get; } = new();
}

class Recovery
{
    public int AutoRecoveryMinutes { get; init; }

    public int Seconds() => AutoRecoveryMinutes * 60;                      // TIME007
    public string Label(DateTime at) => at.ToString("yyyy-MM-dd");         // TIME008
}

class Master
{
    public int OpenHour { get; init; }

    // Compared with a master data value, so nothing is reported
    public bool IsOpen(DateTime now) => now.Hour >= OpenHour;
}
