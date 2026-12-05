using System;

namespace PipetteVceCompat
{
    /// <summary>
    /// VanillaChemExt.Electrolyzer consumes the brine in its feed container one salt part at
    /// a time and needs 0.3 parts of water for every part of salt (WATER_PER_SALT, i.e.
    /// 10 salt : 3 water). As soon as the water runs short, Plan() clamps the cycle to the
    /// remaining water and the machine quietly under-processes the salt, so players have to
    /// keep topping the water up by hand.
    ///
    /// Pen_mod_pipette 1.2.1 routes a bound water container through
    /// PenPipette.WaterTransfer.TryTransfer, which only does water-purity blending and refuses
    /// every target that holds a liquid other than water/its tolerated impurities - a brine
    /// container (water + vce_salt, plus the base the electrolysis leaves behind) is therefore
    /// out of reach. This prefix handles exactly that case: it tops the water up to
    /// 0.3 x the salt already in the target and lets the pipette's own water blending run for
    /// everything else.
    ///
    /// Only the super pipette's water mode calls TryTransfer, so the normal pipette's free-pour
    /// behaviour is untouched.
    /// </summary>
    internal static class BrineTopup
    {
        internal const string SaltId = "vce_salt";
        internal const string WaterId = "water";

        /// <summary>VanillaChemExt.Electrolyzer.WATER_PER_SALT = 0.3 = 10 salt : 3 water.</summary>
        internal const double WaterPerSalt = 0.3;

        // PenPipette.LiquidTransferUtil is internal to the pipette mod; resolved through
        // ModReflect like every other cross-mod touch point so the scanner stays happy.
        private static Type _pourUtilType;
        private static bool _pourUtilUnavailable;

        /// <summary>
        /// Prefix for PenPipette.WaterTransfer.TryTransfer(GameItem source, GameItem target, ...).
        /// Returning false skips the water-purity transfer; the out parameters keep their
        /// defaults and the caller's switch simply does nothing.
        /// </summary>
        private static bool TryTransferPrefix(GameItem source, GameItem target)
        {
            try
            {
                return !TryTopUp(source, target);
            }
            catch (Exception e)
            {
                Log.Error("brine top-up failed", e);
                return true;
            }
        }

        /// <summary>
        /// Tops the water in <paramref name="target"/> up to 0.3 x its salt content.
        /// </summary>
        /// <returns>true when water was poured (so the water-purity transfer must be skipped).</returns>
        internal static bool TryTopUp(GameItem source, GameItem target)
        {
            if (source == null || target == null)
            {
                return false;
            }
            if (source.uniqueId == target.uniqueId)
            {
                return false;
            }
            if (!target.IsTag("LIQUID_CONTAINER_TAG"))
            {
                return false;
            }
            var salt = Part(target, SaltId);
            if (salt <= 0)
            {
                return false;
            }

            // Electrolyzer.Plan does floor(water / 0.3), so round up: one microlitre short
            // would leave one salt part unprocessed until the next night.
            var required = (int)Math.Ceiling(salt * WaterPerSalt);
            var water = Part(target, WaterId);
            var need = required - water;
            if (need <= 0)
            {
                return false;
            }

            var sourceWater = Part(source, WaterId);
            var sourceTotal = WaterHelper.GetTotalVolume(source);
            if (sourceWater <= 0 || sourceTotal <= 0)
            {
                Log.Info("brine top-up skipped: the bound source has no water");
                return false;
            }
            // The source is the pipette's water mode, so water is its largest liquid; require
            // it to be at least half of the source anyway, otherwise we would be pouring more
            // sludge than water into the brine.
            if ((long)sourceWater * 2 < sourceTotal)
            {
                Log.Info("brine top-up skipped: bound source is only " + Percent(sourceWater, sourceTotal) + "% water");
                return false;
            }

            var free = WaterHelper.GetFreeCapacity(target);
            if (free <= 0)
            {
                Log.Info("brine top-up skipped: target container is full");
                return false;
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
                return false;
            }

            if (!Pour(source, target, transfer))
            {
                return false;
            }

            Log.Info("brine top-up: salt=" + salt + "uL water " + water + "uL -> " + Part(target, WaterId)
                + "uL (poured " + transfer + "uL, " + Part(target, SaltId) + "uL salt needs " + required + "uL water)");
            return true;
        }

        /// <summary>
        /// Pours <paramref name="amount"/> uL proportionally from the source into the target,
        /// preferring the pipette's own LiquidTransferUtil so filters, temperature, sprites and
        /// sounds behave exactly like any other pipette transfer; a small local pour is used as
        /// a fallback if a future pipette version renames that helper.
        /// </summary>
        private static bool Pour(GameItem source, GameItem target, int amount)
        {
            if (!_pourUtilUnavailable)
            {
                try
                {
                    if (_pourUtilType == null)
                    {
                        _pourUtilType = ModReflect.FindType("PenPipette.LiquidTransferUtil");
                    }
                    if (_pourUtilType != null)
                    {
                        ModReflect.CallStatic(_pourUtilType, "PourAmount", source, target, amount);
                        return true;
                    }
                    _pourUtilUnavailable = true;
                }
                catch (Exception e)
                {
                    _pourUtilUnavailable = true;
                    Log.Warn("pipette pour helper unavailable, using the local pour: " + e.Message);
                }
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
                    SetInt(target, part, targetNow + take);
                    SetInt(source, part, sourceNow - take);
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

        private static void SetInt(GameItem item, string part, int value)
        {
            item.ModifyTag(part, state =>
            {
                state.Enable().SetInt(value);
            }, true);
        }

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

        private static int Percent(int part, int total)
        {
            if (total <= 0)
            {
                return 0;
            }
            return (int)((long)part * 100 / total);
        }
    }
}
