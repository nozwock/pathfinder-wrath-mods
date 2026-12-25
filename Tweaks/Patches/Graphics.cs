using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Visual.CharacterSystem;
using Owlcat.Runtime.Core.Physics.PositionBasedDynamics.Scene;
using UnityEngine;

namespace Nozwock.Tweaks.Patches;

// PDB - Position-Based Dynamics
// PDBMeshBody seemingly handles cape/cloth meshes while PDBSkinnedBody is left untouched which handles
// wings/tails/horns so that Arueshalae renders correctly and not have visible wings when she isn't supposed to.
[HarmonyPatchCategory(nameof(Settings.DisableClothPhysics))]
[HarmonyPatch]
static class PatchDisableClothPhysics
{
    internal static void OnUpdate()
    {
        try
        {
            var disable = Main.Settings.DisableClothPhysics;
            var meshBodies = UnityEngine.Object.FindObjectsOfType<PBDMeshBody>();
            foreach (var body in meshBodies)
            {
                body?.enabled = !disable;
            }
        }
        catch (Exception ex)
        {
            Main.ModEntry.Logger.Error($"Error updating cloth physics state: {ex}");
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PBDBodyBase), nameof(PBDBodyBase.OnEnable))]
    static bool PBDBodyBase_OnEnable_Prefix(PBDBodyBase __instance)
    {
        if (__instance is PBDMeshBody)
        {
            return false;
        }
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PBDMeshBody), nameof(PBDMeshBody.InitializeInternal))]
    static bool PBDMeshBody_InitializeInternal_Prefix() => false;

    // Ignore cloak collisions.
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Character), nameof(Character.SetupCloakColliders))]
    static bool Character_SetupCloakColliders_Prefix(
        GameObject cloakObject,
        List<PBDColliderBase>? additionalColliders
    )
    {
        if (cloakObject != null)
        {
            var meshBodies = cloakObject.GetComponentsInChildren<PBDMeshBody>(true);
            for (int i = 0; i < meshBodies.Length; i++)
            {
                meshBodies[i].enabled = false;
            }
        }
        return false;
    }
}

[HarmonyPatchCategory(nameof(Settings.HideAllCapes))]
[HarmonyPatch]
static class PatchHideAllCapes
{
    internal static void OnUpdate()
    {
        try
        {
            var characters = UnityEngine.Object.FindObjectsOfType<Character>();
            foreach (var character in characters)
            {
                character?.IsDirty = true;
            }
        }
        catch (Exception ex)
        {
            Main.ModEntry.Logger.Error($"Error updating cape visibility: {ex}");
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(Character), nameof(Character.HideCloakMode), MethodType.Getter)]
    static bool Character_HideCloakMode_get_Prefix(ref bool __result)
    {
        __result = true;
        return false;
    }
}
