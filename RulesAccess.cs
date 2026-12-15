using System;
using System.Reflection;
using HarmonyLib;
using LootEdit;
using ProjectTower.character;
using ProjectTower.character.update;
using ProjectTower.player;

namespace SaS1Resalter
{
    /// <summary>
    /// Cached accessors for internal and private game members used by the rules and affix
    /// patches. All lookups happen once so gameplay hooks do not reflect on every call.
    /// </summary>
    internal static class RulesAccess
    {
        private static readonly MethodInfo MainPlayerMethod = AccessTools.Method(
            typeof(PlayerMgr),
            "GetMainPlayer"
        );
        private static readonly MethodInfo PlayerCharacterMethod = AccessTools.Method(
            typeof(CharMgr),
            "GetPlayerCharacter",
            new[] { typeof(Player) }
        );
        private static readonly MethodInfo WeightPercMethod = AccessTools.Method(
            typeof(CharStats),
            "GetWeightPerc",
            new[] { typeof(InvLoot) }
        );
        private static readonly MethodInfo GetHPMethod = AccessTools.Method(
            typeof(PlayerStats),
            "GetHP"
        );
        private static readonly MethodInfo GetSPMethod = AccessTools.Method(
            typeof(PlayerStats),
            "GetSP"
        );
        private static readonly MethodInfo GetMPMethod = AccessTools.Method(
            typeof(PlayerStats),
            "GetMP"
        );
        private static readonly MethodInfo RandFloatMethod = AccessTools.Method(
            AccessTools.TypeByName("ProjectTower.Rand"),
            "GetRandomFloat",
            new[] { typeof(float), typeof(float) }
        );
        private static readonly MethodInfo RandChanceMethod = AccessTools.Method(
            AccessTools.TypeByName("ProjectTower.Rand"),
            "CoinToss",
            new[] { typeof(float) }
        );
        private static readonly Type GameModeMgrType = AccessTools.TypeByName(
            "ProjectTower.config.GameModeMgr"
        );
        private static readonly MethodInfo IsGameEnhancedMethod =
            GameModeMgrType == null
                ? null
                : AccessTools.Method(GameModeMgrType, "IsGameEnhanced");

        public static readonly AccessTools.FieldRef<PlayerStats, Player> PlayerStatsPlayer =
            AccessTools.FieldRefAccess<PlayerStats, Player>("p");
        public static readonly AccessTools.FieldRef<CharStats, Character> CharStatsCharacter =
            AccessTools.FieldRefAccess<CharStats, Character>("c");
        public static readonly AccessTools.FieldRef<CharUpdate, Character> CharUpdateCharacter =
            AccessTools.FieldRefAccess<CharUpdate, Character>("c");
        public static readonly AccessTools.FieldRef<CharStatsAttackVals, Character> AttackValsCharacter =
            AccessTools.FieldRefAccess<CharStatsAttackVals, Character>("c");
        public static readonly AccessTools.FieldRef<CharUpdateDeath, Character> DeathCharacter =
            AccessTools.FieldRefAccess<CharUpdateDeath, Character>("c");
        public static readonly AccessTools.FieldRef<CharMovement, Character> MovementCharacter =
            AccessTools.FieldRefAccess<CharMovement, Character>("c");

        private static readonly MethodInfo SetBuffMethod = AccessTools.Method(
            typeof(CharBuffs),
            "SetBuff",
            new[] { typeof(int), typeof(float), typeof(float) }
        );
        private static readonly MethodInfo CleanseDebuffMethod = AccessTools.Method(
            typeof(CharBuffs),
            "CleanseDebuff",
            new[] { typeof(int) }
        );
        private static readonly MethodInfo CleanseMethod = AccessTools.Method(
            typeof(CharBuffs),
            "Cleanse",
            new[] { typeof(bool) }
        );
        private static readonly MethodInfo AddSaltMethod = AccessTools.Method(
            typeof(Player),
            "AddSalt",
            new[] { typeof(int), typeof(float) }
        );
        private static readonly MethodInfo AddMagBalanceMethod = AccessTools.Method(
            typeof(CharBuffs),
            "AddMagBalance",
            new[] { typeof(float), typeof(bool) }
        );

        public static Player MainPlayer()
        {
            try
            {
                return MainPlayerMethod == null ? null : MainPlayerMethod.Invoke(null, null) as Player;
            }
            catch
            {
                return null;
            }
        }

        public static Character PlayerCharacter(Player p)
        {
            if (p == null || PlayerCharacterMethod == null) return null;
            try
            {
                return PlayerCharacterMethod.Invoke(null, new object[] { p }) as Character;
            }
            catch
            {
                return null;
            }
        }

        public static bool IsEnhanced()
        {
            if (IsGameEnhancedMethod != null)
            {
                try
                {
                    return (bool)IsGameEnhancedMethod.Invoke(null, null);
                }
                catch
                {
                }
            }
            var main = MainPlayer();
            return main != null && main.isEnhanced;
        }

        public static float GetWeightPerc(Character c, InvLoot loot)
        {
            if (c == null || c.stats == null || WeightPercMethod == null) return 0f;
            try
            {
                return (float)WeightPercMethod.Invoke(c.stats, new object[] { loot });
            }
            catch
            {
                return 1f;
            }
        }

        public static Character MainCharacter()
        {
            return PlayerCharacter(MainPlayer());
        }

        public static float GetHP(PlayerStats stats)
        {
            if (stats == null || GetHPMethod == null) return 100f;
            try
            {
                return (float)GetHPMethod.Invoke(stats, null);
            }
            catch
            {
                return 100f;
            }
        }

        public static float GetSP(PlayerStats stats)
        {
            if (stats == null || GetSPMethod == null) return 30f;
            try
            {
                return (float)GetSPMethod.Invoke(stats, null);
            }
            catch
            {
                return 30f;
            }
        }

        public static float GetMP(PlayerStats stats)
        {
            if (stats == null || GetMPMethod == null) return 0f;
            try
            {
                return (float)GetMPMethod.Invoke(stats, null);
            }
            catch
            {
                return 0f;
            }
        }

        public static int MaxLevel()
        {
            float value = RulesLibrary.CharacterSheet.Number("charStats", "maxLevel", 549f);
            int level = (int)Math.Round(value);
            if (level < 1) level = 1;
            if (level > 10000) level = 10000;
            return level;
        }

        public static float PoiseDivisor()
        {
            return RulesLibrary.Globals.Number("defenseRules", "ArmorPoiseDivisor", 40f);
        }

        public static bool AllowTwoHandStrength(bool twoHanded)
        {
            return twoHanded
                && !RulesLibrary.CharacterSheet.Bool("items", "DisableTwohandStrengthBoost", false);
        }

        public static float RandFloat(float min, float max)
        {
            if (RandFloatMethod == null) return (min + max) * 0.5f;
            try
            {
                return (float)RandFloatMethod.Invoke(null, new object[] { min, max });
            }
            catch
            {
                return (min + max) * 0.5f;
            }
        }

        public static bool RandChance(float chance)
        {
            if (chance <= 0f) return false;
            if (chance >= 1f) return true;
            if (RandChanceMethod == null) return false;
            try
            {
                return (bool)RandChanceMethod.Invoke(null, new object[] { chance });
            }
            catch
            {
                return false;
            }
        }

        public static void SetBuff(Character c, int stat, float value, float buildAdd)
        {
            if (c == null || c.buffs == null || SetBuffMethod == null) return;
            try
            {
                SetBuffMethod.Invoke(c.buffs, new object[] { stat, value, buildAdd });
            }
            catch
            {
            }
        }

        public static void CleanseDebuff(Character c, int debuff)
        {
            if (c == null || c.buffs == null || CleanseDebuffMethod == null) return;
            try
            {
                CleanseDebuffMethod.Invoke(c.buffs, new object[] { debuff });
            }
            catch
            {
            }
        }

        public static void Cleanse(Character c, bool sanctuary)
        {
            if (c == null || c.buffs == null || CleanseMethod == null) return;
            try
            {
                CleanseMethod.Invoke(c.buffs, new object[] { sanctuary });
            }
            catch
            {
            }
        }

        public static void AddSalt(Player p, int amount)
        {
            if (p == null || amount == 0) return;
            if (AddSaltMethod == null)
            {
                p.salt += amount;
                return;
            }
            try
            {
                AddSaltMethod.Invoke(p, new object[] { amount, 1f });
            }
            catch
            {
                p.salt += amount;
            }
        }

        public static void AddMagBalance(Character c, float value)
        {
            if (c == null || c.buffs == null || value == 0f) return;
            if (AddMagBalanceMethod != null)
            {
                try
                {
                    AddMagBalanceMethod.Invoke(c.buffs, new object[] { value, false });
                    return;
                }
                catch
                {
                }
            }
            c.buffs.magBalance += value;
            if (c.buffs.magBalance > 10f) c.buffs.magBalance = 10f;
            if (c.buffs.magBalance < -10f) c.buffs.magBalance = -10f;
        }
    }
}
