using HarmonyLib;
using Kingmaker.Blueprints.Root;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Parts;

namespace Nozwock.Tweaks.Patches;

[HarmonyPatchCategory(nameof(Settings.NoFatigue))]
static class PatchNoFatigue
{
    static void RemoveBuff(UnitPartWeariness part)
    {
        var mechanics = BlueprintRoot.Instance?.SystemMechanics;
        if (mechanics is null || part.Owner?.Buffs is null)
            return;

        if (mechanics.FatigueBuff is { } fatigueBuff)
        {
            while (part.Owner.Buffs.HasFact(fatigueBuff))
            {
                part.Owner.RemoveFact(fatigueBuff);
            }
        }

        if (mechanics.ExhaustedBuff is { } exhaustedBuff)
        {
            while (part.Owner.Buffs.HasFact(exhaustedBuff))
            {
                part.Owner.RemoveFact(exhaustedBuff);
            }
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UnitPartWeariness), nameof(UnitPartWeariness.Tick))]
    static bool UnitPartWeariness_Tick_Prefix(UnitPartWeariness __instance)
    {
        __instance.Reset();
        RemoveBuff(__instance);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UnitPartWeariness), nameof(UnitPartWeariness.ApplyBuff))]
    static bool UnitPartWeariness_ApplyBuff_Prefix() => false;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(RuleCanApplyBuff), nameof(RuleCanApplyBuff.OnTrigger))]
    static void RuleCanApplyBuff_OnTrigger_Prefix(RuleCanApplyBuff __instance)
    {
        if (!__instance.CanApply)
            return;

        var mechanics = BlueprintRoot.Instance?.SystemMechanics;
        if (mechanics is null)
            return;

        if (
            __instance.Blueprint == mechanics.FatigueBuff
            || __instance.Blueprint == mechanics.ExhaustedBuff
        )
        {
            if (__instance.Initiator is { } it && it.IsPlayerFaction)
            {
                __instance.CanApply = false;
            }
        }
    }
}
