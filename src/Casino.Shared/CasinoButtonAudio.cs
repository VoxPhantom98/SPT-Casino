global using static Casino.Shared.CasinoButtonAudio;
using EFT.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Casino.Shared;

internal static class CasinoButtonAudio
{
    internal static Button AddCasinoButton(this GameObject target)
    {
        var button = target.AddComponent<Button>();
        Attach(target);
        return button;
    }

    internal static void Attach(GameObject target, bool taskBar = false)
    {
        // Scope feedback to controls created by this plugin only.
        try
        {
            var feedback = target.GetComponent<ButtonSoundFeedback>() ?? target.AddComponent<ButtonSoundFeedback>();
            feedback._hoverSound = EUISoundType.ButtonOver;
            feedback._clickSound = taskBar ? EUISoundType.ButtonBottomBarClick : EUISoundType.ButtonClick;
            feedback._onPointerEnterSound = true;
            feedback._onPointerClickSound = true;
            feedback.enabled = true;
        }
        catch (System.Exception ex)
        {
            if (_reported) return;
            _reported = true;
            Host.Warn("[Casino] Native button sound setup failed: " + ex.Message);
        }
    }

    private static bool _reported;
}
