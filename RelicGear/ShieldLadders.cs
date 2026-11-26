using System;
using System.Collections.Generic;
using UnityEngine;

namespace RelicGear
{
    // Shield upgrade ladders. Same idea as WeaponLadders.cs / Ladders.cs: only the item's quality changes, so
    // friends need no mod and there is no config file. A bench step adds k quality levels, k being computed so
    // the shield reaches the block power of the next tier of its class. Differences from weapons:
    //  - shields have a vanilla maximum of +3 (not +4), so every ladder starts at +3;
    //  - the metric E is simply block power (all shields gain 6 per level), no damage types, no "pure" bonus.
    // Design and tables: see shield-ladder-design.md in the project.
    internal static class ShieldLadders
    {
        // Last quality level the vanilla game allows for shields; the ladder starts here.
        public const int VanillaMax = 3;

        // A step is only taken when it improves the shield by at least this much block power.
        private const float MinGain = 3f;

        private const int Meadows = 0, BlackForest = 1, Swamp = 2, Mountain = 3, Plains = 4, Mistlands = 5, Ashlands = 6, DeepNorth = 7;

        // Materials that are never charged for a step. SerpentScale is rare: it only pays for crafting the
        // Serpentscale shield itself, not for upgrading other shields.
        private static bool IsExcludedResource(string prefabName)
        {
            return prefabName.StartsWith("Trophy", StringComparison.Ordinal)
                || prefabName.StartsWith("Mold", StringComparison.Ordinal)
                || prefabName == "Chain"
                || prefabName == "ScaleHide"
                || prefabName == "SerpentScale";
        }

        // ---------------------------------------------------------------- data

        // A real rung is a shield of the game (target = its block power at +3, cost = its own recipe).
        // A synthetic rung (Prefab == null) fills a biome that has no shield of the class: fixed target and
        // the cost of a reference shield.
        private sealed class RungDef
        {
            public int Biome;
            public string Prefab;
            public float TargetE3;
            public string CostPrefab;
        }

        private static RungDef Real(int biome, string prefab)
        {
            return new RungDef { Biome = biome, Prefab = prefab, CostPrefab = prefab };
        }

        // A real shield as the target, but priced like another shield.
        private static RungDef RealCost(int biome, string prefab, string costPrefab)
        {
            return new RungDef { Biome = biome, Prefab = prefab, CostPrefab = costPrefab };
        }

        private static RungDef Synth(int biome, float e3, string costPrefab)
        {
            return new RungDef { Biome = biome, Prefab = null, TargetE3 = e3, CostPrefab = costPrefab };
        }

        // A shield that climbs a ladder without being one of its rungs.
        private sealed class ExtraMember
        {
            public string Prefab;
            public int Biome;
            public float Offset;   // added to every target (weaker or special-effect shields stay below the line)
        }

        private static ExtraMember Extra(string prefab, int biome, float offset)
        {
            return new ExtraMember { Prefab = prefab, Biome = biome, Offset = offset };
        }

        private sealed class ClassDef
        {
            public string Name;
            public RungDef[] Rungs;
            public ExtraMember[] Extras;
        }

        private static ClassDef Class(string name, RungDef[] rungs, params ExtraMember[] extras)
        {
            return new ClassDef { Name = name, Rungs = rungs, Extras = extras };
        }

        private static readonly ClassDef[] Classes =
        {
            Class("Round", new[]
            {
                Real(Meadows, "ShieldWood"),
                Synth(BlackForest, 36f, "ShieldBronzeBuckler"),       // no round shield in the Black Forest
                Real(Swamp, "ShieldBanded"), Real(Mountain, "ShieldSilver"), Real(Plains, "ShieldBlackmetal"),
                Real(Mistlands, "ShieldCarapace"), Real(Ashlands, "ShieldFlametal"), Real(DeepNorth, "ShieldGold")
            },
                // Roots: special effect (-10% stamina use, no slowdown) and hard to craft: one level below the line.
                Extra("ShieldRoots", Swamp, -6f),
                // Iron square shield is weaker than Banded and stays weaker.
                Extra("ShieldIronSquare", Swamp, -7f)),

            Class("Tower", new[]
            {
                Real(Meadows, "ShieldWoodTower"), Real(BlackForest, "ShieldBoneTower"), Real(Swamp, "ShieldIronTower"),
                // Priced like the Silver round shield: the Serpentscale recipe has no Mountain material
                // (iron is a swamp material, SerpentScale is not charged), so the step would be cheaper than Swamp's.
                RealCost(Mountain, "ShieldSerpentscale", "ShieldSilver"), Real(Plains, "ShieldBlackmetalTower"),
                Synth(Mistlands, 134f, "ShieldCarapace"),
                Real(Ashlands, "ShieldFlametalTower"), Real(DeepNorth, "ShieldGoldTower")
            }),

            Class("Buckler", new[]
            {
                Real(BlackForest, "ShieldBronzeBuckler"), Real(Swamp, "ShieldIronBuckler"),
                Synth(Mountain, 56f, "ShieldSilver"), Synth(Plains, 72f, "ShieldBlackmetal"),
                Real(Mistlands, "ShieldCarapaceBuckler"), Synth(Ashlands, 96f, "ShieldFlametal"),
                Real(DeepNorth, "ShieldGoldBuckler")
            }),
        };

        // Same recipe item / same stats as the base shield: they climb the base shield's ladder.
        private static readonly Dictionary<string, string[]> Variants = new Dictionary<string, string[]>
        {
            { "ShieldBlackmetalTower", new[] { "FW_ShieldBlackmetalTower", "SP_ShieldBlackmetalTower" } },
        };

        // ------------------------------------------------------- runtime tables

        private sealed class Rung_
        {
            public string Name;       // prefab for a real rung, null for a synthetic one
            public int Biome;
            public float E3;          // target block power at +3
            public float G;           // block power per level (real rungs only)
            public int KFull;         // levels the standard step into this rung takes (from the previous rung)
            public string CostPrefab;
        }

        private sealed class MemberInfo
        {
            public string Prefab;
            public float E3;
            public float G;
            public float Offset;
            public int MinBiome;
            public List<Rung_> Rungs;
        }

        // Result of "what would a bench upgrade of this item do".
        public sealed class Step
        {
            public int K;             // how many quality levels the item gains
            public float Fraction;    // share of the full step cost to pay (<1 for small steps)
            public string CostPrefab;
        }

        private static readonly Dictionary<string, MemberInfo> Members = new Dictionary<string, MemberInfo>();
        private static readonly Dictionary<string, Piece.Requirement[]> RequirementCache = new Dictionary<string, Piece.Requirement[]>();
        private static readonly Dictionary<string, List<KeyValuePair<ItemDrop, int>>> CostCache = new Dictionary<string, List<KeyValuePair<ItemDrop, int>>>();
        private static readonly HashSet<Piece.Requirement> FixedAmounts = new HashSet<Piece.Requirement>();

        public static bool IsFixedAmount(Piece.Requirement requirement) { return FixedAmounts.Contains(requirement); }

        public static bool IsLadderItem(string prefab) { return Members.ContainsKey(prefab); }

        // -------------------------------------------------- metric

        // Block power at a quality level (what vanilla GetBlockPower does, without needing Game.instance).
        private static float E(ItemDrop.ItemData.SharedData shared, int quality)
        {
            return shared.m_blockPower + Math.Max(0, quality - 1) * shared.m_blockPowerPerLevel;
        }

        // ------------------------------------------------------------- setup

        private static ItemDrop ItemDropOf(ObjectDB db, string prefab)
        {
            GameObject go = db.GetItemPrefab(prefab);
            return go != null ? go.GetComponent<ItemDrop>() : null;
        }

        // Quality levels to add: nearest whole number of levels, halves round up.
        private static int StepSize(float gap, float g)
        {
            if (g <= 0f) return 1;
            return Math.Max(1, (int)Math.Floor(gap / g + 0.5f));
        }

        // Builds the tables from the filled item database and raises the max quality of ladder shields.
        public static void Setup(ObjectDB db)
        {
            if (db == null || db.m_items == null || db.m_items.Count == 0) return;

            Members.Clear();
            RequirementCache.Clear();
            CostCache.Clear();
            FixedAmounts.Clear();

            foreach (ClassDef cls in Classes)
            {
                List<Rung_> rungs = BuildRungs(db, cls);
                if (rungs.Count < 2) continue;

                var memberDefs = new List<ExtraMember>();
                for (int i = 0; i < rungs.Count - 1; i++) // the top rung has nothing above it
                {
                    if (rungs[i].Name == null) continue;
                    memberDefs.Add(new ExtraMember { Prefab = rungs[i].Name, Biome = rungs[i].Biome, Offset = 0f });
                }
                foreach (ExtraMember extra in cls.Extras) memberDefs.Add(extra);

                foreach (ExtraMember def in memberDefs)
                {
                    ItemDrop drop = ItemDropOf(db, def.Prefab);
                    if (drop == null)
                    {
                        Jotunn.Logger.LogWarning("Shield '" + def.Prefab + "' skipped, prefab not found");
                        continue;
                    }

                    ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
                    var info = new MemberInfo
                    {
                        Prefab = def.Prefab,
                        E3 = E(shared, VanillaMax),
                        G = shared.m_blockPowerPerLevel,
                        Offset = def.Offset,
                        MinBiome = def.Biome + 1,
                        Rungs = rungs
                    };
                    if (info.G <= 0f) continue;

                    int endQuality = EndQuality(info);
                    Register(db, def.Prefab, info, endQuality);
                    string[] variants;
                    if (Variants.TryGetValue(def.Prefab, out variants))
                        foreach (string variant in variants)
                            Register(db, variant, info, endQuality);

                    Jotunn.Logger.LogInfo("Shield ladder '" + def.Prefab + "' (" + cls.Name + "): +" + VanillaMax + " E "
                        + info.E3.ToString("0.#") + ", reachable quality +" + endQuality);
                }
            }
        }

        private static void Register(ObjectDB db, string prefab, MemberInfo info, int endQuality)
        {
            ItemDrop drop = ItemDropOf(db, prefab);
            if (drop == null) return;
            Members[prefab] = info;
            if (endQuality > drop.m_itemData.m_shared.m_maxQuality)
                drop.m_itemData.m_shared.m_maxQuality = endQuality;
        }

        private static List<Rung_> BuildRungs(ObjectDB db, ClassDef cls)
        {
            var rungs = new List<Rung_>();
            foreach (RungDef def in cls.Rungs)
            {
                var rung = new Rung_ { Biome = def.Biome, CostPrefab = def.CostPrefab };
                if (def.Prefab != null)
                {
                    ItemDrop drop = ItemDropOf(db, def.Prefab);
                    if (drop == null)
                    {
                        Jotunn.Logger.LogWarning("Shield rung '" + def.Prefab + "' (" + cls.Name + ") skipped, prefab not found");
                        continue;
                    }
                    rung.Name = def.Prefab;
                    rung.E3 = E(drop.m_itemData.m_shared, VanillaMax);
                    rung.G = drop.m_itemData.m_shared.m_blockPowerPerLevel;
                }
                else
                {
                    rung.E3 = def.TargetE3;
                }
                rungs.Add(rung);
            }

            // k_full: the standard step into a rung is measured from the previous rung, with the block power
            // per level of the nearest real shield at or below it.
            float runningG = 0f;
            foreach (Rung_ rung in rungs)
                if (rung.Name != null) { runningG = rung.G; break; }

            for (int i = 0; i < rungs.Count; i++)
            {
                rungs[i].KFull = i == 0 ? 1 : StepSize(rungs[i].E3 - rungs[i - 1].E3, runningG);
                if (rungs[i].Name != null) runningG = rungs[i].G;
            }
            return rungs;
        }

        // ------------------------------------------------------------- steps

        // First rung (in biome order) that gains at least MinGain over the current block power.
        private static Rung_ NextRung(MemberInfo info, float current)
        {
            foreach (Rung_ rung in info.Rungs)
            {
                if (rung.Biome < info.MinBiome) continue;
                if (rung.E3 + info.Offset - current >= MinGain) return rung;
            }
            return null;
        }

        private static int EndQuality(MemberInfo info)
        {
            int quality = VanillaMax;
            float current = info.E3;
            for (int guard = 0; guard < 200; guard++)
            {
                Rung_ next = NextRung(info, current);
                if (next == null) break;
                int k = StepSize(next.E3 + info.Offset - current, info.G);
                current += k * info.G;
                quality += k;
            }
            return quality;
        }

        // What a bench upgrade of an item of the given prefab and current quality does (quality = 3 and up).
        public static bool TryGetStep(string prefab, int quality, out Step step)
        {
            step = null;
            MemberInfo info;
            if (quality < VanillaMax || !Members.TryGetValue(prefab, out info)) return false;

            float current = info.E3 + (quality - VanillaMax) * info.G;
            Rung_ next = NextRung(info, current);
            if (next == null) return false;

            int k = StepSize(next.E3 + info.Offset - current, info.G);
            step = new Step
            {
                K = k,
                Fraction = Math.Min(1f, (float)k / Math.Max(1, next.KFull)),
                CostPrefab = next.CostPrefab
            };
            return true;
        }

        // ------------------------------------------------------------- costs

        // Crafting + upgrade to +3 cost of the cost shield (sum of levels 1-3), minus excluded materials.
        private static List<KeyValuePair<ItemDrop, int>> RungCost(string costPrefab)
        {
            List<KeyValuePair<ItemDrop, int>> cached;
            if (CostCache.TryGetValue(costPrefab, out cached)) return cached;

            var result = new List<KeyValuePair<ItemDrop, int>>();
            ObjectDB db = ObjectDB.instance;
            ItemDrop drop = db != null ? ItemDropOf(db, costPrefab) : null;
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
                for (int q = 1; q <= VanillaMax; q++) amount += req.GetAmount(q);
                if (amount <= 0) continue;

                if (!sums.ContainsKey(name)) { sums[name] = 0; drops[name] = req.m_resItem; order.Add(name); }
                sums[name] += amount;
            }
            foreach (string name in order)
                result.Add(new KeyValuePair<ItemDrop, int>(drops[name], sums[name]));

            CostCache[costPrefab] = result;
            return result;
        }

        // Fixed-amount requirement list for upgrading an item to quality 'qualityArg' (= current quality + 1).
        public static bool TryGetRequirements(Recipe recipe, int qualityArg, out Piece.Requirement[] requirements, out Step step)
        {
            requirements = null;
            step = null;
            if (recipe == null || recipe.m_item == null || qualityArg <= VanillaMax) return false;

            string prefab = recipe.m_item.name;
            if (!TryGetStep(prefab, qualityArg - 1, out step)) return false;

            string key = prefab + "|" + qualityArg;
            if (RequirementCache.TryGetValue(key, out requirements)) return true;

            List<KeyValuePair<ItemDrop, int>> cost = RungCost(step.CostPrefab);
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
