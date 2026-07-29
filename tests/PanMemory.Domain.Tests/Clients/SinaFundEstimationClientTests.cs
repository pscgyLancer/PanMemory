using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using PanMemory.Infrastructure.Clients;

namespace PanMemory.Domain.Tests.Clients;

public class SinaFundEstimationClientTests
{
    private static SinaFundEstimationClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        var httpClient = new HttpClient(new StubHttpMessageHandler(handler));
        return new SinaFundEstimationClient(httpClient, NullLogger<SinaFundEstimationClient>.Instance);
    }

    [Fact]
    public async Task GetEstimationsAsync_Parses_Fu_Response()
    {
        // 实测新浪响应格式（名称为 GBK 中文，此处用占位符不影响数字字段解析）
        var body = "var hq_str_fu_161725=\"NAME_A,16:04:00,0.5578,0.5438,2.2599,0,2.5745,2026-07-28,0.5576,2.5377\";\n" +
                   "var hq_str_fu_000834=\"NAME_QDII,13:09:00,6.2354,6.1402,6.1402,0,1.5504,2026-07-21,6.1259,-0.2329\";\n" +
                   "var hq_str_fu_999999=\"\";\n"; // 不存在的代码返回空串
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Encoding.Latin1.GetBytes(body)),
        });

        var result = await client.GetEstimationsAsync(new[] { "161725", "000834", "999999" });

        Assert.Equal(2, result.Count);

        var a = result.Single(e => e.FundCode == "161725");
        Assert.Equal(0.5578m, a.EstimatedNav);
        Assert.Equal(2.5745m, a.EstimatedChangePct); // 百分数
        Assert.Equal(0.5438m, a.LastNav);
        Assert.Equal(new DateTime(2026, 7, 28, 16, 4, 0), a.EstimatedTime);

        // QDII 返回旧日期数据，客户端原样返回，由调用方按日期过滤
        var qdii = result.Single(e => e.FundCode == "000834");
        Assert.Equal(new DateTime(2026, 7, 21, 13, 9, 0), qdii.EstimatedTime);
    }

    [Fact]
    public async Task GetEstimationsAsync_Returns_Empty_On_Http_Failure()
    {
        var client = CreateClient(req => throw new HttpRequestException("boom"));

        var result = await client.GetEstimationsAsync(new[] { "161725" });

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetEstimationsAsync_Skips_Malformed_Line()
    {
        var body = "var hq_str_fu_161725=\"NAME,bad,data\";\n" +
                   "var hq_str_fu_110022=\"NAME,16:04:00,2.9553,2.9080,2.9080,0,1.6265,2026-07-28,2.9685,2.0805\";\n";
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Encoding.Latin1.GetBytes(body)),
        });

        var result = await client.GetEstimationsAsync(new[] { "161725", "110022" });

        Assert.Single(result);
        Assert.Equal("110022", result[0].FundCode);
    }
}
