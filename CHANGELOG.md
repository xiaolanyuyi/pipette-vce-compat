# 更新记录

## 2.5.1 — 2026-12-23（适配 Pen的移液枪 1.2.6 / VCE 最新构建 + 新增勾兑酒乙酸乙酯配平）

- **兼容：VCE 2026-12-23 构建将类型迁入 `VanillaChemExt` 命名空间**：
  - `Upstream.cs` 中的 `Barrel` 桥接改为优先查找 `VanillaChemExt.Barrel`，找不到再回退 `Barrel`，兼容新旧版本 VCE。
- **适配：Pen的移液枪 1.2.6（2026-12-14 构建）**：
  - 核对全部 8 个 Harmony 钩子与反射成员、`Rules/hydra.json`（仍为 24 个内置模式），无需改动钩子逻辑。
- **新增：勾兑酒乙酸乙酯 1.5‰ 配平规则（响应玩家反馈）**：
  - 此前 `ia_ethyl_acetate` 模式仅有核废料萃取阶段 `vce_balance_extractant`，绑定乙酸乙酯对带酒精的水使用会提示没有配方。
  - 在 `PipetteReactions.json` 与 `optional/instant-reactions.json` 的 `ia_ethyl_acetate` 模式新增 `vce_balance_blended_wine`（`kind: "balance"`，`balanceLiquid: "ia_ethyl_acetate"`，`balanceRatio: 0.0015`，落在 VCE `BlendedWine` 理想酯香区间 1–2‰ 中点）。
  - 限定 `requiresAny: ["alcohol", "water"]`（经 `StageTargetsMatchPrefix` 按 AND 匹配，仅触发于同时含酒精与水的容器），并加核废料三项 `forbidOver: 0` 保护；未改动 `alcohol` 模式以免干扰其他含水/酒精配方。
  - 规则总数 23 → 24；更新中英本地化键 `vce_mode_ethyl_acetate`，新增 `vce_stage_balance_blended_wine`。

## 2.5.0 — 2026-12-13（适配 Pen的移液枪 1.2.5 + 补全水玻璃 → 硅胶双向规则）

- **适配：Pen的移液枪 1.2.5（重构阶段匹配入口与 `SelectStage`）**：
  - 移液枪 1.2.5 将 `HydraReaction.StageHasIntent` 改为三参 `(PipetteRuleStage, GameItem, GameItem)`，并把目标匹配抽离到 `StageTargetsMatch(PipetteRuleStage, GameItem)`。原 1.2.3 的 `StageHasIntent` 钩子因此失效，导致 HMX 催化酸被 TNT 阶段抢占、含酒精时的糖化加酸/糖沉淀受阻，以及多阶段 `forbidOver` 失效。
  - 将第 7 条可选钩子升级为优先挂接 `PenPipette.HydraReaction.StageTargetsMatch` Prefix（`HydraCompat.StageTargetsMatchPrefix`），若未找到则自动回退到 1.2.3 的 `StageHasIntent` Prefix，同时兼容 1.2.5、1.2.3 与 1.2.1。
- **修复：移液枪 1.2.5 已配平 `topup` 阶段悬停提示“缺少原料”且二次点击会整桶倾倒**：
  - 移液枪 1.2.5 新增 `HydraReaction.SelectStage` 并在 `StageSubstrateMatches` 里通过 `TopupNeedsFill` 跳过已满足的 `topup` 阶段；当没有后续阶段匹配时 `SelectStage` 返回 `null`，导致悬停显示“目标缺少可反应原料”，且若目标含有主液体会触发 `PourAll` 整桶倾倒。
  - 新增第 8 条可选钩子 `PenPipette.HydraReaction.SelectStage` Postfix（`HydraCompat.SelectStagePostfix`）：当 `SelectStage` 返回 `null` 时，回退选中第一个源有催化液且目标符合 `StageTargetsMatch` 的 `topup` 阶段，让 `PrepareFormulaStage` 正常返回 `alreadyMax`（悬停显示“已达到最大效率，无需额外添加”，点击不倒液）。
- **新增：水玻璃 → 原版酸 1:1 析出硅胶（响应玩家反馈，双向均支持）**：
  - 此前仅在 `acid` 模式有 `vce_balance_water_glass`（绑定酸点水玻璃），绑定**水玻璃**去点**原版酸**会提示缺少配方。
  - 在 `vce_water_glass` 模式新增阶段：`PipetteReactions.json` 新增 `vce_balance_silica_from_acid`（`topup` 1:1 配平，带核废料 `nc_spent_fuel`/`nc_pu_dissolved`/`nc_fission_products` `forbidOver: 0` 保护，防止含残留酸的核废料桶误触发），`optional/instant-reactions.json` 同步新增 `vce_silica_gel_from_acid`（`1 水玻璃 + 1 酸 -> 1 硅胶 + 1 碎屑`），并将 `vce_water_glass` 的 `minShare` 从 `0.3` 下调至 `0.15`。
  - 规则总数 22 → 23（7 个自动模式的 10 个阶段 + 13 条内置模式追加）；新增/更新中英本地化键 `vce_mode_water_glass`、`vce_stage_balance_silica_from_acid`、`vce_stage_silica_gel_from_acid`。
- **核对：VCE 1.12.0（2026-12-13 最新构建）**：
  - 反编译对比新增了 `ReactionClock`、`VanillaReactionStepPatch`、`IceWaterPurityPatch`、`CharringAceticPatch`、`SugarHydrolysisGuardPatch` 与 `MakeUrotropine` 冷冻标记支持；所有液体 ID、化学计量比与门槛均无变化。
- 自检日志更新为 `pipette rules loaded: 31`（移液枪 1.2.5 内置 24 + 本补丁 7 个模式）与 8 行 `hooked ...`。

## 2.4.0 — 2026-12-12（适配 Pen的移液枪 1.2.3 与 VCE 1.12.0 Junker Update 联动更新）

- **修复：移液枪 1.2.3 的 `StageHasIntent` 导致多条酸/还原剂/HMX 规则彻底瘫痪**：
  - 移液枪 1.2.3 新增的 `HydraReaction.StageHasIntent` 在阶段带 `requiresAny`、`requires` 或 `forbidOver` 时会无条件返回 `true`，导致 `PrepareCustomRule` 遇到第一个带这些字段的阶段就 `break` 跳出循环。
  - 新增第 7 条可选 Harmony 钩子 `PenPipette.HydraReaction.StageHasIntent` Prefix（`HydraCompat.StageHasIntentPrefix`，100% 走 `ModReflect` 并按阶段引用缓存）：按目标容器真实底物、`requiresAny` 全量存在以及零阈值 `forbidOver` 冲突项准确判定意图；在移液枪 1.2.1 / 旧分支下因找不到 `PipetteRuleStage` 自动跳过，保持向下兼容。
- **修复：防止移液枪 1.2.3 `acid`/`base` 新增的 `sugar_precipitation` 抢先毁糖**：
  - VCE 的营养果糊同时含淀粉与糖，VCE 自身已用 `SugarHydrolysisGuardPatch` 保护低浓度酸/碱不沉淀糖。
  - 两份规则预设（`PipetteReactions.json` 与 `optional/instant-reactions.json`）中追加到 `acid` / `base` 的全部 11 条 VCE 阶段均加上 `"before": "sugar_precipitation"`，排在糖沉淀之前（移液枪 1.2.1 下自动退回末尾追加）。
- **对齐：`plant_matter` 炭化产物同步 VCE `CharringAceticPatch`（30% 乙酸 + 60% 木炭）**：
  - 移液枪 1.2.3 新增的 `plant_matter` 炭化阶段直接修改液体 Tag 而绕过 `ChemicalHelper.HandleCharringReaction`，导致丢失 VCE 的乙酸副产物。
  - 两份规则预设新增 `set` 补丁，将 `plant_matter` / `charring_plant_matter` 的产出设为 `char: 0.6` 与 `ia_acetic_acid: 0.3`（移液枪 1.2.1 下自动跳过）。
- 自检日志更新为 `pipette rules loaded: 29`（移液枪 1.2.3 内置 22 + 本补丁 7 个模式）与 7 行 `hooked ...`。

## 2.3.1 — 2026-12-11（`<GameVersions>` 补充 `1.0.1` 适配游戏 1.0.1.5 / VERSION 101-REV5）

- **`manifest.xml` 的 `<GameVersions>` 新增 `1.0.1`（同时保留 `1.0.0` 与 `0.46D`）**：
  - 适配《深空当铺·可能是偷的》`1.0.1.5（VERSION 101-REV5）` 及后续 `1.0.1.*` 修订版，消除模组菜单中的版本不匹配警告。
- **无代码与配平规则变更**（DLL 与 `PipetteReactions.json` / `optional/instant-reactions.json` 与 v2.3.0 完全一致）。

## 2.3.0 — 2026-12-07（模组设置界面切换「一键配平 / 瞬间反应」 + 瞬间反应版同步更新）

- **新增：模组设置界面（Mods 菜单齿轮按钮 → 规则模式切换）**：
  - 通过官方 `ModConfig` 注册「启用瞬间反应模式（需重启生效）」开关（默认关闭 = 一键配平模式），开启后在加载移液枪规则时自动切换到 `optional/instant-reactions.json`，无需手动覆盖文件。
  - 新增第 6 条 Harmony 钩子 `PenPipette.PipetteRules.LoadFromMod` Prefix（`CompatConfig.cs`）。
- **全面更新 `optional/instant-reactions.json`**：
  - 对齐 VCE 1.12.0 + v2.2 全部 22 条规则（7 个自定义模式 + 15 条 patches）：补齐 HMX 瞬间反应（`vce_make_urotropine`、`vce_nitrate_hmx`）、保留梦毒/核废料配平及全部 5 处总液量 `balance` 催化酸（包括 `vce_balance_starch_acid` 改用 `balance`）。
  - 为全部 12 条瞬间反应阶段补齐中英本地化 `labelKey`（悬停不再显示原始 key），并新增设置界面中英本地化键 `vce_cfg_instant_label` / `vce_cfg_instant_tooltip`。

## 2.2.1 — 2026-12-07（`<GameVersions>` 补充 `0.46D` 适配非测试版玩家）

- **`manifest.xml` 的 `<GameVersions>` 新增 `0.46D`（同时保留 `1.0.0`）**：
  - 仍在使用正式版（非测试版，版本号上报为 `0.46D`）的玩家启用本补丁时不再弹出版本不匹配警告。
  - 按官方 ModdingGuide 说明，在 `1.0.0.x` 测试版下 `0.46D` 会无色显示且不触发警告，两条分支均可正常绿色/无警告启用。
- **无代码与配平规则变更**（与 v2.2.0 完全一致）。

## 2.2.0 — 2026-12-07（代码从头重构 + 盐水悬停预览/自动解绑 + 5 处总液量催化酸统一为 `balance`）

- **C# 兼容层从头重构**：
  - 抽取统一跨模组桥接与标签/本地化工具模块 `Upstream.cs`（严格 100% 走 `ModReflect`，零 `System.Reflection` 调用），消除 `Part` / `SetPart` 等跨文件重复代码与硬编码模式常量（水模式改由 `HydraMode.Water` 动态读取）。
  - 核废料桶 `OpenedBarrelGuard`（原 `PipetteOpenedBarrelGuard.cs`）优先调用 VCE 的 `Barrel.CanLeave`（若不可解析再降级到本地镜像）。
  - `BrineTopup` 抽取纯计算结构 `BrinePlan`；`PourAmount` 仅在找不到上游方法时永久降级，瞬时异常仅本次回退到本地倒液。
  - `OnDisable()` 完整重置所有静态缓存（`Patches`、`HydraCompat`、`Upstream`）。
- **新增：电解盐水悬停预览与空源自动解绑**：
  - 新增 `PenPipette.WaterTransfer.Describe` Prefix：绑定水容器后鼠标悬停含食盐容器，直接显示本次补水量及水量变化（或已配平/满容/低含水提示），不再显示"不可用"。
  - `TryTransferPrefix` 现在会写回 `amount`、`targetBeforeGrade` / `targetAfterGrade` 与 `WaterTransfer.Result.Applied`，源容器倒空后自动触发移液枪常规解绑。
  - 新增 4 个本地化键：`vce_brine_preview`、`vce_brine_already_enough`、`vce_brine_target_full`、`vce_brine_source_low`。
- **修复：其余 3 处按总液量判定的催化酸全部改用 `balance`**（与 TNT/HMX 一致，稀释溶液不再加酸不足）：
  - `vce_balance_dream_toxin`：`balanceRatio: 0.025`（VCE `ToxinReaction` 要求总液量 0.5–5%）。
  - `vce_balance_ester_catalyst`：`balanceRatio: 0.012`（VCE `FlavorChemistry` 门槛为总液量 ≥ 1%）。
  - `vce_balance_starch_acid`：`balanceRatio: 0.0075`（VCE `Fermentation.Hydrolyze` 门槛 ≥ 0.5%，酵母耐受上限 1%）。
- 自检日志新增第 5 行 `hooked PenPipette.WaterTransfer.Describe (brine water preview)`。

## 2.1.4 — 2026-12-05（适配 VCE 1.12.0 新增的 HMX 支线）

VCE 1.12.0 新增「乌洛托品 → HMX」火药支线，三步都可用超级移液枪配平（纯 JSON 规则，无 DLL 变更）：

- **乙酸模式**：目标含甲苯时补乙酸到甲苯的 1/2（`vce_balance_urotropine`；VCE `MakeUrotropine`：2 甲苯 + 1 乙酸 → 1 乌洛托品，≤ −10°C）。
  为避免误加进 TNT 混液，该阶段带 `forbidOver: {vce_nitric_acid: 0}`（容器里只要有一点硝酸就不动作）。
- **硝酸模式**：目标含乌洛托品时补硝酸到乌洛托品的 3 倍（`vce_balance_nitric_hmx`；VCE `NitrateHmx`：1 乌洛托品 + 3 硝酸 → 1 HMX，≥50°C）。
  与原有「硝酸 = 甲苯×3」是同一模式里的两个阶段，互不干扰。
- **酸模式**：目标含乌洛托品 + 硝酸时，把原版酸补到**容器总液量**的 10.5%（`vce_balance_hmx_catalyst`，`kind: "balance"`；
  VCE `NitrateHmx` 的酸门槛与 TNT 相同：`acid ≥ 总液量 × 10%`，严格 `<`）。
- 三条都做成 `patches` 追加阶段：在旧版 VCE（没有 `vce_urotropine` 液体）上会被单独拒绝并写 Warn，**不影响原有规则**。
- 规则总数 19 → 22（7 个自动模式的 9 个阶段 + 13 条内置模式追加）；本地化新增 3 个键。
- 温度仍由玩家控制（乌洛托品前体 ≤ −10°C、HMX 硝化 ≥50°C），配平只负责比例。

## 2.1.3 — 2026-12-05（修复硝化催化酸按"甲苯+硝酸"算、新增电解盐水自动补水）

- **修复：造 TNT 时催化酸加少了、反应不启动**。VCE 的硝化条件是
  `酸 >= WaterHelper.GetTotalVolume(容器) × 10%`——**总液量**包含甲苯、硝酸、水、已生成的 TNT 和酸自己。
  VCE 的硝酸是"把 NO 溶进水里"做的（溶气上限 40%），所以一桶硝酸里常有一半以上是水；用硝酸模式补到
  甲苯×3 时这些水也会进容器，目标总液量远大于"甲苯+硝酸"。旧规则 `vce_balance_tnt_catalyst` 是
  topup，按 `(甲苯+硝酸)×11.12%` 算，于是永远差一截，玩家必须手动补酸。
  现在改用移液枪内置的 `balance` 阶段：`required = (总液量×10.5% - 目标酸) / (1-10.5%)`，
  **直接按真实总液量**补酸；0.5% 是整数取整余量（VCE 只在 <10% 时停手）。已 ≥10.5% 不动作。
  标签文案同步改为"液总量的 10.5%"。
- **新增：电解盐水自动补水（10 盐 : 3 水）**。VCE 电解槽按 `WATER_PER_SALT = 0.3` 消耗盐水，水不够时
  只按剩余水缩量处理，盐会剩着。现在**绑定水容器（超级枪自动进入注水模式）→ 点装食盐的容器一次**，
  水就补到食盐量的 0.3 倍（向上取整，保证当晚会把盐处理完）；已够水不动作，只补水不动盐，
  电解产生的碱留在容器里也不影响判定。
  实现：在 `PenPipette.WaterTransfer.TryTransfer` 前加一层 Harmony 判定，只接管"目标含 `vce_salt`"的情形，
  用移液枪自己的 `LiquidTransferUtil.PourAmount` 倒水（过滤/温度/贴图/音效与普通转移一致），
  其余注水（水质混合）行为完全不变。钩子失败会自动跳过并写 Warn，不影响其他功能。
- **VCE 1.12.0 复核**：硝化门槛 `NITRATE_ACID_SHARE = 0.1`、电解配比 `WATER_PER_SALT = 0.3`、
  其余 19 条规则用到的比例/门槛均未变化（见 `analysis/notes/feedback-2026-12-05-*`）。
- 自检日志新增第 4 行 `hooked PenPipette.WaterTransfer.TryTransfer (brine water top-up)`。
- 无新增规则、无新增本地化键（规则总数仍为 19）。

## 2.1.2 — 2026-12-04（修复往核废料桶倒试剂被"还原"、快克因成盐配平被水门槛挡住）

- **修复：往开盖核废料桶倒试剂后酸/还原剂"凭空消失"**。1.2.1 的超级枪是"路由器"：枪本身是空的，
  试剂在绑定的源容器里。旧的桶守卫看到"目标=桶、枪是空的"，误以为是普通枪在吸取，于是在操作后把
  桶里的液体恢复原状——而源容器的酸已经被扣掉，表现为"酸减少、桶没变化"。
  现在守卫只对**普通移液枪**生效；超级枪的"桶当源容器"方向由 `PipetteBinding.TryBind` 拒绝，
  往桶里倒试剂（溶解/还原/萃取/玻璃固化）不再被回滚。
- **快克因成盐配平不再被"含水 >1%"静默跳过**：原来的 `forbidOver water` 门槛在碱液还湿的时候直接不动作，
  玩家看不到任何反馈。现在即使含水也会把酸补到生物碱的 10%（酸不会蒸发，先加进去没坏处）；
  VCE 成盐本身仍要求含水 ≤1%、温度 ≥100°C，把水烧掉后就会开始成盐。
- 其余规则、钩子与 2.1.1 相同。

## 2.1.1 — 2026-12-04（修复模组扫描器拒绝激活）

- **修复**：2.1.0 里读取移液枪规则表用了原生反射（`Type.GetProperty` / `GetField`），被游戏的模组扫描器
  判定为未声明的 `reflection-external` 能力而**拒绝激活**。现在规则读取全部改走游戏提供的 `ModReflect`
  （前置 mod 已在清单声明），DLL 里不再有任何 `System.Reflection` 调用，无需申请能力。
- 新增本地校验工具 `analysis/tools/scancheck`（用游戏自带的 DseCecil 扫 DLL 里的反射调用），
  以后改 DLL 可以先扫一遍再进游戏。
- 规则、DLL 钩子逻辑、文档内容与 2.1.0 相同。

## 2.1.0 — 2026-12-04（适配移液枪 1.2.1）

前置 mod 更新后补丁失效，本次从 DLL + 规则两侧重新接上：

- **适配 Pen的移液枪 1.2.1 的绑定式操作**：超级移液枪不再"吸进枪里再拖"，而是先绑定源容器、再点目标容器；
  实际试剂来自源容器，不再受 100 mL 枪容量限制。JSON 公式本身不用改（`pipette.*` 现在就是源容器的量）。
- **修复 VCE 模式识别被 1.2.1 的新判定吃掉**（`PenPipette.HydraMode.Detect` 加 Harmony Postfix）：
  1.2.1 会先判"水是不是最多的液体"，是就直接进「注水」模式；且不再看 `minShare`，改成占比最大者胜。
     VCE 的稀释试剂（硝酸溶液 ≤40%、水玻璃、硅胶、乙酸乙酯、梦帽萃取液）因此全被判成注水模式。
     新逻辑：内置模式仍达到自己的阈值时不动它，否则让本补丁的 VCE 模式按自己的阈值（12–30%）接管。
- **修复梦帽萃取液模式被 1.2.1 新增的 `blend_dream_cap_extract` 压制**：两者主液体相同，内置模式 priority 70 > 65、
  平票时胜出；但它的兴奋混合阶段在遇到"含梦魇帽萃取液的湿目标"时会以"已致命"拒绝，导致 1:1 梦毒配不平。
  现在检测层让本补丁的梦帽萃取液配平模式接管（想用兴奋混合可改用梦魇帽萃取液作源）。
- **核废料桶守卫补上绑定式绕过**（`PenPipette.PipetteBinding.TryBind` 加 Harmony Prefix）：
  1.2.1 下可以把撬开的核废料桶绑成源容器、再点空容器整桶倒出，旧守卫只盯 `OnTarget` 的吸取方向，拦不住。
  现在拒绝把 `nc.opened_waste` 绑成源容器；普通移液枪的吸取守卫保留；往桶里倒试剂不受影响。
- 规则微调：硝化催化酸系数 0.1111 → 0.1112、酯化催化酸系数 0.0202 → 0.0203（避免整数取整后差 1 µL
  掉到 VCE 的 10% / 1% 门槛以下）。规则总数仍为 19 条。
- 自检日志更新：1.2.1 把 `pipette patch applied` 降为 Debug 不再默认打印；改为看 `pipette rules loaded: 21`
  与 3 行 `[pipette-vce-compat] hooked ...`（OnTarget / HydraMode.Detect / PipetteBinding.TryBind）。
- 无新增本地化键；VCE 1.11.1（2026-12-03 构建）侧核对：24 个液体 id、19 条规则的比例/温度/门槛、核废料桶
  与辐射规则均未变（详见 analysis/notes/vce-update-report.md）。

## 2.0.2 — 2026-11-29

- 新增 1 条配平：**糖化加酸**（`vce_balance_starch_acid`，挂在「酸」内置模式）。
  目标容器里有淀粉（`starch`）时，把酸拖上去一次，自动补到
  `(水 + 淀粉 + 糖 + 植物碎屑) × 0.75%`；已经够量就不再倒。
  背景：VCE 的淀粉水解要求 `acid ≥ 总液量 × 0.5%`（`Fermentation.cs:7/89`），而 topup 只能按底物比例算，
  所以用「水+淀粉+糖+植物碎屑」近似总量、比例取 0.75% 以扛住整数取整，实际落在 0.75–0.79%
  （正好在酿造手册的 0.5–1% 区间内）。
- 规则总数 18 → 19（7 个新模式 + 12 条内置模式追加）。
- 本地化新增 `vce_stage_balance_starch_acid`（zh / zh-CN / zh-Hans / en）。
- 无代码/DLL 变更（纯 JSON + 本地化 + 版本号）。

## 2.0.1 — 2026-11-27（上架准备）

- `manifest.xml` 的 `<GameVersions>` 从旧编号 `0.46D` 改为 `1.0.0`（覆盖 1.0.0.16 / VERSION 100-Rev16；
  旧编号在 1.0 之后的游戏里会被当作 pre-1.0 numbering 忽略，不再参与兼容着色）。
- 新增 `preview.png`（512×512，<1 MB）：模组菜单预览图 / 创意工坊物品预览图。
- 新增创意工坊发布资料：`workshop/pipette_vce_compat.vdf`（VDF 模板）、
  `workshop/description.bbcode`（中英双语工坊描述）、`workshop/PUBLISHING.md`（steamcmd 发布步骤）。
- 无代码与配平规则变更。

## 2.0.0 — 2026-11-27

- **重做为「一键配平版」**：18 条规则全部改为移液枪内置 `topup` 配平（`conversion:false`），
  只补试剂到配方比例，反应仍交给原版化学扩展结算（不再是"拖一下瞬间反应完"）。
- 新增 7 个 hydra 模式：生石灰苛化、硅胶脱氟、硝酸硝化、乙酸酯化、梦帽/梦魇萃取液 1:1、水玻璃玻璃固化、乙酸乙酯钚萃取。
- 内置酸/碱/酒精/还原剂模式追加 11 条配平阶段（含梦毒/硝化/酯化所需催化酸比例）。
- 稀释试剂检测阈值下调（生石灰 12%、硅胶/硝酸/乙酸 15%、梦帽萃取液 20%、乙酸乙酯 25%、水玻璃 30%），
  优先级降到 65 以避免抢内置模式行为。
- **修复**：核废料桶守卫在正常启动路径下装不上——游戏加载器先调用 `OnEnable` 后登记模组，
  跨模组反射此时不可用；改为在所有模组登记完成的游戏钩子里延迟安装（幂等 + 自动退订）。
- 守卫还原液体后补充调用移液枪的视觉刷新与模式清理，消除"空枪仍显示满、残留模式标签"。
- 可选"瞬间反应版"规则同步新的检测阈值（`mod/optional/instant-reactions.json`）。

## 1.1.0 — 2026-11-27

- 追加 4 条规则：硝酸硝化、乙酸酯化、快克因成盐、失能剂辣酯。

## 1.0.0 — 2026-11-27

- 首个版本：2 个 hydra 模式（生石灰苛化、硅胶脱氟）+ 4 条阶段补丁 + 核废料桶守卫。