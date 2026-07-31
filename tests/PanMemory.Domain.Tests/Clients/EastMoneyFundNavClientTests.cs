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

    private const string FundMNFInfoJson = "{\"Datas\":[{\"FCODE\":\"000001\",\"SHORTNAME\":\"华夏成长\"," +
        "\"NAV\":\"1.2300\",\"PDATE\":\"2026-07-29\",\"NAVCHGRT\":\"0.50\"," +
        "\"GSZ\":null,\"GSZZL\":null,\"GZTIME\":null}]}";

    [Fact]
    public async Task GetEstimationAsync_Parses_FundMNFInfo_Response()
    {
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(FundMNFInfoJson, Encoding.UTF8, "application/json"),
        });

        var est = await client.GetEstimationAsync("000001");

        Assert.NotNull(est);
        Assert.Equal("000001", est!.FundCode);
        Assert.Equal("华夏成长", est.Name);
        Assert.Equal(new DateTime(2026, 7, 29), est.LastNavDate);
        Assert.Equal(1.2300m, est.LastNav);
        Assert.Null(est.EstimatedNav);
        Assert.Equal(0.50m, est.EstimatedChangePct);
        Assert.Null(est.EstimatedTime);
    }

    [Fact]
    public async Task GetEstimationAsync_Returns_Null_On_NonSuccess_Status()
    {
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var est = await client.GetEstimationAsync("000001");

        Assert.Null(est);
    }

    [Fact]
    public async Task GetEstimationAsync_Returns_Null_On_Empty_Datas()
    {
        var json = "{\"Datas\":[],\"ErrCode\":0}";
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });

        var est = await client.GetEstimationAsync("000001");

        Assert.Null(est);
    }

    [Fact]
    public async Task GetHistoryAsync_Parses_FundMNHisNetList_Response()
    {
        // FundMNHisNetList 返回全量历史（无日期过滤），客户端按日期范围筛选
        var json = "{\"Datas\":[" +
            "{\"FSRQ\":\"2026-07-29\",\"DWJZ\":\"1.2300\",\"LJJZ\":\"2.3450\",\"JZZZL\":\"0.50\"}," +
            "{\"FSRQ\":\"2026-07-25\",\"DWJZ\":\"1.2239\",\"LJJZ\":\"2.3389\",\"JZZZL\":\"-0.10\"}," +
            "{\"FSRQ\":\"2026-06-30\",\"DWJZ\":\"1.2100\",\"LJJZ\":\"2.3300\",\"JZZZL\":\"0.20\"}" +
            "],\"ErrCode\":0}";
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });

        // 日期范围 7/1 ~ 7/31，应排除 6/30
        var history = await client.GetHistoryAsync("000001", new DateTime(2026, 7, 1), new DateTime(2026, 7, 31));

        Assert.Equal(2, history.Count);
        // 应按 date 升序排列
        Assert.Equal(new DateTime(2026, 7, 25), history[0].Date);
        Assert.Equal(1.2239m, history[0].UnitNav);
        Assert.Equal(2.3389m, history[0].CumulativeNav);
        Assert.Equal(-0.10m, history[0].ChangePct);
        Assert.Equal(new DateTime(2026, 7, 29), history[1].Date);
        Assert.Equal(1.2300m, history[1].UnitNav);
        Assert.Equal(0.50m, history[1].ChangePct);
    }

    [Fact]
    public async Task GetHistoryAsync_Returns_Empty_When_Datas_Missing()
    {
        var json = "{\"Datas\":null,\"ErrCode\":0}";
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
