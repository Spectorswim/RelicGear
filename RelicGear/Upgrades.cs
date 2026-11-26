using System;

namespace RelicGear
{
    // One entry point for the Harmony patches: asks the armor ladders first, then weapons, then shields.
    // The rules of Ladders.cs (armor), WeaponLadders.cs and ShieldLadders.cs stay completely separate; item
    // prefab names never overlap, so the first one that knows an item answers.
    internal static class Upgrades
    {
        public static void Setup(ObjectDB db)
        {
            try { Ladders.Setup(db); }
            catch (Exception e) { Jotunn.Logger.LogError("Ladders.Setup (armor) failed: " + e); }

            try { WeaponLadders.Setup(db); }
            catch (Exception e) { Jotunn.Logger.LogError("WeaponLadders.Setup failed: " + e); }

            try { ShieldLadders.Setup(db); }
            catch (Exception e) { Jotunn.Logger.LogError("ShieldLadders.Setup failed: " + e); }
        }

        public static bool IsFixedAmount(Piece.Requirement requirement)
        {
            return Ladders.IsFixedAmount(requirement) || WeaponLadders.IsFixedAmount(requirement)
                || ShieldLadders.IsFixedAmount(requirement);
        }

        public static bool IsLadderItem(string prefab)
        {
            return Ladders.IsLadderItem(prefab) || WeaponLadders.IsLadderItem(prefab) || ShieldLadders.IsLadderItem(prefab);
        }

        // Last quality level the vanilla game allows for this item; the mod's steps start above it.
        public static int VanillaMax(string prefab)
        {
            return ShieldLadders.IsLadderItem(prefab) ? ShieldLadders.VanillaMax : 4;
        }

        // How many quality levels a bench step adds for this item (quality = vanilla maximum and up).
        public static bool TryGetStepLevels(string prefab, int quality, out int levels)
        {
            levels = 0;

            Ladders.Step armor;
            if (Ladders.TryGetStep(prefab, quality, out armor)) { levels = armor.K; return true; }

            WeaponLadders.Step weapon;
            if (WeaponLadders.TryGetStep(prefab, quality, out weapon)) { levels = weapon.K; return true; }

            ShieldLadders.Step shield;
            if (ShieldLadders.TryGetStep(prefab, quality, out shield)) { levels = shield.K; return true; }

            return false;
        }

        // Fixed-amount requirements of a bench step to quality 'qualityArg' (= current quality + 1).
        public static bool TryGetRequirements(Recipe recipe, int qualityArg, out Piece.Requirement[] requirements, out int levels)
        {
            levels = 0;

            Ladders.Step armor;
            if (Ladders.TryGetRequirements(recipe, qualityArg, out requirements, out armor)) { levels = armor.K; return true; }

            WeaponLadders.Step weapon;
            if (WeaponLadders.TryGetRequirements(recipe, qualityArg, out requirements, out weapon)) { levels = weapon.K; return true; }

            ShieldLadders.Step shield;
            if (ShieldLadders.TryGetRequirements(recipe, qualityArg, out requirements, out shield)) { levels = shield.K; return true; }

            requirements = null;
            return false;
        }
    }
}
