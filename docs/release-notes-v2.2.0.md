## v2.2.0 — 兼容层从头重构 + 盐水悬停预览与自动解绑 + 总液量催化酸全量对齐 `balance`

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.0.16（VERSION 100-Rev16）**，
前置：**Pen的移液枪 1.2.1** + **原版化学扩展 1.12.0**。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 1. C# 兼容层从头重构（符合 2026-12-10 新版扫描器规范）

- 抽取统一跨模组桥接与共享工具模块 `Upstream.cs`（100% 走游戏提供的 `ModReflect`，零原生 `System.Reflection` 调用），消除跨文件重复代码与硬编码模式常量（水模式改由 `PenPipette.HydraMode.Water` 动态读取）。
- `CompatMod.TryOptionalPatch` 内联编译期字面量 `typeof(...)` + 方法名，提前适配 2026 年 12 月 10 日游戏更新的 `reflection-external` 扫描规则，并接入官方 `ModLog` 日志前缀。
- `OpenedBarrelGuard`（原 `PipetteOpenedBarrelGuard.cs`）优先调用 VCE 的 `Barrel.CanLeave(Liquid)`（不可解析时再回退到本地镜像）；`OnDisable()` 完整重置所有静态缓存（`Patches`、`HydraCompat`、`Upstream`）。
- `BrineTopup` 抽取纯计算结构 `BrinePlan`，`PourAmount` 仅在找不到上游方法时永久降级，单次运行时异常只回退当次操作。

### 2. 新增：电解盐水悬停预览与空源自动解绑

- 新增 `PenPipette.WaterTransfer.Describe` Prefix：超级枪绑定水容器后，鼠标悬停含食盐容器时直接显示本次补水量与水体积变化（或已配平 / 满容 / 源含水不足 50% 提示），不再显示"不可用"。
- `BrineTopup.TryTransferPrefix` 写回 `amount`、`targetBeforeGrade` / `targetAfterGrade` 与 `WaterTransfer.Result.Applied`，源容器倒空后自动触发移液枪常规解绑。
- 本地化精简为官方支持的 `en.csv` 与 `zh.csv`，并新增 4 个盐水预览键（`vce_brine_preview`、`vce_brine_already_enough`、`vce_brine_target_full`、`vce_brine_source_low`）。

### 3. 修复：全 5 处总液量催化酸统一改为 `balance`

此前只有 TNT 与 HMX 的硝化催化酸按真实总液量计算，其余 3 处仍用 `topup` 估算，遇到稀释溶剂（如水或醇水混液）时容易加酸不足。本版全部统一为移液枪内置 `balance` 阶段（直接按 `targetTotal` 反算）：

| 阶段 ID | 反应 | `balanceRatio` | VCE 实装门槛 |
|---|---|---|---|
| `vce_balance_dream_toxin` | 梦魔菌毒素 | `0.025`（2.5%） | `ToxinReaction`：总液量 0.5–5% |
| `vce_balance_ester_catalyst` | 乙酸乙酯酯化 | `0.012`（1.2%） | `FlavorChemistry`：总液量 ≥ 1% |
| `vce_balance_starch_acid` | 淀粉水解糖化 | `0.0075`（0.75%） | `Fermentation`：糖化 ≥ 0.5%，酵母耐受 ≤ 1% |
| `vce_balance_tnt_catalyst` | TNT 硝化 | `0.105`（10.5%） | 保持不变：总液量 ≥ 10% |
| `vce_balance_hmx_catalyst` | HMX 硝化 | `0.105`（10.5%） | 保持不变：总液量 ≥ 10% |

### 安装与自检

- 订阅并启用 **Pen的移液枪 1.2.1** + **原版化学扩展 1.12.0**；
- 创意工坊订阅本补丁，或将 `pipette_vce_compat` 文件夹放进 `<Steam>\steamapps\common\Probably Stolen\Mods\`；
- 自检日志：`pipette rules loaded: 21`（14 内置模式 + 本补丁 7 个模式）+ **5 行** `[pipette_vce_compat] hooked ...`（含新增的 `PenPipette.WaterTransfer.Describe (brine water preview)`）；F8 控制台可跑 `mod-scan pipette_vce_compat`。

### 校验与兼容

- 本地 `build.ps1`：0 警告、0 错误；
- `ScanCheck`：`NO direct System.Reflection calls found`；
- `RuleCheck` / `BalanceCheck` / `PatchCheck`（`net6.0` + 游戏自带 `0Harmony 2.4.2.0`）：全部 `ALL OK`。
- 存档完全兼容。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
