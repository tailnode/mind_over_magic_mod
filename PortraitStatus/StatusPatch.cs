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
    [HarmonyLib.HarmonyPatch(typeof(View.HUDPanel_MageSelection), "Update")]
    internal static class StatusSnapshotPatch
    {
        private static void Postfix() { Plugin.CaptureStatus(); }
    }

    [HarmonyLib.HarmonyPatch(typeof(View.HUDPanel_SelectedEntity), "Update")]
    internal static class OpenNativeStatusPatch
    {
        private static void Postfix(View.HUDPanel_SelectedEntity __instance) { Plugin.OpenPendingNativeStatus(__instance); }
    }
}
