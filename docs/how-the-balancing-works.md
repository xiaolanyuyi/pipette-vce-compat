# 这个补丁是怎么工作的

## 1. 扩展点：PipetteReactions.json

Pen的移液枪会扫描每个已启用 mod 根目录下的 `PipetteReactions.json`，把里面的 `modes` 与 `patches`
编译进它自己的 hydra 规则表（在内存里，不写回任何文件）。本补丁的规则都用这个公开接口实现，
DLL 只负责三件事：核废料桶守卫、1.2.1 新判定下让 VCE 模式仍能被识别、以及电解盐水自动补水（见 §4、§5、§6）。

规则是纯数据的：

```json
{
  "modes": [ { "id": "...", "mainLiquid": "...", "detect": "share", "minShare": 0.15, "stages": [ ... ] } ],
  "patches": [ { "mode": "acid", "addStage": { ... } } ]
}
```

- `modes`：新增一条 hydra 规则（超级枪**绑定的源容器**里 `mainLiquid` 占主导即进入该模式）。
- `patches`：往内置规则（acid/base/alcohol/reducing…）追加阶段，不覆盖原阶段。

> 1.2.1 起超级移液枪是"绑定式"：空枪点源容器 = 绑定，再点目标 = 按模式转移/配平；
> 不再把液体吸进枪里。公式里的 `pipette.*` / `totalPipette` 现在指**绑定的源容器**。

## 2. 配平（topup）怎么算

每条配平阶段写成：

```json
{
  "id": "vce_balance_crackine",
  "kind": "topup",
  "conversion": false,
  "substrate": { "liquid": "vce_alkaloid", "locations": ["target"] },
  "catalytic": { "liquid": "acid", "locations": ["pipette"] },
  "forbidOver": { "water": 0.01 }
}
```

移液枪内部会把它编译成：

- `required = substrate × ratio`（ratio 取自 `catalyticFullAt`）
- `need = max(0, round(required) - target.催化液体)`
- `transfer = round(need × totalPipette / pipette.催化液体)`

也就是"目标里还差多少试剂"，再按**源容器**里试剂浓度换算成实际倒出的体积
（1.2.1 里 `totalPipette` / `pipette.*` = 绑定源容器的总量 / 该液体量）。
`need = 0` 时移液枪直接返回"已达配平"，不会倒液——所以重复点目标是安全的。

`forbidOver` / `requires` 是按**目标液体占比**的前置条件（例如快克因要求含水 ≤1%、
生石灰苛化要求碱 ≥50%），不满足时该阶段不触发。

### 少数步骤用 `balance`（按目标总液量）而不是 topup

VCE 的硝化要求 `酸 ≥ 容器总液量 × 10%`（`FlavorChemistry.Nitrate`），而 topup 只能按**底物**比例算。
所以 `vce_balance_tnt_catalyst` 写成内置的 `kind: "balance"` 阶段（和移液枪自己的「矿物质补平」同一套）：

```
targetTotal = 目标总液量（含甲苯、硝酸、水、已生成的 TNT、酸）
required    = max(0, round((targetTotal × 0.105 - target.acid) / (1 - 0.105)))
transfer    = round(required × 源容器总量 / 源容器酸量)
```

10% 是 VCE 的真实门槛（严格 `<` 判失败），0.5% 是整数取整余量。这样"稀释硝酸带进来的水"也被算进总液量，
不会再出现"按甲苯算 10%、实际总量 10% 不够"的问题。VCE 1.12.0 新增的 HMX 硝化（`NitrateHmx`）用的是同一条
"酸 ≥ 总液量 10%"门槛，所以 `vce_balance_hmx_catalyst` 也用同一套 `balance` 写法，只是把 `requiresAny` 换成
乌洛托品 + 硝酸；乌洛托品前体（2 甲苯 + 1 乙酸）和 HMX 的硝酸配比（1 乌洛托品 + 3 硝酸）则是普通 `topup`。

## 3. 为什么是"配平"而不是"瞬间反应"

VCE 的化学是挂在容器每秒 tick（夜间额外 360 tick）上的持续结算。移液枪的 hydra 原本可以在拖拽瞬间
直接结算反应；但那样会跳过 VCE 的速率与平衡。本补丁选择只调比例，让 VCE 自己按原节奏反应，
效果等同于"自动、精确地加试剂"，而不是加速器。

## 4. 检测阈值与优先级

移液枪的 hydra 模式完全由"绑定的源容器里哪种主液体最多"推断（没有选择 UI）。
VCE 很多试剂天生稀释（生石灰 25–30%、硅胶 ≤50%、乙酸 ≤33%、硝酸 ≤40%、水玻璃/乙酸乙酯也常含水），
所以本补丁把阈值下调（12–30%）。

移液枪 **1.2.1** 换了判定方式：先看"水是不是最多的液体"（是则进内置「注水」模式），
再按"占比最大的规则"选模式，并且不再读取 `minShare`。稀释试剂因此会被判成注水模式。
本补丁的 DLL 在 `PenPipette.HydraMode.Detect` 上加了 Postfix：

- 内置模式仍然达到**它自己的** `minShare` 时，保持内置结果（不抢移液枪原有行为）；
- 否则让本补丁的 VCE 模式按自己的阈值（12–30%）接管，按占比最大、同占比比 priority 选一条。

另外 1.2.1 新增的内置 `blend_dream_cap_extract`（主液体同为梦帽萃取液、priority 70 > 65）
会在平票时压过本补丁的梦帽萃取液模式；但它的"兴奋混合"阶段遇到含梦魇帽萃取液的湿目标会以
"已致命"拒绝，梦毒配不平。检测层因此让本补丁的 1:1 梦毒模式优先接管。

## 5. 核废料桶守卫（DLL）

VCE 把撬开的核废料桶做成"内容物不能离开"的容器，方式是在 `WaterHelper.TransferLiquid` 上做拦截。
移液枪不走这个函数（它直接改物品的液体 tag），所以本补丁分两条路处理：

- **普通移液枪**（`PipetteTransfer.OnTarget`）：空枪点到桶上时，Prefix 记录桶内所有"不允许离开"的液体，
  Postfix 原样放回；倒入方向完全不动，便于溶解/还原/萃取/玻璃固化。
- **超级移液枪（1.2.1 绑定式）**（`PipetteBinding.TryBind`）：拒绝把撬开的核废料桶绑成源容器。
  否则"绑桶 → 点空容器"就能一次把整桶倒进别的容器，而 `OnTarget` 只看得到目标，看不到源容器。

跨 mod 调用走游戏提供的 `ModReflect`（前置 mod 需在 manifest 的 `<Prerequisites>` 里声明），
不申请反射能力。因为游戏加载器在调用 `OnEnable` 时还没把模组登记进 `ModLoader.Mods`，
守卫会等到第一个"所有模组登记完成"的钩子（模组资产加载 / 读档 / 新游戏）再安装。

## 6. 电解盐水补水（DLL）

VCE 电解槽每天按 `1 盐 : 0.3 水`（`Electrolyzer.WATER_PER_SALT`）消耗盐水；水不够时 `Plan()` 只按
`floor(水 / 0.3)` 缩量处理，剩下的盐不动，玩家只能反复手动补水。

移液枪的注水模式（mode 13）由 `PenPipette.WaterTransfer.TryTransfer` 执行，只做**水质等级混合**：
目标里除了水/惰性杂质以外的任何液体（包括 `vce_salt` 和电解产生的 `base`）都会让它直接拒绝。
补丁因此在 `WaterTransfer.TryTransfer` 上加了一个 **Prefix**：

- 目标里 `vce_salt > 0` 时：`need = ceil(盐 × 0.3) - 目标水`；
  按 `need × 源容器总量 / 源容器水` 折算实际倒出体积（和移液枪的换算公式一致），
  优先调用移液枪自己的 `PenPipette.LiquidTransferUtil.PourAmount` 倒水（过滤/温度/贴图/音效一致），
  然后返回 `false` 跳过水质混合阶段。
- 其他目标返回 `true`，原样交给移液枪的水质混合逻辑，行为完全不变。
- 源容器水不到一半、目标已满时跳过并写 Info/Warn 日志；`PourAmount` 在未来版本改名时自动退回本地的
  按比例倾倒实现，不会让整个补丁失效。
