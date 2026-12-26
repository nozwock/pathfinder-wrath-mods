using HarmonyLib;
using Kingmaker;
using Kingmaker.Controllers.Clicks;
using Kingmaker.Controllers.Clicks.Handlers;
using Kingmaker.GameModes;
using Kingmaker.UI.Common;
using Kingmaker.View;
using UnityEngine;

namespace Nozwock.Tweaks.Patches;

[HarmonyPatchCategory(nameof(Settings.WorldMapDrag))]
[HarmonyPatch]
static class PatchWorldMapDrag
{
    const float DragThresholdPx = 4f;

    static bool s_IsPendingDrag;
    static bool s_IsDragging;
    static bool s_SuppressNextClick;
    static Vector3 s_DragStartScreenPos;
    static Vector3 s_PrevScreenPos;

    static bool CanDrag()
    {
        var game = Game.Instance;
        if (game == null || game.IsControllerGamepad || !UIUtility.IsGlobalMap())
            return false;

        return game.CurrentMode == GameModeType.GlobalMap
            || game.CurrentMode == GameModeType.Kingdom;
    }

    internal static void Reset()
    {
        if (s_IsDragging)
        {
            Game.Instance?.CursorController?.SetMoveCameraCursor(state: false);
        }

        s_IsPendingDrag = false;
        s_IsDragging = false;
        s_SuppressNextClick = false;
    }

    static bool TryGetGroundPoint(
        Camera camera,
        Vector3 screenPos,
        float planeY,
        out Vector3 worldPoint
    )
    {
        var plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
        var ray = camera.ScreenPointToRay(screenPos);
        if (plane.Raycast(ray, out var enter))
        {
            worldPoint = ray.GetPoint(enter);
            return true;
        }

        worldPoint = Vector3.zero;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(CameraRig), nameof(CameraRig.GetCameraScrollShiftByMouse))]
    static bool CameraRig_GetCameraScrollShiftByMouse_Prefix(ref Vector2 __result)
    {
        if (s_IsDragging)
        {
            __result = Vector2.zero;
            return false;
        }

        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CameraRig), nameof(CameraRig.TickScroll))]
    static void CameraRig_TickScroll_Postfix(CameraRig __instance)
    {
        if (
            !CanDrag()
            || __instance.m_ScrollRoutine != null
            || __instance.m_BaseMousePoint.HasValue
        )
        {
            Reset();
            return;
        }

        var camera = __instance.Camera;
        if (camera == null)
        {
            Reset();
            return;
        }

        if (Input.GetMouseButtonDown(0)) // Left mouse button
        {
            Reset();
            if (!PointerController.InGui)
            {
                s_IsPendingDrag = true;
                s_DragStartScreenPos = Input.mousePosition;
                s_PrevScreenPos = Input.mousePosition;
            }
            return;
        }

        if (!Input.GetMouseButton(0))
        {
            if (s_IsPendingDrag || s_IsDragging || s_SuppressNextClick)
            {
                Reset();
            }
            return;
        }

        if (!s_IsPendingDrag && !s_IsDragging)
            return;

        var currScreenPos = Input.mousePosition;
        if (!s_IsDragging)
        {
            if (Vector2.Distance(s_DragStartScreenPos, currScreenPos) <= DragThresholdPx)
                return;

            s_IsDragging = true;
            s_SuppressNextClick = true;
            s_PrevScreenPos = s_DragStartScreenPos;
            Game.Instance.CursorController?.SetMoveCameraCursor(state: true);
        }

        var planeY = __instance.m_TargetPosition.y;
        if (
            TryGetGroundPoint(camera, s_PrevScreenPos, planeY, out var prevWorld)
            && TryGetGroundPoint(camera, currScreenPos, planeY, out var currWorld)
        )
        {
            var delta = prevWorld - currWorld;
            delta.y = 0f;
            if (delta.sqrMagnitude > 0f)
            {
                Game.Instance.CameraController?.Follower?.Release();
                var target = __instance.m_TargetPosition + delta;
                if (!__instance.NoClamp && !__instance.m_SkipClampOneFrame)
                {
                    target = __instance.ClampByLevelBounds(target);
                }
                target = __instance.PlaceOnGround(target);
                __instance.m_TargetPosition = target;
            }
        }

        s_PrevScreenPos = currScreenPos;
    }

    [HarmonyPrefix]
    [HarmonyPatch(
        typeof(ClickOnDetectClicksObjectHandler),
        nameof(ClickOnDetectClicksObjectHandler.OnClick)
    )]
    static bool ClickOnDetectClicksObjectHandler_OnClick_Prefix(
        int button,
        bool simulate,
        ref bool __result
    )
    {
        if (button != 0 || simulate || !CanDrag())
            return true;

        var exceededThreshold =
            s_IsPendingDrag
            && Vector2.Distance(s_DragStartScreenPos, Input.mousePosition) > DragThresholdPx;
        if (s_IsDragging || s_SuppressNextClick || exceededThreshold)
        {
            __result = false;
            return false;
        }

        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CameraRig), nameof(CameraRig.OnGameModeStop))]
    static void CameraRig_OnGameModeStop_Postfix()
    {
        Reset();
    }
}
