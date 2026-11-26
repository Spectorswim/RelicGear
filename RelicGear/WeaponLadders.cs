using System;
using System.Collections.Generic;
using UnityEngine;

namespace RelicGear
{
    // Weapon upgrade ladders: the weapon counterpart of Ladders.cs (armor). Same idea: nothing in the item
    // changes except its quality, so friends need no mod and no config file exists. A bench step adds k
    // quality levels, k being computed so the weapon reaches the "effective damage" of the next tier of its
    // class. Design and tables: see weapon-ladder-design.md in the project.
    internal static class WeaponLadders
    {
        // A "pure" weapon (one counted damage type, no special effects) gets this much extra effective damage,
        // once, because the upgraded old weapon never gains the special effects of the next tier.
        private const float PureBonus = 6f;

        // A step is only taken when it improves the weapon by at least this much effective damage.
        private const float MinGain = 3f;

        // Biomes in progression order; every class has a rung (real or synthetic) in each biome it exists in.
        private const int Meadows = 0, BlackForest = 1, Swamp = 2, Mountain = 3, Plains = 4, Mistlands = 5, Ashlands = 6, DeepNorth = 7;

        // Materials that are never charged for a step (trophies, quest drops and weapon-specific parts).
        private static bool IsExcludedResource(string prefabName)
        {
            return prefabName.StartsWith("Trophy", StringComparison.Ordinal)
                || prefabName.StartsWith("Mold", StringComparison.Ordinal)
                || prefabName == "Chain"
                || prefabName == "MorgenHeart"
                || prefabName == "MorgenSinew"
                || prefabName == "BarkaBranch"
                || prefabName == "ScaleHide"
                || prefabName == "BonemawSerpentTooth"
                || prefabName == "Needle";
        }

        // ---------------------------------------------------------------- data

        // One rung of a class ladder. A real rung is a weapon of the game: its target is that weapon's effective
        // damage at +4 and its cost is its own recipe. A synthetic rung (Prefab == null) fills a biome that has no
        // weapon of the class: fixed target, cost of a reference weapon.
        private sealed class RungDef
        {
            public int Biome;
            public string Prefab;
            public float TargetE4;
            public string CostPrefab;
            public bool Level4Cost;   // pay the single level-4 requirement instead of the sum of levels 1-4
        }

        private static RungDef Real(int biome, string prefab)
        {
            return new RungDef { Biome = biome, Prefab = prefab, CostPrefab = prefab };
        }

        private static RungDef Synth(int biome, float e4, string costPrefab)
        {
            return new RungDef { Biome = biome, Prefab = null, TargetE4 = e4, CostPrefab = costPrefab };
        }

        private static RungDef SynthLevel4(int biome, float e4, string costPrefab)
        {
            return new RungDef { Biome = biome, Prefab = null, TargetE4 = e4, CostPrefab = costPrefab, Level4Cost = true };
        }

        // A weapon that climbs a ladder without being one of its rungs.
        private sealed class ExtraMember
        {
            public string Prefab;
            public int Biome;
            public float Offset;           // added to every target (AxeEarly: -10, fast attacks compensate)
            public bool StartsAtOwnBiome;  // may climb to the rung of its own biome (a weapon weaker than its tier)
            public float Level4Multiplier; // price factor on rungs that are paid at the level-4 cost
        }

        private static ExtraMember Extra(string prefab, int biome, float offset)
        {
            return new ExtraMember { Prefab = prefab, Biome = biome, Offset = offset, Level4Multiplier = 1f };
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
            Class("Sword1H", new[]
            {
                Real(BlackForest, "SwordBronze"), Real(Swamp, "SwordIron"), Real(Mountain, "SwordSilver"),
                Real(Plains, "SwordBlackmetal"), Real(Mistlands, "SwordMistwalker"), Real(Ashlands, "SwordNiedhogg"),
                Real(DeepNorth, "SwordGold")
            }, Extra("SwordDyrnwyn", Ashlands, 0f)),

            Class("Sword2H", new[]
            {
                Real(Mistlands, "THSwordKrom"), Real(Ashlands, "THSwordSlayer"), Real(DeepNorth, "THSwordGold")
            }),

            Class("Axe1H", new[]
            {
                Real(Meadows, "AxeFlint"), Real(BlackForest, "AxeBronze"), Real(Swamp, "AxeIron"),
                Synth(Mountain, 95f, "SwordSilver"),
                Real(Plains, "AxeBlackMetal"),
                // Jotunbane is too weak for its biome: the Mistlands rung is where its first step lands,
                // and the other axes pay Jotunbane's level-4 cost to reach it.
                SynthLevel4(Mistlands, 136f, "AxeJotunBane"),
                Real(Ashlands, "AxeBerzerkr"), Real(DeepNorth, "AxeGold")
            },
                Extra("AxeEarly", BlackForest, -10f),
                new ExtraMember { Prefab = "AxeJotunBane", Biome = Mistlands, Offset = 0f, StartsAtOwnBiome = true, Level4Multiplier = 1.5f }),

            Class("Axe2H", new[]
            {
                Real(Swamp, "Battleaxe"), Real(Mountain, "BattleaxeCrystal"), Real(Plains, "BattleaxeBlackmetal"),
                Real(Mistlands, "BattleaxeSkullSplittur"), Synth(Ashlands, 175f, "THSwordSlayer"), Real(DeepNorth, "BattleaxeGold")
            }),

            Class("Mace", new[]
            {
                Real(BlackForest, "MaceBronze"), Real(Swamp, "MaceIron"), Real(Mountain, "MaceSilver"),
                Real(Plains, "MaceNeedle"), Synth(Mistlands, 133f, "SwordMistwalker"), Real(Ashlands, "MaceEldner"),
                Real(DeepNorth, "MaceGold")
            }),

            Class("Sledge", new[]
            {
                Real(Meadows, "SledgeStagbreaker"), Synth(BlackForest, 58f, "AtgeirBronze"), Real(Swamp, "SledgeIron"),
                Synth(Mountain, 103f, "BattleaxeCrystal"), Synth(Plains, 133f, "BattleaxeBlackmetal"),
                Real(Mistlands, "SledgeDemolisher"), Synth(Ashlands, 179f, "THSwordSlayer"), Real(DeepNorth, "SledgeGold")
            }),

            Class("Spear", new[]
            {
                Real(Meadows, "SpearFlint"), Real(BlackForest, "SpearBronze"), Real(Swamp, "SpearElderbark"),
                Real(Mountain, "SpearWolfFang"), Synth(Plains, 113f, "SwordBlackmetal"), Real(Mistlands, "SpearCarapace"),
                Real(Ashlands, "SpearSplitner"), Real(DeepNorth, "SpearGold")
            }),

            Class("Atgeir", new[]
            {
                Real(BlackForest, "AtgeirBronze"), Real(Swamp, "AtgeirIron"), Synth(Mountain, 103f, "BattleaxeCrystal"),
                Real(Plains, "AtgeirBlackmetal"), Real(Mistlands, "AtgeirHimminAfl"), Synth(Ashlands, 170f, "THSwordSlayer"),
                Real(DeepNorth, "AtgeirGold")
            }),

            Class("Knife", new[]
            {
                Real(Meadows, "KnifeFlint"), Real(BlackForest, "KnifeCopper"), Real(Swamp, "KnifeChitin"),
                Real(Mountain, "KnifeSilver"), Real(Plains, "KnifeBlackMetal"), Real(Mistlands, "KnifeSkollAndHati"),
                Synth(Ashlands, 106f, "SwordNiedhogg"), Real(DeepNorth, "KnifeGold")
            }, Extra("KnifeVoid", BlackForest, 0f)),

            Class("Bow", new[]
            {
                Real(Meadows, "Bow"), Real(BlackForest, "BowFineWood"), Real(Swamp, "BowHuntsman"),
                Real(Mountain, "BowDraugrFang"), Synth(Plains, 70f, "SwordBlackmetal"), Real(Mistlands, "BowSpineSnap"),
                Real(Ashlands, "BowAshlands"), Real(DeepNorth, "BowGold")
            }),

            Class("Crossbow", new[]
            {
                Real(Mistlands, "CrossbowArbalest"), Real(Ashlands, "CrossbowRipper"), Real(DeepNorth, "CrossbowGold")
            }),

            Class("Fist", new[]
            {
                Real(BlackForest, "FistBjornClaw"), Synth(Swamp, 55f, "SwordIron"), Real(Mountain, "FistFenrirClaw"),
                Real(Plains, "FistBjornUndeadClaw"), Synth(Mistlands, 99f, "SwordMistwalker"),
                Synth(Ashlands, 114f, "SwordNiedhogg"), Real(DeepNorth, "FistGold")
            }),
        };

        // Gem variants climb on the ladder of their base weapon; the gem bonus stays as it is.
        private static readonly Dictionary<string, string[]> Variants = new Dictionary<string, string[]>
        {
            { "SwordNiedhogg",  new[] { "SwordNiedhoggBlood", "SwordNiedhoggLightning", "SwordNiedhoggNature" } },
            { "THSwordSlayer",  new[] { "THSwordSlayerBlood", "THSwordSlayerLightning", "THSwordSlayerNature" } },
            { "AxeBerzerkr",    new[] { "AxeBerzerkrBlood", "AxeBerzerkrLightning", "AxeBerzerkrNature" } },
            { "MaceEldner",     new[] { "MaceEldnerBlood", "MaceEldnerLightning", "MaceEldnerNature" } },
            { "SpearSplitner",  new[] { "SpearSplitner_Blood", "SpearSplitner_Lightning", "SpearSplitner_Nature" } },
            { "BowAshlands",    new[] { "BowAshlandsBlood", "BowAshlandsRoot", "BowAshlandsStorm" } },
            { "CrossbowRipper", new[] { "CrossbowRipperBlood", "CrossbowRipperLightning", "CrossbowRipperNature" } },
        };

        // ------------------------------------------------------- runtime tables

        private sealed class Rung_
        {
            public string Name;       // prefab for a real rung, null for a synthetic one
            public int Biome;
            public float E4;          // target effective damage at +4
            public float G;           // effective damage per level of the weapon (real rungs only)
            public int KFull;         // levels the standard step into this rung takes (from the previous rung)
            public string CostPrefab;
            public bool Level4Cost;
        }

        private sealed class MemberInfo
        {
            public string Prefab;
            public float E4;
            public float G;
            public bool Pure;
            public float Offset;
            public int MinBiome;
            public float Level4Multiplier;
            public List<Rung_> Rungs;
        }

        // Result of "what would a bench upgrade of this item do".
        public sealed class Step
        {
            public int K;             // how many quality levels the item gains
            public float Fraction;    // share of the full step cost to pay (<1 for items already partly upgraded)
            public float Multiplier;  // extra price factor (Jotunbane's own step)
            public string CostPrefab;
            public bool Level4Cost;
        }

        private static readonly Dictionary<string, MemberInfo> Members = new Dictionary<string, MemberInfo>();
        private static readonly Dictionary<string, Piece.Requirement[]> RequirementCache = new Dictionary<string, Piece.Requirement[]>();
        private static readonly Dictionary<string, List<KeyValuePair<ItemDrop, int>>> CostCache = new Dictionary<string, List<KeyValuePair<ItemDrop, int>>>();
        private static readonly HashSet<Piece.Requirement> FixedAmounts = new HashSet<Piece.Requirement>();

        public static bool IsFixedAmount(Piece.Requirement requirement) { return FixedAmounts.Contains(requirement); }

        public static bool IsLadderItem(string prefab) { return Members.ContainsKey(prefab); }

        // -------------------------------------------------- effective damage

        // Damage types that count: true, blunt, slash, pierce, frost, lightning, fire. chop and pickaxe are
        // ignored; poison and spirit are special effects that an upgraded weapon would not inherit.
        private static float Counted(HitData.DamageTypes d)
        {
            return d.m_damage + d.m_blunt + d.m_slash + d.m_pierce + d.m_frost + d.m_lightning + d.m_fire;
        }

        // Not GetDamage(): it needs Game.instance, which does not exist while the main menu fills ObjectDB.
        private static float E(ItemDrop.ItemData.SharedData shared, int quality)
        {
            int levels = Math.Max(0, quality - 1);
            return Counted(shared.m_damages) + levels * Counted(shared.m_damagesPerLevel);
        }

        private static float Perlevel(ItemDrop.ItemData.SharedData shared)
        {
            return Counted(shared.m_damagesPerLevel);
        }

        private static int CountedTypes(HitData.DamageTypes d)
        {
            int n = 0;
            if (d.m_damage > 0f) n++;
            if (d.m_blunt > 0f) n++;
            if (d.m_slash > 0f) n++;
            if (d.m_pierce > 0f) n++;
            if (d.m_frost > 0f) n++;
            if (d.m_lightning > 0f) n++;
            if (d.m_fire > 0f) n++;
            return n;
        }

        // Exactly one counted damage type at +4 and no special effects (spirit, poison, status effect).
        private static bool IsPure(ItemDrop.ItemData.SharedData shared)
        {
            HitData.DamageTypes d = shared.m_damages;
            HitData.DamageTypes p = shared.m_damagesPerLevel;
            HitData.DamageTypes at4 = d;
            at4.m_damage += 3f * p.m_damage;
            at4.m_blunt += 3f * p.m_blunt;
            at4.m_slash += 3f * p.m_slash;
            at4.m_pierce += 3f * p.m_pierce;
            at4.m_frost += 3f * p.m_frost;
            at4.m_lightning += 3f * p.m_lightning;
            at4.m_fire += 3f * p.m_fire;
            float poison = d.m_poison + 3f * p.m_poison;
            float spirit = d.m_spirit + 3f * p.m_spirit;
            return CountedTypes(at4) == 1 && poison <= 0f && spirit <= 0f && shared.m_attackStatusEffect == null;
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

        // Builds the tables from the filled item database and raises the max quality of ladder weapons.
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
                    memberDefs.Add(new ExtraMember { Prefab = rungs[i].Name, Biome = rungs[i].Biome, Offset = 0f, Level4Multiplier = 1f });
                }
                foreach (ExtraMember extra in cls.Extras) memberDefs.Add(extra);

                foreach (ExtraMember def in memberDefs)
                {
                    ItemDrop drop = ItemDropOf(db, def.Prefab);
                    if (drop == null)
                    {
                        Jotunn.Logger.LogWarning("Weapon '" + def.Prefab + "' skipped, prefab not found");
                        continue;
                    }

                    ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
                    var info = new MemberInfo
                    {
                        Prefab = def.Prefab,
                        E4 = E(shared, 4),
                        G = Perlevel(shared),
                        Pure = IsPure(shared),
                        Offset = def.Offset,
                        MinBiome = def.StartsAtOwnBiome ? def.Biome : def.Biome + 1,
                        Level4Multiplier = def.Level4Multiplier,
                        Rungs = rungs
                    };
                    if (info.G <= 0f) continue;

                    int endQuality = EndQuality(info);
                    Register(db, def.Prefab, info, endQuality);
                    string[] variants;
                    if (Variants.TryGetValue(def.Prefab, out variants))
                        foreach (string variant in variants)
                            Register(db, variant, info, endQuality);

                    Jotunn.Logger.LogInfo("Weapon ladder '" + def.Prefab + "': +4 E " + info.E4.ToString("0.#")
                        + (info.Pure ? " (pure)" : "") + ", reachable quality +" + endQuality);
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
                var rung = new Rung_ { Biome = def.Biome, CostPrefab = def.CostPrefab, Level4Cost = def.Level4Cost };
                if (def.Prefab != null)
                {
                    ItemDrop drop = ItemDropOf(db, def.Prefab);
                    if (drop == null)
                    {
                        Jotunn.Logger.LogWarning("Weapon rung '" + def.Prefab + "' (" + cls.Name + ") skipped, prefab not found");
                        continue;
                    }
                    rung.Name = def.Prefab;
                    rung.E4 = E(drop.m_itemData.m_shared, 4);
                    rung.G = Perlevel(drop.m_itemData.m_shared);
                }
                else
                {
                    rung.E4 = def.TargetE4;
                }
                rungs.Add(rung);
            }

            // k_full: the standard step into a rung is measured from the previous rung, with the damage per
            // level of the nearest real weapon at or below it.
            float runningG = 0f;
            foreach (Rung_ rung in rungs)
                if (rung.Name != null) { runningG = rung.G; break; }

            for (int i = 0; i < rungs.Count; i++)
            {
                rungs[i].KFull = i == 0 ? 1 : StepSize(rungs[i].E4 - rungs[i - 1].E4, runningG);
                if (rungs[i].Name != null) runningG = rungs[i].G;
            }
            return rungs;
        }

        // ------------------------------------------------------------- steps

        private static float Target(MemberInfo info, Rung_ rung)
        {
            return rung.E4 + info.Offset + (info.Pure ? PureBonus : 0f);
        }

        // First rung (in biome order) that gains at least MinGain over the current effective damage.
        private static Rung_ NextRung(MemberInfo info, float current)
        {
            foreach (Rung_ rung in info.Rungs)
            {
                if (rung.Biome < info.MinBiome) continue;
                if (Target(info, rung) - current >= MinGain) return rung;
            }
            return null;
        }

        private static int EndQuality(MemberInfo info)
        {
            int quality = 4;
            float current = info.E4;
            for (int guard = 0; guard < 200; guard++)
            {
                Rung_ next = NextRung(info, current);
                if (next == null) break;
                int k = StepSize(Target(info, next) - current, info.G);
                current += k * info.G;
                quality += k;
            }
            return quality;
        }

        // What a bench upgrade of an item of the given prefab and current quality does (quality = 4 and up).
        public static bool TryGetStep(string prefab, int quality, out Step step)
        {
            step = null;
            MemberInfo info;
            if (quality < 4 || !Members.TryGetValue(prefab, out info)) return false;

            float current = info.E4 + (quality - 4) * info.G;
            Rung_ next = NextRung(info, current);
            if (next == null) return false;

            int k = StepSize(Target(info, next) - current, info.G);
            step = new Step
            {
                K = k,
                Fraction = Math.Min(1f, (float)k / Math.Max(1, next.KFull)),
                Multiplier = next.Level4Cost ? info.Level4Multiplier : 1f,
                CostPrefab = next.CostPrefab,
                Level4Cost = next.Level4Cost
            };
            return true;
        }

        // ------------------------------------------------------------- costs

        // Crafting + upgrade to +4 cost of the cost weapon (or only its level-4 requirement), minus excluded materials.
        private static List<KeyValuePair<ItemDrop, int>> RungCost(string costPrefab, bool level4)
        {
            string key = costPrefab + (level4 ? "|4" : "|sum");
            List<KeyValuePair<ItemDrop, int>> cached;
            if (CostCache.TryGetValue(key, out cached)) return cached;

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
                ItemDrop resItem = req.m_resItem;
                if (IsExcludedResource(name)) continue;

                // The vanilla Skoll & Hati knife (Mistlands rung) needs nothing from the Mistlands: Iron, Black
                // Metal and Fine Wood are all available before it. Yggdrasil wood replaces the Fine Wood.
                if (costPrefab == "KnifeSkollAndHati" && name == "FineWood")
                {
                    ItemDrop ygg = ItemDropOf(db, "YggdrasilWood");
                    if (ygg != null) { resItem = ygg; name = "YggdrasilWood"; }
                }

                int amount = 0;
                if (level4) amount = req.GetAmount(4);
                else for (int q = 1; q <= 4; q++) amount += req.GetAmount(q);
                if (amount <= 0) continue;

                if (!sums.ContainsKey(name)) { sums[name] = 0; drops[name] = resItem; order.Add(name); }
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

            List<KeyValuePair<ItemDrop, int>> cost = RungCost(step.CostPrefab, step.Level4Cost);
            if (cost.Count == 0) return false;

            var list = new List<Piece.Requirement>();
            foreach (var pair in cost)
            {
                int amount = Math.Max(1, (int)Math.Ceiling(pair.Value * step.Multiplier * step.Fraction - 0.0001f));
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
