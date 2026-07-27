using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;
using PanMemory.Infrastructure.Services;

namespace PanMemory.Domain.Tests.Services;

public class HoldingDerivationServiceTests
{
    private static async Task<IServiceProvider> BuildProviderAsync(string dbName, Func<PanMemoryDbContext, Task> seed)
    {
        var services = new ServiceCollection();
        services.AddDbContext<PanMemoryDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddScoped<IHoldingDerivationService, HoldingDerivationService>();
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
        db.Funds.Add(new Fund { Code = code, Name = name, Type = FundType.Mixed, LatestNav = latestNav, LatestNavDate = DateTime.Today });
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Derive_SnapshotOnly_NoTransactions_ReturnsInitialShares()
    {
        // 期初快照 100 份，无交易；市值 100*100 = 10000 落入 [9000, 11000] → InBand
        var sp = await BuildProviderAsync("snap_only", async db =>
        {
            await SeedFundAsync(db, "000001", "测试基金", 100m);
            db.Holdings.Add(new Holding
            {
                Id = 1,
                FundCode = "000001",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 15),
                TargetMarketValue = 10000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 100m,
                InitialSnapshotDate = new DateTime(2026, 1, 15)
            });
        });

        using var scope = sp.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IHoldingDerivationService>();

        var view = await svc.DeriveAsync(1);

        Assert.Equal(100m, view.CurrentShares);
        Assert.Equal(10000m, view.CurrentCost);          // 100 * 100
        Assert.Equal(10000m, view.CurrentMarketValue);   // 100 * 100
        Assert.Equal(0m, view.TransactionCount);
        Assert.Equal(BasePositionStatus.InBand, view.BasePosition.Status);
        Assert.Equal(9000m, view.BasePosition.LowerBound);
        Assert.Equal(11000m, view.BasePosition.UpperBound);
    }

    [Fact]
    public async Task Derive_WithPurchaseAndRedemption_SumsShares()
    {
        // 期初 100 + 申购 50 - 赎回 30 = 120 份
        var sp = await BuildProviderAsync("with_txn", async db =>
        {
            await SeedFundAsync(db, "000002", "测试基金2", 2.0m);
            db.Holdings.Add(new Holding
            {
                Id = 2,
                FundCode = "000002",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 1000m,
                TolerancePct = 0.2m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 1.0m,
                InitialSnapshotDate = new DateTime(2026, 1, 1),
                Transactions = new List<Transaction>
                {
                    new() { HoldingId = 2, Date = new DateTime(2026, 2, 1), Type = TransactionType.Purchase, Shares = 50m, PricePerShare = 1.6m, Amount = 80m },
                    new() { HoldingId = 2, Date = new DateTime(2026, 3, 1), Type = TransactionType.Redemption, Shares = -30m, PricePerShare = 1.8m, Amount = -54m }
                }
            });
        });

        using var scope = sp.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IHoldingDerivationService>();

        var view = await svc.DeriveAsync(2);

        Assert.Equal(120m, view.CurrentShares);             // 100 + 50 - 30
        Assert.Equal(126m, view.CurrentCost);               // 100*1.0 + 80 + (-54) = 126
        Assert.Equal(240m, view.CurrentMarketValue);        // 120 * 2.0
        Assert.Equal(2, view.TransactionCount);
        Assert.Equal(new DateTime(2026, 3, 1), view.LatestTransactionDate);
        // pnl_total = 240 - 126 = 114
        Assert.Equal(114m, view.PnlTotal);
    }

    [Fact]
    public async Task Derive_MarketValueBelowLowerBound_TriggersTopup()
    {
        // target=10000, tolerance=0.1 -> lower=9000
        // 100 份 × nav=80 → market value=8000 < 9000 → Topup
        var sp = await BuildProviderAsync("topup", async db =>
        {
            await SeedFundAsync(db, "000003", "测试基金3", 80m);
            db.Holdings.Add(new Holding
            {
                Id = 3,
                FundCode = "000003",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 10000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 80m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
        });

        using var scope = sp.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IHoldingDerivationService>();

        var view = await svc.DeriveAsync(3);

        Assert.Equal(8000m, view.CurrentMarketValue);
        Assert.Equal(BasePositionStatus.Topup, view.BasePosition.Status);
    }

    [Fact]
    public async Task Derive_MarketValueAboveUpperBound_TriggersTakeprofit()
    {
        // target=10000, tolerance=0.1 -> upper=11000
        // 100 份 × nav=120 → market value=12000 > 11000 → Takeprofit
        var sp = await BuildProviderAsync("takeprofit", async db =>
        {
            await SeedFundAsync(db, "000004", "测试基金4", 120m);
            db.Holdings.Add(new Holding
            {
                Id = 4,
                FundCode = "000004",
                PortfolioId = 1,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 10000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 120m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
        });

        using var scope = sp.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IHoldingDerivationService>();

        var view = await svc.DeriveAsync(4);

        Assert.Equal(12000m, view.CurrentMarketValue);
        Assert.Equal(BasePositionStatus.Takeprofit, view.BasePosition.Status);
    }

    [Fact]
    public async Task DeriveByPortfolio_ReturnsOnlyHoldingsInPortfolio()
    {
        var sp = await BuildProviderAsync("by_portfolio", async db =>
        {
            await SeedFundAsync(db, "000005", "测试基金5", 1.0m);
            db.Holdings.Add(new Holding
            {
                Id = 10,
                FundCode = "000005",
                PortfolioId = 100,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 1000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 10m,
                InitialSnapshotCostPerShare = 1.0m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
            db.Holdings.Add(new Holding
            {
                Id = 11,
                FundCode = "000005",
                PortfolioId = 999,
                FirstBuyDate = new DateTime(2026, 1, 1),
                TargetMarketValue = 1000m,
                TolerancePct = 0.1m,
                InitialSnapshotShares = 20m,
                InitialSnapshotCostPerShare = 1.0m,
                InitialSnapshotDate = new DateTime(2026, 1, 1)
            });
        });

        using var scope = sp.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IHoldingDerivationService>();

        var views = await svc.DeriveByPortfolioAsync(100);

        Assert.Single(views);
        Assert.Equal(10, views[0].HoldingId);
    }
}
