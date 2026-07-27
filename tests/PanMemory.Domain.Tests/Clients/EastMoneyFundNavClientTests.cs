using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PanMemory.Domain.Exceptions;
using PanMemory.Infrastructure.Clients;

namespace PanMemory.Domain.Tests.Clients;

/// <summary>
/// 简单的 HttpMessageHandler mock：根据请求 URL 返回预设响应。
/// </summary>
internal class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

    public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        _handler = handler;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(_handler(request));
    }
}

public class EastMoneyFundNavClientTests
{
    private static ILogger<EastMoneyFundNavClient> Logger => NullLogger<EastMoneyFundNavClient>.Instance;

    private static EastMoneyFundNavClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        var httpClient = new HttpClient(new StubHttpMessageHandler(handler));
        return new EastMoneyFundNavClient(httpClient, Logger);
    }

    [Fact]
    public async Task GetEstimationAsync_Parses_Jsonp_Response()
    {
        // 东方财富返回的 JSONP：jsonpgz({...});
        var jsonp = "jsonpgz({\"fundcode\":\"000001\",\"name\":\"华夏成长\",\"jzrq\":\"2026-07-27\",\"dwjz\":\"1.2345\",\"gsz\":\"1.2400\",\"gszzl\":\"0.45\",\"gztime\":\"2026-07-28 10:30\"});";
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(jsonp, Encoding.UTF8, "application/javascript"),
        });

        var est = await client.GetEstimationAsync("000001");

        Assert.NotNull(est);
        Assert.Equal("000001", est!.FundCode);
        Assert.Equal("华夏成长", est.Name);
        Assert.Equal(new DateTime(2026, 7, 27), est.LastNavDate);
        Assert.Equal(1.2345m, est.LastNav);
        Assert.Equal(1.2400m, est.EstimatedNav);
        Assert.Equal(0.45m, est.EstimatedChangePct);
        Assert.Equal(new DateTime(2026, 7, 28, 10, 30, 0), est.EstimatedTime);
    }

    [Fact]
    public async Task GetEstimationAsync_Returns_Null_On_NonSuccess_Status()
    {
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var est = await client.GetEstimationAsync("000001");

        Assert.Null(est);
    }

    [Fact]
    public async Task GetEstimationAsync_Returns_Null_On_Invalid_Jsonp()
    {
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("not a jsonp response", Encoding.UTF8),
        });

        var est = await client.GetEstimationAsync("000001");

        Assert.Null(est);
    }

    [Fact]
    public async Task GetHistoryAsync_Parses_LSJZList_Response()
    {
        var json = "{\"Data\":{\"LSJZList\":[" +
            "{\"FSRQ\":\"2026-07-25\",\"DWJZ\":\"1.2300\",\"LJJZ\":\"2.3450\",\"JZZZL\":\"0.50\"}," +
            "{\"FSRQ\":\"2026-07-24\",\"DWJZ\":\"1.2239\",\"LJJZ\":\"2.3389\",\"JZZZL\":\"-0.10\"}" +
            "]},\"ErrCode\":0}";
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });

        var history = await client.GetHistoryAsync("000001", new DateTime(2026, 7, 1), new DateTime(2026, 7, 31));

        Assert.Equal(2, history.Count);
        // 应按 date 升序排列
        Assert.Equal(new DateTime(2026, 7, 24), history[0].Date);
        Assert.Equal(1.2239m, history[0].UnitNav);
        Assert.Equal(2.3389m, history[0].CumulativeNav);
        Assert.Equal(-0.10m, history[0].ChangePct);
        Assert.Equal(new DateTime(2026, 7, 25), history[1].Date);
        Assert.Equal(1.2300m, history[1].UnitNav);
        Assert.Equal(0.50m, history[1].ChangePct);
    }

    [Fact]
    public async Task GetHistoryAsync_Returns_Empty_When_LSJZList_Missing()
    {
        var json = "{\"Data\":{},\"ErrCode\":0}";
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });

        var history = await client.GetHistoryAsync("000001", new DateTime(2026, 7, 1), new DateTime(2026, 7, 31));

        Assert.Empty(history);
    }

    [Fact]
    public async Task GetHistoryAsync_Throws_FundNavFetchException_On_NonSuccess_Status()
    {
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var ex = await Assert.ThrowsAsync<FundNavFetchException>(
            () => client.GetHistoryAsync("000001", new DateTime(2026, 7, 1), new DateTime(2026, 7, 31)));

        Assert.Equal("000001", ex.FundCode);
    }
}
