## v2.5.0 — 适配 Pen的移液枪 1.2.5 + 补全水玻璃 → 硅胶双向规则

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.1.5（VERSION 101-REV5）** / **1.0.0** / **0.46D**，
前置：**Pen的移液枪 1.2.5**（向下兼容 1.2.3 / 1.2.1）+ **原版化学扩展 1.12.0**（2026-12-13）。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 本版变更

- **适配：Pen的移液枪 1.2.5（重构阶段匹配入口与 `SelectStage`）**
  - 移液枪 1.2.5 将 `HydraReaction.StageHasIntent` 改为三参 `(PipetteRuleStage, GameItem, GameItem)`，并把目标匹配抽离到 `StageTargetsMatch(PipetteRuleStage, GameItem)`。
  - 第 7 条可选钩子升级为优先挂接 `PenPipette.HydraReaction.StageTargetsMatch` Prefix（`HydraCompat.StageTargetsMatchPrefix`），未找到时自动回退至 1.2.3 的 `StageHasIntent` Prefix，同时兼容 1.2.5、1.2.3 与 1.2.1。
- **修复：移液枪 1.2.5 已配平 `topup` 阶段悬停提示“缺少原料”与二次点击整桶倾倒**
  - 移液枪 1.2.5 新增 `HydraReaction.SelectStage` 并在 `StageSubstrateMatches` 里通过 `TopupNeedsFill` 跳过已满足的 `topup` 阶段；当没有后续阶段匹配时 `SelectStage` 返回 `null`，导致悬停显示“目标缺少可反应原料”，且若目标含主液体会触发 `PourAll` 整桶倾倒。
  - 新增第 8 条可选钩子 `PenPipette.HydraReaction.SelectStage` Postfix（`HydraCompat.SelectStagePostfix`）：当 `SelectStage` 返回 `null` 时回退选中源有催化液且目标符合 `StageTargetsMatch` 的 `topup` 阶段，使 `PrepareFormulaStage` 正常返回 `alreadyMax`。
- **新增：水玻璃 → 原版酸 1:1 析出硅胶（双向配平，响应玩家反馈）**
  - 在 `vce_water_glass` 模式新增阶段：`PipetteReactions.json` 新增 `vce_balance_silica_from_acid`（`topup` 1:1 补水玻璃，含核废料 `nc_spent_fuel`/`nc_pu_dissolved`/`nc_fission_products` `forbidOver: 0` 保护），`optional/instant-reactions.json` 同步新增 `vce_silica_gel_from_acid`（`1 水玻璃 + 1 酸 -> 1 硅胶 + 1 碎屑`），并将 `vce_water_glass` 的 `minShare` 从 `0.3` 下调至 `0.15`。
  - 规则总数 22 → 23（7 个自动模式的 10 个阶段 + 13 条内置模式追加）；新增/更新中英本地化键 `vce_mode_water_glass`、`vce_stage_balance_silica_from_acid`、`vce_stage_silica_gel_from_acid`。
- **核对：VCE 1.12.0（2026-12-13 最新构建）**：全部液体 ID、化学计量比与门槛均无变化。
- 自检日志：`pipette rules loaded: 31`（内置 24 + 本补丁 7）与 8 行 `hooked ...`。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
