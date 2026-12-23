using System;
using System.Globalization;

namespace PipetteVceCompat
{
    /// <summary>
    /// Shared game-tag/localization helpers and centralized cross-mod ModReflect bridges
    /// to Pen_mod_pipette (1.2.1+) and vanilla_chem_ext (1.12.0+).
    ///
    /// Keeping all ModReflect lookups in one place ensures zero raw System.Reflection usage
    /// across the assembly (satisfying the game's mod scanner) and clean cache reset on OnDisable.
    /// </summary>
    internal static class Upstream
    {
        private const int DefaultWaterMode = 13;
        private const string SuperPipetteId = "Pen_mod_pipette.superpipette";
        private const string PuExtractId = "nc_pu_extract";

        private static readonly string[] BarrelBlockedRadioactiveIds =
        {
            "nc_spent_fuel",
            "nc_pu_dissolved",
            "nc_fission_products"
        };

        private static Type _hydraModeType;
        private static Type _pipetteRulesType;
        private static Type _pipetteVisualType;
        private static Type _liquidTransferUtilType;
        private static Type _waterResultType;
        private static Type _pipetteTextType;
        private static Type _hydraReactionType;
        private static Type _barrelType;

        private static int _waterModeCache = -1;
        private static object _waterResultApplied;
        private static bool _waterResultResolved;
        private static bool _pourUtilMissing;
        private static bool _barrelTypeMissing;

        internal static void Reset()
        {
            _hydraModeType = null;
            _pipetteRulesType = null;
            _pipetteVisualType = null;
            _liquidTransferUtilType = null;
            _waterResultType = null;
            _pipetteTextType = null;
            _hydraReactionType = null;
            _barrelType = null;
            _waterModeCache = -1;
            _waterResultApplied = null;
            _waterResultResolved = false;
            _pourUtilMissing = false;
            _barrelTypeMissing = false;
        }

        // ---------------------------------------------------------------- shared item / text helpers

        internal static int Part(GameItem item, string liquidId)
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

        internal static void SetPart(GameItem item, string part, int value)
        {
            item.ModifyTag(part, state =>
            {
                state.Enable().SetInt(value);
            }, skipValidate: true);
        }

        internal static int Percent(int part, int total)
        {
            if (total <= 0)
            {
                return 0;
            }
            return (int)((long)part * 100 / total);
        }

        internal static string Text(string key, string fallback, params object[] args)
        {
            try
            {
                var localized = ModHelper.GetLocalized(CompatMod.ModId, key, args);
                if (!string.IsNullOrEmpty(localized) && !string.Equals(localized, key, StringComparison.Ordinal))
                {
                    return localized;
                }
            }
            catch
            {
            }
            try
            {
                return args != null && args.Length > 0
                    ? string.Format(CultureInfo.InvariantCulture, fallback, args)
                    : fallback;
            }
            catch
            {
                return fallback;
            }
        }

        internal static string FormatUnit(int microliters)
        {
            if (microliters <= 0)
            {
                return "0μL";
            }
            var ml = microliters / 1000;
            var ul = microliters % 1000;
            if (ml > 0 && ul > 0)
            {
                return ml.ToString(CultureInfo.InvariantCulture) + "mL" + ul.ToString(CultureInfo.InvariantCulture) + "μL";
            }
            if (ml > 0)
            {
                return ml.ToString(CultureInfo.InvariantCulture) + "mL";
            }
            return ul.ToString(CultureInfo.InvariantCulture) + "μL";
        }

        // ---------------------------------------------------------------- Pen_mod_pipette bridges

        internal static int WaterMode
        {
            get
            {
                if (_waterModeCache > 0)
                {
                    return _waterModeCache;
                }
                try
                {
                    var type = GetHydraModeType();
                    if (type != null)
                    {
                        var val = ModReflect.GetStatic(type, "Water");
                        if (val is int mode && mode > 0)
                        {
                            _waterModeCache = mode;
                            return mode;
                        }
                    }
                }
                catch
                {
                }
                _waterModeCache = DefaultWaterMode;
                return _waterModeCache;
            }
        }

        internal static bool IsHydra(GameItem pipette)
        {
            if (pipette == null)
            {
                return false;
            }
            try
            {
                var type = GetHydraModeType();
                if (type != null)
                {
                    var result = ModReflect.CallStatic(type, "IsHydra", pipette);
                    if (result is bool isHydra)
                    {
                        return isHydra;
                    }
                }
            }
            catch
            {
            }
            try
            {
                return string.Equals(pipette.identifier, SuperPipetteId, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        internal static void RefreshPipette(GameItem pipette)
        {
            if (pipette == null)
            {
                return;
            }
            try
            {
                if (_pipetteVisualType == null)
                {
                    _pipetteVisualType = ModReflect.FindType("PenPipette.PipetteVisual");
                }
                if (_pipetteVisualType != null)
                {
                    ModReflect.CallStatic(_pipetteVisualType, "Refresh", pipette);
                }
            }
            catch
            {
            }
            try
            {
                var hydraType = GetHydraModeType();
                if (hydraType != null)
                {
                    ModReflect.CallStatic(hydraType, "SyncIfEmpty", pipette);
                }
            }
            catch
            {
            }
        }

        internal static object GetPipetteRules()
        {
            try
            {
                if (_pipetteRulesType == null)
                {
                    _pipetteRulesType = ModReflect.FindType("PenPipette.PipetteRules");
                }
                return _pipetteRulesType != null ? ModReflect.GetStatic(_pipetteRulesType, "Rules") : null;
            }
            catch
            {
                return null;
            }
        }

        internal static bool TryPourAmount(GameItem source, GameItem target, int amount)
        {
            if (_pourUtilMissing)
            {
                return false;
            }
            try
            {
                if (_liquidTransferUtilType == null)
                {
                    _liquidTransferUtilType = ModReflect.FindType("PenPipette.LiquidTransferUtil");
                }
                if (_liquidTransferUtilType == null)
                {
                    _pourUtilMissing = true;
                    return false;
                }
                ModReflect.CallStatic(_liquidTransferUtilType, "PourAmount", source, target, amount);
                return true;
            }
            catch (ModReflectAccessException e)
            {
                _pourUtilMissing = true;
                Log.Warn("pipette pour helper unavailable, using local pour: " + e.Message);
                return false;
            }
            catch (Exception e)
            {
                Log.Warn("pipette pour helper failed for this transfer, falling back: " + e.Message);
                return false;
            }
        }

        internal static object WaterResultApplied
        {
            get
            {
                if (_waterResultResolved)
                {
                    return _waterResultApplied;
                }
                _waterResultResolved = true;
                try
                {
                    if (_waterResultType == null)
                    {
                        _waterResultType = ModReflect.FindType("PenPipette.WaterTransfer+Result");
                    }
                    if (_waterResultType != null)
                    {
                        _waterResultApplied = ModReflect.GetStatic(_waterResultType, "Applied");
                    }
                }
                catch
                {
                    _waterResultApplied = null;
                }
                return _waterResultApplied;
            }
        }

        internal static string WrapWaterPreview(GameItem source, string body)
        {
            try
            {
                if (_pipetteTextType == null)
                {
                    _pipetteTextType = ModReflect.FindType("PenPipette.Text");
                }
                var hydraType = GetHydraModeType();
                if (_pipetteTextType != null && hydraType != null)
                {
                    var modeLabel = ModReflect.CallStatic(hydraType, "Label", WaterMode) as string ?? "Water";
                    var sourceName = source != null ? source.GetDisplayName(true) : "?";
                    var formatted = ModReflect.CallStatic(
                        _pipetteTextType,
                        "Get",
                        new[] { typeof(string), typeof(object[]) },
                        "hydra_bind_preview",
                        new object[] { sourceName, modeLabel, body }) as string;
                    if (!string.IsNullOrEmpty(formatted))
                    {
                        return formatted.Replace("\\n", "\n");
                    }
                }
            }
            catch
            {
            }
            var fallbackName = "?";
            try
            {
                if (source != null)
                {
                    fallbackName = source.GetDisplayName(true);
                }
            }
            catch
            {
            }
            return fallbackName + "\n" + body;
        }

        // ---------------------------------------------------------------- vanilla_chem_ext bridges

        internal static bool CanLeaveBarrel(Liquid liquid)
        {
            if (liquid == null)
            {
                return true;
            }
            if (!_barrelTypeMissing)
            {
                try
                {
                    if (_barrelType == null)
                    {
                        _barrelType = ModReflect.FindType("VanillaChemExt.Barrel") ?? ModReflect.FindType("Barrel");
                    }
                    if (_barrelType != null)
                    {
                        var result = ModReflect.CallStatic(_barrelType, "CanLeave", liquid);
                        if (result is bool canLeave)
                        {
                            return canLeave;
                        }
                    }
                    _barrelTypeMissing = true;
                }
                catch (ModReflectAccessException)
                {
                    _barrelTypeMissing = true;
                }
                catch
                {
                    // Fall through to local mirror for this call.
                }
            }
            return CanLeaveBarrelFallback(liquid);
        }

        private static bool CanLeaveBarrelFallback(Liquid liquid)
        {
            if (string.Equals(liquid.identifier, PuExtractId, StringComparison.Ordinal))
            {
                return true;
            }
            if (liquid.isEvaporative)
            {
                for (var i = 0; i < BarrelBlockedRadioactiveIds.Length; i++)
                {
                    if (string.Equals(BarrelBlockedRadioactiveIds[i], liquid.identifier, StringComparison.Ordinal))
                    {
                        return false;
                    }
                }
                return true;
            }
            return false;
        }

        private static Type GetHydraModeType()
        {
            if (_hydraModeType == null)
            {
                _hydraModeType = ModReflect.FindType("PenPipette.HydraMode");
            }
            return _hydraModeType;
        }

        internal static bool CallStageTargetsMatch(object stage, GameItem target)
        {
            if (stage == null || target == null)
            {
                return false;
            }
            try
            {
                if (_hydraReactionType == null)
                {
                    _hydraReactionType = ModReflect.FindType("PenPipette.HydraReaction");
                }
                if (_hydraReactionType == null)
                {
                    return false;
                }
                var result = ModReflect.CallStatic(_hydraReactionType, "StageTargetsMatch", stage, target);
                return result is bool matched && matched;
            }
            catch
            {
                return false;
            }
        }
    }
}
