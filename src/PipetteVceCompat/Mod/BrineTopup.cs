using System;

namespace PipetteVceCompat
{
    /// <summary>
    /// VanillaChemExt.Electrolyzer consumes brine at WATER_PER_SALT = 0.3 (10 salt : 3 water).
    /// PenPipette.WaterTransfer only accepts water + tolerated impurities, so brine containers
    /// containing vce_salt are rejected. BrineTopup intercepts both TryTransfer and Describe
    /// for brine targets so clicking pours the exact water top-up (rounded up to match VCE's
    /// floor(water / 0.3)), hovering shows a clear preview, and draining the source triggers
    /// PipetteTransfer's normal empty-source unbind.
    /// </summary>
    internal static class BrineTopup
    {
        internal const string SaltId = "vce_salt";
        internal const string WaterId = "water";

        /// <summary>VanillaChemExt.Electrolyzer.WATER_PER_SALT = 0.3 (10 salt : 3 water).</summary>
        internal const double WaterPerSalt = 0.3;

        internal enum SkipReason
        {
            None,
            AlreadyEnough,
            SourceNoWater,
            SourceLowWater,
            TargetFull
        }

        internal struct BrinePlan
        {
            public bool Applicable;
            public int Salt;
            public int Water;
            public int Required;
            public int Transfer;
            public int ProjectedWater;
            public int SourceWaterPercent;
            public SkipReason Reason;
        }

        /// <summary>Prefix for PenPipette.WaterTransfer.TryTransfer.</summary>
        private static bool TryTransferPrefix(
            GameItem source,
            GameItem target,
            ref int amount,
            ref string targetBeforeGrade,
            ref string targetAfterGrade,
            ref object __result)
        {
            try
            {
                var plan = Plan(source, target);
                if (!plan.Applicable)
                {
                    return true;
                }
                if (plan.Transfer <= 0)
                {
                    LogSkip(plan);
                    return true;
                }

                if (!Pour(source, target, plan.Transfer))
                {
                    return true;
                }

                amount = plan.Transfer;
                targetBeforeGrade = "brine";
                targetAfterGrade = "brine";
                var applied = Upstream.WaterResultApplied;
                if (applied != null)
                {
                    __result = applied;
                }

                Log.Info("brine top-up: salt=" + plan.Salt + "uL water " + plan.Water + "uL -> "
                    + Upstream.Part(target, WaterId) + "uL (poured " + plan.Transfer + "uL, "
                    + Upstream.Part(target, SaltId) + "uL salt needs " + plan.Required + "uL water)");
                return false;
            }
            catch (Exception e)
            {
                Log.Error("brine top-up failed", e);
                return true;
            }
        }

        /// <summary>Prefix for PenPipette.WaterTransfer.Describe(GameItem source, GameItem target).</summary>
        private static bool DescribePrefix(GameItem source, GameItem target, ref string __result)
        {
            try
            {
                var plan = Plan(source, target);
                if (!plan.Applicable)
                {
                    return true;
                }

                string body;
                switch (plan.Reason)
                {
                    case SkipReason.AlreadyEnough:
                        body = Upstream.Text(
                            "vce_brine_already_enough",
                            "Brine already balanced (10 salt : 3 water)");
                        break;
                    case SkipReason.TargetFull:
                        body = Upstream.Text(
                            "vce_brine_target_full",
                            "Target container is full");
                        break;
                    case SkipReason.SourceNoWater:
                    case SkipReason.SourceLowWater:
                        body = Upstream.Text(
                            "vce_brine_source_low",
                            "Bound source is under 50 pct water; skipped");
                        break;
                    default:
                        body = Upstream.Text(
                            "vce_brine_preview",
                            "Brine top-up: pour {0} (water {1} -> {2}, 10 salt : 3 water)",
                            Upstream.FormatUnit(plan.Transfer),
                            Upstream.FormatUnit(plan.Water),
                            Upstream.FormatUnit(plan.ProjectedWater));
                        break;
                }

                __result = Upstream.WrapWaterPreview(source, body);
                return false;
            }
            catch (Exception e)
            {
                Log.Warn("brine preview failed: " + e.Message);
                return true;
            }
        }

        internal static BrinePlan Plan(GameItem source, GameItem target)
        {
            var plan = default(BrinePlan);
            if (source == null || target == null || source.uniqueId == target.uniqueId)
            {
                return plan;
            }
            if (!target.IsTag("LIQUID_CONTAINER_TAG"))
            {
                return plan;
            }
            var salt = Upstream.Part(target, SaltId);
            if (salt <= 0)
            {
                return plan;
            }

            plan.Applicable = true;
            plan.Salt = salt;
            // Electrolyzer.Plan uses floor(water / 0.3), so round up to avoid leaving 1 uL short.
            plan.Required = (int)Math.Ceiling(salt * WaterPerSalt);
            plan.Water = Upstream.Part(target, WaterId);

            var need = plan.Required - plan.Water;
            if (need <= 0)
            {
                plan.Reason = SkipReason.AlreadyEnough;
                return plan;
            }

            var sourceWater = Upstream.Part(source, WaterId);
            var sourceTotal = WaterHelper.GetTotalVolume(source);
            if (sourceWater <= 0 || sourceTotal <= 0)
            {
                plan.Reason = SkipReason.SourceNoWater;
                return plan;
            }
            if ((long)sourceWater * 2 < sourceTotal)
            {
                plan.SourceWaterPercent = Upstream.Percent(sourceWater, sourceTotal);
                plan.Reason = SkipReason.SourceLowWater;
                return plan;
            }

            var free = WaterHelper.GetFreeCapacity(target);
            if (free <= 0)
            {
                plan.Reason = SkipReason.TargetFull;
                return plan;
            }

            var transfer = (int)Math.Round((double)need * sourceTotal / sourceWater, MidpointRounding.AwayFromZero);
            if (transfer > sourceTotal)
            {
                transfer = sourceTotal;
            }
            if (transfer > free)
            {
                transfer = free;
            }
            if (transfer <= 0)
            {
                plan.Reason = SkipReason.AlreadyEnough;
                return plan;
            }

            plan.Transfer = transfer;
            var addedWater = (int)Math.Round((double)transfer * sourceWater / sourceTotal, MidpointRounding.AwayFromZero);
            plan.ProjectedWater = plan.Water + Math.Min(addedWater, transfer);
            return plan;
        }

        private static void LogSkip(BrinePlan plan)
        {
            switch (plan.Reason)
            {
                case SkipReason.SourceNoWater:
                    Log.Info("brine top-up skipped: the bound source has no water");
                    break;
                case SkipReason.SourceLowWater:
                    Log.Info("brine top-up skipped: bound source is only " + plan.SourceWaterPercent + "% water");
                    break;
                case SkipReason.TargetFull:
                    Log.Info("brine top-up skipped: target container is full");
                    break;
            }
        }

        private static bool Pour(GameItem source, GameItem target, int amount)
        {
            if (Upstream.TryPourAmount(source, target, amount))
            {
                return true;
            }
            return PourFallback(source, target, amount);
        }

        private static bool PourFallback(GameItem source, GameItem target, int amount)
        {
            try
            {
                var free = WaterHelper.GetFreeCapacity(target);
                var total = WaterHelper.GetTotalVolume(source);
                if (amount > free)
                {
                    amount = free;
                }
                if (amount > total)
                {
                    amount = total;
                }
                if (amount <= 0)
                {
                    return false;
                }

                var wasEmpty = WaterHelper.IsEmpty(target);
                var split = WaterHelper.SplitProportionally(WaterHelper.GetLiquidParts(source), amount);
                var liquids = Liquid.Liquids;
                for (var i = 0; i < liquids.Count && i < split.Length; i++)
                {
                    var take = split[i];
                    if (take <= 0)
                    {
                        continue;
                    }
                    var part = liquids[i].currentPart;
                    var sourceNow = source.GetTagReadonly(part).GetInt();
                    if (take > sourceNow)
                    {
                        take = sourceNow;
                    }
                    if (take <= 0)
                    {
                        continue;
                    }
                    var targetNow = target.GetTagReadonly(part).GetInt();
                    ChemicalHelper.HandleReceiveLiquidTemp(target, take, source);
                    Upstream.SetPart(target, part, targetNow + take);
                    Upstream.SetPart(source, part, sourceNow - take);
                }

                WaterFeatureHelper.OnLiquidContainerPourInto(target, source, wasEmpty);
                WaterFeatureHelper.OnLiquidContainerPourOutOf(source);
                SpriteHelper.UpdateWaterContainerSprite(source);
                SpriteHelper.UpdateWaterContainerSprite(target);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("brine top-up fallback pour failed", e);
                return false;
            }
        }
    }
}
