using System;
using System.Text;
using HarmonyLib;
using ProjectTower.gamestate;
using ProjectTower.player;

namespace SaS1Resalter
{
    /// <summary>
    /// Applies rules/charclass.json after the game builds its eight starting classes. The
    /// postfix keeps the vanilla catalog intact when the override is missing or invalid.
    /// </summary>
    [HarmonyPatch]
    public static class CharacterClassPatch
    {
        [HarmonyPatch(typeof(ClassCatalog), nameof(ClassCatalog.Init))]
        [HarmonyPostfix]
        private static void InitPostfix()
        {
            try
            {
                CharacterClassLibrary.Apply();
                RefreshMenuNames();
            }
            catch (Exception ex)
            {
                Plugin.Instance.Log.LogWarning(
                    "[CharClass] Apply failed, keeping vanilla classes: " + ex.Message
                );
            }
        }

        /// <summary>Refresh the class names already cached in SelectClass menu items.</summary>
        private static void RefreshMenuNames()
        {
            var classes = ClassCatalog.startingClass;
            if (classes == null) return;
            var players = PlayerMgr.player;
            if (players == null || players.Length == 0) return;
            int index = GameStateManager.mainPlayerIdx;
            var player =
                index >= 0 && index < players.Length ? players[index] : players[0];
            var menu = player != null ? player.menuMgr : null;
            if (menu == null || menu.menuLevel == null || menu.menuLevel.Length <= 4) return;
            var select = menu.menuLevel[4];
            if (select == null || select.item == null) return;
            for (
                int i = 0;
                i < select.item.Length && i < classes.Length;
                i++
            )
            {
                var item = select.item[i];
                if (item == null || item.str == null || item.str.Length == 0) continue;
                item.str[0] = new StringBuilder(classes[i].name.ToString());
            }
        }
    }
}
