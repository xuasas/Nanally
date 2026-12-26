using System;
using System.Globalization;

namespace VPet_Simulator.Windows.Interface;

/// <summary>
/// 节假日限定类型
/// </summary>
public enum HolidayType
{
    /// <summary>
    /// 不启用
    /// </summary>
    None,
    /// <summary>
    /// 中秋
    /// </summary>
    Mid_Autumn_Festival,
    /// <summary>
    /// 端午
    /// </summary>
    Dragon_Boat_Festival,
    /// <summary>
    /// 新年
    /// </summary>
    New_Years_Day,
    /// <summary>
    /// 春节
    /// </summary>
    Spring_Festival,
    /// <summary>
    /// 圣诞
    /// </summary>
    Christmas,
    /// <summary>
    /// 生日(玩家)
    /// </summary>
    Player_Birthday,
    /// <summary>
    /// 七夕
    /// </summary>
    Qixi_Festival
}

/// <summary>
/// 节假日与农历日期检查工具（从已移除的图库 Photo 类中保留）
/// </summary>
public static class HolidayHelper
{
    public static bool GetHolidayCheck(HolidayType holiday, int dateOffset, GameSave_v2 save)
    {
        DateTime now = DateTime.Now;
        switch (holiday)
        {
            case HolidayType.Mid_Autumn_Festival:
                if (CheckDate(GetLunarDate(8, 15), dateOffset))
                    return true;
                break;
            case HolidayType.Dragon_Boat_Festival:
                if (CheckDate(GetLunarDate(5, 5), dateOffset))
                    return true;
                break;
            case HolidayType.New_Years_Day:
                if (CheckDate(new DateTime(now.Year, 1, 1), dateOffset))
                    return true;
                break;
            case HolidayType.Spring_Festival:
                if (CheckDate(GetLunarDate(1, 1), dateOffset))
                    return true;
                break;
            case HolidayType.Christmas:
                if (CheckDate(new DateTime(now.Year, 12, 25), dateOffset))
                    return true;
                break;
            case HolidayType.Qixi_Festival:
                if (CheckDate(GetLunarDate(7, 7), dateOffset))
                    return true;
                break;
            case HolidayType.Player_Birthday: //玩家生日
                var bdt = save.GetDateTime("HostBDay");
                if (now.Month == bdt.Month && now.Day == bdt.Day)
                    return true;
                break;
            case HolidayType.None:
                return true;
        }
        return false;
    }

    public static bool CheckDate(DateTime date, int dateOffset)
    {
        var now = DateTime.Now;
        return date < now && date.AddDays(dateOffset) > now;
    }

    public static DateTime GetLunarDate(int month, int day)
    {
        ChineseLunisolarCalendar lunarCalendar = new ChineseLunisolarCalendar();
        return lunarCalendar.ToDateTime(DateTime.Now.Year, month, day, 0, 0, 0, 0);
    }
}
