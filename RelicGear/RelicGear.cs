using System;
using BepInEx;
using HarmonyLib;
using Jotunn.Utils;

namespace RelicGear
{
    // Client-side only: the server and other players do not need this mod.
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.NotEnforced, VersionStrictness.None)]
    internal class RelicGear : BaseUnityPlugin
    {
        public const string PluginGUID = "spectorswim.relicgear";
        public const string PluginName = "Relic Gear";
        public const string PluginVersion = "1.0.0";

        private void Awake()
        {
            try
            {
                new Harmony(PluginGUID).PatchAll();
                Jotunn.Logger.LogInfo("Relic Gear patches applied");
                Jotunn.Managers.CommandManager.Instance.AddConsoleCommand(new SetQualityCommand());
            }
            catch (Exception e)
            {
                Jotunn.Logger.LogError("Patching failed: " + e);
            }
        }
    }
}
