using System;
using HarmonyLib;
using KleiWidgets;
using Model;
using View;

namespace PortraitStatus
{
    internal static class CraftInventoryCount
    {
        private static bool TryGet(DefId<Archetype> output, out int count)
        {
            count = 0;
            var inventory = ViewState.Instance?.InventoryCountsByResourceCategoryThenEntityKey;
            if (output.IsInvalid() || inventory == null) return false;
            foreach (var category in inventory.Values)
            {
                if (category == null) continue;
                foreach (var item in category)
                    if (item.Item1.Equals(output)) count = Math.Max(count, item.Item2);
            }
            return true;
        }
        internal static void Append(LabelWidget label, DefId<Archetype> output)
        {
            if (label == null || !TryGet(output, out int count)) return;
            label.SetText(label.GetText() + string.Format(UiText.StockCount, count));
        }
    }

    [HarmonyPatch(typeof(SelectedEntity_Crafting_Entry), nameof(SelectedEntity_Crafting_Entry.Update))]
    internal static class CraftQueueCountPatch
    {
        private static void Postfix(LabelWidget ____recipeName, CraftErrand craftErrand)
        {
            if (craftErrand == null || craftErrand is TradeErrand) return;
            CraftInventoryCount.Append(____recipeName, craftErrand.Output);
        }
    }

    [HarmonyPatch(typeof(SelectedEntity_Crafting_SelectRecipe_Entry), nameof(SelectedEntity_Crafting_SelectRecipe_Entry.Update))]
    internal static class CraftRecipeCountPatch
    {
        private static void Postfix(LabelWidget ____name, RecipeDefinition recipe)
        {
            if (recipe != null) CraftInventoryCount.Append(____name, recipe.Output);
        }
    }

}
