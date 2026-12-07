using System;

namespace PipetteVceCompat
{
    /// <summary>
    /// Registers the mod's settings entry via ModHelper.GetConfig so players can switch
    /// between the default ratio-balancing preset (PipetteReactions.json) and the instant
    /// reaction preset (optional/instant-reactions.json) from the Mods menu without manually
    /// copying JSON files.
    ///
    /// PenPipette.PipetteRules.LoadFromMod reads the preset once per run when rules load;
    /// changing the toggle sets requiresRestart: true so the panel prompts a restart.
    /// </summary>
    internal static class CompatConfig
    {
        private static ConfigEntry<bool> _instantReactions;

        internal static bool InstantReactions => _instantReactions != null && _instantReactions.Value;

        internal static void Init(ModManifest manifest)
        {
            if (manifest == null)
            {
                return;
            }
            try
            {
                var config = ModHelper.GetConfig(manifest.ID);
                _instantReactions = config.Define(
                    "instant_reactions",
                    false,
                    "Rules",
                    () => Upstream.Text("vce_cfg_instant_label", "Instant reactions mode (restart required)"),
                    () => Upstream.Text(
                        "vce_cfg_instant_tooltip",
                        "OFF (default): one-click ratio balancing (keeps VCE reaction speed). ON: super pipette performs VCE reactions instantly on click."),
                    requiresRestart: true);
            }
            catch (Exception e)
            {
                // Older pre-1.0 game builds may lack ModConfig; fail gracefully and keep defaults.
                Log.Warn("ModConfig unavailable; using default ratio-balancing rules: " + e.Message);
            }
        }

        /// <summary>
        /// Prefix for PenPipette.PipetteRules.LoadFromMod(string modId, string relativePath).
        /// Redirects this mod's PipetteReactions.json to optional/instant-reactions.json when enabled.
        /// </summary>
        private static void LoadFromModPrefix(string modId, ref string relativePath)
        {
            try
            {
                if (!InstantReactions)
                {
                    return;
                }
                if (string.Equals(modId, CompatMod.ModId, StringComparison.Ordinal) &&
                    string.Equals(relativePath, "PipetteReactions.json", StringComparison.Ordinal))
                {
                    relativePath = "optional/instant-reactions.json";
                    Log.Info("rule preset = instant-reactions (optional/instant-reactions.json)");
                }
            }
            catch (Exception e)
            {
                Log.Warn("rule preset switch failed: " + e.Message);
            }
        }
    }
}
