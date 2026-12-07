using System;
using System.Collections.Generic;

namespace PipetteVceCompat
{
    /// <summary>
    /// Prevents radioactive liquids inside VCE's opened nuclear waste barrel (`nc.opened_waste`)
    /// from leaving through a normal pipette draw. Pouring reagents into the barrel is untouched;
    /// using the barrel as a super-pipette source is blocked separately in HydraCompat.TryBindPrefix.
    /// </summary>
    internal static class OpenedBarrelGuard
    {
        internal const string OpenedBarrelId = "nc.opened_waste";

        private sealed class State
        {
            public GameItem Pipette;
            public GameItem Barrel;
            public readonly List<string> Parts = new List<string>();
            public readonly List<int> BarrelBefore = new List<int>();
            public readonly List<int> PipetteBefore = new List<int>();
        }

        internal static bool IsOpenedBarrel(GameItem item)
        {
            try
            {
                return item != null && string.Equals(item.identifier, OpenedBarrelId, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static void Prefix(object[] __args, out State __state)
        {
            __state = null;
            try
            {
                if (__args == null || __args.Length < 2)
                {
                    return;
                }
                var pipette = __args[0] as GameItem;
                var target = __args[1] as GameItem;
                if (pipette == null || target == null || !IsOpenedBarrel(target))
                {
                    return;
                }
                // Non-empty normal pipettes pour into the barrel; super pipettes route from a
                // bound external source into the barrel (the barrel-as-source case is blocked
                // at bind time).
                if (!WaterHelper.IsEmpty(pipette) || Upstream.IsHydra(pipette))
                {
                    return;
                }

                var liquids = Liquid.Liquids;
                var state = new State { Pipette = pipette, Barrel = target };
                for (var i = 0; i < liquids.Count; i++)
                {
                    var liquid = liquids[i];
                    if (liquid == null || Upstream.CanLeaveBarrel(liquid))
                    {
                        continue;
                    }
                    state.Parts.Add(liquid.currentPart);
                    state.BarrelBefore.Add(target.GetTagReadonly(liquid.currentPart).GetInt());
                    state.PipetteBefore.Add(pipette.GetTagReadonly(liquid.currentPart).GetInt());
                }
                if (state.Parts.Count > 0)
                {
                    __state = state;
                }
            }
            catch (Exception e)
            {
                Log.Error("opened-barrel guard prefix failed", e);
                __state = null;
            }
        }

        private static void Postfix(State __state)
        {
            if (__state == null)
            {
                return;
            }
            try
            {
                var moved = 0;
                for (var i = 0; i < __state.Parts.Count; i++)
                {
                    var part = __state.Parts[i];
                    if (__state.Pipette.GetTagReadonly(part).GetInt() != __state.PipetteBefore[i])
                    {
                        moved++;
                    }
                    Upstream.SetPart(__state.Pipette, part, __state.PipetteBefore[i]);
                    Upstream.SetPart(__state.Barrel, part, __state.BarrelBefore[i]);
                }
                if (moved > 0)
                {
                    SpriteHelper.UpdateWaterContainerSprite(__state.Barrel);
                    WaterFeatureHelper.OnLiquidContainerPourOutOf(__state.Barrel);
                    Upstream.RefreshPipette(__state.Pipette);
                    Log.Info("blocked " + moved + " VCE liquid(s) from leaving the opened nuclear waste barrel through a pipette");
                }
            }
            catch (Exception e)
            {
                Log.Error("opened-barrel guard postfix failed", e);
            }
        }
    }
}
