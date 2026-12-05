## v2.1.3 — 修复硝化加酸量、新增电解盐水自动补水

**移液枪 × 原版化学扩展 兼容补丁**，适用于《深空当铺·可能是偷的》**1.0.0.16（VERSION 100-Rev16）**，
前置：**Pen的移液枪 1.2.1** + **原版化学扩展 1.12.0**。

**Steam 创意工坊：https://steamcommunity.com/sharedfiles/filedetails/?id=3846674523**

### 本版修复 / 新增

**1. 修复：造 TNT 时催化酸加少了、反应不启动（作者反馈）**

VCE 的硝化条件是 `酸 >= WaterHelper.GetTotalVolume(容器) × 10%`，这里的**总液量**包含甲苯、硝酸、水、已生成的 TNT 和酸自己。
VCE 的硝酸是把 NO 气体溶进水里做的（溶气上限 40%），一桶硝酸里往往一半以上是水；用硝酸模式把硝酸补到甲苯的 3 倍时，这些水也会一起进容器，
目标总液量远大于"甲苯 + 硝酸"。旧版 `vce_balance_tnt_catalyst` 是 topup，按 `(甲苯+硝酸) × 11.12%` 算，于是永远差一截，
玩家必须手动补酸。

2.1.3 改用移液枪内置的 `balance` 阶段，直接按**目标真实总液量**补酸：

```
required = max(0, round((总液量 × 10.5% - 目标酸) / (1 - 10.5%)))
transfer = round(required × 源容器总量 / 源容器酸量)
```

- 10% 是 VCE 的真实门槛，多出来的 0.5% 用来吸收整数取整（VCE 用严格 `<` 判失败）。
- 含水、含 TNT 的容器一次到位；已经 ≥10.5% 时不动作。
- 酸源本身含水时第一次会按比例带水：微稀释（p≥0.9）一次点击也有 ~10.38%（够 10% 门槛），明显稀释的多点几次即可
  （每次重新按真实总液量算，达标后提示"已达配平"不再倒液）。

**2. 新增：电解盐水自动补水（10 盐 : 3 水）**

VCE 电解槽按 `WATER_PER_SALT = 0.3`（即 10 盐 : 3 水）消耗盐水；水不够时 `Plan()` 只按剩余水缩量处理，
盐会一直剩着，只能手动补水。现在：

> **超级移液枪绑定一桶水（空枪点水容器，自动进入注水模式）→ 点装食盐的容器一次 = 水补到食盐的 0.3 倍。**

- 向上取整，保证当晚会把盐处理完；已经够水就不动作。
- 只补水、不动盐；电解产生的碱留在容器里不影响判定。
- 容器装不下时按剩余容量截断；倒掉一部分或换大容器后再点一次补齐。
- 普通移液枪不受影响；注水模式原来的"水质混合"行为完全不变（只有目标含食盐时才由本补丁接管）。
- 实现上在 `PenPipette.WaterTransfer.TryTransfer` 前加了一层 Harmony 判定，倒水走移液枪自己的
  `LiquidTransferUtil.PourAmount`（过滤/温度/贴图/音效一致）；钩子失败自动跳过并写 Warn，不影响其他功能。

**3. VCE 1.12.0 规则复核**

对照当前安装的 `VanillaChemExt.dll`（manifest 1.12.0）：硝化门槛 `NITRATE_ACID_SHARE = 0.1`、
电解配比 `WATER_PER_SALT = 0.3`、其余 19 条规则用到的比例/门槛均未变化。
详见 `analysis/notes/feedback-2026-12-05-vce-1.12.0-check.md`。

### 安装

- 订阅并启用 Pen的移液枪 1.2.1 + 原版化学扩展 1.12.0；
- 创意工坊订阅本补丁，或把 `pipette_vce_compat` 文件夹放进 `<Steam>\steamapps\common\Probably Stolen\Mods\`；
- 自检：`pipette rules loaded: 21` + 4 行 `[pipette-vce-compat] hooked ...`
  （新增 `hooked PenPipette.WaterTransfer.TryTransfer (brine water top-up)`）。

### 兼容

- 规则总数仍为 19，无新增本地化键，存档兼容（规则是纯数据，DLL 钩子失败会自动降级）。
- 若前置 mod 以后改掉 `WaterTransfer.TryTransfer` 签名，补水功能会跳过并在日志里写 Warn，其余功能不受影响。
- VCE 1.12.0 新增的 HMX 支线（乌洛托品 → HMX）本次没有单独配平规则，仍需手动补硝酸/催化酸；红矾/钨等新内容同理。

完整说明见 [README](https://github.com/xiaolanyuyi/pipette-vce-compat#readme)。
