// 从京东金融同步基金持仓到 PanMemory
// 依赖：Chrome 已登录京东金融（ms.jr.jd.com）
// 用法：opencli panmemory sync-jd --account 京东金融
import { cli, Strategy } from '@jackwener/opencli/registry';

cli({
  site: 'panmemory',
  name: 'sync-jd',
  description: '从京东金融同步基金持仓到 PanMemory',
  domain: 'localhost:5000',
  strategy: Strategy.COOKIE,
  browser: true,
  args: [
    { name: 'account', type: 'string', default: '京东金融', description: 'PanMemory 中的账户名' },
  ],
  columns: ['fundCode', 'fundName', 'amount', 'pnl', 'status'],
  func: async (page, kwargs) => {
    const account = kwargs.account || '京东金融';

    // 京东金融需要先进入 jd.com 域，才能携带 cookie 调 ms.jr.jd.com
    await page.goto('https://www.jd.com/', { waitUntil: 'domcontentloaded' });
    await page.wait(2);

    // 用 IIFE 包装，避免变量泄漏；全部 fetch 在浏览器上下文内执行
    const data = await page.evaluate(
      '(async () => {' +
      '  const account = ' + JSON.stringify(account) + ';' +
      '  const PANMEMORY = "http://localhost:5000";' +
      '  const JD_API = "https://ms.jr.jd.com/gw/generic/base/h5/m/fundHoldGroup";' +
      '' +
      '  // 1. 抓京东持仓' +
      '  const jdRes = await fetch(JD_API, { credentials: "include" });' +
      '  if (!jdRes.ok) {' +
      '    return { error: "jd_fetch_failed", status: jdRes.status };' +
      '  }' +
      '  const jdJson = await jdRes.json();' +
      '  const fundList = (jdJson.resultData && jdJson.resultData.resultData && jdJson.resultData.resultData.fundData && jdJson.resultData.resultData.fundData.fundList) || [];' +
      '  const items = [];' +
      '  for (const group of fundList) {' +
      '    const productList = group.productList || [];' +
      '    for (const p of productList) {' +
      '      const skuId = String(p.skuId || "");' +
      '      let code = skuId.startsWith("1") ? skuId.slice(1) : skuId;' +
      '      code = code.padStart(6, "0");' +
      '      const name = p.productName || "";' +
      '      const amount = (p.totalAmount && typeof p.totalAmount.amt === "number") ? p.totalAmount.amt : 0;' +
      '      const pnl = (p.holdIncome && typeof p.holdIncome.amt === "number") ? p.holdIncome.amt : 0;' +
      '      items.push({ code: code, name: name, amount: amount, pnl: pnl });' +
      '    }' +
      '  }' +
      '  if (!items.length) {' +
      '    return { error: "empty_holdings" };' +
      '  }' +
      '' +
      '  // 2. 登录 PanMemory' +
      '  const loginRes = await fetch(PANMEMORY + "/api/auth/login", {' +
      '    method: "POST",' +
      '    headers: { "Content-Type": "application/json" },' +
      '    body: JSON.stringify({ username: "admin", password: "Admin@12345" }),' +
      '    credentials: "include",' +
      '  });' +
      '  if (!loginRes.ok) {' +
      '    return { error: "panmemory_login_failed", status: loginRes.status };' +
      '  }' +
      '' +
      '  // 3. 查 account' +
      '  const accRes = await fetch(PANMEMORY + "/api/accounts", { credentials: "include" });' +
      '  const accJson = await accRes.json();' +
      '  const accounts = Array.isArray(accJson) ? accJson : (accJson.data || accJson.accounts || []);' +
      '  let accountId = null;' +
      '  for (const a of accounts) {' +
      '    if (String(a.name || a.accountName || "") === account) {' +
      '      accountId = a.id || a.accountId;' +
      '      break;' +
      '    }' +
      '  }' +
      '  if (accountId == null) {' +
      '    const createRes = await fetch(PANMEMORY + "/api/accounts", {' +
      '      method: "POST",' +
      '      headers: { "Content-Type": "application/json" },' +
      '      body: JSON.stringify({ name: account }),' +
      '      credentials: "include",' +
      '    });' +
      '    if (!createRes.ok) {' +
      '      return { error: "create_account_failed", status: createRes.status };' +
      '    }' +
      '    const created = await createRes.json();' +
      '    accountId = created.id || created.accountId;' +
      '  }' +
      '  if (accountId == null) {' +
      '    return { error: "no_account_id" };' +
      '  }' +
      '' +
      '  // 4. 逐个同步' +
      '  const results = [];' +
      '  for (const it of items) {' +
      '    let status = "fail";' +
      '    try {' +
      '      // 触发净值抓取' +
      '      try { await fetch(PANMEMORY + "/api/funds/" + it.code, { credentials: "include" }); } catch (e) {}' +
      '      // 创建持仓' +
      '      const r = await fetch(PANMEMORY + "/api/holdings", {' +
      '        method: "POST",' +
      '        headers: { "Content-Type": "application/json" },' +
      '        body: JSON.stringify({' +
      '          accountId: accountId,' +
      '          fundCode: it.code,' +
      '          currentMarketValue: it.amount,' +
      '          totalPnl: it.pnl,' +
      '        }),' +
      '        credentials: "include",' +
      '      });' +
      '      if (r.status === 201) {' +
      '        status = "ok";' +
      '      } else if (r.status === 409) {' +
      '        status = "skip";' +
      '      } else {' +
      '        status = "fail:" + r.status;' +
      '      }' +
      '    } catch (e) {' +
      '      status = "fail:" + (e && e.message ? e.message : "exception");' +
      '    }' +
      '    results.push({' +
      '      fundCode: it.code,' +
      '      fundName: it.name,' +
      '      amount: it.amount,' +
      '      pnl: it.pnl,' +
      '      status: status,' +
      '    });' +
      '    // 简单节流，避免 PanMemory 后端基金抓取排队' +
      '    await new Promise(resolve => setTimeout(resolve, 500));' +
      '  }' +
      '  return { results: results };' +
      '})()'
    );

    if (!data || data.error) {
      const err = (data && data.error) ? data.error : 'unknown';
      throw new Error('sync-jd 失败: ' + err + (data && data.status ? ' (status=' + data.status + ')' : ''));
    }

    return (data.results || []).map(row => ({
      fundCode: row.fundCode,
      fundName: row.fundName,
      amount: row.amount,
      pnl: row.pnl,
      status: row.status,
    }));
  },
});
