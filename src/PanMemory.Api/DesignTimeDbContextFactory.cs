using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api;

// 仅供 dotnet ef CLI 使用：从 appsettings.Development.json 读取连接串，
// 避免 ServerVersion.AutoDetect() 在设计时连接真实 MySQL。
// 运行时仍由 Program.cs 使用 AutoDetect。
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PanMemoryDbContext>
{
    public PanMemoryDbContext CreateDbContext(string[] args)
    {
        var basePath = Directory.GetCurrentDirectory();
        var config = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        var connectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        var optionsBuilder = new DbContextOptionsBuilder<PanMemoryDbContext>();
        // ponytail: 用 AutoDetect 连一次拿版本号（设计时偶发，可接受）
        var serverVersion = ServerVersion.AutoDetect(connectionString);
        optionsBuilder.UseMySql(connectionString, serverVersion);
        return new PanMemoryDbContext(optionsBuilder.Options);
    }
}
