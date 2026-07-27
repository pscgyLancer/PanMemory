using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using PanMemory.Domain.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;
using PanMemory.Infrastructure.Services;

namespace PanMemory.Domain.Tests.Services;

public class AlertEngineTests
{
    private static async Task<IServiceProvider> BuildProviderAsync(string dbName, Func<PanMemoryDbContext, Task> seed)
    {
        var services = new ServiceCollection();
        services.AddDbContext<PanMemoryDbContext>(o => o.UseInMemoryDatabase(dbName));
        var sp = services.BuildServiceProvider();
        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PanMemoryDbContext>();
            await seed(db);
            await db.SaveChangesAsync();
        }
        return sp;
    }

    private static async Task SeedFundAsync(PanMemoryDbContext db, string code, string name, decimal latestNav)
    {
        db.Funds.Add(new Fund
        {
            Code = code,
            Name = name,
            Type = FundType.Mixed,
            LatestNav = latestNav,
            LatestNavDate = DateTime.Today
        });
        await Task.CompletedTask;
    }

    /// <summary>
    /// 构造 AlertEngine：注入真实的 HoldingDerivationService + mock 的 IWebhookNotifier。
    /// </summary>
    private static AlertEngine BuildEngine(IServiceProvider rootSp, Mock<IWebhookNotifier>? notifierMock = null)
    {
        var scope = rootSp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PanMemoryDbContext>();
        var derivation = new HoldingDerivationService(db);
        notifierMock ??= new Mock<IWebhookNotifier>();
        var logger = new Mock<ILogger<AlertEngine>>().Object;
        return new AlertEngine(db, derivation, notifierMock.Object, logger);
    }

    [Fact]
    public async Task CheckAllAsync_TopupCondition_CreatesTopupAlert()
    {
        // target=10000, tolerance=0.1 → lower=9000
        // 100 份 × nav=80 → market value=8000 < 9000 → Topup
        var notifierMock = new Mock<IWebhookNotifier>();
        var sp = await BuildProviderAsync("alert_topup", async db =>
        {
            await SeedFundAsync(db, "000001", "测试基金", 80m);
            db.Holdings.Add(new Holding
            {
                Id = 1,
                FundCode = "000001",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 10000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 80m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
        });

        var engine = BuildEngine(sp, notifierMock);

        await engine.CheckAllAsync();

        using var verifyScope = sp.CreateScope();
        var db2 = verifyScope.ServiceProvider.GetRequiredService<PanMemoryDbContext>();
        var alert = await db2.Alerts.SingleAsync();
        Assert.Equal(AlertType.Topup, alert.Type);
        Assert.Equal(8000m, alert.CurrentValue);
        Assert.Equal(9000m, alert.Threshold);          // lower_bound
        Assert.Null(alert.ReadAt);

        // 验证 webhook 被调用一次
        notifierMock.Verify(n => n.NotifyAsync(It.IsAny<WebhookPayload>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckAllAsync_TakeprofitCondition_CreatesTakeprofitAlert()
    {
        // target=10000, tolerance=0.1 → upper=11000
        // 100 份 × nav=120 → market value=12000 > 11000 → Takeprofit
        var notifierMock = new Mock<IWebhookNotifier>();
        var sp = await BuildProviderAsync("alert_takeprofit", async db =>
        {
            await SeedFundAsync(db, "000002", "测试基金2", 120m);
            db.Holdings.Add(new Holding
            {
                Id = 2,
                FundCode = "000002",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 10000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 120m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
        });

        var engine = BuildEngine(sp, notifierMock);

        await engine.CheckAllAsync();

        using var verifyScope = sp.CreateScope();
        var db2 = verifyScope.ServiceProvider.GetRequiredService<PanMemoryDbContext>();
        var alert = await db2.Alerts.SingleAsync();
        Assert.Equal(AlertType.Takeprofit, alert.Type);
        Assert.Equal(12000m, alert.CurrentValue);
        Assert.Equal(11000m, alert.Threshold);         // upper_bound

        notifierMock.Verify(n => n.NotifyAsync(It.IsAny<WebhookPayload>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckAllAsync_InBand_DoesNotCreateAlert()
    {
        // target=10000, tolerance=0.1 → [9000, 11000]
        // 100 份 × nav=100 → market value=10000 在区间内
        var notifierMock = new Mock<IWebhookNotifier>();
        var sp = await BuildProviderAsync("alert_inband", async db =>
        {
            await SeedFundAsync(db, "000003", "测试基金3", 100m);
            db.Holdings.Add(new Holding
            {
                Id = 3,
                FundCode = "000003",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 10000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 100m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
        });

        var engine = BuildEngine(sp, notifierMock);

        await engine.CheckAllAsync();

        using var verifyScope = sp.CreateScope();
        var db2 = verifyScope.ServiceProvider.GetRequiredService<PanMemoryDbContext>();
        Assert.Equal(0, await db2.Alerts.CountAsync());

        notifierMock.Verify(n => n.NotifyAsync(It.IsAny<WebhookPayload>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckAllAsync_Dedup_DoesNotCreateDuplicateWithin24h()
    {
        // 先放一条 1 小时前的 topup Alert，再检查应跳过
        var notifierMock = new Mock<IWebhookNotifier>();
        var sp = await BuildProviderAsync("alert_dedup", async db =>
        {
            await SeedFundAsync(db, "000004", "测试基金4", 80m);
            db.Holdings.Add(new Holding
            {
                Id = 4,
                FundCode = "000004",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 10000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 80m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
            // 已有 1 小时前的同方向 Alert
            db.Alerts.Add(new Alert
            {
                HoldingId = 4,
                Type = AlertType.Topup,
                CurrentValue = 8000m,
                Threshold = 9000m,
                DeviationPct = -20m,
                CreatedAt = DateTime.UtcNow.AddHours(-1),
            });
        });

        var engine = BuildEngine(sp, notifierMock);

        await engine.CheckAllAsync();

        using var verifyScope = sp.CreateScope();
        var db2 = verifyScope.ServiceProvider.GetRequiredService<PanMemoryDbContext>();
        // 仍只有原来那一条
        var alerts = await db2.Alerts.ToListAsync();
        Assert.Single(alerts);
        Assert.Equal(AlertType.Topup, alerts[0].Type);

        // 不应再触发 webhook
        notifierMock.Verify(n => n.NotifyAsync(It.IsAny<WebhookPayload>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckAllAsync_Dedup_Expired24h_CreatesNewAlert()
    {
        // 已有 25 小时前的 topup Alert → 应触发新的
        var notifierMock = new Mock<IWebhookNotifier>();
        var sp = await BuildProviderAsync("alert_dedup_expired", async db =>
        {
            await SeedFundAsync(db, "000005", "测试基金5", 80m);
            db.Holdings.Add(new Holding
            {
                Id = 5,
                FundCode = "000005",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 10000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 80m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
            db.Alerts.Add(new Alert
            {
                HoldingId = 5,
                Type = AlertType.Topup,
                CurrentValue = 8000m,
                Threshold = 9000m,
                DeviationPct = -20m,
                CreatedAt = DateTime.UtcNow.AddHours(-25),
            });
        });

        var engine = BuildEngine(sp, notifierMock);

        await engine.CheckAllAsync();

        using var verifyScope = sp.CreateScope();
        var db2 = verifyScope.ServiceProvider.GetRequiredService<PanMemoryDbContext>();
        var alerts = await db2.Alerts.ToListAsync();
        Assert.Equal(2, alerts.Count);

        notifierMock.Verify(n => n.NotifyAsync(It.IsAny<WebhookPayload>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetUnreadAlertsAsync_ReturnsOnlyUnread()
    {
        var sp = await BuildProviderAsync("alert_unread", async db =>
        {
            db.Alerts.Add(new Alert { HoldingId = 1, Type = AlertType.Topup, CreatedAt = DateTime.UtcNow });
            db.Alerts.Add(new Alert
            {
                HoldingId = 1,
                Type = AlertType.Takeprofit,
                CreatedAt = DateTime.UtcNow,
                ReadAt = DateTime.UtcNow
            });
        });

        var engine = BuildEngine(sp);

        var unread = await engine.GetUnreadAlertsAsync();

        Assert.Single(unread);
        Assert.Equal(AlertType.Topup, unread[0].Type);
    }

    [Fact]
    public async Task MarkAsReadAsync_SetsReadAt()
    {
        var sp = await BuildProviderAsync("alert_markread", async db =>
        {
            db.Alerts.Add(new Alert
            {
                Id = 100,
                HoldingId = 1,
                Type = AlertType.Topup,
                CreatedAt = DateTime.UtcNow
            });
        });

        var engine = BuildEngine(sp);

        await engine.MarkAsReadAsync(100);

        using var verifyScope = sp.CreateScope();
        var db2 = verifyScope.ServiceProvider.GetRequiredService<PanMemoryDbContext>();
        var alert = await db2.Alerts.SingleAsync();
        Assert.NotNull(alert.ReadAt);
    }
}
