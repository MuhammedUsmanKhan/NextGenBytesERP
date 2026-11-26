namespace NextGenBytes.ERP.Infrastructure.Payroll.Services.Readers;

public static class ZkTimeHelper
{
    public static DateTime DecodeZkTime(uint t)
    {
        uint second = t % 60;
        t /= 60;
        uint minute = t % 60;
        t /= 60;
        uint hour = t % 24;
        t /= 24;
        uint day = (t % 31) + 1;
        t /= 31;
        uint month = (t % 12) + 1;
        t /= 12;
        uint year = t + 2000;

        try
        {
            if (year < 2000 || year > 2099 || month < 1 || month > 12 || day < 1 || day > 31)
                return DateTime.MinValue;

            return new DateTime((int)year, (int)month, (int)day, (int)hour, (int)minute, (int)second);
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    public static uint EncodeZkTime(DateTime dt)
    {
        uint year = (uint)(dt.Year - 2000);
        uint month = (uint)(dt.Month - 1);
        uint day = (uint)(dt.Day - 1);
        uint hour = (uint)dt.Hour;
        uint minute = (uint)dt.Minute;
        uint second = (uint)dt.Second;

        uint t = year;
        t = t * 12 + month;
        t = t * 31 + day;
        t = t * 24 + hour;
        t = t * 60 + minute;
        t = t * 60 + second;
        return t;
    }
}
