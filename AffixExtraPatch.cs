using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LootEdit;
using LootEdit.loot;
using Microsoft.Xna.Framework;
using ProjectTower.character;
using ProjectTower.character.update;
using ProjectTower.hit;
using ProjectTower.particles;
using ProjectTower.player;

namespace SaS1Resalter
{
    internal static class AffixEffects
    {
        public static void SpawnEffect(Character caster, Vector2 location, string property)
        {
            if (caster == null || string.IsNullOrWhiteSpace(property)) return;
            var script = ActionEffectLibrary.GetSpellScript(property);
            if (script == null) script = ActionEffectLibrary.GetItemScript(property);
            if (script == null) script = ActionEffectLibrary.GetBuiltinScript(property);
            if (script == null) return;
            try
            {
                var host = new SaS1SpellHost(caster, location, Vector2.Zero, -1);
                SpellEventPatch.RunEvent(-1, () => new ScriptVm(script, host).RunEvent("cast"));
            }
            catch (Exception ex)
            {
                Plugin.Instance?.Log.LogWarning("[Affix] projectile effect failed: " + ex.Message);
            }
        }

        public static void AddHp(Character c, float amount)
        {
            if (c == null || amount == 0f) return;
            var player = c.GetPlayer();
            float max = player != null && player.stats != null ? RulesAccess.GetHP(player.stats) : c.hp;
            c.hp = Math.Max(0f, Math.Min(max, c.hp + amount));
        }

        public static void AddMp(Character c, float amount)
        {
            if (c == null || amount == 0f) return;
            var player = c.GetPlayer();
            float max = player != null && player.stats != null ? RulesAccess.GetMP(player.stats) : c.mp;
            c.mp = Math.Max(0f, Math.Min(max, c.mp + amount));
        }

        public static void AddSp(Character c, float amount)
        {
            if (c == null || amount == 0f) return;
            var player = c.GetPlayer();
            float max = player != null && player.stats != null ? RulesAccess.GetSP(player.stats) : c.stamina;
            c.stamina = Math.Max(0f, Math.Min(max, c.stamina + amount));
        }

        public static void AddSalt(Character c, float amount)
        {
            if (c == null || amount < 1f) return;
            var player = c.GetPlayer();
            if (player != null) RulesAccess.AddSalt(player, (int)Math.Round(amount));
        }

        public static void ApplyPotionAffixes(Character c, string itemName)
        {
            if (c == null || string.IsNullOrEmpty(itemName)) return;
            var totals = AffixLibrary.ItemTotals(itemName, c);
            if (totals.Count == 0) return;
            var player = c.GetPlayer();
            double v;
            v = AffixRules.Get(totals, "POTION_INSTANT_HEAL");
            if (v != 0.0) AddHp(c, (float)v);
            v = AffixRules.Get(totals, "POTION_INSTANT_RESTORE");
            if (v != 0.0) AddMp(c, (float)v);
            v = AffixRules.Get(totals, "POTION_INSTANT_MEND");
            if (v != 0.0) c.hpCapDmg = Math.Max(0f, c.hpCapDmg - (float)v);
            v = AffixRules.Get(totals, "POTION_INSTANT_ADD_SALT");
            if (v != 0.0) AddSalt(c, (float)v);
            v = AffixRules.Get(totals, "POTION_INSTANT_SELFPOISON");
            if (v > 0.0) RulesAccess.SetBuff(c, 4, (float)v, (float)v);
            v = AffixRules.Get(totals, "POTION_INSTANT_ANTIDOTE");
            if (v != 0.0) RulesAccess.CleanseDebuff(c, 4);
            v = AffixRules.Get(totals, "POTION_INSTANT_CLEANSE");
            if (v != 0.0) RulesAccess.Cleanse(c, false);
            v = AffixRules.Get(totals, "POTION_INSTANT_CORRUPTION");
            if (v != 0.0 && player != null) player.corruption += (int)Math.Round(v);

            ApplyBuff(c, totals, "POTION_BUFF_HEAL", 15);
            ApplyBuff(c, totals, "POTION_BUFF_HEAL_STACK", 22);
            ApplyBuff(c, totals, "POTION_BUFF_RESTORE", 28);
            ApplyBuff(c, totals, "POTION_BUFF_STAMINA_REGEN", 29);
            ApplyBuff(c, totals, "POTION_BUFF_STAMHOLD_REGEN", 21);
            ApplyBuff(c, totals, "POTION_BUFF_PROTECT", 7);
            ApplyBuff(c, totals, "POTION_BUFF_DIVINE", 23);
            ApplyBuff(c, totals, "POTION_BUFF_ETHEREAL", 24);
            ApplyBuff(c, totals, "POTION_BUFF_GOLDEN_PHYS_DEF", 17);
            ApplyBuff(c, totals, "POTION_BUFF_GOLDEN_ELEM_DEF", 17);
            ApplyBuff(c, totals, "POTION_BUFF_MULT_GOLDEN_WEALTH", 17);
            ApplyBuff(c, totals, "POTION_BUFF_GOLDEN_STAGGER", 17);
            ApplyBuff(c, totals, "POTION_BUFF_VISION", 18);
            ApplyBuff(c, totals, "POTION_BUFF_MULT_MAGIC_DAM", 25);
            v = AffixRules.Get(totals, "POTION_BUFF_DRUNK");
            if (v > 0.0) RulesAccess.SetBuff(c, 22, (float)v, (float)v);
            v = AffixRules.Get(totals, "POTION_BUFF_SPELLBALANCE");
            if (v != 0.0) RulesAccess.AddMagBalance(c, (float)v);
            ApplyBuff(c, totals, "POTION_ENCHANT_MULT_BLUNT", 8);
            ApplyBuff(c, totals, "POTION_ENCHANT_MULT_SLASH", 9);
            ApplyBuff(c, totals, "POTION_ENCHANT_MULT_POISON", 10);
            ApplyBuff(c, totals, "POTION_ENCHANT_MULT_FIRE", 11);
            ApplyBuff(c, totals, "POTION_ENCHANT_MULT_LIT", 12);
            ApplyBuff(c, totals, "POTION_ENCHANT_MULT_HOLY", 13);
            ApplyBuff(c, totals, "POTION_ENCHANT_MULT_ARCANE", 13);
        }

        private static void ApplyBuff(
            Character c,
            Dictionary<string, double> totals,
            string eid,
            int buffId
        )
        {
            double value = AffixRules.Get(totals, eid);
            if (value != 0.0) RulesAccess.SetBuff(c, buffId, (float)value, 1f);
        }
    }

    [HarmonyPatch]
    public static class AffixRegenPatch
    {
        [HarmonyPatch(typeof(CharUpdate), "Update")]
        [HarmonyPostfix]
        private static void UpdatePostfix(CharUpdate __instance, float frameTime)
        {
            if (frameTime <= 0f) return;
            var c = RulesAccess.CharUpdateCharacter(__instance);
            if (c == null || c.playerIdx < 0 || c.hp <= 0f) return;
            var totals = AffixValues.For(c);
            if (totals.Count == 0) return;
            double hpRegen = AffixRules.Get(totals, "ADD_HP_REGEN");
            if (hpRegen != 0.0) AffixEffects.AddHp(c, (float)hpRegen * frameTime);
            double mpRegen = AffixRules.Get(totals, "ADD_MP_REGEN");
            if (mpRegen != 0.0) AffixEffects.AddMp(c, (float)mpRegen * frameTime);
            double spRegen = AffixRules.Get(totals, "ADD_SP_REGEN");
            if (spRegen != 0.0) AffixEffects.AddSp(c, (float)spRegen * frameTime);
        }
    }

    [HarmonyPatch]
    public static class AffixTriggerPatch
    {
        private static float HitTotal()
        {
            float total = 0f;
            var hVal = ProjectTower.hit.HitManager.hVal;
            if (hVal != null)
            {
                for (int i = 0; i < hVal.Length; i++)
                    if (hVal[i] > 0f) total += hVal[i];
            }
            return total;
        }

        private static void ApplySelfTriggers(
            Character c,
            Dictionary<string, double> totals,
            string suffix,
            Vector2 origin,
            string projectilePrefix
        )
        {
            float hp = (float)AffixRules.Get(totals, "ADD_HP_" + suffix);
            if (hp != 0f) AffixEffects.AddHp(c, hp);
            float mp = (float)AffixRules.Get(totals, "ADD_MP_" + suffix);
            if (mp != 0f) AffixEffects.AddMp(c, mp);
            float sp = (float)AffixRules.Get(totals, "ADD_SP_" + suffix);
            if (sp != 0f) AffixEffects.AddSp(c, sp);
            float salt = (float)AffixRules.Get(totals, "ADD_SALT_" + suffix);
            if (salt >= 1f) AffixEffects.AddSalt(c, salt);
            double balance = AffixRules.Get(totals, "ADD_ELEM_BAL_" + suffix);
            if (balance != 0.0) RulesAccess.AddMagBalance(c, (float)balance);
            double reset = AffixRules.Get(totals, "ON_ELEM_BAL_RESET_" + suffix);
            if (reset > 0.0 && c.buffs != null) c.buffs.magBalance = 0f;
            double projectile = AffixRules.Get(totals, projectilePrefix);
            if (projectile > 0.0)
            {
                float chance = projectile > 1.0 ? (float)(projectile / 100.0) : (float)projectile;
                string property = AffixLibrary.Property(c, projectilePrefix);
                if (!string.IsNullOrEmpty(property) && RulesAccess.RandChance(chance))
                    AffixEffects.SpawnEffect(c, origin, property);
            }
        }

        [HarmonyPatch(typeof(HitDamage), nameof(HitDamage.Damage))]
        [HarmonyPrefix]
        private static void BlockTriggersPrefix(Character c, Particle p, bool block)
        {
            if (!block || c == null || c.playerIdx < 0) return;
            var totals = AffixValues.For(c);
            if (totals.Count == 0) return;
            ApplySelfTriggers(c, totals, "BLOCK", p != null ? p.loc : c.loc, "CHANCE_CREATE_PROJECTILE_BLOCK");
            double selfPoison = AffixRules.Get(totals, "ADD_PLAYER_POISON_BLOCK");
            if (selfPoison > 0.0) RulesAccess.SetBuff(c, 4, (float)selfPoison, (float)selfPoison);
            double enemyPoison = AffixRules.Get(totals, "ADD_POISON_BLOCK");
            Character attacker = null;
            if (
                p != null
                && p.owner > -1
                && ProjectTower.character.CharMgr.character != null
                && p.owner < ProjectTower.character.CharMgr.character.Length
            )
                attacker = ProjectTower.character.CharMgr.character[p.owner];
            if (enemyPoison > 0.0 && attacker != null)
                RulesAccess.SetBuff(attacker, 4, (float)enemyPoison * 2f, (float)enemyPoison);
            double thorns = AffixRules.Get(totals, "MULT_THORNS_BLOCK");
            if (thorns > 0.0 && attacker != null && p != null && p.type == 5)
            {
                float oldHp = attacker.hp;
                attacker.hp -= HitTotal() * (float)thorns;
                HitFunctions.CheckSalt75(attacker, oldHp);
            }
        }

        [HarmonyPatch(typeof(HitParry), nameof(HitParry.DoParry))]
        [HarmonyPostfix]
        private static void DoParryPostfix(Particle p, Character c, ref bool __result)
        {
            if (!__result || c == null || c.playerIdx < 0) return;
            var totals = AffixValues.For(c);
            if (totals.Count == 0) return;
            ApplySelfTriggers(c, totals, "PARRY", p != null ? p.loc : c.loc, "CHANCE_CREATE_PROJECTILE_PARRY");
            double poison = AffixRules.Get(totals, "ADD_POISON_PARRY");
            if (poison > 0.0 && p != null && p.owner > -1)
            {
                var attacker = ProjectTower.character.CharMgr.character[p.owner];
                if (attacker != null)
                    RulesAccess.SetBuff(attacker, 4, (float)poison * 2f, (float)poison);
            }
        }

        [HarmonyPatch(typeof(Character), "Parry")]
        [HarmonyPostfix]
        private static void ParryPostfix(Character __instance)
        {
            if (__instance == null) return;
            var totals = AffixValues.For(__instance);
            if (totals.Count == 0) return;
            double mult = AffixRules.Get(totals, "MULT_PARRY_DURATION");
            if (mult != 0.0) __instance.parryFrame *= 1f + (float)mult;
        }

        [HarmonyPatch(typeof(CharUpdate), "Damage", new[] { typeof(Vector2), typeof(float), typeof(int) })]
        [HarmonyPostfix]
        private static void GetHitPostfix(CharUpdate __instance, float p)
        {
            if (p <= 0f) return;
            var c = RulesAccess.CharUpdateCharacter(__instance);
            if (c == null || c.playerIdx < 0) return;
            var totals = AffixValues.For(c);
            if (totals.Count == 0) return;
            ApplySelfTriggers(c, totals, "GETHIT", c.loc, "CHANCE_CREATE_PROJECTILE_GETHIT");
            double poison = AffixRules.Get(totals, "ADD_POISON_GETHIT");
            if (poison > 0.0) RulesAccess.SetBuff(c, 4, (float)poison, (float)poison);
        }

        [HarmonyPatch(typeof(CharUpdateDeath), nameof(CharUpdateDeath.KillMe))]
        [HarmonyPostfix]
        private static void KillMePostfix(CharUpdateDeath __instance)
        {
            var dead = RulesAccess.DeathCharacter(__instance);
            if (dead == null || dead.lastHitBy < 0) return;
            var characters = ProjectTower.character.CharMgr.character;
            if (characters == null || dead.lastHitBy >= characters.Length) return;
            var attacker = characters[dead.lastHitBy];
            if (attacker == null || attacker.playerIdx < 0) return;
            var totals = AffixValues.For(attacker);
            if (totals.Count == 0) return;
            ApplySelfTriggers(attacker, totals, "KILL", dead.loc, "CHANCE_CREATE_PROJECTILE_KILL");
            double poison = AffixRules.Get(totals, "ADD_PLAYER_POISON_KILL");
            if (poison > 0.0) RulesAccess.SetBuff(attacker, 4, (float)poison, (float)poison);
        }

        [HarmonyPatch(typeof(PlayerInv), "FireUseItem", new[] { typeof(Character), typeof(LootDef) })]
        [HarmonyPrefix]
        private static void FireUseItemAffixPrefix(Character c, LootDef lDef)
        {
            if (c == null || lDef == null) return;
            if (ActionEffectLibrary.GetItemScript(lDef.name) != null) return;
            AffixEffects.ApplyPotionAffixes(c, lDef.name);
        }
    }

    [HarmonyPatch]
    public static class AffixCostAndDropPatch
    {
        [HarmonyPatch(typeof(CharEquipment), "GetSpellCost")]
        [HarmonyPostfix]
        private static void GetSpellCostPostfix(Character c, ref float __result)
        {
            if (c == null) return;
            var totals = AffixValues.For(c);
            if (totals.Count == 0) return;
            double mult = AffixRules.Get(totals, "MULT_SPELL_MP_COST");
            if (mult != 0.0) __result *= Math.Max(0f, 1f + (float)mult);
        }

        private static double SaltMultiplier(Player player)
        {
            var totals = AffixValues.For(RulesAccess.PlayerCharacter(player));
            if (totals.Count == 0) return 1.0;
            return 1.0 + AffixRules.Get(totals, "MULT_MORE_SALT");
        }

        [HarmonyPatch(typeof(Player), "AddSalt", new[] { typeof(int), typeof(float) })]
        [HarmonyPrefix]
        private static void AddSaltPrefix(Player __instance, ref int salt)
        {
            double mult = SaltMultiplier(__instance);
            if (Math.Abs(mult - 1.0) > 0.0001) salt = (int)Math.Round(salt * mult);
        }
    }

    [HarmonyPatch]
    public static class GoldAffixPatch
    {
        private static float Multiplier(Player player)
        {
            var totals = AffixValues.For(RulesAccess.PlayerCharacter(player));
            if (totals.Count == 0) return 1f;
            return 1f + (float)AffixRules.Get(totals, "MULT_MORE_GOLD");
        }

        [HarmonyTargetMethod]
        private static MethodBase TargetMethod()
        {
            var type = AccessTools.TypeByName("ProjectTower.particles.particles.pickup.Gold");
            return type == null ? null : AccessTools.Method(type, "DrawAndGiveGold");
        }

        [HarmonyPrefix]
        private static void DrawAndGiveGoldPrefix(Player player, Particle p)
        {
            if (player == null || p == null) return;
            float mult = Multiplier(player);
            if (Math.Abs(mult - 1f) > 0.0001f) p.flags = (int)Math.Round(p.flags * mult);
        }
    }
}
