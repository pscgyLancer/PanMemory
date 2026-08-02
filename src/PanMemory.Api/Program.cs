using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.BackgroundServices;
using PanMemory.Infrastructure.Clients;
using PanMemory.Infrastructure.Data;
using PanMemory.Infrastructure.Services;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Serilog
builder.Host.UseSerilog((context, config) => config.ReadFrom.Configuration(context.Configuration));

// DbContext
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<PanMemoryDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// Identity
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.User.RequireUniqueEmail = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<PanMemoryDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "panmemory_auth";
    options.Cookie.HttpOnly = true;
    // ponytail: dev 环境用 HTTP，若 SecurePolicy=Always 浏览器不回传 Cookie → 401。生产部署 HTTPS 后改回 Always。
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.None : CookieSecurePolicy.Always;
    // ponytail: dev 环境前端 5174 → 后端 5000 跨端口，SameSite=Strict 会丢 Cookie。生产同源后改回 Strict。
    options.Cookie.SameSite = builder.Environment.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
    options.LoginPath = "/login";
    options.LogoutPath = "/api/auth/logout";
    options.AccessDeniedPath = "/login";
    options.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = 401;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// 派生规则 & 工作日服务
builder.Services.AddScoped<IHoldingDerivationService, HoldingDerivationService>();
builder.Services.AddHttpClient<IWorkdayCalendar, NagerDateWorkdayCalendar>();

// 东方财富基金净值客户端 & 新浪盘中估值客户端 & QDII自算估值 & 同步服务
builder.Services.AddHttpClient<IFundNavClient, EastMoneyFundNavClient>();
builder.Services.AddHttpClient<IFundEstimationClient, SinaFundEstimationClient>();
builder.Services.AddHttpClient<IQdiiEstimationService, QdiiEstimationService>();
builder.Services.AddScoped<IFundSyncService, FundSyncService>();

// AI 服务（OpenAI 兼容网关，支持视觉解析持仓截图 ADR-0014）
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.SectionName));
builder.Services.AddHttpClient<IAiService, OpenAiService>();

// BackgroundService 调度
builder.Services.AddHostedService<FundSyncBackgroundService>();

// Add services to the container.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // 接受 camelCase 输入（前端发送 { name, type }）
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        // 枚举反序列化忽略大小写（"alipay" 也能匹配 Alipay）
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues: false));
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// 反向代理感知：读取 X-Forwarded-Proto/For。
// Production 下 Cookie 为 SecurePolicy=Always，nginx 终端 HTTPS 后必须靠此识别原始协议，否则登录 Cookie 不下发。
// Docker 网络中代理 IP 非回环，清空已知代理列表以信任上游 nginx。
var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
};
forwardedOptions.KnownProxies.Clear();
forwardedOptions.KnownNetworks.Clear();
app.UseForwardedHeaders(forwardedOptions);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Seed admin user (idempotent)
using (var scope = app.Services.CreateScope())
{
    var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    var username = config["Auth:AdminUsername"] ?? "admin";
    var password = config["Auth:AdminPassword"]
        ?? throw new InvalidOperationException("Auth:AdminPassword not configured");
    try
    {
        await DbInitializer.SeedAdminUserAsync(app.Services, username, password);
        Log.Information("Admin user seeded successfully");
    }
    catch (Exception ex)
    {
        Log.Error(ex, "Failed to seed admin user");
    }
}

app.Run();
