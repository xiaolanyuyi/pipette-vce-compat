using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace PipetteVceCompat
{
    /// <summary>
    /// Pen_mod_pipette 1.2.1 compatibility.
    ///
    /// 1.2.1 replaced the draw-then-pour flow with container binding and rewrote hydra mode
    /// detection: HydraMode.Detect picks the built-in water mode whenever water is the single
    /// largest liquid, and PipetteRules.DetectByMode ignores minShare (largest share wins, ties
    /// broken by priority). Both changes make diluted VCE reagents unreachable and allow
    /// built-in blend_dream_cap_extract (priority 70) to shadow our 1:1 dream-extract rule (65).
    ///
    /// DetectPostfix keeps built-in modes that still satisfy their own minShare, while letting
    /// pipette_vce_compat rules take over for diluted VCE reagents and blend_* modes.
    /// TryBindPrefix prevents the opened nuclear waste barrel from being bound as a source.
    /// </summary>
    internal static class HydraCompat
    {
        private sealed class RuleInfo
        {
            public string Id;
            public string MainLiquid;
            public double MinShare;
            public int Priority;
            public int Mode;
            public bool Ours;
        }

        private sealed class StageMeta
        {
            public static readonly StageMeta PassthroughMeta = new StageMeta { Passthrough = true };

            public bool Passthrough;
            public string[] RequiresAny;
            public string[] ZeroForbids;
            public string[] TargetLiquids;
            public bool MatchAnyTargetLiquid;
        }

        private static List<RuleInfo> _rules;
        private static int _rulesCount = -1;
        private static readonly Dictionary<object, StageMeta> _stageMeta = new Dictionary<object, StageMeta>();

        internal static void Reset()
        {
            _rules = null;
            _rulesCount = -1;
            _stageMeta.Clear();
        }

        // ---------------------------------------------------------------- Harmony patches

        /// <summary>Postfix for PenPipette.HydraMode.Detect(GameItem source).</summary>
        private static void DetectPostfix(GameItem source, ref int __result)
        {
            try
            {
                if (source == null)
                {
                    return;
                }
                var rules = Rules();
                if (rules == null || rules.Count == 0)
                {
                    return;
                }
                var total = WaterHelper.GetTotalVolume(source);
                if (total <= 0)
                {
                    return;
                }

                if (!ShouldOverrideBuiltIn(__result, source, total, rules))
                {
                    return;
                }

                var best = FindBestOurRule(source, total, rules);
                if (best != null && best.Mode != 0)
                {
                    __result = best.Mode;
                }
            }
            catch (Exception e)
            {
                Log.Warn("hydra detection compatibility check failed: " + e.Message);
            }
        }

        /// <summary>Prefix for PenPipette.PipetteBinding.TryBind(GameItem pipette, GameItem source).</summary>
        private static bool TryBindPrefix(object[] __args, ref bool __result)
        {
            try
            {
                if (__args == null || __args.Length < 2)
                {
                    return true;
                }
                var source = __args[1] as GameItem;
                if (!OpenedBarrelGuard.IsOpenedBarrel(source))
                {
                    return true;
                }
                __result = false;
                Log.Info("refused to bind the opened nuclear waste barrel as a pipette source");
                return false;
            }
            catch (Exception e)
            {
                Log.Error("opened-barrel bind guard failed", e);
                return true;
            }
        }

        /// <summary>
        /// Prefix for PenPipette.HydraReaction.StageTargetsMatch(PipetteRuleStage stage, GameItem target)
        /// in Pipette 1.2.5+, and fallback prefix for StageHasIntent(PipetteRuleStage stage, GameItem target)
        /// in Pipette 1.2.3.
        /// Pipette's built-in check treats RequiresAny as ANY (whereas CustomStageAvailable requires ALL)
        /// and ignores zero-threshold ForbidOver, which causes multi-stage acid / reducing / VCE rules to
        /// match the wrong stage or break out early.
        /// </summary>
        private static bool StageTargetsMatchPrefix(object[] __args, ref bool __result)
        {
            try
            {
                if (__args == null || __args.Length < 2 || __args[0] == null)
                {
                    return true;
                }
                var stage = __args[0];
                var target = __args[1] as GameItem;
                var meta = GetStageMeta(stage);
                if (meta == null || meta.Passthrough)
                {
                    return true;
                }
                if (target == null || WaterHelper.GetTotalVolume(target) <= 0)
                {
                    __result = false;
                    return false;
                }
                for (var i = 0; i < meta.RequiresAny.Length; i++)
                {
                    if (Upstream.Part(target, meta.RequiresAny[i]) <= 0)
                    {
                        __result = false;
                        return false;
                    }
                }
                for (var i = 0; i < meta.ZeroForbids.Length; i++)
                {
                    if (Upstream.Part(target, meta.ZeroForbids[i]) > 0)
                    {
                        __result = false;
                        return false;
                    }
                }
                if (meta.TargetLiquids.Length > 0)
                {
                    if (meta.MatchAnyTargetLiquid)
                    {
                        var any = false;
                        for (var i = 0; i < meta.TargetLiquids.Length; i++)
                        {
                            if (Upstream.Part(target, meta.TargetLiquids[i]) > 0)
                            {
                                any = true;
                                break;
                            }
                        }
                        if (!any)
                        {
                            __result = false;
                            return false;
                        }
                    }
                    else
                    {
                        for (var i = 0; i < meta.TargetLiquids.Length; i++)
                        {
                            if (Upstream.Part(target, meta.TargetLiquids[i]) <= 0)
                            {
                                __result = false;
                                return false;
                            }
                        }
                    }
                }
                if (meta.RequiresAny.Length == 0 && meta.TargetLiquids.Length == 0)
                {
                    return true;
                }
                __result = true;
                return false;
            }
            catch (Exception e)
            {
                Log.Warn("stage target-match compatibility check failed: " + e.Message);
                return true;
            }
        }

        /// <summary>Legacy alias for PenPipette.HydraReaction.StageHasIntent(PipetteRuleStage, GameItem) in Pipette 1.2.3.</summary>
        private static bool StageHasIntentPrefix(object[] __args, ref bool __result)
        {
            return StageTargetsMatchPrefix(__args, ref __result);
        }

        /// <summary>
        /// Postfix for PenPipette.HydraReaction.SelectStage(PipetteRuleMode rule, GameItem pipette, GameItem target, out int index).
        /// Pipette 1.2.5 skips already-satisfied topup stages via TopupNeedsFill so later stages can run,
        /// but if no other stage matches it returns null instead of letting PrepareFormulaStage report
        /// alreadyMax — causing "missing reactants" on hover and PourAll dumping on a second click.
        /// </summary>
        private static void SelectStagePostfix(object rule, GameItem pipette, GameItem target, ref int index, ref object __result)
        {
            try
            {
                if (__result != null || rule == null || pipette == null || target == null || WaterHelper.GetTotalVolume(target) <= 0)
                {
                    return;
                }
                var stages = ModReflect.Get(rule, "Stages") as IEnumerable;
                if (stages == null)
                {
                    return;
                }
                var mainLiquid = ModReflect.Get<string>(rule, "MainLiquid");
                var i = 0;
                foreach (var stage in stages)
                {
                    var idx = i++;
                    if (stage == null)
                    {
                        continue;
                    }
                    var kind = ModReflect.Get<string>(stage, "Kind");
                    if (!string.Equals(kind, "topup", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    var catalytic = ModReflect.Get(stage, "Catalytic");
                    var catLiquid = catalytic != null ? ModReflect.Get<string>(catalytic, "Liquid") : null;
                    if (string.IsNullOrEmpty(catLiquid))
                    {
                        catLiquid = mainLiquid;
                    }
                    if (string.IsNullOrEmpty(catLiquid) || Upstream.Part(pipette, catLiquid) <= 0)
                    {
                        continue;
                    }
                    if (Upstream.CallStageTargetsMatch(stage, target))
                    {
                        __result = stage;
                        index = idx;
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("select-stage compatibility check failed: " + e.Message);
            }
        }

        // ---------------------------------------------------------------- helpers

        private static StageMeta GetStageMeta(object stage)
        {
            if (_stageMeta.TryGetValue(stage, out var cached))
            {
                return cached;
            }

            var id = ModReflect.Get<string>(stage, "Id");
            var kind = ModReflect.Get<string>(stage, "Kind");
            var requiresAnyRaw = ModReflect.Get(stage, "RequiresAny") as IEnumerable;
            var requiresRaw = ModReflect.Get(stage, "Requires") as IDictionary;
            var forbidOverRaw = ModReflect.Get(stage, "ForbidOver") as IDictionary;

            var requiresAny = new List<string>();
            if (requiresAnyRaw != null)
            {
                foreach (var item in requiresAnyRaw)
                {
                    if (item is string reqId && !string.IsNullOrEmpty(reqId) && !requiresAny.Contains(reqId))
                    {
                        requiresAny.Add(reqId);
                    }
                }
            }

            var hasRequires = requiresRaw != null && requiresRaw.Count > 0;
            var hasForbid = forbidOverRaw != null && forbidOverRaw.Count > 0;
            var isOurs = id != null && id.StartsWith("vce_", StringComparison.Ordinal);

            if (!isOurs && requiresAny.Count == 0 && !hasRequires && !hasForbid)
            {
                _stageMeta[stage] = StageMeta.PassthroughMeta;
                return StageMeta.PassthroughMeta;
            }

            var zeroForbids = new List<string>();
            if (forbidOverRaw != null)
            {
                foreach (DictionaryEntry entry in forbidOverRaw)
                {
                    if (entry.Key is string forbidId && !string.IsNullOrEmpty(forbidId) && entry.Value != null)
                    {
                        var threshold = Convert.ToDouble(entry.Value, CultureInfo.InvariantCulture);
                        if (threshold <= 0.0 && !zeroForbids.Contains(forbidId))
                        {
                            zeroForbids.Add(forbidId);
                        }
                    }
                }
            }

            var targetLiquids = new List<string>();
            CollectTargetRef(ModReflect.Get(stage, "Substrate"), targetLiquids);

            var additionalTargetCount = 0;
            if (ModReflect.Get(stage, "AdditionalSubstrates") is IEnumerable additionalRaw)
            {
                foreach (var item in additionalRaw)
                {
                    if (CollectTargetRef(item, targetLiquids))
                    {
                        additionalTargetCount++;
                    }
                }
            }

            if (ModReflect.Get(stage, "Consume") is IDictionary consumeRaw)
            {
                foreach (DictionaryEntry entry in consumeRaw)
                {
                    if (entry.Key is string key && key.StartsWith("target.", StringComparison.Ordinal))
                    {
                        var liqId = key.Substring("target.".Length);
                        if (!string.IsNullOrEmpty(liqId) && !targetLiquids.Contains(liqId))
                        {
                            targetLiquids.Add(liqId);
                        }
                    }
                }
            }

            var meta = new StageMeta
            {
                Passthrough = false,
                RequiresAny = requiresAny.ToArray(),
                ZeroForbids = zeroForbids.ToArray(),
                TargetLiquids = targetLiquids.ToArray(),
                MatchAnyTargetLiquid = string.Equals(kind, "topup", StringComparison.Ordinal) && additionalTargetCount > 0
            };
            _stageMeta[stage] = meta;
            return meta;
        }

        private static bool CollectTargetRef(object liquidRef, List<string> dst)
        {
            if (liquidRef == null)
            {
                return false;
            }
            var liquid = ModReflect.Get<string>(liquidRef, "Liquid");
            if (string.IsNullOrEmpty(liquid))
            {
                return false;
            }

            var hasLocations = false;
            var hasTargetLocation = false;
            if (ModReflect.Get(liquidRef, "Locations") is IEnumerable locations)
            {
                foreach (var loc in locations)
                {
                    hasLocations = true;
                    if (loc is string locStr && string.Equals(locStr, "target", StringComparison.Ordinal))
                    {
                        hasTargetLocation = true;
                        break;
                    }
                }
            }

            var isTarget = hasLocations
                ? hasTargetLocation
                : !string.Equals(ModReflect.Get<string>(liquidRef, "Location"), "pipette", StringComparison.Ordinal);

            if (isTarget && !dst.Contains(liquid))
            {
                dst.Add(liquid);
            }
            return isTarget;
        }

        private static bool ShouldOverrideBuiltIn(int current, GameItem source, int total, List<RuleInfo> rules)
        {
            if (current == 0 || current == Upstream.WaterMode)
            {
                return true;
            }
            var cur = FindByMode(rules, current);
            if (cur == null)
            {
                // Unknown built-in mode whose rule is not loaded; leave it alone.
                return false;
            }
            if (cur.Ours)
            {
                return false;
            }
            if (cur.Id != null && cur.Id.StartsWith("blend_", StringComparison.Ordinal))
            {
                // blend_dream_cap_extract shares its main liquid with our dream-extract rule,
                // and its target check rejects wet extract mixtures as already lethal.
                return true;
            }
            if (string.IsNullOrEmpty(cur.MainLiquid))
            {
                return false;
            }
            var part = Upstream.Part(source, cur.MainLiquid);
            return !(part > 0 && (double)part + 1e-09 >= cur.MinShare * total);
        }

        private static RuleInfo FindBestOurRule(GameItem source, int total, List<RuleInfo> rules)
        {
            RuleInfo best = null;
            var bestShare = -1.0;
            for (var i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                if (!rule.Ours || string.IsNullOrEmpty(rule.MainLiquid))
                {
                    continue;
                }
                var part = Upstream.Part(source, rule.MainLiquid);
                if (part <= 0)
                {
                    continue;
                }
                var share = (double)part / total;
                if (share + 1e-09 < rule.MinShare)
                {
                    continue;
                }
                if (best == null || share > bestShare + 1e-09 ||
                    (Math.Abs(share - bestShare) <= 1e-09 && rule.Priority > best.Priority))
                {
                    best = rule;
                    bestShare = share;
                }
            }
            return best;
        }

        private static RuleInfo FindByMode(List<RuleInfo> rules, int mode)
        {
            for (var i = 0; i < rules.Count; i++)
            {
                if (rules[i].Mode == mode)
                {
                    return rules[i];
                }
            }
            return null;
        }

        private static List<RuleInfo> Rules()
        {
            var raw = Upstream.GetPipetteRules();
            var sequence = raw as IEnumerable;
            if (sequence == null)
            {
                return _rules;
            }

            int count;
            if (raw is ICollection col)
            {
                count = col.Count;
            }
            else
            {
                count = 0;
                foreach (var unused in sequence)
                {
                    count++;
                }
            }

            if (_rules != null && count == _rulesCount)
            {
                return _rules;
            }

            var list = new List<RuleInfo>(count);
            foreach (var rule in sequence)
            {
                try
                {
                    list.Add(new RuleInfo
                    {
                        Id = ModReflect.Get<string>(rule, "Id"),
                        MainLiquid = ModReflect.Get<string>(rule, "MainLiquid"),
                        MinShare = ModReflect.Get<double>(rule, "MinShare"),
                        Priority = ModReflect.Get<int>(rule, "Priority"),
                        Mode = ModReflect.Get<int>(rule, "Mode"),
                        Ours = string.Equals(ModReflect.Get<string>(rule, "SourceModId"),
                            CompatMod.ModId, StringComparison.Ordinal)
                    });
                }
                catch
                {
                    // A malformed rule must not disable the whole compatibility layer.
                }
            }
            _rules = list;
            _rulesCount = count;
            return list;
        }
    }
}
