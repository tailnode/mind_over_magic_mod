using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using InputManager = CommonSpark.InputManager;
using HarmonyLib;
using KleiWidgets;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    internal static class CraftInventoryCount
    {
        internal static bool TryGet(Model.DefId<Model.Archetype> output, out int count)
        {
            count = 0;
            if (output.IsInvalid() || View.ViewState.Instance == null || View.ViewState.Instance.InventoryCountsByResourceCategoryThenEntityKey == null) return false;
            var inventory = View.ViewState.Instance.InventoryCountsByResourceCategoryThenEntityKey;
            foreach (var category in inventory.Values)
            {
                if (category == null) continue;
                foreach (var item in category)
                    if (item.Item1.Equals(output)) count = Math.Max(count, item.Item2);
            }
            return true;
        }
        internal static void Append(KleiWidgets.LabelWidget label, Model.DefId<Model.Archetype> output)
        {
            int count;
            if (label == null || !TryGet(output, out count)) return;
            label.SetText(label.GetText() + " (" + count + "个)");
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(View.SelectedEntity_Crafting_Entry), "Update")]
    internal static class CraftQueueCountPatch
    {
        private static readonly System.Reflection.FieldInfo NameField = HarmonyLib.AccessTools.Field(typeof(View.SelectedEntity_Crafting_Entry), "_recipeName");
        private static void Postfix(View.SelectedEntity_Crafting_Entry __instance, Model.CraftErrand craftErrand)
        {
            if (craftErrand == null || craftErrand is Model.TradeErrand) return;
            CraftInventoryCount.Append((KleiWidgets.LabelWidget)NameField.GetValue(__instance), craftErrand.Output);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(View.SelectedEntity_Crafting_SelectRecipe_Entry), "Update")]
    internal static class CraftRecipeCountPatch
    {
        private static readonly System.Reflection.FieldInfo NameField = HarmonyLib.AccessTools.Field(typeof(View.SelectedEntity_Crafting_SelectRecipe_Entry), "_name");
        private static void Postfix(View.SelectedEntity_Crafting_SelectRecipe_Entry __instance, Model.RecipeDefinition recipe)
        {
            if (recipe != null) CraftInventoryCount.Append((KleiWidgets.LabelWidget)NameField.GetValue(__instance), recipe.Output);
        }
    }

}
