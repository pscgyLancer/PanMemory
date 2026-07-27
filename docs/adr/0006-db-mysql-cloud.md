# ADR-0006: DB = MySQL（云端已部署）

- **状态**: Accepted
- **日期**: 2026-07-27
- **决策者**: Lance

## 背景

Q8 中用户初选 MySQL+Redis，Q8b 中我质疑 Redis 在单用户场景下无意义。
用户澄清：项目实际**部署到云服务器**，MySQL+Redis 均为已部署的云服务。
用户接受推荐 B：MySQL only（暂不引入 Redis，等真正需求出现再加）。

## 决策

- **DB**: MySQL 8.x（云服务，已部署）
- **EF Core provider**: `Pomelo.EntityFrameworkCore.MySql`（社区主流，比 Oracle 官方包更新更快）
- **Redis**: v1 不引入；若未来出现以下场景再加：
  - 多用户并发导致 DB 压力（短期内不会发生）
  - 需要分布式 session/锁
  - 需要限流（API 防刷）
- **连接池**: EF Core 默认 `MySqlConnection` 池化

## 后果

- ✅ 复用已有云基础设施，无需额外部署
- ✅ Pomelo provider 与 EF Core 8+ 完美配合
- ✅ MySQL 备份由云服务托管，无需 mysqldump
- ❌ AOT 部署复杂度增加（MySql.Data/Pomelo 在 Native AOT 下需额外配置）—— 暂用 JIT 部署
- ❌ "部署即用"原则修订为"已部署 infra 即用"
- 部署模型从"本地单用户"转为"云端单用户"（需重新考虑认证、HTTPS、域名）
