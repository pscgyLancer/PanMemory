# ===== PanMemory 后端（.NET 10 多阶段构建）=====
# 构建上下文为仓库根目录（docker-compose 中 context: .）

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# 先复制 csproj 恢复依赖，利用 Docker 层缓存（源码变动不触发重新 restore）
COPY src/PanMemory.Api/PanMemory.Api.csproj src/PanMemory.Api/
COPY src/PanMemory.Infrastructure/PanMemory.Infrastructure.csproj src/PanMemory.Infrastructure/
COPY src/PanMemory.Domain/PanMemory.Domain.csproj src/PanMemory.Domain/
RUN dotnet restore src/PanMemory.Api/PanMemory.Api.csproj

# 复制源码并发布（不依赖 sln，避免拉入测试项目）
COPY src/ src/
RUN dotnet publish src/PanMemory.Api/PanMemory.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

# ===== 运行时 =====
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# 容器内监听 8080（compose 通过 ASPNETCORE_ENVIRONMENT=Production 注入其余配置）
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "PanMemory.Api.dll"]
