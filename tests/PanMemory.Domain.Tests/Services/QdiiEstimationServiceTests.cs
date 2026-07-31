using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PanMemory.Domain.Tests.Clients;
using PanMemory.Infrastructure.Services;

namespace PanMemory.Domain.Tests.Services;

public class QdiiEstimationServiceTests
{
    private static ILogger<QdiiEstimationService> Logger => NullLogger<QdiiEstimationService>.Instance;

    private static QdiiEstimationService CreateClient(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        var httpClient = new HttpClient(new StubHttpMessageHandler(handler));
        return new QdiiEstimationService(httpClient, Logger);
    }

    // FundMNInverstPosition 返回：Datas.fundStocks 数组，含 GPDM/JZBL/NEWTEXCH
    private const string HoldingsJson = "{\"Datas\":{\"fundStocks\":[" +
        "{\"GPDM\":\"NVDA\",\"GPJC\":\"英伟达\",\"JZBL\":\"9.50\",\"TEXCH\":\"7\",\"NEWTEXCH\":\"105\"}," +
        "{\"GPDM\":\"AAPL\",\"GPJC\":\"苹果\",\"JZBL\":\"8.20\",\"TEXCH\":\"7\",\"NEWTEXCH\":\"105\"}," +
        "{\"GPDM\":\"00700\",\"GPJC\":\"腾讯控股\",\"JZBL\":\"7.10\",\"TEXCH\":\"5\",\"NEWTEXCH\":\"116\"}" +
        "]}}";

    // push2 股票行情：data.diff 数组，f3=涨跌幅(number), f12=代码, f13=市场ID
    private const string QuotesJson = "{\"data\":{\"diff\":[" +
        "{\"f2\":195.04,\"f3\":2.65,\"f12\":\"NVDA\",\"f13\":105,\"f14\":\"英伟达\"}," +
        "{\"f2\":333.43,\"f3\":-1.41,\"f12\":\"AAPL\",\"f13\":105,\"f14\":\"苹果\"}," +
        "{\"f2\":475.2,\"f3\":0.72,\"f12\":\"00700\",\"f13\":116,\"f14\":\"腾讯控股\"}" +
        "]}}";

    // push2 汇率行情：USD/CNY 和 HKD/CNY 中间价，f3=变动%
    private const string FxJson = "{\"data\":{\"diff\":[" +
        "{\"f2\":6.7894,\"f3\":0,\"f12\":\"USDCNYC\",\"f13\":120,\"f14\":\"美元人民币中间价\"}," +
        "{\"f2\":0.8656,\"f3\":0,\"f12\":\"HKDCNYC\",\"f13\":120,\"f14\":\"港币人民币中间价\"}" +
        "]}}";

    // 默认 stub：按 URL 分发 holdings / benchmark / stock quotes / FX rates
    private static Func<HttpRequestMessage, HttpResponseMessage> DefaultHandler(string holdingsJson, string quotesJson) =>
        req => req.RequestUri!.ToString() switch
        {
            var u when u.Contains("FundMNInverstPosition") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(holdingsJson, Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("FundMNNBasicInformation") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"Datas\":{}}", Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("120.USDCNYC") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(FxJson, Encoding.UTF8, "application/json"),
            },
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(quotesJson, Encoding.UTF8, "application/json"),
            }
        };

    [Fact]
    public async Task EstimateBatchAsync_Calculates_Weighted_ChangePct()
    {
        var client = CreateClient(DefaultHandler(HoldingsJson, QuotesJson));

        var result = await client.EstimateBatchAsync(new[] { "501226" });

        Assert.Single(result);
        Assert.True(result.ContainsKey("501226"));

        // FX=0 时，加权计算：(2.65*9.50 + (-1.41)*8.20 + 0.72*7.10) / (9.50+8.20+7.10)
        // = (25.175 - 11.562 + 5.112) / 24.8 = 18.725 / 24.8 ≈ 0.7550
        Assert.Equal(0.7550m, result["501226"], precision: 4);
    }

    [Fact]
    public async Task EstimateBatchAsync_Applies_Fx_Adjustment()
    {
        // USD/CNY +0.5%, HKD/CNY -0.1%
        var fxFJson = "{\"data\":{\"diff\":[" +
            "{\"f2\":6.8234,\"f3\":0.5,\"f12\":\"USDCNYC\",\"f13\":120,\"f14\":\"美元人民币中间价\"}," +
            "{\"f2\":0.8647,\"f3\":-0.1,\"f12\":\"HKDCNYC\",\"f13\":120,\"f14\":\"港币人民币中间价\"}" +
            "]}}";

        var client = CreateClient(req => req.RequestUri!.ToString() switch
        {
            var u when u.Contains("FundMNInverstPosition") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(HoldingsJson, Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("FundMNNBasicInformation") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"Datas\":{}}", Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("120.USDCNYC") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(fxFJson, Encoding.UTF8, "application/json"),
            },
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(QuotesJson, Encoding.UTF8, "application/json"),
            }
        });

        var result = await client.EstimateBatchAsync(new[] { "501226" });

        Assert.Single(result);
        // NVDA(USD): 2.65 + 0.5 = 3.15, AAPL(USD): -1.41 + 0.5 = -0.91, 00700(HKD): 0.72 + (-0.1) = 0.62
        // 加权: (3.15*9.50 + (-0.91)*8.20 + 0.62*7.10) / 24.8
        // = (29.925 - 7.462 + 4.402) / 24.8 = 26.865 / 24.8 ≈ 1.0833
        Assert.Equal(1.0833m, result["501226"], precision: 4);
    }

    [Fact]
    public async Task EstimateBatchAsync_Returns_Empty_When_No_Holdings()
    {
        var emptyJson = "{\"Datas\":{\"fundStocks\":[]}}";
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(emptyJson, Encoding.UTF8, "application/json"),
        });

        var result = await client.EstimateBatchAsync(new[] { "020989" });

        Assert.Empty(result);
    }

    [Fact]
    public async Task EstimateBatchAsync_Skips_Stocks_With_Missing_Quotes()
    {
        // 只返回 NVDA 的行情，AAPL 和 00700 缺失
        var partialQuotes = "{\"data\":{\"diff\":[" +
            "{\"f2\":195.04,\"f3\":2.65,\"f12\":\"NVDA\",\"f13\":105,\"f14\":\"英伟达\"}" +
            "]}}";

        var client = CreateClient(req => req.RequestUri!.ToString() switch
        {
            var u when u.Contains("FundMNInverstPosition") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(HoldingsJson, Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("FundMNNBasicInformation") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"Datas\":{}}", Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("120.USDCNYC") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(FxJson, Encoding.UTF8, "application/json"),
            },
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(partialQuotes, Encoding.UTF8, "application/json"),
            }
        });

        var result = await client.EstimateBatchAsync(new[] { "501226" });

        Assert.Single(result);
        // 只有 NVDA (USD, 权重 9.50)，涨跌幅 2.65 + FX 0 = 2.65
        Assert.Equal(2.65m, result["501226"]);
    }

    [Fact]
    public async Task EstimateBatchAsync_Returns_Empty_On_Holdings_Fetch_Failure()
    {
        var client = CreateClient(req => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var result = await client.EstimateBatchAsync(new[] { "501226" });

        Assert.Empty(result);
    }

    [Fact]
    public async Task EstimateBatchAsync_Handles_Multiple_Funds()
    {
        var holdingsJson2 = "{\"Datas\":{\"fundStocks\":[" +
            "{\"GPDM\":\"600519\",\"GPJC\":\"贵州茅台\",\"JZBL\":\"10.00\",\"TEXCH\":\"1\",\"NEWTEXCH\":\"1\"}" +
            "]}}";
        // 合并行情：501226 的 3 只 + 110011 的 1 只
        var combinedQuotes = "{\"data\":{\"diff\":[" +
            "{\"f2\":195.04,\"f3\":2.65,\"f12\":\"NVDA\",\"f13\":105,\"f14\":\"英伟达\"}," +
            "{\"f2\":333.43,\"f3\":-1.41,\"f12\":\"AAPL\",\"f13\":105,\"f14\":\"苹果\"}," +
            "{\"f2\":475.2,\"f3\":0.72,\"f12\":\"00700\",\"f13\":116,\"f14\":\"腾讯控股\"}," +
            "{\"f2\":1337.33,\"f3\":-1.79,\"f12\":\"600519\",\"f13\":1,\"f14\":\"贵州茅台\"}" +
            "]}}";

        var client = CreateClient(req => req.RequestUri!.ToString() switch
        {
            var u when u.Contains("FCODE=501226") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(HoldingsJson, Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("FCODE=110011") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(holdingsJson2, Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("FundMNNBasicInformation") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"Datas\":{}}", Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("120.USDCNYC") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(FxJson, Encoding.UTF8, "application/json"),
            },
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(combinedQuotes, Encoding.UTF8, "application/json"),
            }
        });

        var result = await client.EstimateBatchAsync(new[] { "501226", "110011" });

        Assert.True(result.ContainsKey("501226"));
        Assert.True(result.ContainsKey("110011"));
        // 110011 持有 A 股 600519，FX=0，涨跌幅 -1.79
        Assert.Equal(-1.79m, result["110011"]);
    }

    [Fact]
    public async Task EstimateBatchAsync_Blends_With_Benchmark_Index()
    {
        // 基准：纳斯达克100×95% + 存款×5%
        var benchJson = "{\"Datas\":{\"BENCH\":\"纳斯达克100指数收益率×95%+银行活期存款利率×5%\"}}";
        // 行情含 NDX 指数
        var quotesWithIndex = "{\"data\":{\"diff\":[" +
            "{\"f2\":195.04,\"f3\":2.65,\"f12\":\"NVDA\",\"f13\":105,\"f14\":\"英伟达\"}," +
            "{\"f2\":333.43,\"f3\":-1.41,\"f12\":\"AAPL\",\"f13\":105,\"f14\":\"苹果\"}," +
            "{\"f2\":475.2,\"f3\":0.72,\"f12\":\"00700\",\"f13\":116,\"f14\":\"腾讯控股\"}," +
            "{\"f2\":21000,\"f3\":2.0,\"f12\":\"NDX\",\"f13\":100,\"f14\":\"纳斯达克100\"}" +
            "]}}";

        var client = CreateClient(req => req.RequestUri!.ToString() switch
        {
            var u when u.Contains("FundMNInverstPosition") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(HoldingsJson, Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("FundMNNBasicInformation") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(benchJson, Encoding.UTF8, "application/json"),
            },
            var u when u.Contains("120.USDCNYC") => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(FxJson, Encoding.UTF8, "application/json"),
            },
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(quotesWithIndex, Encoding.UTF8, "application/json"),
            }
        });

        var result = await client.EstimateBatchAsync(new[] { "501226" });

        Assert.Single(result);
        // stock_change = (2.65*9.50 + (-1.41)*8.20 + 0.72*7.10) / 24.8 ≈ 0.7550
        // stock_coverage = 24.8 / 100 = 0.248
        // benchmark_change = (2.0*95 + 0*5) / 100 = 1.9
        // estimate = 0.248 * 0.7550 + 0.752 * 1.9 ≈ 0.1872 + 1.4288 = 1.6160
        Assert.Equal(1.6160m, result["501226"], precision: 4);
    }
}
