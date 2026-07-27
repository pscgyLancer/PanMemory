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

    private static Account SeedAccount(PanMemoryDbContext db, long id = 1, string name = "支付宝")
    {
        var account = new Account { Id = id, Name = name };
        db.Accounts.Add(account);
        return account;
    }

    [Fact]
    public async Task Derive_SnapshotOnly_NoTransactions_ReturnsUserInputMarketValueAndPnl()
    {
        // 养基宝模式：用户录入 currentMarketValue=10000, totalPnl=200
        // 派生 currentCost = 10000 - 200 = 9800；pnlTotalPct = 200/9800
        var sp = await BuildProviderAsync("snap_only", async db =>
        {
            SeedAccount(db);
            await SeedFundAsync(db, "000001", "测试基金", 100m);
            db.Holdings.Add(new Holding
            {
                Id = 1,
                AccountId = 1,
                FundCode = "000001",
                FirstBuyDate = new DateTime(2026, 1, 15),
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 98m,
                InitialSnapshotDate = new DateTime(2026, 1, 15),
                CurrentMarketValue = 10000m,
                TotalPnl = 200m
            });
        });

        using var scope = sp.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IHoldingDerivationService>();

        var view = await svc.DeriveAsync(1);

        Assert.Equal(100m, view.CurrentShares);              // InitialSnapshotShares
        Assert.Equal(10000m, view.CurrentMarketValue);       // 用户录入
        Assert.Equal(9800m, view.CurrentCost);               // 10000 - 200
        Assert.Equal(200m, view.PnlTotal);                   // 用户录入
        Assert.Equal(0m, view.TransactionCount);
        Assert.Equal(1, view.AccountId);
        Assert.Equal("支付宝", view.AccountName);
    }

    [Fact]
    public async Task Derive_WithTransactions_SumsSharesForDisplay()
    {
        // 期初 100 + 申购 50 - 赎回 30 = 120 份（仅用于展示）
        // currentMarketValue 和 totalPnl 来自用户录入，不受交易影响
        var sp = await BuildProviderAsync("with_txn", async db =>
        {
            SeedAccount(db, id: 1, name: "天天基金");
            await SeedFundAsync(db, "000002", "测试基金2", 2.0m);
            db.Holdings.Add(new Holding
            {
                Id = 2,
                AccountId = 1,
                FundCode = "000002",
                FirstBuyDate = new DateTime(2026, 1, 1),
                InitialSnapshotShares = 100m,
                InitialSnapshotCostPerShare = 1.0m,
                InitialSnapshotDate = new DateTime(2026, 1, 1),
                CurrentMarketValue = 240m,
                TotalPnl = 114m,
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

        Assert.Equal(120m, view.CurrentShares);             // 100 + 50 - 30 (展示用)
        Assert.Equal(240m, view.CurrentMarketValue);        // 用户录入
        Assert.Equal(126m, view.CurrentCost);               // 240 - 114
        Assert.Equal(114m, view.PnlTotal);                  // 用户录入
        Assert.Equal(2, view.TransactionCount);
        Assert.Equal(new DateTime(2026, 3, 1), view.LatestTransactionDate);
    }

    [Fact]
    public async Task DeriveAllAsync_ReturnsAllHoldings()
    {
        var sp = await BuildProviderAsync("all", async db =>
        {
            SeedAccount(db);
            await SeedFundAsync(db, "000005", "测试基金5", 1.0m);
            db.Holdings.Add(new Holding
            {
                Id = 10,
                AccountId = 1,
                FundCode = "000005",
                FirstBuyDate = new DateTime(2026, 1, 1),
                InitialSnapshotShares = 10m,
                InitialSnapshotCostPerShare = 1.0m,
                InitialSnapshotDate = new DateTime(2026, 1, 1),
                CurrentMarketValue = 100m,
                TotalPnl = 10m
            });
            db.Holdings.Add(new Holding
            {
                Id = 11,
                AccountId = 1,
                FundCode = "000005",
                FirstBuyDate = new DateTime(2026, 1, 1),
                InitialSnapshotShares = 20m,
                InitialSnapshotCostPerShare = 1.0m,
                InitialSnapshotDate = new DateTime(2026, 1, 1),
                CurrentMarketValue = 200m,
                TotalPnl = 20m
            });
        });

        using var scope = sp.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IHoldingDerivationService>();

        var views = await svc.DeriveAllAsync();

        Assert.Equal(2, views.Count);
        Assert.Contains(views, v => v.HoldingId == 10);
        Assert.Contains(views, v => v.HoldingId == 11);
    }
}
