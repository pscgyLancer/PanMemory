using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.BackgroundServices;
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
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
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

// Alert 引擎 & Webhook 通知
builder.Services.AddScoped<IAlertEngine, AlertEngine>();
builder.Services.AddScoped<IWebhookNotifier, WebhookNotifier>();
builder.Services.AddHttpClient("webhook", c =>
{
    c.Timeout = TimeSpan.FromSeconds(5);
});

// BackgroundService 调度
builder.Services.AddHostedService<FundSyncBackgroundService>();
builder.Services.AddHostedService<AlertCheckBackgroundService>();

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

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
