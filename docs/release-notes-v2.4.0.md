## v2.4.0 — 适配 Pen的移液枪 1.2.3 与 VCE 1.12.0（1.0.1 Junker Update）

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.1.5（VERSION 101-REV5）** / **1.0.0** / **0.46D**，
前置：**Pen的移液枪 1.2.3**（向下兼容 1.2.1）+ **原版化学扩展 1.12.0**（2026-12-12 Junker Update）。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 本版变更

- **修复：移液枪 1.2.3 `StageHasIntent` 导致多阶段规则短路失效**
  - 移液枪 1.2.3 新增的 `HydraReaction.StageHasIntent` 对带 `requiresAny`、`requires` 或 `forbidOver` 的阶段无条件返回 `true`，导致 `PrepareCustomRule` 在首个此类阶段就 `break` 跳出循环，使 `acid`、`reducing` 及瞬间反应版 `vce_nitric_acid` / `ia_acetic_acid` 的后续阶段全部失效。
  - 新增第 7 条可选 Harmony 钩子 `PenPipette.HydraReaction.StageHasIntent` Prefix（`HydraCompat.StageHasIntentPrefix`，100% 走 `ModReflect` 并按阶段缓存），按目标真实底物、`requiresAny` 全量存在及零阈值冲突项精准判定意图；旧版移液枪 1.2.1 自动跳过。
- **修复：防止 `acid`/`base` 新增的 `sugar_precipitation`（糖沉淀）抢先毁糖**
  - 为 `PipetteReactions.json` 与 `optional/instant-reactions.json` 中追加到 `acid` / `base` 模式的全部 11 条 VCE 阶段加上 `"before": "sugar_precipitation"`，保护淀粉糖化与含糖液中和不被提前沉淀成残渣。
- **对齐：`plant_matter` 炭化产率同步 VCE `CharringAceticPatch`**
  - 新增 `set` 补丁，将移液枪 1.2.3 `plant_matter` / `charring_plant_matter` 的产出设为 `char: 0.6` 与 `ia_acetic_acid: 0.3`（30% 乙酸 + 60% 木炭）。
- 自检日志：`pipette rules loaded: 29`（内置 22 + 本补丁 7）与 7 行 `hooked ...`。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
