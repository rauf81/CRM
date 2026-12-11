using System.Security.Claims;
using CrmApi.Models;

namespace CrmApi.Auth;

public static class CurrentUser
{
    public static int Id(this ClaimsPrincipal p) => int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public static bool IsAdmin(this ClaimsPrincipal p) => p.IsInRole(Roles.Admin);
}

/// <summary>Business rules shared by controllers and the dashboard.</summary>
public static class Rules
{
    // D-01: target of 24 WORKING hours (Mon-Fri). Weekend hours are not counted.
    public static bool IsOverdue(DateTime createdAtUtc, DateTime? lastContactedAt, DateTime nowUtc)
        => lastContactedAt is null && WorkingHoursBetween(createdAtUtc, nowUtc) > 24;

    public static double WorkingHoursBetween(DateTime fromUtc, DateTime toUtc)
    {
        if (toUtc <= fromUtc) return 0;
        double hours = 0;
        var cursor = fromUtc;
        while (cursor < toUtc)
        {
            var nextMidnight = cursor.Date.AddDays(1);
            var end = nextMidnight < toUtc ? nextMidnight : toUtc;
            if (cursor.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                hours += (end - cursor).TotalHours;
            cursor = end;
        }
        return hours;
    }
}
