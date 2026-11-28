using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using LootEdit;

namespace SaS1Resalter
{
    /// <summary>
    /// One upgrade step: the material's flags value plus the material count and salt cost.
    /// </summary>
    internal sealed class UpgradeLevelRule
    {
        public int Flags;
        public int Count;
        public int Salt;
    }

    /// <summary>
    /// Per-item upgrade overrides read from upgrade_rules.txt. MaterialType is the category 7
    /// type shared by every level, and Levels holds levels 0 to 6 in order.
    /// </summary>
    internal sealed class UpgradeRule
    {
        public const int LevelCount = 7;

        public string Item;
        public int MaterialType;
        public readonly UpgradeLevelRule[] Levels = new UpgradeLevelRule[LevelCount];
    }

    /// <summary>
    /// Loads and watches BepInEx/config/amione.SaS1Resalter/upgrade_rules.txt.
    /// The file format is line based so the plugin stays dependency free on .NET 4.0:
    ///   I &lt;item&gt; &lt;materialType&gt;
    ///   L &lt;level&gt; &lt;materialFlags&gt; &lt;count&gt; &lt;salt&gt;
    /// Lines starting with # are comments. A missing or empty file disables all overrides.
    /// </summary>
    internal static class UpgradeRules
    {
        private static readonly Dictionary<string, UpgradeRule> Rules =
            new Dictionary<string, UpgradeRule>(StringComparer.OrdinalIgnoreCase);

        private static readonly object Gate = new object();
        private static FileSystemWatcher _watcher;

        public static void Init()
        {
            Load();
            try
            {
                var path = FilePath();
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

                _watcher = new FileSystemWatcher(directory, Path.GetFileName(path))
                {
                    NotifyFilter =
                        NotifyFilters.LastWrite
                        | NotifyFilters.Size
                        | NotifyFilters.FileName
                        | NotifyFilters.CreationTime,
                    IncludeSubdirectories = false,
                    EnableRaisingEvents = true,
                };
                _watcher.Changed += (_, __) => Load();
                _watcher.Created += (_, __) => Load();
                _watcher.Deleted += (_, __) => Load();
                _watcher.Renamed += (_, __) => Load();
            }
            catch (Exception ex)
            {
                LogWarning("Watcher setup failed: " + ex.Message);
            }
        }

        private static string FilePath()
        {
            return Path.Combine(Plugin.OverrideRoot, "upgrade_rules.txt");
        }

        public static bool TryGet(string item, out UpgradeRule rule)
        {
            if (string.IsNullOrEmpty(item))
            {
                rule = null;
                return false;
            }
            lock (Gate)
            {
                return Rules.TryGetValue(item, out rule);
            }
        }

        public static void Load()
        {
            var parsed = new Dictionary<string, UpgradeRule>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var path = FilePath();
                if (File.Exists(path))
                {
                    UpgradeRule current = null;
                    foreach (var raw in File.ReadAllLines(path))
                    {
                        var line = raw.Trim();
                        if (line.Length == 0 || line[0] == '#') continue;
                        var parts = line.Split(
                            new[] { ' ', '\t' },
                            StringSplitOptions.RemoveEmptyEntries
                        );
                        if (parts.Length == 0) continue;

                        if (parts[0] == "I" && parts.Length >= 3)
                        {
                            if (!TryInt(parts[2], out var materialType)) continue;
                            current = new UpgradeRule
                            {
                                Item = parts[1],
                                MaterialType = materialType,
                            };
                            parsed[parts[1]] = current;
                        }
                        else if (parts[0] == "L" && current != null && parts.Length >= 5)
                        {
                            if (!TryInt(parts[1], out var level)) continue;
                            if (!TryInt(parts[2], out var flags)) continue;
                            if (!TryInt(parts[3], out var count)) continue;
                            if (!TryInt(parts[4], out var salt)) continue;
                            if (level < 0 || level >= UpgradeRule.LevelCount) continue;
                            current.Levels[level] = new UpgradeLevelRule
                            {
                                Flags = flags,
                                Count = Math.Max(0, count),
                                Salt = Math.Max(0, salt),
                            };
                        }
                    }
                }

                lock (Gate)
                {
                    Rules.Clear();
                    foreach (var pair in parsed)
                    {
                        Rules[pair.Key] = pair.Value;
                    }
                }
                LogInfo("Loaded " + parsed.Count + " item upgrade rule(s).");
            }
            catch (Exception ex)
            {
                LogWarning("Load failed: " + ex.Message);
            }
        }

        private static bool TryInt(string text, out int value)
        {
            return int.TryParse(
                text,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out value
            );
        }

        private static void LogInfo(string message)
        {
            if (Plugin.Instance != null) Plugin.Instance.Log.LogInfo("[UpgradeRules] " + message);
        }

        private static void LogWarning(string message)
        {
            if (Plugin.Instance != null)
                Plugin.Instance.Log.LogWarning("[UpgradeRules] " + message);
        }
    }

    [HarmonyPatch]
    public static class UpgradeRulePatch
    {
        [HarmonyPatch(typeof(LootDef), nameof(LootDef.GetUpgradeMaterial))]
        [HarmonyPostfix]
        private static void GetUpgradeMaterialPostfix(LootDef __instance, ref int __result)
        {
            if (UpgradeRules.TryGet(__instance.name, out var rule))
                __result = rule.MaterialType;
        }

        [HarmonyPatch(typeof(LootDef), "GetUpgradeMaterialLevel")]
        [HarmonyPostfix]
        private static void GetUpgradeMaterialLevelPostfix(
            LootDef __instance,
            int __0,
            ref int __result
        )
        {
            if (!UpgradeRules.TryGet(__instance.name, out var rule)) return;
            if (__0 < 0 || __0 >= UpgradeRule.LevelCount) return;
            var level = rule.Levels[__0];
            if (level != null) __result = level.Flags;
        }

        [HarmonyPatch(typeof(LootDef), "GetUpgradeMaterialCount")]
        [HarmonyPostfix]
        private static void GetUpgradeMaterialCountPostfix(
            LootDef __instance,
            int __0,
            ref int __result
        )
        {
            if (!UpgradeRules.TryGet(__instance.name, out var rule)) return;
            if (__0 < 0 || __0 >= UpgradeRule.LevelCount) return;
            var level = rule.Levels[__0];
            if (level != null) __result = level.Count;
        }

        [HarmonyPatch(typeof(LootDef), "GetUpgradeSaltCost")]
        [HarmonyPostfix]
        private static void GetUpgradeSaltCostPostfix(
            LootDef __instance,
            int __0,
            ref int __result
        )
        {
            if (!UpgradeRules.TryGet(__instance.name, out var rule)) return;
            if (__0 < 0 || __0 >= UpgradeRule.LevelCount) return;
            var level = rule.Levels[__0];
            if (level != null) __result = level.Salt;
        }
    }
}
