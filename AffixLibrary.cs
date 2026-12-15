using System;
using System.Collections.Generic;
using System.IO;
using LootEdit;
using LootEdit.loot;
using ProjectTower.character;
using ProjectTower.player;
using SkillTreeEdit.skilltree;

namespace SaS1Resalter
{
    /// <summary>
    /// Runtime affix collector for rules/charactersheet.json charAffixes, item_ext.json item
    /// affixes and skilltree_ext.json per-rank skill affixes. Totals are cached per character
    /// keyed by the equipment, unlocks, level, stats, salt and gold that can affect evaluated
    /// values. Items without item_ext affixes never enter the affix path, so unmodified vanilla
    /// items keep their vanilla flags and specials with no double application.
    /// </summary>
    internal static class AffixLibrary
    {
        private static readonly object Gate = new object();
        private static string _root;
        private static Action<string> _log;
        private static Dictionary<string, List<AffixRow>> _itemAffixes =
            new Dictionary<string, List<AffixRow>>(StringComparer.OrdinalIgnoreCase);
        private static long _itemExtStamp = -1;
        private static int _lastStampCheck = -10000;
        private static int _generation;

        private sealed class CachedTotals
        {
            public int Signature;
            public int Generation;
            public Dictionary<string, double> Totals;
            public Dictionary<string, string> Properties;
        }

        private static readonly Dictionary<int, CachedTotals> Cache = new Dictionary<int, CachedTotals>();
        private static readonly Dictionary<string, double> Empty = new Dictionary<string, double>();

        public static void Configure(string root, Action<string> log)
        {
            _root = root;
            _log = log;
            Invalidate();
        }

        public static void Invalidate()
        {
            lock (Gate)
            {
                _generation++;
                _itemExtStamp = -1;
                _lastStampCheck = -10000;
                Cache.Clear();
            }
        }

        public static Dictionary<string, double> Totals(Character c)
        {
            if (c == null || c.stats == null) return Empty;
            var player = c.GetPlayer();
            var context = BuildContext(c, player);
            var itemRows = GatherItemAffixes(c);
            var skillRows = GatherSkillAffixes(player);
            var charRows = GatherCharAffixes();
            int signature = BuildSignature(c, player, context, itemRows, skillRows, charRows);
            lock (Gate)
            {
                CachedTotals cached;
                if (Cache.TryGetValue(c.ID, out cached)
                    && cached.Signature == signature
                    && cached.Generation == _generation)
                    return cached.Totals;
            }
            var sources = new List<AffixSource>();
            if (itemRows.Count > 0)
            {
                var source = new AffixSource { Group = AffixRules.GroupItem, Origin = "item" };
                source.Rows.AddRange(itemRows);
                sources.Add(source);
            }
            if (skillRows.Count > 0)
            {
                var source = new AffixSource { Group = AffixRules.GroupSkill, Origin = "skill" };
                source.Rows.AddRange(skillRows);
                sources.Add(source);
            }
            if (charRows.Count > 0)
            {
                var source = new AffixSource { Group = AffixRules.GroupChar, Origin = "char" };
                source.Rows.AddRange(charRows);
                sources.Add(source);
            }
            var sheet = RulesLibrary.CharacterSheet;
            var multiplicative = new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                { AffixRules.GroupSkill, sheet.Bool("scalingRules", "SkillAffixBonusesAreMultiplicative", true) },
                { AffixRules.GroupChar, sheet.Bool("scalingRules", "CharAffixBonusesAreMultiplicative", false) },
                { AffixRules.GroupBuff, sheet.Bool("scalingRules", "BuffAffixBonusesAreMultiplicative", false) },
            };
            var totals = AffixRules.Stack(sources, context, multiplicative, _log);
            var properties = new Dictionary<string, string>(StringComparer.Ordinal);
            CollectProperties(properties, itemRows);
            CollectProperties(properties, skillRows);
            CollectProperties(properties, charRows);
            lock (Gate)
            {
                if (Cache.Count > 256) Cache.Clear();
                Cache[c.ID] = new CachedTotals
                {
                    Signature = signature,
                    Generation = _generation,
                    Totals = totals,
                    Properties = properties,
                };
            }
            return totals;
        }

        private static void CollectProperties(Dictionary<string, string> map, List<AffixRow> rows)
        {
            foreach (var row in rows)
            {
                if (row == null || string.IsNullOrEmpty(row.Eid)) continue;
                string property = row.Property;
                if (string.IsNullOrWhiteSpace(property) || property == "0") continue;
                string key = row.Eid.Trim().ToUpperInvariant();
                if (!map.ContainsKey(key)) map[key] = property;
            }
        }

        public static string Property(Character c, string eid)
        {
            if (c == null || string.IsNullOrEmpty(eid)) return null;
            Totals(c);
            lock (Gate)
            {
                CachedTotals cached;
                if (!Cache.TryGetValue(c.ID, out cached) || cached.Properties == null) return null;
                string property;
                return cached.Properties.TryGetValue(eid.Trim().ToUpperInvariant(), out property)
                    ? property
                    : null;
            }
        }

        public static string ItemProperty(string itemName, string eid)
        {
            if (string.IsNullOrEmpty(itemName) || string.IsNullOrEmpty(eid)) return null;
            RefreshItemAffixes();
            List<AffixRow> rows;
            lock (Gate)
            {
                if (!_itemAffixes.TryGetValue(itemName, out rows) || rows == null) return null;
            }
            foreach (var row in rows)
            {
                if (row == null) continue;
                if (
                    string.Equals(row.Eid, eid, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(row.Property)
                    && row.Property != "0"
                )
                    return row.Property;
            }
            return null;
        }

        public static Dictionary<string, double> ItemTotals(string itemName, Character c)
        {
            if (string.IsNullOrEmpty(itemName)) return Empty;
            RefreshItemAffixes();
            List<AffixRow> rows;
            lock (Gate)
            {
                if (!_itemAffixes.TryGetValue(itemName, out rows) || rows == null || rows.Count == 0)
                    return Empty;
            }
            var player = c != null ? c.GetPlayer() : null;
            var context = BuildContext(c, player);
            var source = new AffixSource { Group = AffixRules.GroupItem, Origin = itemName };
            source.Rows.AddRange(rows);
            var multiplicative = new Dictionary<string, bool>(StringComparer.Ordinal);
            return AffixRules.Stack(new[] { source }, context, multiplicative, _log);
        }

        private static int BuildSignature(
            Character c,
            Player player,
            Dictionary<string, double> context,
            List<AffixRow> items,
            List<AffixRow> skills,
            List<AffixRow> chars
        )
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + _generation;
                if (player != null && player.stats != null)
                {
                    hash = hash * 31 + player.stats.level;
                    if (player.stats.stat != null)
                    {
                        for (int i = 0; i < player.stats.stat.Length; i++)
                            hash = hash * 31 + player.stats.stat[i];
                    }
                    hash = hash * 31 + player.salt;
                    hash = hash * 31 + player.gold;
                }
                if (c.equipment != null)
                {
                    hash = hash * 31 + c.equipment.active.GetHashCode();
                    hash = hash * 31 + c.equipment.loadoutIdx;
                }
                hash = hash * 31 + items.Count;
                hash = hash * 31 + skills.Count;
                hash = hash * 31 + chars.Count;
                foreach (var row in items)
                {
                    hash = hash * 31 + (row.Eid ?? "").GetHashCode();
                    hash = hash * 31 + (row.Value ?? "").GetHashCode();
                }
                foreach (var row in skills)
                {
                    hash = hash * 31 + (row.Eid ?? "").GetHashCode();
                    hash = hash * 31 + (row.Value ?? "").GetHashCode();
                }
                foreach (var row in chars)
                {
                    hash = hash * 31 + (row.Eid ?? "").GetHashCode();
                    hash = hash * 31 + (row.Value ?? "").GetHashCode();
                }
                foreach (var pair in context)
                {
                    hash = hash * 31 + pair.Key.GetHashCode();
                    hash = hash * 31 + pair.Value.GetHashCode();
                }
                return hash;
            }
        }

        private static Dictionary<string, double> BuildContext(Character c, Player player)
        {
            var context = AffixRules.DefaultContext();
            if (player == null || player.stats == null) return context;
            var stats = player.stats;
            context["lvl"] = stats.level;
            int[] indices = { 0, 1, 2, 3, 4, 5, 6, 7 };
            string[] names = { "str", "end", "dex", "will", "mag", "wis", "vit", "luck" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = indices[i];
                context[names[i]] = index < stats.stat.Length
                    ? stats.GetEquipAdjustedStat(index, null)
                    : 0;
            }
            context["hp"] = c.hp;
            context["xhp"] = RulesAccess.GetHP(stats);
            context["mp"] = c.mp;
            context["sp"] = c.stamina;
            context["salt"] = player.salt;
            context["gold"] = player.gold;
            try
            {
                context["scalem"] = stats.GetCappedStat40(4, 40f) / 50.0;
                context["scalew"] = stats.GetCappedStat40(5, 40f) / 50.0;
            }
            catch
            {
            }
            return context;
        }

        private static List<AffixRow> GatherItemAffixes(Character c)
        {
            RefreshItemAffixes();
            var rows = new List<AffixRow>();
            var equipment = c.equipment;
            if (equipment == null || !equipment.active) return rows;
            var names = new List<string>();
            AddSlot(equipment.helm, names);
            AddSlot(equipment.armor, names);
            AddSlot(equipment.gloves, names);
            AddSlot(equipment.boots, names);
            if (equipment.loadout != null && equipment.loadout.GetLength(0) > 0 && equipment.loadout.GetLength(1) > 0)
            {
                int loadout = equipment.loadoutIdx;
                for (int slot = 0; slot < equipment.loadout.GetLength(1); slot++)
                {
                    if (loadout >= 0 && loadout < equipment.loadout.GetLength(0))
                        AddSlot(equipment.loadout[loadout, slot], names);
                }
            }
            if (equipment.ring != null)
            {
                foreach (var slot in equipment.ring) AddSlot(slot, names);
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
                List<AffixRow> itemRows;
                if (_itemAffixes.TryGetValue(name, out itemRows)) rows.AddRange(itemRows);
            }
            return rows;
        }

        private static void AddSlot(
            CharEquipment.EquippedLoot slot,
            List<string> names
        )
        {
            if (slot.catalogIdx < 0) return;
            if (slot.category < 0) return;
            var categories = LootCatalog.category;
            if (categories == null || slot.category >= categories.Length) return;
            var category = categories[slot.category];
            if (category == null || category.loot == null) return;
            if (slot.catalogIdx >= category.loot.Length) return;
            var def = category.loot[slot.catalogIdx];
            if (def != null && !string.IsNullOrEmpty(def.name)) names.Add(def.name);
        }

        private static List<AffixRow> GatherSkillAffixes(Player player)
        {
            var rows = new List<AffixRow>();
            if (player == null || player.stats == null) return rows;
            var nodes = SkillTree.nodes;
            var unlocks = player.stats.treeUnlocks;
            var classUnlocks = player.stats.classUnlocks;
            if (nodes == null) return rows;
            int count = nodes.Length;
            if (unlocks != null && unlocks.Length < count) count = unlocks.Length;
            for (int i = 0; i < count; i++)
            {
                int rank = unlocks != null && i < unlocks.Length ? unlocks[i] : 0;
                bool classUnlock =
                    classUnlocks != null
                    && classUnlocks.Length > 0
                    && (classUnlocks[0] == i || (classUnlocks.Length > 1 && classUnlocks[1] == i));
                if (rank <= 0 && !classUnlock) continue;
                var node = nodes[i];
                if (node == null || node.img < 0) continue;
                int effectiveRank = Math.Max(rank, classUnlock ? 1 : 0);
                foreach (var affix in SkillTreeExtLibrary.GetAffixes(node))
                {
                    if (affix.Rank > effectiveRank) continue;
                    rows.Add(new AffixRow
                    {
                        Eid = affix.Eid,
                        Value = affix.Value,
                        Duration = affix.Duration,
                        Property = affix.Property,
                    });
                }
            }
            return rows;
        }

        private static List<AffixRow> GatherCharAffixes()
        {
            return RulesLibrary.CharacterSheet.Affixes("charAffixes");
        }

        private static void RefreshItemAffixes()
        {
            if (string.IsNullOrEmpty(_root)) return;
            int now = Environment.TickCount;
            lock (Gate)
            {
                if (unchecked(now - _lastStampCheck) < 500) return;
                _lastStampCheck = now;
            }
            var path = Path.Combine(_root, "item_ext.json");
            long stamp = 0;
            try
            {
                if (File.Exists(path)) stamp = File.GetLastWriteTimeUtc(path).Ticks;
            }
            catch
            {
                return;
            }
            if (stamp == _itemExtStamp) return;
            try
            {
                var parsed = new Dictionary<string, List<AffixRow>>(StringComparer.OrdinalIgnoreCase);
                if (stamp != 0)
                {
                    var text = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        var root = MiniJson.AsObject(MiniJson.Parse(text));
                        var items = MiniJson.AsObject(MiniJson.Field(root, "items"));
                        if (items != null)
                        {
                            foreach (var pair in items)
                            {
                                var entry = MiniJson.AsObject(pair.Value);
                                if (entry == null) continue;
                                var affixes = MiniJson.AsArray(MiniJson.Field(entry, "affixes"));
                                if (affixes == null) continue;
                                var list = new List<AffixRow>();
                                foreach (var item in affixes)
                                {
                                    var obj = MiniJson.AsObject(item);
                                    if (obj == null) continue;
                                    list.Add(new AffixRow
                                    {
                                        Eid = MiniJson.Str(MiniJson.Field(obj, "eid"), "NONE"),
                                        Value = MiniJson.Str(MiniJson.Field(obj, "value"), "0"),
                                        Duration = MiniJson.Str(MiniJson.Field(obj, "duration"), "0"),
                                        Property = MiniJson.Str(MiniJson.Field(obj, "property"), "0"),
                                    });
                                }
                                if (list.Count > 0) parsed[pair.Key] = list;
                            }
                        }
                    }
                }
                lock (Gate)
                {
                    _itemAffixes = parsed;
                    _itemExtStamp = stamp;
                    _generation++;
                    Cache.Clear();
                }
                if (_log != null && parsed.Count > 0)
                    _log("[Affix] Loaded item affixes for " + parsed.Count + " item(s).");
            }
            catch (Exception ex)
            {
                if (_log != null)
                    _log("[Affix] Failed to parse item_ext.json, keeping previous data: " + ex.Message);
            }
        }
    }
}
