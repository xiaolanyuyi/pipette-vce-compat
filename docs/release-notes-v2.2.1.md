## v2.2.1 — `<GameVersions>` 补充 `0.46D` 适配非测试版

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.0.16（VERSION 100-Rev16）** 及 **0.46D（正式版/非测试版）**，
前置：**Pen的移液枪 1.2.1** + **原版化学扩展 1.12.0**。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 本版变更

- `manifest.xml` 的 `<GameVersions>` 现在同时列出 `1.0.0` 与 `0.46D`：
  - 消除正式版（非测试版，`0.46D`）玩家在模组菜单中的版本不匹配提示；
  - 在 `1.0.0.x` 分支下 `0.46D` 不触发警告，`1.0.0` 仍保持绿色匹配。
- **无代码与配平规则变更**（DLL 与 `PipetteReactions.json` 与 v2.2.0 完全一致）。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
