# ADR-0007: 反代 + 认证 = Nginx + Cookie Session

- **状态**: Accepted
- **日期**: 2026-07-27
- **决策者**: Lance

## 背景

Q9/Q9b 澄清：用户已有自己的 Nginx 配置体系 + 公网服务器 + 域名。
未使用 Cloudflare，故 CF Tunnel 方案不适用。

## 决策

```
反代:
  - 复用用户已有 Nginx
  - HTTPS: 已有 Let's Encrypt / Certbot 流程
  - 反代 Kestrel :5000

认证:
  - 应用层 ASP.NET Core Identity（简化版单用户）
  - Cookie auth
  - 不引入 JWT（单用户场景过度工程）
  - 不引入外部 OAuth（CF Access 不可用）
```

## 后果

- ✅ 复用现有 Nginx 体系，零额外基础设施
- ✅ Cookie auth 体验最佳（浏览器自动带 cookie，无需手动管理 token）
- ✅ ASP.NET Core Identity 内置密码哈希、锁定等安全特性
- ❌ 需自写登录页（React 前端实现）
- ❌ 单用户简化版 Identity 仍需配置（用户表、role 表、cookie 配置）
