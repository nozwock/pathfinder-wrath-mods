using System.Linq;
using System.Reflection;
using HarmonyLib;
using Kingmaker.Items;
using Kingmaker.UI.Common;
using Kingmaker.UI.MVVM;
using Kingmaker.UI.MVVM._VM.Loot;
using Kingmaker.UI.MVVM._VM.Slots;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;

namespace Nozwock.Tweaks.Patches;

[HarmonyPatchCategory(nameof(Settings.IdentifyLootItems))]
[HarmonyPatch]
static class PatchIdentifyLootItems
{
    static ItemsCollection? s_InitializingCollection;

    static (ItemEntity? Item, ItemEntityWeapon? Second) BeginIdentified(ItemEntity? item)
    {
        if (!IsInLootWindow(item) || item!.IsIdentified)
            return default;

        item.IsIdentified = true;

        var second = (item as ItemEntityWeapon)?.Second;
        if (second != null && !second.IsIdentified)
        {
            second.IsIdentified = true;
            return (item, second);
        }

        return (item, null);
    }

    // Restore IsIdentified after each UI/tooltip call so gameplay logic that relies on it (RuleIdentifyItem, Trickster
    // Arcana IIdentifyHandler tricks, etc.) is unaffected.
    // Field is flipped instead of patching get_IsIdentified to avoid JIT inlining issues.
    static void EndIdentified((ItemEntity? Item, ItemEntityWeapon? Second) state)
    {
        state.Item?.IsIdentified = false;
        state.Second?.IsIdentified = false;
    }

    static bool IsInLootWindow(ItemEntity? item)
    {
        var collection = item?.Collection;
        if (collection == null)
            return false;

        if (s_InitializingCollection != null && collection == s_InitializingCollection)
            return true;

        var lootVM = RootUIContext.Instance?.InGameVM?.StaticPartVM?.LootContextVM?.LootVM?.Value;
        if (lootVM == null)
            return false;

        foreach (var lootObject in lootVM.ContextLoot)
        {
            if (lootObject?.ItemsCollection == collection)
                return true;
        }

        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(
        typeof(LootObjectVM),
        MethodType.Constructor,
        typeof(string),
        typeof(string),
        typeof(ItemsCollection),
        typeof(LootContextVM.LootWindowMode),
        typeof(int)
    )]
    static void LootObjectVM_Ctor_Prefix(ItemsCollection itemsCollection)
    {
        s_InitializingCollection = itemsCollection;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(
        typeof(LootObjectVM),
        MethodType.Constructor,
        typeof(string),
        typeof(string),
        typeof(ItemsCollection),
        typeof(LootContextVM.LootWindowMode),
        typeof(int)
    )]
    static void LootObjectVM_Ctor_Finalizer()
    {
        s_InitializingCollection = null;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(ItemSlotVM), nameof(ItemSlotVM.ItemChangedHandler))]
    static void ItemSlotVM_ItemChangedHandler_Prefix(
        ItemEntity item,
        out (ItemEntity? Item, ItemEntityWeapon? Second) __state
    )
    {
        __state = BeginIdentified(item);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(ItemSlotVM), nameof(ItemSlotVM.ItemChangedHandler))]
    static void ItemSlotVM_ItemChangedHandler_Finalizer(
        (ItemEntity? Item, ItemEntityWeapon? Second) __state
    )
    {
        EndIdentified(__state);
    }

    [HarmonyPrefix]
    [HarmonyPatch(
        typeof(UIUtilityItem),
        nameof(UIUtilityItem.GetItemTooltipData),
        typeof(ItemEntity),
        typeof(bool)
    )]
    static void UIUtilityItem_GetItemTooltipData_Prefix(
        ItemEntity item,
        out (ItemEntity? Item, ItemEntityWeapon? Second) __state
    )
    {
        __state = BeginIdentified(item);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(
        typeof(UIUtilityItem),
        nameof(UIUtilityItem.GetItemTooltipData),
        typeof(ItemEntity),
        typeof(bool)
    )]
    static void UIUtilityItem_GetItemTooltipData_Finalizer(
        (ItemEntity? Item, ItemEntityWeapon? Second) __state
    )
    {
        EndIdentified(__state);
    }

    // Note: Do not patch UIUtilityTexts.GetItemCost directly - UIUtilityTexts has static field initializers referencing
    // BlueprintRoot.Instance, which throws during mod load due to uninitialized blueprints.
    // Instead we patch methods that call GetItemCost. DescriptionTemplatesItem.ItemFooter is ignored due to being
    // legacy.
    [HarmonyPatch]
    static class TooltipTemplateItem_GetFooter_Patch
    {
        static FieldInfo? s_ThisField;

        [HarmonyTargetMethod]
        static MethodBase TargetMethod()
        {
            var method = AccessTools.Method(
                typeof(TooltipTemplateItem),
                nameof(TooltipTemplateItem.GetFooter)
            );
            var moveNext = AccessTools.EnumeratorMoveNext(method);
            s_ThisField = AccessTools
                .GetDeclaredFields(moveNext.DeclaringType)
                .FirstOrDefault(f => f.FieldType == typeof(TooltipTemplateItem));
            return moveNext;
        }

        [HarmonyPrefix]
        static void Prefix(
            object __instance,
            out (ItemEntity? Item, ItemEntityWeapon? Second) __state
        )
        {
            var tooltip = s_ThisField?.GetValue(__instance) as TooltipTemplateItem;
            __state = BeginIdentified(tooltip?.m_Item);
        }

        [HarmonyFinalizer]
        static void Finalizer((ItemEntity? Item, ItemEntityWeapon? Second) __state)
        {
            EndIdentified(__state);
        }
    }
}
