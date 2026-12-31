using System;
using EFT.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Hits = Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>;

namespace Casino.Client;

// Observe Casino controls only. Never replace Unity listeners or consume input.
internal static class CasinoFeedback
{
    private static GUISounds sounds;
    private static Image highlight;
    private static CanvasGroup group;
    private static GameObject owner;
    private static bool over;
    private static int lastClick = -1, hovered;
    private static bool warned, panelFailed;
    private static EventSystem system;
    private static PointerEventData pointer;
    private static Hits hits;
    private static Vector3 lastPosition;
    private static float nextCheck;

    private static void Play(EUISoundType cue)
    {
        try
        {
            if (sounds == null) sounds = UnityEngine.Object.FindObjectOfType<GUISounds>();
            if (sounds != null) sounds.PlayUISound(cue);
            else Warn("GUI audio unavailable");
        }
        catch (Exception e) { Warn(e.Message); }
    }

    private static void Warn(string text)
    {
        if (warned) return;
        warned = true;
        CasinoPlugin.Log.LogWarning("[Casino] UI feedback: " + text);
    }

    internal static void TabClick()
    {
        if (lastClick == Time.frameCount) return;
        lastClick = Time.frameCount;
        Play(EUISoundType.ButtonBottomBarClick);
    }

    internal static void Refresh(GameObject tab)
    {
        try
        {
            bool panel = CasinoLobby.Anything;
            if (tab != null && tab.activeInHierarchy)
            {
                if (tab != owner || highlight == null)
                {
                    owner = tab;
                    highlight = tab.transform.Find("CasinoHitArea")?.GetComponent<Image>();
                    group = tab.GetComponent<CanvasGroup>();
                    over = false;
                }
                if (highlight != null && group != null)
                {
                    bool live = !panel && !CasinoTab.InRaid && group.interactable &&
                        Cursor.lockState != CursorLockMode.Locked;
                    bool inside = false;
                    if (live)
                    {
                        var canvas = highlight.canvas;
                        var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay
                            ? null : canvas.worldCamera;
                        inside = RectTransformUtility.RectangleContainsScreenPoint(
                            highlight.rectTransform, Input.mousePosition, cam);
                    }
                    if (inside && !over) Play(EUISoundType.ButtonOver);
                    over = inside;
                    if (group.interactable) group.alpha = inside ? 1f : 0.77f;
                    highlight.color = inside ? new Color(1f, 0.96f, 0.83f,
                        Input.GetMouseButton(0) ? 0.24f : 0.13f) : Color.clear;
                }
            }
            else over = false;
            if (!panel) { hovered = 0; return; }
            if (!panelFailed && lastClick != Time.frameCount) CheckPanel();
        }
        catch (Exception e) { panelFailed = true; Warn(e.ToString()); }
    }

    private static void CheckPanel()
    {
        var es = EventSystem.current;
        if (es == null) return;
        var pos = Input.mousePosition;
        bool down = Input.GetMouseButtonDown(0);
        if (!down && pos == lastPosition && Time.unscaledTime < nextCheck) return;
        lastPosition = pos;
        nextCheck = Time.unscaledTime + 0.12f;
        if (system != es || pointer == null)
        {
            system = es;
            pointer = new PointerEventData(es);
            hits = new Hits();
        }
        pointer.position = pos;
        hits.Clear();
        es.RaycastAll(pointer, hits);
        GameObject target = null;
        if (hits.Count > 0 && hits[0].gameObject != null)
        {
            var hit = hits[0].gameObject;
            var button = hit.GetComponentInParent<Button>();
            if (button != null && button.isActiveAndEnabled && button.IsInteractable())
                target = button.gameObject;
            else if (button == null)
                target = Roulette.Client.ClothView.FindSpot(hit);
        }
        int id = 0;
        if (target != null)
        {
            for (var t = target.transform; t != null; t = t.parent)
            {
                if (t.name is "BlackjackPanel" or "CasinoGiftCanvas" or "CasinoIntroCanvas" or
                    "CasinoLobbyCanvas" or "HorseRacingTableCanvas" or "PokerTableCanvas" or
                    "RouletteTableCanvas" or "SlotMachineCanvas" or "WarPanel" or "CasinoExtraGames")
                { id = target.GetInstanceID(); break; }
            }
        }
        if (id != 0 && down) Play(EUISoundType.ButtonClick);
        else if (id != 0 && id != hovered) Play(EUISoundType.ButtonOver);
        hovered = id;
    }
}

