using System;
using System.Reflection;
using HarmonyLib;

namespace RelicGear
{
    internal static class Util
    {
        // At the Forge of Potential (station.m_upgrader) the mod must stay out of the way completely.
        public static bool AtUpgraderStation(Player player)
        {
            CraftingStation station = player != null ? player.GetCurrentCraftingStation() : null;
            return station != null && station.m_upgrader;
        }

        // Calls a non-public game method whose signature may differ between game versions:
        // every parameter gets its declared default value (or false / 0 / null).
        public static void InvokeWithDefaults(MethodInfo method, object target)
        {
            if (method == null) return;
            ParameterInfo[] parameters = method.GetParameters();
            object[] args = new object[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo p = parameters[i];
                if (p.HasDefaultValue && p.DefaultValue != DBNull.Value) args[i] = p.DefaultValue;
                else if (p.ParameterType.IsValueType) args[i] = Activator.CreateInstance(p.ParameterType);
                else args[i] = null;
            }
            method.Invoke(target, args);
        }
    }

    // ------------------------------------------------------------------ item database hooks

    // Setup must never throw into the game's own startup code (Upgrades.Setup catches per ladder family).
    internal static class SafeSetup
    {
        public static void Run(ObjectDB db)
        {
            try { Upgrades.Setup(db); }
            catch (Exception e) { Jotunn.Logger.LogError("Upgrades.Setup failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(ObjectDB), nameof(ObjectDB.Awake))]
    internal static class Patch_ObjectDB_Awake
    {
        private static void Postfix(ObjectDB __instance) { SafeSetup.Run(__instance); }
    }

    [HarmonyPatch(typeof(ObjectDB), nameof(ObjectDB.CopyOtherDB))]
    internal static class Patch_ObjectDB_CopyOtherDB
    {
        private static void Postfix(ObjectDB __instance) { SafeSetup.Run(__instance); }
    }

    // ------------------------------------------------------------------ requirements (UI + checks)

    // Fixed amount for the requirements the mod creates; vanilla would multiply by quality.
    [HarmonyPatch(typeof(Piece.Requirement), nameof(Piece.Requirement.GetAmount))]
    internal static class Patch_GetAmount
    {
        private static bool Prefix(Piece.Requirement __instance, ref int __result)
        {
            if (!Upgrades.IsFixedAmount(__instance)) return true;
            __result = __instance.m_amount;
            return false;
        }
    }

    // Same station level as the last vanilla level of the item (+4, shields +3), however far it is upgraded.
    [HarmonyPatch(typeof(Recipe), nameof(Recipe.GetRequiredStationLevel))]
    internal static class Patch_GetRequiredStationLevel
    {
        private static bool Prefix(Recipe __instance, int quality, ref int __result)
        {
            if (__instance.m_item == null) return true;
            string prefab = __instance.m_item.name;
            if (!Upgrades.IsLadderItem(prefab)) return true;

            int vanillaMax = Upgrades.VanillaMax(prefab);
            if (quality <= vanillaMax) return true;
            if (Util.AtUpgraderStation(Player.m_localPlayer)) return true;

            __result = Math.Max(1, __instance.m_minStationLevel + vanillaMax - 1);
            return false;
        }
    }

    // Swaps the recipe's resources for the step cost while the game builds the requirement list.
    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.SetupRequirementList), new[] { typeof(int), typeof(Player), typeof(bool), typeof(int) })]
    internal static class Patch_SetupRequirementList
    {
        private static readonly FieldInfo SelectedRecipeField = AccessTools.Field(typeof(InventoryGui), "m_selectedRecipe");
        private static readonly Type RecipeDataPairType = SelectedRecipeField.FieldType;
        private static readonly FieldInfo RecipeFieldInfo = AccessTools.Field(RecipeDataPairType, "Recipe");
        private static readonly PropertyInfo RecipePropertyInfo = AccessTools.Property(RecipeDataPairType, "Recipe");

        private static Recipe GetSelectedRecipe(InventoryGui instance)
        {
            object pair = SelectedRecipeField.GetValue(instance);
            if (RecipeFieldInfo != null) return RecipeFieldInfo.GetValue(pair) as Recipe;
            if (RecipePropertyInfo != null) return RecipePropertyInfo.GetValue(pair) as Recipe;
            return null;
        }

        private static void Prefix(InventoryGui __instance, int quality, Player player, out Piece.Requirement[] __state)
        {
            __state = null;
            if (Util.AtUpgraderStation(player)) return;

            Recipe recipe = GetSelectedRecipe(__instance);
            Piece.Requirement[] requirements;
            int levels;
            if (Upgrades.TryGetRequirements(recipe, quality, out requirements, out levels))
            {
                __state = recipe.m_resources;
                recipe.m_resources = requirements;
            }
        }

        private static void Finalizer(InventoryGui __instance, Piece.Requirement[] __state)
        {
            if (__state == null) return;
            Recipe recipe = GetSelectedRecipe(__instance);
            if (recipe != null) recipe.m_resources = __state;
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.HaveRequirements), new[] { typeof(Recipe), typeof(bool), typeof(int), typeof(int) })]
    internal static class Patch_HaveRequirements
    {
        private static void Prefix(Player __instance, Recipe recipe, int qualityLevel, out Piece.Requirement[] __state)
        {
            __state = null;
            if (Util.AtUpgraderStation(__instance)) return;

            Piece.Requirement[] requirements;
            int levels;
            if (Upgrades.TryGetRequirements(recipe, qualityLevel, out requirements, out levels))
            {
                __state = recipe.m_resources;
                recipe.m_resources = requirements;
            }
        }

        private static void Finalizer(Recipe recipe, Piece.Requirement[] __state)
        {
            if (__state != null && recipe != null) recipe.m_resources = __state;
        }
    }

    // ------------------------------------------------------------------ display of the real target level

    // Vanilla UpdateRecipe shows "quality + 1" in the upgrade caption and in the stat preview. A mod step
    // adds k levels, so after vanilla has filled the panel we overwrite those two texts with quality + k.
    [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe", new[] { typeof(Player), typeof(float) })]
    internal static class Patch_UpdateRecipe
    {
        private static readonly System.Collections.Generic.Dictionary<string, string> TooltipCache =
            new System.Collections.Generic.Dictionary<string, string>();

        private static void Postfix(InventoryGui __instance, Player player)
        {
            Recipe recipe = __instance.m_selectedRecipe.Recipe;
            ItemDrop.ItemData item = __instance.m_selectedRecipe.ItemData;
            if (recipe == null || item == null || recipe.m_item == null || Util.AtUpgraderStation(player)) return;

            int levels;
            if (!Upgrades.TryGetStepLevels(recipe.m_item.name, item.m_quality, out levels)) return;

            int target = item.m_quality + levels;

            string key = recipe.m_item.name + "|" + target + "|" + Game.m_worldLevel;
            string tooltip;
            if (!TooltipCache.TryGetValue(key, out tooltip))
            {
                tooltip = Localization.instance.Localize(
                    ItemDrop.ItemData.GetTooltip(recipe.m_item.m_itemData, target, true, Game.m_worldLevel, recipe.m_amount));
                TooltipCache[key] = tooltip;
            }
            __instance.m_recipeDecription.text = tooltip;

            string name = Localization.instance.Localize(item.m_shared.m_name);
            __instance.m_itemCraftType.text = Localization.instance.Localize("$inventory_upgrade", name, target.ToString());
        }
    }

    // ------------------------------------------------------------------ the actual upgrade

    internal sealed class CraftState
    {
        public Recipe Recipe;
        public Piece.Requirement[] OriginalResources;
        public Vector2i Position;
        public string SharedName;
        public int OldQuality;
        public int K;
    }

    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.DoCrafting), new[] { typeof(Player) })]
    internal static class Patch_DoCrafting
    {
        private static void Prefix(InventoryGui __instance, Player player, out CraftState __state)
        {
            __state = null;
            ItemDrop.ItemData item = __instance.m_craftUpgradeItem;
            Recipe recipe = __instance.m_craftRecipe;
            if (item == null || recipe == null || Util.AtUpgraderStation(player)) return;

            Piece.Requirement[] requirements;
            int levels;
            if (!Upgrades.TryGetRequirements(recipe, item.m_quality + 1, out requirements, out levels)) return;

            __state = new CraftState
            {
                Recipe = recipe,
                OriginalResources = recipe.m_resources,
                Position = item.m_gridPos,
                SharedName = item.m_shared.m_name,
                OldQuality = item.m_quality,
                K = levels
            };
            recipe.m_resources = requirements; // the game now consumes the step cost
        }

        // Vanilla has just replaced the item with a copy one quality level higher; lift it by k levels.
        private static void Postfix(InventoryGui __instance, Player player, CraftState __state)
        {
            if (__state == null || player == null) return;

            Inventory inventory = player.GetInventory();
            ItemDrop.ItemData upgraded = inventory.GetItemAt(__state.Position.x, __state.Position.y);
            if (upgraded == null || upgraded.m_shared.m_name != __state.SharedName) return;
            if (upgraded.m_quality != __state.OldQuality + 1) return; // upgrade did not happen

            upgraded.m_quality = __state.OldQuality + __state.K;
            upgraded.m_durability = upgraded.GetMaxDurability();

            // let the inventory UI refresh (the method is not public)
            MethodInfo changed = AccessTools.Method(typeof(Inventory), "Changed");
            try { Util.InvokeWithDefaults(changed, inventory); }
            catch (Exception e) { Jotunn.Logger.LogWarning("Inventory.Changed failed: " + e.Message); }

            // Vanilla rebuilt the crafting panel inside DoCrafting, BEFORE we lifted the quality, so the
            // recipe list still shows the old value (quality + 1). Rebuild it once more now.
            try { Util.InvokeWithDefaults(AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel"), __instance); }
            catch (Exception e) { Jotunn.Logger.LogWarning("UpdateCraftingPanel failed: " + e.Message); }
        }

        private static void Finalizer(CraftState __state)
        {
            if (__state != null) __state.Recipe.m_resources = __state.OriginalResources;
        }
    }
}
