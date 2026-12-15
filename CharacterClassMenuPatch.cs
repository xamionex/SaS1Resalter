using System;
using HarmonyLib;
using MapEdit;
using Microsoft.Xna.Framework;
using ProjectTower.gamestate;
using ProjectTower.hud;
using ProjectTower.menu.levels;
using ProjectTower.player;

namespace SaS1Resalter
{
    /// <summary>
    /// Keeps the SelectClass menu list in sync with ClassCatalog.startingClass when custom
    /// classes are appended, including a dynamic multi-column draw for lists beyond 8 entries.
    /// </summary>
    [HarmonyPatch]
    public static class CharacterClassMenuPatch
    {
        [HarmonyPatch(typeof(SelectClass), MethodType.Constructor)]
        [HarmonyPostfix]
        private static void ConstructorPostfix(SelectClass __instance)
        {
            RebuildItems(__instance);
        }

        internal static void RebuildItems(MenuLevel menu)
        {
            var classes = ClassCatalog.startingClass;
            if (menu == null || classes == null) return;
            var items = new MenuItem[classes.Length];
            for (int i = 0; i < classes.Length; i++)
            {
                items[i] = new MenuItem(i, classes[i].name.ToString());
            }
            menu.item = items;
            if (menu.selected < 0 || menu.selected >= items.Length)
            {
                menu.selected = items.Length > 0 ? items.Length - 1 : 0;
            }
        }

        internal static void RefreshMenuItems()
        {
            var players = PlayerMgr.player;
            if (players == null || players.Length == 0) return;
            int index = GameStateManager.mainPlayerIdx;
            var player =
                index >= 0 && index < players.Length ? players[index] : players[0];
            var menu = player != null ? player.menuMgr : null;
            if (menu == null || menu.menuLevel == null || menu.menuLevel.Length <= 4) return;
            var select = menu.menuLevel[4];
            if (select == null) return;
            RebuildItems(select);
        }

        [HarmonyPatch(typeof(SelectClass), nameof(SelectClass.SelectedDraw))]
        [HarmonyPrefix]
        private static bool SelectedDrawPrefix(
            SelectClass __instance,
            Player p,
            float alpha,
            float scale,
            Rectangle dRect
        )
        {
            var items = __instance.item;
            if (items == null || items.Length <= 8) return true;
            try
            {
                DrawDynamic(__instance, p, alpha);
                return false;
            }
            catch
            {
                return true;
            }
        }


        private static bool IsClick(Player p)
        {
            return p.ID == GameStateManager.mainPlayerIdx
                && MouseMgr.isActive
                && MouseMgr.isClick;
        }

        private static bool MouseInRect(Player p, Rectangle rect)
        {
            return p.ID == GameStateManager.mainPlayerIdx
                && MouseMgr.isActive
                && MouseMgr.mLoc.X > (float)rect.X
                && MouseMgr.mLoc.X < (float)rect.Right
                && MouseMgr.mLoc.Y > (float)rect.Y
                && MouseMgr.mLoc.Y < (float)rect.Bottom;
        }

        private static void DrawDynamic(SelectClass menu, Player p, float alpha)
        {
            const int RowsPerColumn = 8;
            var items = menu.item;
            float hdFactor = ScrollManager.GetHdFactor();
            float rowHeight = 36f * hdFactor;
            int panelWidth = (int)(200f * hdFactor);
            int columns = (items.Length + RowsPerColumn - 1) / RowsPerColumn;
            int rows = Math.Min(RowsPerColumn, items.Length);
            int height = rows * (int)rowHeight;
            int gap = (int)(8f * hdFactor);
            int baseX = (int)(
                ScrollManager.screenSize.X / 2f
                - (float)(panelWidth / 2)
                - 164f * hdFactor
                - 24f * hdFactor
            );
            int baseY = (int)(
                ScrollManager.screenSize.Y / 2f
                - 134f * hdFactor
                + (float)((int)CreateCharacter.LINE * 3) * hdFactor
            );
            bool overItem = false;
            for (int column = 0; column < columns; column++)
            {
                Rectangle panel = new Rectangle(
                    baseX + column * (panelWidth + gap),
                    baseY,
                    panelWidth + (int)(2f * hdFactor),
                    height
                );
                InterfaceRender.DrawRect(panel, alpha * 0.95f);
                for (int row = 0; row < RowsPerColumn; row++)
                {
                    int index = column * RowsPerColumn + row;
                    if (index >= items.Length) break;
                    Rectangle rowRect = new Rectangle(
                        panel.X,
                        panel.Y + row * (int)rowHeight,
                        panelWidth,
                        (int)(36f * hdFactor)
                    );
                    if (MouseInRect(p, rowRect))
                    {
                        overItem = true;
                        if (menu.selected != index)
                        {
                            menu.selected = index;
                            var creator = p.menuMgr.menuLevel[3] as CreateCharacter;
                            if (creator != null) creator.needsEquipmentUpdate = true;
                        }
                        if (IsClick(p)) p.keyQueueAccept = true;
                    }
                    InterfaceRender.DrawRect(
                        rowRect,
                        alpha * (0.5f + items[index].sel * 0.5f),
                        1
                    );
                    Text.DrawText(
                        items[index].str[0],
                        new Vector2(panel.X + 4f * hdFactor, rowRect.Y + 17f * hdFactor),
                        new Color(1f, 1f, 1f, alpha * (items[index].sel * 0.5f + 0.5f)),
                        0.55f * hdFactor,
                        0
                    );
                }
            }
            if (IsClick(p) && !overItem)
            {
                p.keyQueueCancel = true;
            }
        }
    }
}
