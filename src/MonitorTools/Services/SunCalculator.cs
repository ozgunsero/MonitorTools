namespace MonitorTools.Services;

/// <summary>
/// Gün doğumu / batımı (resmî zenit 90.833°). "Almanac for Computers" algoritması;
/// orta enlemlerde birkaç dakika hassasiyet yeterlidir.
/// </summary>
public static class SunCalculator
{
    private const double Zenith = 90.833;

    public static (DateTime? Sunrise, DateTime? Sunset) Calculate(DateOnly date, double latitude, double longitude, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        return (Compute(date, latitude, longitude, rising: true, zone), Compute(date, latitude, longitude, rising: false, zone));
    }

    private static DateTime? Compute(DateOnly date, double latitude, double longitude, bool rising, TimeZoneInfo zone)
    {
        var dayOfYear = date.DayOfYear;
        var lngHour = longitude / 15.0;
        var t = dayOfYear + ((rising ? 6 : 18) - lngHour) / 24.0;

        var m = 0.9856 * t - 3.289;
        var l = Normalize(m + 1.916 * Sin(m) + 0.020 * Sin(2 * m) + 282.634, 360);

        var ra = Normalize(Atan(0.91764 * Tan(l)), 360);
        ra += Math.Floor(l / 90) * 90 - Math.Floor(ra / 90) * 90;
        ra /= 15;

        var sinDec = 0.39782 * Sin(l);
        var cosDec = Math.Cos(Math.Asin(sinDec));
        var cosH = (Cos(Zenith) - sinDec * Sin(latitude)) / (cosDec * Cos(latitude));
        if (cosH is > 1 or < -1)
            return null; // kutup gündüzü / gecesi

        var h = (rising ? 360 - Acos(cosH) : Acos(cosH)) / 15;
        var localMean = h + ra - 0.06571 * t - 6.622;
        var ut = Normalize(localMean - lngHour, 24);

        var utc = new DateTime(date.Year, date.Month, date.Day, 0, 0, 0, DateTimeKind.Utc).AddHours(ut);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);

        // UT gün sınırını aştıysa yerel tarih kayabilir; istenen güne geri getir.
        var shift = date.DayNumber - DateOnly.FromDateTime(local).DayNumber;
        return local.AddDays(shift);
    }

    private static double Normalize(double value, double range) => (value % range + range) % range;

    private static double Sin(double degrees) => Math.Sin(degrees * Math.PI / 180);

    private static double Cos(double degrees) => Math.Cos(degrees * Math.PI / 180);

    private static double Tan(double degrees) => Math.Tan(degrees * Math.PI / 180);

    private static double Atan(double x) => Math.Atan(x) * 180 / Math.PI;

    private static double Acos(double x) => Math.Acos(x) * 180 / Math.PI;
}
