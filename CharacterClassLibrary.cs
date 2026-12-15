using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProjectTower;
using ProjectTower.player;
using SkillTreeEdit.skilltree;

namespace SaS1Resalter
{
    internal sealed class CharacterClassOverride
    {
        public string[] Titles;
        public string Helm;
        public string Armor;
        public string Gloves;
        public string Boots;
        public string[,] Loadout;
        public string[] Consumables;
        public string[] Incantations;
        public string[] Rings;
        public int[] StartingSkills;
        public int? StartingLevel;
    }

    /// <summary>
    /// Loads BepInEx/config/amione.SaS1Resalter/rules/charclass.json and applies the class
    /// overrides after ClassCatalog.Init. Invalid files keep the previous valid data and log the
    /// error. Starting skills are limited to the two slots stored in the save.
    /// </summary>
    internal static class CharacterClassLibrary
    {
        public const int SchemaVersion = 1;
        private const int TitleCount = 13;
        private const int LoadoutRows = 2;
        private const int LoadoutColumns = 3;
        private const int ConsumableSlots = 6;
        private const int IncantationSlots = 6;
        private const int RingSlots = 4;
        private const int StartingSkillSlots = 2;

        private static readonly Dictionary<string, int> ClassIndices =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "knight", 0 },
                { "mage", 1 },
                { "paladin", 2 },
                { "thief", 3 },
                { "chef", 4 },
                { "cleric", 5 },
                { "pauper", 6 },
                { "hunter", 7 },
            };

        private static readonly object Gate = new object();
        private static string _root;
        private static Action<string> _log;
        private static long _stamp = -1;
        private static Dictionary<int, CharacterClassOverride> _classes =
            new Dictionary<int, CharacterClassOverride>();

        public static void Configure(string root, Action<string> log)
        {
            _root = root;
            _log = log;
            _stamp = -1;
            lock (Gate)
            {
                _classes = new Dictionary<int, CharacterClassOverride>();
            }
        }

        public static void Apply()
        {
            RefreshIfChanged();
            Dictionary<int, CharacterClassOverride> snapshot;
            lock (Gate)
            {
                snapshot = _classes;
            }
            var classes = ClassCatalog.startingClass;
            if (classes == null || snapshot.Count == 0) return;

            int language = Game1.language;
            if (language < 0 || language >= TitleCount) language = 0;
            foreach (var pair in snapshot)
            {
                if (pair.Key < 0 || pair.Key >= classes.Length) continue;
                var item = classes[pair.Key];
                ApplyOne(ref item, pair.Value, language);
                classes[pair.Key] = item;
            }
        }

        private static void ApplyOne(
            ref ClassCatalog.PortableClass item,
            CharacterClassOverride def,
            int language
        )
        {
            if (def.Titles != null)
            {
                string title =
                    language >= 0 && language < def.Titles.Length
                        ? def.Titles[language]
                        : null;
                if (!string.IsNullOrEmpty(title)) item.name = new StringBuilder(title);
            }
            if (def.Helm != null) item.helm = def.Helm;
            if (def.Armor != null) item.armor = def.Armor;
            if (def.Gloves != null) item.gloves = def.Gloves;
            if (def.Boots != null) item.boots = def.Boots;
            if (def.Loadout != null) item.loadout = def.Loadout;
            if (def.Consumables != null) item.consumable = def.Consumables;
            if (def.Incantations != null) item.incantation = def.Incantations;
            if (def.Rings != null) item.ring = def.Rings;
            if (def.StartingSkills != null)
            {
                var skills = new int[StartingSkillSlots];
                for (int i = 0; i < StartingSkillSlots; i++)
                {
                    int id = i < def.StartingSkills.Length ? def.StartingSkills[i] : -1;
                    skills[i] = SafeSkillId(id);
                }
                item.startingSkill = skills;
            }
            if (def.StartingLevel.HasValue && def.StartingLevel.Value > 0)
            {
                item.startingLevel = def.StartingLevel.Value;
            }
        }

        private static int SafeSkillId(int id)
        {
            if (id < 0) return -1;
            var nodes = SkillTree.nodes;
            if (nodes == null) return id < 500 ? id : -1;
            return id < nodes.Length ? id : -1;
        }

        private static void RefreshIfChanged()
        {
            if (string.IsNullOrEmpty(_root)) return;
            string path = Path.Combine(_root, "rules", "charclass.json");
            long stamp = 0;
            try
            {
                if (File.Exists(path)) stamp = File.GetLastWriteTimeUtc(path).Ticks;
            }
            catch
            {
                return;
            }
            if (stamp == _stamp) return;
            long previousStamp = _stamp;
            _stamp = stamp;
            try
            {
                var parsed = new Dictionary<int, CharacterClassOverride>();
                bool hadFile = File.Exists(path);
                if (hadFile)
                {
                    string text = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        var root = MiniJson.AsObject(MiniJson.Parse(text));
                        int version = (int)
                            MiniJson.Num(
                                MiniJson.Field(root, "schema_version"),
                                SchemaVersion
                            );
                        if (version > SchemaVersion)
                            throw new Exception(
                                "unsupported schema_version " + version
                            );
                        var classes = MiniJson.AsObject(MiniJson.Field(root, "classes"));
                        if (classes != null)
                        {
                            foreach (var pair in classes)
                            {
                                int index;
                                if (!ClassIndices.TryGetValue(pair.Key, out index)) continue;
                                var obj = MiniJson.AsObject(pair.Value);
                                if (obj == null) continue;
                                parsed[index] = ParseClass(obj);
                            }
                        }
                    }
                }
                lock (Gate)
                {
                    _classes = parsed;
                }
                if (_log != null && (hadFile || parsed.Count > 0))
                    _log("[CharClass] Loaded character class overrides (" + parsed.Count + " classes).");
            }
            catch (Exception ex)
            {
                _stamp = previousStamp;
                if (_log != null)
                    _log(
                        "[CharClass] Invalid rules/charclass.json, keeping previous data: "
                            + ex.Message
                    );
            }
        }

        private static CharacterClassOverride ParseClass(Dictionary<string, object> obj)
        {
            var def = new CharacterClassOverride();

            if (obj.ContainsKey("titles"))
            {
                var titles = MiniJson.AsArray(obj["titles"]);
                if (titles != null)
                {
                    def.Titles = new string[TitleCount];
                    for (int i = 0; i < TitleCount && i < titles.Count; i++)
                    {
                        def.Titles[i] = MiniJson.Str(titles[i]);
                    }
                }
            }

            def.Helm = ReadOptionalString(obj, "helm");
            def.Armor = ReadOptionalString(obj, "armor");
            def.Gloves = ReadOptionalString(obj, "gloves");
            def.Boots = ReadOptionalString(obj, "boots");

            if (obj.ContainsKey("loadout"))
            {
                var rows = MiniJson.AsArray(obj["loadout"]);
                if (rows != null)
                {
                    var loadout = new string[LoadoutRows, LoadoutColumns];
                    for (int r = 0; r < LoadoutRows; r++)
                    {
                        var row = r < rows.Count ? MiniJson.AsArray(rows[r]) : null;
                        for (int c = 0; c < LoadoutColumns; c++)
                        {
                            loadout[r, c] =
                                row != null && c < row.Count ? MiniJson.Str(row[c]) : "";
                        }
                    }
                    def.Loadout = loadout;
                }
            }

            def.Consumables = ReadOptionalStrings(obj, "consumables", ConsumableSlots);
            def.Incantations = ReadOptionalStrings(obj, "incantations", IncantationSlots);
            def.Rings = ReadOptionalStrings(obj, "rings", RingSlots);

            if (obj.ContainsKey("starting_skills"))
            {
                var skills = MiniJson.AsArray(obj["starting_skills"]);
                if (skills != null)
                {
                    var values = new int[StartingSkillSlots];
                    for (int i = 0; i < StartingSkillSlots; i++)
                    {
                        values[i] =
                            i < skills.Count
                                ? (int)MiniJson.Num(skills[i], -1)
                                : -1;
                    }
                    def.StartingSkills = values;
                }
            }

            if (obj.ContainsKey("starting_level"))
            {
                int level = (int)MiniJson.Num(obj["starting_level"], 0);
                if (level > 0) def.StartingLevel = level;
            }

            return def;
        }

        private static string ReadOptionalString(Dictionary<string, object> obj, string key)
        {
            if (!obj.ContainsKey(key)) return null;
            return MiniJson.Str(obj[key]);
        }

        private static string[] ReadOptionalStrings(
            Dictionary<string, object> obj,
            string key,
            int count
        )
        {
            if (!obj.ContainsKey(key)) return null;
            var arr = MiniJson.AsArray(obj[key]);
            if (arr == null) return null;
            var values = new string[count];
            for (int i = 0; i < count; i++)
            {
                values[i] = i < arr.Count ? MiniJson.Str(arr[i]) : "";
            }
            return values;
        }
    }
}
