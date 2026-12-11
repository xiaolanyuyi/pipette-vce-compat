## v2.3.1 — `<GameVersions>` 补充 `1.0.1` 适配游戏 1.0.1.5（VERSION 101-REV5）

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.1.5（VERSION 101-REV5）** / **1.0.0** / **0.46D**，
前置：**Pen的移液枪 1.2.1** + **原版化学扩展 1.12.0**。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 本版变更

- `manifest.xml` 的 `<GameVersions>` 新增 `1.0.1`（同时保留 `1.0.0` 与 `0.46D`）：
  - 覆盖 `1.0.1.5（VERSION 101-REV5）` 及后续 `1.0.1.*` 修订版，消除模组菜单中的版本不匹配提示；
  - 保留 `1.0.0` 与 `0.46D` 以兼容旧分支玩家。
- **无代码与配平规则变更**（DLL、`PipetteReactions.json` 与 `optional/instant-reactions.json` 与 v2.3.0 完全一致）。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
