## v2.1.1 — 修复模组扫描器拒绝激活

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.0.16（VERSION 100-Rev16）**，
前置：**Pen的移液枪 1.2.1** + **原版化学扩展 1.11.1**（2026-12-03 构建）。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 本版变更

- **修复激活被拒**：2.1.0 读取移液枪规则表时用了原生反射（`Type.GetProperty` / `GetField`），
  被游戏模组扫描器判定为未声明的 `reflection-external` 能力，MOD 列表里显示"无法激活此模组"。
  现在全部改走游戏提供的 `ModReflect`（前置 mod 已在清单里声明），DLL 中不再有 `System.Reflection` 调用。
- 规则、钩子逻辑与 2.1.0 相同（绑定式操作适配、模式判定修复、核废料桶绑定绕过修复，见 2.1.0 说明）。
- 新增本地校验工具 `analysis/tools/scancheck`：用游戏自带 DseCecil 扫 DLL 的反射调用，进游戏前先自检。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
