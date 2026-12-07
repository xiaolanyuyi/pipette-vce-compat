## v2.3.0 — 模组设置界面切换「一键配平 / 瞬间反应」+ 瞬间反应版同步更新

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.0.16（VERSION 100-Rev16）** 及 **0.46D（正式版）**，
前置：**Pen的移液枪 1.2.1** + **原版化学扩展 1.12.0**。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 1. 新增：模组设置界面（Mods 菜单齿轮按钮一键切换模式）

- 通过官方 `ModConfig`（`ModHelper.GetConfig`）注册设置项 **`启用瞬间反应模式（需重启生效）`**（默认关闭 = 一键配平模式）。
- 开启后，模组加载移液枪规则时通过 `PenPipette.PipetteRules.LoadFromMod` Prefix 自动加载 `optional/instant-reactions.json`，**不再需要手动复制或覆盖文件**。
- 修改设置后按面板提示重启游戏即可切换。

### 2. 全面更新 `optional/instant-reactions.json`（7 模式 + 15 patches）

- **补齐 VCE 1.12.0 HMX 瞬间反应**：
  - `vce_make_urotropine`（乙酸模式）：2 甲苯 + 1 乙酸 → 1 乌洛托品（≤ −10°C，含防混入硝酸门控 `forbidOver: vce_nitric_acid=0`）；
  - `vce_nitrate_hmx`（硝酸模式）：1 乌洛托品 + 3 硝酸 → 1 HMX（≥ 50°C，要求酸 ≥ 10%）。
- **对齐 v2.2 全套机制**：补齐梦帽萃取液 / 水玻璃 / 乙酸乙酯模式、梦毒 / 核废料桶溶解与还原剂配平，并将全 5 处总液量催化酸（含 `vce_balance_starch_acid`）全部统一为 `kind: "balance"`。
- **修复 4 处瞬间模式死锁**：
  - 移除 `vce_lantern_ester`（辣椒素 → 辣酯）上的 `"requires": { "alcohol": 0.8 }` 门控，解决加热 ≥ 50°C 后对纯辣椒素瓶提示"无可反应液体"的问题；
  - 放宽 TNT / HMX / 酯化催化酸阶段的 `requiresAny`（只需底物自身存在，酯化催化酸附带 `forbidOver: vce_capsaicin=0`），支持直接对纯甲苯/纯乌洛托品/纯酒精先加催化酸。
- **补齐全部中英本地化键**：补充设置界面 2 个键与全部 12 条瞬间反应阶段文案，悬停不再显示原始 key。

### 安装与自检

- 在 Mods 菜单中启用 **Pen的移液枪 1.2.1** + **原版化学扩展 1.12.0** + 本补丁；
- 自检日志：`pipette rules loaded: 21` + **6 行** `hooked ...`（新增 `hooked PenPipette.PipetteRules.LoadFromMod (rule preset switch)`）；开启瞬间反应模式时额外打印 `rule preset = instant-reactions (optional/instant-reactions.json)`。

### 校验

- `build.ps1`：0 警告、0 错误；
- `ScanCheck`：`NO direct System.Reflection calls found`；
- `RuleCheck`：`PipetteReactions.json` 与 `optional/instant-reactions.json` 均 `ALL OK`；
- `PatchCheck`（`net6.0` + `0Harmony 2.4.2.0`）：6 个 Harmony 钩子全部 `ALL OK`。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
