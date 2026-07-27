using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Services;

namespace PanMemory.Domain.Tests.Services;

/// <summary>
/// 用于测试的简易 HttpMessageHandler，按 URL 返回预设 JSON。
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<Uri, string?> _responder;

    public FakeHttpMessageHandler(Func<Uri, string?> responder)
    {
        _responder = responder;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.RequestUri != null ? _responder(request.RequestUri) : null;
        var resp = new HttpResponseMessage(body == null ? HttpStatusCode.NotFound : HttpStatusCode.OK)
        {
            Content = new StringContent(body ?? string.Empty, System.Text.Encoding.UTF8, "application/json")
        };
        return Task.FromResult(resp);
    }
}

public class NagerDateWorkdayCalendarTests
{
    private static IWorkdayCalendar CreateCalendar(Func<Uri, string?> responder)
    {
        var handler = new FakeHttpMessageHandler(responder);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://date.nager.at") };
        var logger = new Microsoft.Extensions.Logging.LoggerFactory().CreateLogger<NagerDateWorkdayCalendar>();
        return new NagerDateWorkdayCalendar(http, logger);
    }

    private static string HolidayJson(params (int year, int month, int day, string name)[] holidays)
    {
        var list = holidays.Select(h => new
        {
            date = $"{h.year:0000}-{h.month:00}-{h.day:00}",
            localName = h.name,
            name = h.name,
            countryCode = "CN",
            fixed_ = true,
            global = true,
            counties = Array.Empty<string?>(),
            launchYear = (int?)null,
            types = new[] { "Public" }
        });
        return JsonSerializer.Serialize(list);
    }

    [Fact]
    public void IsWorkday_WeekendSaturday_ReturnsFalse()
    {
        // 2026-07-25 是周六，无需请求 API
        var cal = CreateCalendar(_ => null);
        Assert.False(cal.IsWorkday(new DateTime(2026, 7, 25)));
    }

    [Fact]
    public void IsWorkday_WeekdayMondayNotHoliday_ReturnsTrue()
    {
        // 2026-07-27 周一，无节假日
        var cal = CreateCalendar(uri => HolidayJson());
        Assert.True(cal.IsWorkday(new DateTime(2026, 7, 27)));
    }

    [Fact]
    public void IsWorkday_SpringFestivalHoliday_ReturnsFalse()
    {
        // 2026-02-17 春节假期
        var cal = CreateCalendar(_ => HolidayJson((2026, 2, 17, "Spring Festival")));
        Assert.False(cal.IsWorkday(new DateTime(2026, 2, 17)));
    }

    [Fact]
    public void IsWorkday_NationalDay_ReturnsFalse()
    {
        // 2026-10-01 国庆节
        var cal = CreateCalendar(_ => HolidayJson((2026, 10, 1, "National Day")));
        Assert.False(cal.IsWorkday(new DateTime(2026, 10, 1)));
    }

    [Fact]
    public void NextWorkday_FromFridayNoHoliday_ReturnsMonday()
    {
        // 2026-07-24 周五 → 下一个是 2026-07-27 周一（7-25/26 周末，无节假日）
        var cal = CreateCalendar(_ => HolidayJson());
        var next = cal.NextWorkday(new DateTime(2026, 7, 24));
        Assert.Equal(new DateTime(2026, 7, 27), next);
    }
}
