using System;
using System.IO;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace SaS1Resalter
{
    [BepInPlugin(PluginInfo.PluginGuid, PluginInfo.PluginName, PluginInfo.PluginVersion)]
    public class Plugin : BasePlugin
    {
        internal static Plugin Instance;
        internal static string OverrideRoot;

        internal static bool PendingLootReload;
        internal static bool PendingMonsterReload;
        internal static bool PendingDialogReload;

        public override void Load()
        {
            Instance = this;
            OverrideRoot = Path.Combine(Paths.ConfigPath, "amione.SaS1Resalter");
            Directory.CreateDirectory(OverrideRoot);

            UpgradeRules.Init();
            RuntimeReloadPatch.Init();

            HarmonyInstance.PatchAll();

            Log.LogInfo(PluginInfo.PluginName + " v" + PluginInfo.PluginVersion + " loaded.");
            Log.LogInfo("Override root: " + OverrideRoot);
        }

        public override bool Unload()
        {
            HarmonyInstance.UnpatchSelf();
            return true;
        }
    }
}
