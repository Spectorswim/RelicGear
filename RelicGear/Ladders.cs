using System;
using System.Collections.Generic;
using UnityEngine;

namespace RelicGear
{
    // Describes the upgrade ladders (which set climbs towards which sets) and computes, at runtime,
    // everything a bench upgrade needs: how many forge levels one step adds (k), what it costs and
    // which quality an item can reach. Nothing is stored in config files and no armor value is changed:
    // the result of a step is just a higher item quality, exactly like the vanilla Forge of Potential.
    internal static class Ladders
    {
        // 3 armor pieces x 2 armor per quality level (the vanilla Forge of Potential value).
        private const float SetArmorPerLevel = 6f;

        // A step is only taken when it improves the set by at least half a level (3 armor).
        private const float MinGain = 3f;

        // Materials that are never charged for a step (trophies are boss/hard-to-farm drops).
        private static bool IsExcludedResource(string prefabName)
        {
            return prefabName.StartsWith("Trophy", StringComparison.Ordinal)
                || prefabName == "Chain"
                || prefabName == "MorgenHeart";
        }

        // ---------------------------------------------------------------- data

        // Prefab names per set: helmet, chest, legs (index = slot).
        private static readonly Dictionary<string, string[]> SetPieces = new Dictionary<string, string[]>
        {
            // light
            { "Leather",        new[] { "HelmetLeather",            "ArmorLeatherChest",         "ArmorLeatherLegs" } },
            { "Troll",          new[] { "HelmetTrollLeather",       "ArmorTrollLeatherChest",    "ArmorTrollLeatherLegs" } },
            { "Bear",           new[] { "HelmetBerserkerHood",      "ArmorBerserkerChest",       "ArmorBerserkerLegs" } },
            { "Root",           new[] { "HelmetRoot",               "ArmorRootChest",            "ArmorRootLegs" } },
            { "Fenris",         new[] { "HelmetFenring",            "ArmorFenringChest",         "ArmorFenringLegs" } },
            { "Lox",            new[] { "HelmetLox",                "ArmorLoxChest",             "ArmorLoxLegs" } },
            { "Vilebone",       new[] { "HelmetBerserkerUndead",    "ArmorBerserkerUndeadChest", "ArmorBerserkerUndeadLegs" } },
            { "AshlandsMedium", new[] { "HelmetAshlandsMediumHood", "ArmorAshlandsMediumChest",  "ArmorAshlandsMediumlegs" } },
            { "DeepNorthMedium",new[] { "HelmetDNMediumHood",       "ArmorDeepNorthMediumChest", "ArmorDeepNorthMediumlegs" } },
            // mage
            { "EitrWeave",      new[] { "HelmetMage",               "ArmorMageChest",            "ArmorMageLegs" } },
            { "EitrWeaveAsh",   new[] { "HelmetMage_Ashlands",      "ArmorMageChest_Ashlands",   "ArmorMageLegs_Ashlands" } },
            { "DeepNorthMage",  new[] { "HelmetDNMage",             "ArmorDeepNorthMageChest",   "ArmorDeepNorthMagelegs" } },
            // heavy
            { "Bronze",         new[] { "HelmetBronze",             "ArmorBronzeChest",          "ArmorBronzeLegs" } },
            { "Iron",           new[] { "HelmetIron",               "ArmorIronChest",            "ArmorIronLegs" } },
            { "Wolf",           new[] { "HelmetDrake",              "ArmorWolfChest",            "ArmorWolfLegs" } },
            { "Padded",         new[] { "HelmetPadded",             "ArmorPaddedCuirass",        "ArmorPaddedGreaves" } },
            { "Carapace",       new[] { "HelmetCarapace",           "ArmorCarapaceChest",        "ArmorCarapaceLegs" } },
            { "Flametal",       new[] { "HelmetFlametal",           "ArmorFlametalChest",        "ArmorFlametalLegs" } },
            { "DeepNorthHeavy", new[] { "HelmetDNHeavy",            "ArmorDeepNorthHeavyChest",  "ArmorDeepNorthHeavylegs" } },
        };

        // One rung of a ladder. The armor target is the vanilla +4 total of TargetSet, or, when AverageOf
        // is set, the mean of the +4 totals of those two sets (used for the Mistlands rung, which has no
        // light set of its own). CostSet is the set whose crafting + upgrading cost is paid for the step.
        private sealed class RungDef
        {
            public string TargetSet;
            public string[] AverageOf;
            public string CostSet;
        }

        private sealed class LadderDef
        {
            public string[] Members;
            public RungDef[] Rungs;
        }

        private static RungDef Rung(string set) { return new RungDef { TargetSet = set, CostSet = set }; }

        private static readonly LadderDef[] LadderDefs =
        {
            new LadderDef
            {
                Members = new[] { "Leather", "Troll", "Bear", "Root", "Fenris", "Lox", "Vilebone", "AshlandsMedium" },
                Rungs = new[]
                {
                    Rung("Troll"), Rung("Root"), Rung("Fenris"), Rung("Lox"),
                    new RungDef { TargetSet = null, AverageOf = new[] { "Vilebone", "AshlandsMedium" }, CostSet = "EitrWeave" },
                    Rung("AshlandsMedium"), Rung("DeepNorthMedium"),
                }
            },
            new LadderDef
            {
                Members = new[] { "EitrWeave", "EitrWeaveAsh" },
                Rungs = new[] { Rung("EitrWeaveAsh"), Rung("DeepNorthMage") }
            },
            new LadderDef
            {
                Members = new[] { "Bronze", "Iron", "Wolf", "Padded", "Carapace", "Flametal" },
                Rungs = new[] { Rung("Iron"), Rung("Wolf"), Rung("Padded"), Rung("Carapace"), Rung("Flametal"), Rung("DeepNorthHeavy") }
            },
        };

        // ------------------------------------------------------- runtime tables

        private sealed class Rung_
        {
            public string CostSet;
            public float Total;
        }

        private sealed class PieceInfo
        {
            public string SetName;
            public int Slot;
            public float Total4;      // vanilla +4 armor total of the owning set
            public List<Rung_> Rungs; // ascending by Total
        }

        // Result of "what would a bench upgrade of this item do".
        public sealed class Step
        {
            public int K;            // how many quality levels the item gains
            public float Fraction;   // share of the full step cost to pay (<1 for items already partly upgraded)
            public string CostSet;
            public int Slot;
        }

        private static readonly Dictionary<string, PieceInfo> Pieces = new Dictionary<string, PieceInfo>();
        private static readonly Dictionary<string, Piece.Requirement[]> RequirementCache = new Dictionary<string, Piece.Requirement[]>();
        private static readonly Dictionary<string, List<KeyValuePair<ItemDrop, int>>> CostCache = new Dictionary<string, List<KeyValuePair<ItemDrop, int>>>();
        private static readonly HashSet<Piece.Requirement> FixedAmounts = new HashSet<Piece.Requirement>();

        public static bool IsFixedAmount(Piece.Requirement requirement) { return FixedAmounts.Contains(requirement); }

        // ------------------------------------------------------------- setup

        // Builds the tables from the filled item database and raises the max quality of ladder items.
        public static void Setup(ObjectDB db)
        {
            if (db == null || db.m_items == null || db.m_items.Count == 0) return;

            Pieces.Clear();
            RequirementCache.Clear();
            CostCache.Clear();
            FixedAmounts.Clear();

            // +4 armor total of every set
            var totals = new Dictionary<string, float>();
            foreach (var pair in SetPieces)
            {
                float total = 0f;
                bool ok = true;
                foreach (string prefab in pair.Value)
                {
                    ItemDrop drop = ItemDropOf(db, prefab);
                    if (drop == null)
                    {
                        Jotunn.Logger.LogWarning("Set '" + pair.Key + "' skipped, prefab not found: " + prefab);
                        ok = false;
                        break;
                    }
                    if (Math.Abs(drop.m_itemData.m_shared.m_armorPerLevel - 2f) > 0.01f)
                        Jotunn.Logger.LogWarning(prefab + " has armor per level " + drop.m_itemData.m_shared.m_armorPerLevel + " (expected 2), k values will be off");
                    // Not GetArmor(): it needs Game.instance, which does not exist while the main menu fills ObjectDB.
                    ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
                    total += shared.m_armor + 3 * shared.m_armorPerLevel;
                }
                if (ok) totals[pair.Key] = total;
            }

            foreach (LadderDef ladder in LadderDefs)
            {
                var rungs = new List<Rung_>();
                foreach (RungDef def in ladder.Rungs)
                {
                    float total;
                    if (!TryRungTotal(def, totals, out total) || !totals.ContainsKey(def.CostSet)) continue;
                    rungs.Add(new Rung_ { CostSet = def.CostSet, Total = total });
                }
                rungs.Sort((a, b) => a.Total.CompareTo(b.Total));

                foreach (string member in ladder.Members)
                {
                    if (!totals.ContainsKey(member)) continue;
                    float total4 = totals[member];

                    int endQuality = 4;
                    float armor = total4;
                    while (true)
                    {
                        Rung_ next = NextRung(rungs, armor);
                        if (next == null) break;
                        int k = StepSize(next.Total, armor);
                        armor += k * SetArmorPerLevel;
                        endQuality += k;
                    }

                    string[] prefabs = SetPieces[member];
                    for (int slot = 0; slot < prefabs.Length; slot++)
                    {
                        Pieces[prefabs[slot]] = new PieceInfo { SetName = member, Slot = slot, Total4 = total4, Rungs = rungs };
                        ItemDrop drop = ItemDropOf(db, prefabs[slot]);
                        if (drop != null && endQuality > drop.m_itemData.m_shared.m_maxQuality)
                            drop.m_itemData.m_shared.m_maxQuality = endQuality;
                    }
                    Jotunn.Logger.LogInfo("Ladder '" + member + "': +4 total " + total4 + ", reachable quality +" + endQuality);
                }
            }
        }

        private static bool TryRungTotal(RungDef def, Dictionary<string, float> totals, out float total)
        {
            total = 0f;
            if (def.AverageOf != null)
            {
                foreach (string set in def.AverageOf)
                {
                    float value;
                    if (!totals.TryGetValue(set, out value)) return false;
                    total += value;
                }
                total /= def.AverageOf.Length;
                return true;
            }
            return totals.TryGetValue(def.TargetSet, out total);
        }

        private static ItemDrop ItemDropOf(ObjectDB db, string prefab)
        {
            GameObject go = db.GetItemPrefab(prefab);
            return go != null ? go.GetComponent<ItemDrop>() : null;
        }

        // ------------------------------------------------------------- steps

        // Next rung that gains at least MinGain armor over the current armor total.
        private static Rung_ NextRung(List<Rung_> rungs, float armor)
        {
            foreach (Rung_ rung in rungs)
                if (rung.Total - armor >= MinGain) return rung;
            return null;
        }

        // Quality levels to add: nearest whole number of levels, halves round up.
        private static int StepSize(float target, float armor)
        {
            return Math.Max(1, (int)Math.Floor((target - armor) / SetArmorPerLevel + 0.5));
        }

        // What a bench upgrade of an item of the given prefab and current quality does (quality = 4 and up).
        public static bool TryGetStep(string prefab, int quality, out Step step)
        {
            step = null;
            PieceInfo info;
            if (quality < 4 || !Pieces.TryGetValue(prefab, out info)) return false;

            float armor = info.Total4 + (quality - 4) * SetArmorPerLevel;
            Rung_ next = NextRung(info.Rungs, armor);
            if (next == null) return false;

            // "Full" size of this rung: measured from the previous rung (or the set's own total).
            float previous = info.Total4;
            foreach (Rung_ rung in info.Rungs)
                if (rung.Total < next.Total && rung.Total > previous) previous = rung.Total;

            int k = StepSize(next.Total, armor);
            int full = StepSize(next.Total, previous);
            step = new Step
            {
                K = k,
                Fraction = Math.Min(1f, (float)k / full),
                CostSet = next.CostSet,
                Slot = info.Slot
            };
            return true;
        }

        public static bool IsLadderItem(string prefab) { return Pieces.ContainsKey(prefab); }

        // ------------------------------------------------------------- costs

        // Crafting + upgrade to +4 cost of one piece of a set, minus excluded materials.
        private static List<KeyValuePair<ItemDrop, int>> PieceCost(string costSet, int slot)
        {
            string key = costSet + "|" + slot;
            List<KeyValuePair<ItemDrop, int>> cached;
            if (CostCache.TryGetValue(key, out cached)) return cached;

            var result = new List<KeyValuePair<ItemDrop, int>>();
            ObjectDB db = ObjectDB.instance;
            ItemDrop drop = db != null ? ItemDropOf(db, SetPieces[costSet][slot]) : null;
            Recipe recipe = drop != null ? db.GetRecipe(drop.m_itemData) : null;
            if (recipe == null) return result; // not cached, will be retried

            var sums = new Dictionary<string, int>();
            var drops = new Dictionary<string, ItemDrop>();
            var order = new List<string>();
            foreach (Piece.Requirement req in recipe.m_resources)
            {
                if (req == null || req.m_resItem == null || req.m_upgraderResource) continue;
                string name = req.m_resItem.name;
                if (IsExcludedResource(name)) continue;

                int amount = 0;
                for (int q = 1; q <= 4; q++) amount += req.GetAmount(q);

                if (!sums.ContainsKey(name)) { sums[name] = 0; drops[name] = req.m_resItem; order.Add(name); }
                sums[name] += amount;
            }
            foreach (string name in order)
                result.Add(new KeyValuePair<ItemDrop, int>(drops[name], sums[name]));

            CostCache[key] = result;
            return result;
        }

        // Fixed-amount requirement list for upgrading an item to quality 'qualityArg' (= current quality + 1).
        public static bool TryGetRequirements(Recipe recipe, int qualityArg, out Piece.Requirement[] requirements, out Step step)
        {
            requirements = null;
            step = null;
            if (recipe == null || recipe.m_item == null || qualityArg < 5) return false;

            string prefab = recipe.m_item.name;
            if (!TryGetStep(prefab, qualityArg - 1, out step)) return false;

            string key = prefab + "|" + qualityArg;
            if (RequirementCache.TryGetValue(key, out requirements)) return true;

            List<KeyValuePair<ItemDrop, int>> cost = PieceCost(step.CostSet, step.Slot);
            if (cost.Count == 0) return false;

            var list = new List<Piece.Requirement>();
            foreach (var pair in cost)
            {
                int amount = Math.Max(1, (int)Math.Ceiling(pair.Value * step.Fraction - 0.0001f));
                var req = new Piece.Requirement
                {
                    m_resItem = pair.Key,
                    m_amount = amount,
                    m_amountPerLevel = 0
                };
                FixedAmounts.Add(req);
                list.Add(req);
            }
            requirements = list.ToArray();
            RequirementCache[key] = requirements;
            return true;
        }
    }
}
