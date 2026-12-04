using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace PipetteVceCompat
{
    /// <summary>
    /// Pen_mod_pipette 1.2.1 compatibility.
    ///
    /// 1.2.1 replaced the "draw the reagent into the pipette, then click the target" flow with a
    /// binding flow (bind a source container, then click the target) and rewrote hydra mode
    /// detection: HydraMode.Detect answers the built-in water mode whenever water is the single
    /// largest liquid, and PipetteRules.DetectByMode no longer honours minShare, so the rule with
    /// the largest share wins (ties go to the higher priority). Both changes make our VCE modes
    /// unreachable:
    ///   - VCE reagents are usually diluted in water (nitric acid is capped at 40%, silica gel
    ///     and water glass come out of wet reactions, ethyl acetate is esterified in diluted
    ///     alcohol), so the water shortcut wins before our rules are even looked at;
    ///   - the built-in blend_dream_cap_extract rule now shares our dream_cap_extract main liquid
    ///     with a higher priority (70 vs 65), so it wins the 100% tie.
    ///
    /// DetectPostfix fixes this without touching the other built-in modes: a built-in result is
    /// kept while it still satisfies its own minShare, otherwise the best pipette_vce_compat rule
    /// wins (largest share, priority on ties). The blend_* modes are the one exception: their
    /// target checks in PipetteTransfer.HydraTarget reject a wet extract mixture as "already
    /// lethal", so the dream-extract balancing rule takes over from blend_dream_cap_extract (the
    /// nightmare/fanta blend variants are untouched).
    ///
    /// TryBindPrefix keeps the opened nuclear waste barrel from becoming a hydra source: with the
    /// binding flow the barrel contents would be pumped into another container without ever going
    /// through PipetteTransfer.OnTarget, which is where OpenedBarrelGuard sits.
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

        private static Type _rulesType;
        private static PropertyInfo _rulesProperty;
        private static Dictionary<string, MemberInfo> _members;
        private static List<RuleInfo> _rules;
        private static int _rulesCount = -1;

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

                var current = __result;
                if (current != 0)
                {
                    var cur = FindByMode(rules, current);
                    if (cur != null)
                    {
                        if (cur.Ours)
                        {
                            return; // the pipette mod already picked one of our modes
                        }
                        if (cur.Id != null && cur.Id.StartsWith("blend_", StringComparison.Ordinal))
                        {
                            // The new euphoria blend modes share their main liquid with our
                            // balancing rules (dream_cap_extract). Their target checks in
                            // PipetteTransfer.HydraTarget reject a wet extract mixture as
                            // "already lethal", so a balancing mode is the only way to mix dream
                            // toxin; let our rule take over when its reagent is present. The
                            // nightmare/fanta blend variants have no balancing counterpart and
                            // keep winning as usual.
                        }
                        else if (!string.IsNullOrEmpty(cur.MainLiquid))
                        {
                            var part = Part(source, cur.MainLiquid);
                            if (part > 0 && (double)part + 1e-09 >= cur.MinShare * total)
                            {
                                return; // the built-in mode is still above its own minShare
                            }
                        }
                        else
                        {
                            return;
                        }
                    }
                    else if (current != 13)
                    {
                        return; // a built-in mode whose rule is not loaded; leave it alone
                    }
                }

                RuleInfo best = null;
                var bestShare = -1.0;
                for (var i = 0; i < rules.Count; i++)
                {
                    var rule = rules[i];
                    if (!rule.Ours || string.IsNullOrEmpty(rule.MainLiquid))
                    {
                        continue;
                    }
                    var part = Part(source, rule.MainLiquid);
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

        private static int Part(GameItem item, string liquidId)
        {
            try
            {
                if (item == null || string.IsNullOrEmpty(liquidId))
                {
                    return 0;
                }
                return item.GetTagReadonly(Liquid.GetCurrentPartFromId(liquidId)).GetInt();
            }
            catch
            {
                return 0;
            }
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

        /// <summary>
        /// Snapshot of PenPipette.PipetteRules.Rules (rebuilt when the rule count changes, e.g.
        /// after the external rules are rescanned once all liquids are registered).
        /// </summary>
        private static List<RuleInfo> Rules()
        {
            if (_rulesType == null)
            {
                // FindType goes through ModReflect (Pen_mod_pipette is a declared prerequisite).
                // Fall back to a plain type lookup so a trust-policy change cannot silently
                // disable the detection layer.
                try
                {
                    _rulesType = ModReflect.FindType("PenPipette.PipetteRules");
                }
                catch
                {
                    _rulesType = null;
                }
                if (_rulesType == null)
                {
                    try
                    {
                        _rulesType = Type.GetType("PenPipette.PipetteRules, Pen_mod_pipette");
                    }
                    catch
                    {
                        _rulesType = null;
                    }
                }
                if (_rulesType == null)
                {
                    return null;
                }
                _rulesProperty = _rulesType.GetProperty("Rules",
                    BindingFlags.Public | BindingFlags.Static);
                if (_rulesProperty == null)
                {
                    _rulesType = null;
                    return null;
                }
            }

            object raw;
            try
            {
                raw = _rulesProperty.GetValue(null, null);
            }
            catch
            {
                return _rules;
            }
            var sequence = raw as IEnumerable;
            if (sequence == null)
            {
                return _rules;
            }

            var count = 0;
            foreach (var unused in sequence)
            {
                count++;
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
                        Id = Read<string>(rule, "Id"),
                        MainLiquid = Read<string>(rule, "MainLiquid"),
                        MinShare = Read<double>(rule, "MinShare"),
                        Priority = Read<int>(rule, "Priority"),
                        Mode = Read<int>(rule, "Mode"),
                        Ours = string.Equals(Read<string>(rule, "SourceModId"),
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

        private static T Read<T>(object rule, string member)
        {
            if (_members == null)
            {
                _members = new Dictionary<string, MemberInfo>(StringComparer.Ordinal);
            }
            MemberInfo info;
            if (!_members.TryGetValue(member, out info))
            {
                const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
                info = (MemberInfo)_rulesType.GetProperty(member, flags)
                       ?? (MemberInfo)_rulesType.GetField(member, flags);
                if (info == null)
                {
                    throw new MissingMemberException(_rulesType.FullName, member);
                }
                _members[member] = info;
            }
            var property = info as PropertyInfo;
            if (property != null)
            {
                return (T)property.GetValue(rule, null);
            }
            return (T)((FieldInfo)info).GetValue(rule);
        }
    }
}
