using System;
using HarmonyLib;

namespace PipetteVceCompat
{
    /// <summary>
    /// Carrier mod for the pipette x Vanilla Chem Ext compatibility patch.
    /// The carrier DLL is required because the game's ModLoader only loads
    /// assembly-bearing mods; rule data lives in PipetteReactions.json next to it.
    ///
    /// ModReflect resolves the calling mod from ModLoader.Mods, which is populated
    /// right after IMod.OnEnable returns. Startup hooks are therefore attached on
    /// OnEnable and detached as soon as all prerequisite types are resolvable.
    /// </summary>
    public sealed class CompatMod : IMod
    {
        internal const string HarmonyId = "pipette_vce_compat";
        internal const string ModId = "pipette_vce_compat";

        private static bool hooksAttached;
        private static bool warnedNotReady;

        public void Init(ModManifest manifest)
        {
            Log.Init(manifest);
            CompatConfig.Init(manifest);
            Log.Info("init " + manifest.ID + " v" + manifest.ModVersion);
        }

        public void OnEnable()
        {
            try
            {
                if (Patches.Apply())
                {
                    Log.Info("enabled");
                    return;
                }
                AttachHooks();
                Log.Info("enabled (guard will hook after the game finishes loading mods)");
            }
            catch (Exception e)
            {
                Log.Error("OnEnable failed", e);
            }
        }

        public void OnDisable()
        {
            try
            {
                DetachHooks();
                new Harmony(HarmonyId).UnpatchAll(HarmonyId);
                Patches.Reset();
                HydraCompat.Reset();
                Upstream.Reset();
                warnedNotReady = false;
                Log.Info("disabled");
            }
            catch (Exception e)
            {
                Log.Error("OnDisable failed", e);
            }
        }

        private static void AttachHooks()
        {
            if (hooksAttached)
            {
                return;
            }
            hooksAttached = true;
            ModHook.OnModAssetsLoaded += OnModAssetsLoaded;
            ModHook.OnGameLoadedInit += OnGameReady;
            ModHook.OnNewGameStarted += OnNewGameStarted;
        }

        private static void DetachHooks()
        {
            if (!hooksAttached)
            {
                return;
            }
            hooksAttached = false;
            ModHook.OnModAssetsLoaded -= OnModAssetsLoaded;
            ModHook.OnGameLoadedInit -= OnGameReady;
            ModHook.OnNewGameStarted -= OnNewGameStarted;
        }

        private static void OnModAssetsLoaded(LoadedMod mod) => TryReady();
        private static void OnGameReady() => TryReady();
        private static void OnNewGameStarted(string scenarioId) => TryReady();

        private static void TryReady()
        {
            try
            {
                if (Patches.Applied)
                {
                    DetachHooks();
                    return;
                }
                if (Patches.Apply())
                {
                    DetachHooks();
                    Log.Info("enabled");
                }
                else if (!warnedNotReady)
                {
                    warnedNotReady = true;
                    Log.Warn("Pen_mod_pipette not resolvable yet; opened-barrel guard is inactive. The rules still work.");
                }
            }
            catch (Exception e)
            {
                Log.Error("deferred patch failed", e);
            }
        }
    }

    internal static class Patches
    {
        internal static bool Applied { get; private set; }

        internal static void Reset()
        {
            Applied = false;
        }

        internal static bool Apply()
        {
            if (Applied)
            {
                return true;
            }

            Type transferType;
            try
            {
                transferType = ModReflect.FindType("PenPipette.PipetteTransfer");
            }
            catch (Exception e)
            {
                Log.Warn("ModReflect lookup failed: " + e.Message);
                return false;
            }
            if (transferType == null)
            {
                return false;
            }

            var harmony = new Harmony(CompatMod.HarmonyId);
            var target = ModReflect.Target(transferType, "OnTarget", new[] { typeof(GameItem), typeof(GameItem) });
            harmony.Patch(
                target,
                new HarmonyMethod(AccessTools.Method(typeof(OpenedBarrelGuard), "Prefix")),
                new HarmonyMethod(AccessTools.Method(typeof(OpenedBarrelGuard), "Postfix")));
            Log.Info("hooked " + transferType.FullName + ".OnTarget (opened-barrel containment)");

            TryOptionalPatch(
                harmony,
                "PenPipette.HydraMode",
                "Detect",
                new[] { typeof(GameItem) },
                prefix: null,
                postfix: new HarmonyMethod(AccessTools.Method(typeof(HydraCompat), "DetectPostfix")),
                label: "VCE reagent detection",
                fallbackNote: "VCE reagent detection falls back to the pipette mod");

            TryOptionalPatch(
                harmony,
                "PenPipette.PipetteBinding",
                "TryBind",
                new[] { typeof(GameItem), typeof(GameItem) },
                prefix: new HarmonyMethod(AccessTools.Method(typeof(HydraCompat), "TryBindPrefix")),
                postfix: null,
                label: "opened-barrel bind guard",
                fallbackNote: "opened-barrel bind guard inactive");

            TryOptionalPatch(
                harmony,
                "PenPipette.WaterTransfer",
                "TryTransfer",
                signature: null,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(BrineTopup), "TryTransferPrefix")),
                postfix: null,
                label: "brine water top-up",
                fallbackNote: "brine water top-up inactive");

            TryOptionalPatch(
                harmony,
                "PenPipette.WaterTransfer",
                "Describe",
                new[] { typeof(GameItem), typeof(GameItem) },
                prefix: new HarmonyMethod(AccessTools.Method(typeof(BrineTopup), "DescribePrefix")),
                postfix: null,
                label: "brine water preview",
                fallbackNote: "brine water preview inactive");

            TryOptionalPatch(
                harmony,
                "PenPipette.PipetteRules",
                "LoadFromMod",
                new[] { typeof(string), typeof(string) },
                prefix: new HarmonyMethod(AccessTools.Method(typeof(CompatConfig), "LoadFromModPrefix")),
                postfix: null,
                label: "rule preset switch",
                fallbackNote: "instant-reactions config toggle inactive");

            try
            {
                var stageType = ModReflect.FindType("PenPipette.PipetteRuleStage");
                if (stageType == null)
                {
                    Log.Warn("PenPipette.PipetteRuleStage not found; stage target-match fix inactive");
                }
                else if (!TryStagePatch(
                    harmony,
                    "PenPipette.HydraReaction",
                    "StageTargetsMatch",
                    new[] { stageType, typeof(GameItem) },
                    new HarmonyMethod(AccessTools.Method(typeof(HydraCompat), "StageTargetsMatchPrefix")),
                    "stage target-match fix"))
                {
                    if (!TryStagePatch(
                        harmony,
                        "PenPipette.HydraReaction",
                        "StageHasIntent",
                        new[] { stageType, typeof(GameItem) },
                        new HarmonyMethod(AccessTools.Method(typeof(HydraCompat), "StageHasIntentPrefix")),
                        "stage intent fix"))
                    {
                        Log.Warn("neither StageTargetsMatch nor StageHasIntent found; stage target-match fix inactive");
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("could not resolve PenPipette.PipetteRuleStage: " + e.Message);
            }

            TryOptionalPatch(
                harmony,
                "PenPipette.HydraReaction",
                "SelectStage",
                signature: null,
                prefix: null,
                postfix: new HarmonyMethod(AccessTools.Method(typeof(HydraCompat), "SelectStagePostfix")),
                label: "already-balanced topup fix",
                fallbackNote: "Pipette 1.2.5 already-balanced topup fix inactive");

            Applied = true;
            return true;
        }

        private static bool TryStagePatch(
            Harmony harmony,
            string typeName,
            string methodName,
            Type[] signature,
            HarmonyMethod prefix,
            string label)
        {
            try
            {
                var type = ModReflect.FindType(typeName);
                if (type == null)
                {
                    return false;
                }
                var target = ModReflect.Target(type, methodName, signature);
                harmony.Patch(target, prefix, null);
                Log.Info("hooked " + type.FullName + "." + methodName + " (" + label + ")");
                return true;
            }
            catch (ModReflectAccessException)
            {
                return false;
            }
            catch (Exception e)
            {
                Log.Warn("could not hook " + typeName + "." + methodName + ": " + e.Message);
                return false;
            }
        }

        private static void TryOptionalPatch(
            Harmony harmony,
            string typeName,
            string methodName,
            Type[] signature,
            HarmonyMethod prefix,
            HarmonyMethod postfix,
            string label,
            string fallbackNote)
        {
            try
            {
                var type = ModReflect.FindType(typeName);
                if (type == null)
                {
                    Log.Warn(typeName + " not found; " + fallbackNote);
                    return;
                }
                var target = ModReflect.Target(type, methodName, signature);
                harmony.Patch(target, prefix, postfix);
                Log.Info("hooked " + type.FullName + "." + methodName + " (" + label + ")");
            }
            catch (Exception e)
            {
                Log.Warn("could not hook " + typeName + "." + methodName + ": " + e.Message);
            }
        }
    }

    internal static class Log
    {
        private const string Tag = "[pipette-vce-compat] ";
        private static ModLog _modLog;

        public static void Init(ModManifest manifest)
        {
            _modLog = manifest != null ? new ModLog(manifest) : null;
        }

        public static void Info(string message)
        {
            if (_modLog != null)
            {
                _modLog.Log(message);
                return;
            }
            UnityEngine.Debug.Log(Tag + message);
        }

        public static void Warn(string message)
        {
            if (_modLog != null)
            {
                _modLog.Warning(message);
                return;
            }
            UnityEngine.Debug.LogWarning(Tag + message);
        }

        public static void Error(string message, Exception e)
        {
            var text = message + " :: " + (e == null ? "?" : e.ToString());
            if (_modLog != null)
            {
                _modLog.Error(text);
                return;
            }
            UnityEngine.Debug.LogError(Tag + text);
        }
    }
}
