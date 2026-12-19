using System;
using System.Collections.Generic;
using HarmonyLib;
using LootEdit;
using LootEdit.loot;
using ProjectTower.character;
using ProjectTower.player;

namespace SaS1Resalter
{
    /// <summary>item_ext.json fields that change how items behave, read with a short throttle.</summary>
    internal static class ItemExtFields
    {
        private static Dictionary<string, object> _items;
        private static int _lastCheck = -10000;

        public static object Field(string item, string key)
        {
            if (string.IsNullOrEmpty(item)) return null;
            int now = Environment.TickCount;
            if (unchecked(now - _lastCheck) >= 500 || unchecked(now - _lastCheck) < 0)
            {
                _lastCheck = now;
                var root = SidecarConfigLoader.ReadObject("item_ext.json", 1);
                _items = root == null ? null : MiniJson.AsObject(MiniJson.Field(root, "items"));
            }
            if (_items == null) return null;
            var entry = MiniJson.AsObject(MiniJson.Field(_items, item));
            var fields = entry == null ? null : MiniJson.AsObject(MiniJson.Field(entry, "fields"));
            return fields == null ? null : MiniJson.Field(fields, key);
        }

        public static string Text(string item, string key)
        {
            return MiniJson.Str(Field(item, key));
        }
    }

    /// <summary>
    /// Shield parry animations and durations, and weapons that parry with a linked shield while no real shield is held.
    /// </summary>
    [HarmonyPatch]
    public static class ItemParryPatch
    {
        [HarmonyPatch(typeof(Character), "Parry")]
        [HarmonyPrefix]
        private static bool ParryPrefix(Character __instance)
        {
            var c = __instance;
            if (c.playerIdx < 0 || c.equipment == null || !c.equipment.active) return true;
            var equipment = c.equipment;
            string shield = null;
            bool linked = false;
            var slot = equipment.loadout[equipment.loadoutIdx, 1];
            if (
                RulesAccess.HasSwordShieldLoadout(equipment)
                && slot.category == 1
                && slot.catalogIdx > -1
                && slot.catalogIdx < LootCatalog.category[1].loot.Length
            )
            {
                shield = LootCatalog.category[1].loot[slot.catalogIdx].name;
            }
            else
            {
                LootDef main;
                if (c.GetMainhandWeapon(out main) && main != null)
                {
                    shield = ItemExtFields.Text(main.name, "weaponShieldLink");
                    linked = true;
                }
            }
            string anim = ItemExtFields.Text(shield, "parryAnim");
            if (string.IsNullOrEmpty(anim)) return true;
            c.anim.SetAnimation(anim);
            // A linked shield has no vanilla parry window to fall back on.
            c.parryFrame = (float)MiniJson.Num(
                ItemExtFields.Field(shield, "parryTime"),
                linked ? 0.0 : 0.2
            );
            return false;
        }
    }

    /// <summary>
    /// One handed requirement from item_ext.json requirements.requiredSkill: "never" keeps a weapon two handed,
    /// "twohand" lets it be held in one hand as soon as it can be held in two.
    /// </summary>
    [HarmonyPatch]
    public static class WeaponHandRequirementPatch
    {
        [HarmonyPatch(typeof(PlayerStats), "Equippable")]
        [HarmonyPostfix]
        private static void EquippablePostfix(LootDef lootDef, int checkClass, ref int __result)
        {
            if (lootDef == null || lootDef.category != 0 || __result == 0) return;
            if (checkClass != -1 && checkClass != 0) return;
            var requirements = MiniJson.AsObject(ItemExtFields.Field(lootDef.name, "requirements"));
            if (requirements == null) return;
            __result = AffixFormulas.OneHandedRequirement(
                __result,
                MiniJson.Str(MiniJson.Field(requirements, "requiredSkill"))
            );
        }
    }

    /// <summary>
    /// items.InactiveLoadoutCostsEquipLoad: the weapons of the other loadout weigh too.
    /// An item held in both loadouts is counted once.
    /// </summary>
    [HarmonyPatch]
    public static class InactiveLoadoutWeightPatch
    {
        [HarmonyPatch(typeof(CharStats), "GetEquipWeight", new Type[0])]
        [HarmonyPostfix]
        private static void EquipWeightPostfix(CharStats __instance, ref float __result)
        {
            __result += InactiveWeight(__instance);
        }

        [HarmonyPatch(typeof(CharStats), "GetEquipWeight", new[] { typeof(Player), typeof(InvLoot) })]
        [HarmonyPostfix]
        private static void PreviewEquipWeightPostfix(CharStats __instance, ref float __result)
        {
            __result += InactiveWeight(__instance);
        }

        private static float InactiveWeight(CharStats stats)
        {
            if (!RulesLibrary.CharacterSheet.Bool("items", "InactiveLoadoutCostsEquipLoad", false))
                return 0f;
            var c = RulesAccess.CharStatsCharacter(stats);
            if (c == null || c.playerIdx < 0 || c.equipment == null) return 0f;
            var equipment = c.equipment;
            var held = new HashSet<LootDef>();
            for (int slot = 0; slot < 2; slot++)
                held.Add(Weapon(equipment, equipment.loadoutIdx, slot));
            float weight = 0f;
            for (int slot = 0; slot < 2; slot++)
            {
                var item = Weapon(equipment, 1 - equipment.loadoutIdx, slot);
                if (item != null && held.Add(item)) weight += item.weight;
            }
            return weight;
        }

        /// <summary>The weapon or shield in a hand slot, or null. Offhand weapons are stored 128 higher.</summary>
        private static LootDef Weapon(CharEquipment equipment, int loadout, int slot)
        {
            var equipped = equipment.loadout[loadout, slot];
            int index = equipped.catalogIdx;
            int category = 0;
            if (slot == 1)
            {
                if (index >= 128) index -= 128;
                else if (equipped.category == 1) category = 1;
                else return null;
            }
            var loot = LootCatalog.category[category].loot;
            return index > -1 && index < loot.Length ? loot[index] : null;
        }
    }
}
