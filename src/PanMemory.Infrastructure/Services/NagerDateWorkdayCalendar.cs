using System.Collections.Concurrent;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Services;

namespace PanMemory.Infrastructure.Services;

/// <summary>
/// 基于 Nager.Date 公共 REST API (https://date.nager.at) 的工作日历实现。
/// 免费、无需 LicenseKey，数据源与 Nager.Date NuGet 包一致。
/// 节假日按年缓存，避免重复请求。
/// </summary>
public class NagerDateWorkdayCalendar : IWorkdayCalendar
{
    private readonly ConcurrentDictionary<int, HashSet<DateOnly>> _holidayCache = new();
    private readonly HttpClient _http;
    private readonly ILogger<NagerDateWorkdayCalendar> _logger;

    public NagerDateWorkdayCalendar(HttpClient http, ILogger<NagerDateWorkdayCalendar> logger)
    {
        _http = http;
        _logger = logger;
    }

    public bool IsWorkday(DateTime date)
    {
        if (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday)
            return false;
        var holidays = GetHolidaysForYear(date.Year).GetAwaiter().GetResult();
        var dateOnly = DateOnly.FromDateTime(date);
        return !holidays.Contains(dateOnly);
    }

    public DateTime NextWorkday(DateTime from)
    {
        var d = from.AddDays(1);
        while (!IsWorkday(d))
        {
            d = d.AddDays(1);
        }
        return d;
    }

    private async Task<HashSet<DateOnly>> GetHolidaysForYear(int year)
    {
        if (_holidayCache.TryGetValue(year, out var cached))
            return cached;

        try
        {
            var url = $"https://date.nager.at/api/v3/publicholidays/{year}/CN";
            var list = await _http.GetFromJsonAsync<List<NagerHoliday>>(url);
            var set = new HashSet<DateOnly>();
            if (list != null)
            {
                foreach (var h in list)
                {
                    set.Add(DateOnly.FromDateTime(h.Date));
                }
            }
            _holidayCache[year] = set;
            return set;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch Nager.Date holidays for year {Year}", year);
            // 失败时缓存空集合避免反复请求；返回空意味着仅按周末判断
            var empty = new HashSet<DateOnly>();
            _holidayCache[year] = empty;
            return empty;
        }
    }

    private sealed class NagerHoliday
    {
        public DateTime Date { get; set; }
        public string LocalName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CountryCode { get; set; } = string.Empty;
        public bool Fixed { get; set; }
        public bool Global { get; set; }
        public string[]? Counties { get; set; }
        public int? LaunchYear { get; set; }
        public string[]? Types { get; set; }
    }
}
