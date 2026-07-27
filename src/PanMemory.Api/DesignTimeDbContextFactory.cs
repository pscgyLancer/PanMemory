using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api;

// 仅供 dotnet ef CLI 使用：避免 ServerVersion.AutoDetect() 在设计时连接真实 MySQL。
// 运行时仍由 Program.cs 使用 AutoDetect。
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PanMemoryDbContext>
{
    public PanMemoryDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PanMemoryDbContext>();
        var connectionString = "Server=localhost;Port=3306;Database=panmemory;User=root;Password=changeme;CharSet=utf8mb4;";
        var serverVersion = ServerVersion.Parse("8.0.36");
        optionsBuilder.UseMySql(connectionString, serverVersion);
        return new PanMemoryDbContext(optionsBuilder.Options);
    }
}
