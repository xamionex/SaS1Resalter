using System.IO;
using HarmonyLib;
using ProjectTower.io;

namespace SaS1Resalter
{
    /// <summary>
    /// Redirects the loot, monster, dialog, sheet and character-definition opens to a mirrored file
    /// under BepInEx/config/amione.SaS1Resalter when one exists. The mirrored path keeps the game's
    /// relative layout, for example loot/data/enhanced/loot.zlx or texturesheet/data/master.zcm.
    /// </summary>
    [HarmonyPatch]
    public static class FileOverridePatch
    {
        [HarmonyPatch(typeof(FileMgr), nameof(FileMgr.Open), typeof(string))]
        [HarmonyPrefix]
        private static void OpenPrefix(ref string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || Path.IsPathRooted(path)) return;

                var relative = path.Replace('\\', '/').TrimStart('/');
                if (!IsCatalogPath(relative)) return;

                var candidate = Path.Combine(Plugin.OverrideRoot, relative);
                if (!File.Exists(candidate)) return;

                path = candidate;
                Plugin.Instance.Log.LogInfo("[FileOverride] " + relative + " -> override");
            }
            catch
            {
                // Keep the original path on any error so vanilla loading continues.
            }
        }

        private static bool IsCatalogPath(string relative)
        {
            if (relative.StartsWith("loot/data/") && relative.EndsWith(".zlx")) return true;
            if (relative.StartsWith("monsters/data/") && relative.EndsWith(".zox")) return true;
            if (relative == "texturesheet/data/master.zcm") return true;
            if (relative.StartsWith("character/data/") && relative.EndsWith(".zsx")) return true;
            return false;
        }
    }
}
