# 京东金融持仓导入脚本
$funds = @(
  @{code="013285";name="易方达上证科创50ETF联接A";amount=10;pnl=0},
  @{code="016371";name="信澳业绩驱动混合C";amount=2421.52;pnl=-590.22},
  @{code="020692";name="博时中证全指通信设备指数发起式C";amount=1573.63;pnl=-294.39},
  @{code="025500";name="东方阿尔法科技智选混合发起C";amount=1793.42;pnl=-448.56},
  @{code="022365";name="永赢科技智选混合发起C";amount=200;pnl=0},
  @{code="017811";name="东方人工智能主题混合C";amount=2418.05;pnl=-131.94},
  @{code="025687";name="国泰半导体制造精选混合发起C";amount=3167.59;pnl=132.65},
  @{code="022184";name="富国全球科技互联网股票(QDII)C";amount=4071.24;pnl=-520.55},
  @{code="020989";name="南方恒生科技ETF发起联接(QDII)C";amount=862.23;pnl=-21.64},
  @{code="501226";name="长城全球新能源车股票发起式(QDII)A";amount=6330.03;pnl=-589.97},
  @{code="018123";name="永赢数字经济智选混合发起C";amount=1425.7;pnl=-101.95},
  @{code="020398";name="中银港股通医药混合发起C";amount=2313.51;pnl=-16.69},
  @{code="008266";name="华夏移动互联混合(QDII)";amount=884.53;pnl=-215.47},
  @{code="006151";name="建信新兴市场混合(QDII)A";amount=960.74;pnl=-89.26},
  @{code="016665";name="天弘全球高端制造混合(QDII)C";amount=2021.43;pnl=-418.57},
  @{code="010355";name="华宝致远混合A";amount=2568.54;pnl=-411.46},
  @{code="019441";name="万家纳斯达克100指数发起式(QDII)A";amount=1387.59;pnl=-85.24},
  @{code="024239";name="华夏全球科技先锋混合(QDII)C";amount=5343.15;pnl=-1596.85},
  @{code="017731";name="嘉实全球产业升级股票发起式(QDII)C";amount=3997.61;pnl=-273.5},
  @{code="021842";name="国富全球科技互联混合(QDII)人民币C";amount=936.92;pnl=-163.08},
  @{code="016702";name="银华海外数字经济量化选股混合发起式(QDII)C";amount=1495.42;pnl=-104.58},
  @{code="006160";name="建信纳斯达克100指数(QDII)A人民币";amount=5204.94;pnl=-192.19},
  @{code="018147";name="建信新兴市场混合(QDII)C";amount=3069.03;pnl=59.02},
  @{code="025857";name="华夏中证电网设备主题ETF发起式联接C";amount=199.38;pnl=-0.62},
  @{code="023652";name="富国上证科创板芯片ETF发起式联接C";amount=2055.79;pnl=-224.44},
  @{code="024417";name="华夏上证科创板半导体材料设备主题ETF发起式联接A";amount=575.5;pnl=-82.4},
  @{code="023408";name="华宝创业板人工智能ETF发起式联接C";amount=2348.54;pnl=-299.24},
  @{code="021528";name="财通成长优选混合C";amount=1938.61;pnl=-280.45},
  @{code="025209";name="永赢先锋半导体智选混合发起C";amount=493.19;pnl=-94.48},
  @{code="020900";name="天弘中证全指通信设备指数发起C";amount=418.24;pnl=-118.06},
  @{code="026211";name="平安科技精选混合发起式C";amount=313.24;pnl=-136.52},
  @{code="013387";name="华商均衡成长混合C";amount=489.22;pnl=-177.32},
  @{code="017223";name="富国中证电池主题ETF发起式联接C";amount=1198.59;pnl=-235.64},
  @{code="019442";name="万家纳斯达克100指数发起式(QDII)C";amount=566.8;pnl=-30.28},
  @{code="024203";name="永赢制造升级智选混合发起C";amount=2004.18;pnl=-559.03},
  @{code="016664";name="天弘全球高端制造混合(QDII)A";amount=1110.22;pnl=-389.78},
  @{code="010356";name="华宝致远混合C";amount=1433.77;pnl=-266.23},
  @{code="010455";name="财通集成电路产业股票C";amount=1406.92;pnl=-593.08},
  @{code="025547";name="财通周期优选混合C";amount=529.89;pnl=-295.1},
  @{code="012920";name="易方达全球成长精选混合(QDII)A";amount=99.38;pnl=-30.62},
  @{code="008025";name="泰信发展主题混合";amount=783.83;pnl=-290.1},
  @{code="015677";name="鹏华中证一带一路主题指数(LOF)C";amount=1316.09;pnl=-83.91},
  @{code="023567";name="德邦高端装备混合发起式C";amount=674.35;pnl=-225.7},
  @{code="018036";name="长城全球新能源车股票发起式(QDII)C";amount=3049.52;pnl=-250.48},
  @{code="024738";name="永赢新材料智选混合发起C";amount=301.58;pnl=-165.11},
  @{code="020651";name="博时国证粮食产业ETF发起式联接C";amount=325.01;pnl=-74.99},
  @{code="020096";name="富国中证绿色电力ETF发起式联接C";amount=185.54;pnl=-14.46},
  @{code="014887";name="浦银安盛全球智能科技(QDII)C";amount=1789.47;pnl=-10.53},
  @{code="022475";name="国泰中证畜牧养殖ETF联接E";amount=438.45;pnl=-61.55},
  @{code="011947";name="国泰黄金ETF联接C";amount=327.7;pnl=-74.35},
  @{code="017057";name="嘉实国证绿色电力ETF发起联接C";amount=286.3;pnl=-13.7},
  @{code="013832";name="招商中证白酒指数C";amount=360;pnl=-79.92}
)

$accountId = 4
$base = "http://localhost:5000"
$s = New-Object Microsoft.PowerShell.Commands.WebRequestSession

# 登录
$loginBody = '{"username":"admin","password":"Admin@12345"}'
Invoke-WebRequest -Uri "$base/api/auth/login" -Method POST -Body $loginBody -ContentType 'application/json' -WebSession $s -UseBasicParsing | Out-Null

$ok = 0
$fail = 0
$skip = 0

foreach ($f in $funds) {
  $code = $f.code
  $amount = $f.amount
  $pnl = $f.pnl

  # 先抓基金净值
  try {
    Invoke-WebRequest -Uri "$base/api/funds/$code" -WebSession $s -UseBasicParsing | Out-Null
  } catch {
    Write-Host "[SKIP] $code $($f.name) - 基金抓取失败"
    $skip++
    continue
  }

  # 创建持仓
  $body = "{`"accountId`":$accountId,`"fundCode`":`"$code`",`"currentMarketValue`":$amount,`"totalPnl`":$pnl}"
  try {
    $r = Invoke-WebRequest -Uri "$base/api/holdings" -Method POST -Body $body -ContentType 'application/json' -WebSession $s -UseBasicParsing
    if ($r.StatusCode -eq 201) {
      $ok++
      Write-Host "[OK]   $code $($f.name) -> $($f.amount) ($($f.pnl))"
    }
  } catch {
    $status = $_.Exception.Response.StatusCode.value__
    if ($status -eq 409) {
      $skip++
      Write-Host "[SKIP] $code $($f.name) - 已存在"
    } else {
      $fail++
      $msg = $_.ErrorDetails.Message
      Write-Host "[FAIL] $code $($f.name) - $status $msg"
    }
  }
  Start-Sleep -Milliseconds 500
}

Write-Host ""
Write-Host "=== 导入完成 ==="
Write-Host "成功: $ok | 跳过: $skip | 失败: $fail | 总计: $($funds.Count)"
