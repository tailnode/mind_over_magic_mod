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
    [HarmonyPatch]
    internal static class KeyboardInputPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(InputManager), "GetKey");
            yield return AccessTools.Method(typeof(InputManager), "GetKeyDown");
            yield return AccessTools.Method(typeof(InputManager), "GetKeyUp");
        }
        private static bool Prefix(KeyCode __0, ref bool __result)
        {
            if (!Plugin.BlockGameKeyboard && !Plugin.BlockRulerEscape(__0)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class MouseInputPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(InputManager), "GetMouseButton");
            yield return AccessTools.Method(typeof(InputManager), "GetMouseButtonDown");
            yield return AccessTools.Method(typeof(InputManager), "GetMouseButtonUp");
        }
        private static bool Prefix(int __0, ref bool __result)
        {
            if (!Plugin.BlockGameMouse && !Plugin.BlockRulerButton(__0) && !DemolitionTools.SuppressNativeClick(__0)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(InputManager), "get_mouseScrollDelta")]
    internal static class MouseScrollPatch
    {
        private static bool Prefix(ref Vector2 __result)
        {
            if (!Plugin.BlockGameMouse) return true;
            __result = Vector2.zero;
            return false;
        }
    }

    // Clear widget hover and press tracking while the panel owns the pointer.
    [HarmonyPatch(typeof(UIManagerMouseHandler), "Update")]
    internal static class WidgetMousePanelPatch
    {
        private static bool Prefix(UIManagerMouseHandler __instance)
        {
            if (!Plugin.BlockGameMouse) return true;
            __instance.HandleLostFocus();
            return false;
        }
    }

    [HarmonyPatch(typeof(UIManager), "Update")]
    internal static class WidgetHoverClickPanelPatch
    {
        private static void Prefix(ref IHoverListener ____trackingMouseDown)
        {
            if (Plugin.BlockGameMouse) ____trackingMouseDown = null;
        }
    }

    [HarmonyPatch(typeof(UIManager), "IsPointerOverUI")]
    internal static class PointerOverPanelPatch
    {
        private static void Postfix(ref bool __result) { if (Plugin.BlockGameMouse) __result = true; }
    }

}
