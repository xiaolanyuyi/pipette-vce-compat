## v2.1.4 — 适配 VCE 1.12.0 新增的 HMX 火药支线

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.0.16（VERSION 100-Rev16）**，
前置：**Pen的移液枪 1.2.1** + **原版化学扩展 1.12.0**。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 本版新增：HMX 支线三处配平（规则 19 → 22 条）

VCE 1.12.0 新增「乌洛托品 → HMX」支线（`FlavorChemistry.cs`），三步都可以用超级移液枪一键配平：

| 步骤 | VCE 条件（1.12.0 实装代码） | 新增规则 |
|---|---|---|
| 乌洛托品前体 | `MakeUrotropine`：**2 甲苯 + 1 乙酸 → 1 乌洛托品**，≤ −10°C | 绑定**乙酸**容器点甲苯容器一次：乙酸 = 甲苯 ×1/2（`vce_balance_urotropine`） |
| HMX 硝化 | `NitrateHmx`：**1 乌洛托品 + 3 硝酸 → 1 HMX**，≥50°C | 绑定**硝酸**容器点乌洛托品容器一次：硝酸 = 乌洛托品 ×3（`vce_balance_nitric_hmx`） |
| HMX 催化酸 | `NitrateHmx`：**酸 ≥ 容器总液量 × 10%**（严格 `<` 判失败） | 绑定**原版酸**容器点一次：酸 = 总液量 ×10.5%（`vce_balance_hmx_catalyst`，同 TNT 的 `balance` 写法） |

- 前体规则带 `forbidOver: {vce_nitric_acid: 0}`：容器里只要有一点硝酸就不动作，**不会误加进 TNT 混液**。
- 三条都做成 `patches` 追加阶段：在旧版 VCE（没有 `vce_urotropine` 液体）上会被单独拒绝并写 Warn，**不影响原有 19 条规则**。
- 温度仍由玩家控制：乌洛托品前体需要 ≤ −10°C，HMX 硝化需要 ≥50°C。

### 数值验证（真实 1.2.1 编译器 + 整数 µL 仿真）

| HMX 容器（乌洛托品 + 硝酸 [+ 稀释硝酸带进的水]） | 点击一次后的酸占比 | VCE 门槛 |
|---|---|---|
| 干混 100 mL 乌洛托品 + 300 mL 硝酸 | **10.500%**（余量 +2234 µL） | ≥10% 通过 |
| +450 mL 水（40% 硝酸源） | **10.500%**（余量 +4749 µL） | 通过 |
| +600 mL 水 | **10.500%**（余量 +5586 µL） | 通过 |
| 小批量 2 mL + 6 mL | **10.505%** | 通过 |
| 已含 12% 酸 | 不动作（23.1% 已在门槛上） | 通过 |

前体/硝酸配平为普通 topup：甲苯 100 mL → 乙酸 50 mL；乌洛托品 100 mL → 硝酸 300 mL（已配平不动作）。

### 安装与自检

- 订阅并启用 Pen的移液枪 1.2.1 + 原版化学扩展 1.12.0；
- 创意工坊订阅本补丁，或把 `pipette_vce_compat` 文件夹放进 `<Steam>\steamapps\common\Probably Stolen\Mods\`；
- 自检：`pipette rules loaded: 21`（14 内置模式 + 本补丁 7 个模式；规则阶段数量不在这行里）+ 4 行
  `[pipette-vce-compat] hooked ...`；规则总数 22 条，本地化新增 3 个键。

### 兼容

- 纯 JSON + 本地化 + 文案变更，**DLL 与 2.1.3 相同**；存档兼容。
- 若 VCE 以后改掉乌洛托品/HMX 的液体 id 或比例，对应 3 条规则会被单独拒绝并写 Warn，其余规则照常。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
