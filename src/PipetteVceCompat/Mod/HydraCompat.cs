using System;
using System.Collections;
using System.Collections.Generic;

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

        private static List<RuleInfo> _rules;
        private static int _rulesCount = -1;

        internal static void Reset()
        {
            _rules = null;
            _rulesCount = -1;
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

        // ---------------------------------------------------------------- helpers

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
