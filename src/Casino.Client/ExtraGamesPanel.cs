using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Casino.Arcade;
using Casino.Shared;
using SPTushonka.Common.Http;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Casino.Client;

internal static partial class ExtraGamesPanel
{
    private static GameObject _root;
    private static RectTransform _wheel;
    private static TextMeshProUGUI _status, _balance, _point, _walletLabel;
    private static CrapsTableView _crapsTable;
    private static TMP_InputField _wager;
    private static Button _play;
    private static JsonObject _state;
    private static string _game, _wallet = "Roubles";
    private static bool _busy;
    private static bool _artworkReady;
    private static bool _physicalSupported;
    private static bool _wheelRulesMatched;
    private static int _revision;

    private static string _balanceAfter;
    private static PhysicalDiceRoll _physicalRoll;
    private static Coroutine _animation;
    private static int _physicalShownRevision = -1;
    private const float DicePlaybackRate = 1.12f;
    private static readonly string[] Wallets = { "Roubles", "Dollars", "Euros" };
    private static readonly Color Gold = new(0.72f, 0.65f, 0.46f);
    internal static bool CrapsOpen => _root != null && _game == "craps";
    internal static bool WheelOpen => _root != null && _game == "wheel";

    internal static void OpenCraps() => Open("craps");
    internal static void OpenWheel() => Open("wheel");
    internal static void Close()
    {
        if (_busy) return; // Finish the pending request/animation before discarding its UI.
        DiceImpactAudio.Stop(); WheelSpinAudio.Stop();
        _crapsTable?.Dispose(); _crapsTable = null;
        if (_root != null) UnityEngine.Object.Destroy(_root);
        _root = null;
    }
    private static void Open(string game)
    {
        if (_busy) return;
        Close(); _physicalSupported = false; _physicalRoll = null; _physicalShownRevision = -1; _artworkReady = true; _game = game; _state = null; _revision = 0; _wheel = null;
        _walletLabel = null; _showingStats = false; _walletButtons.Clear(); _balances = null; _wheelRulesMatched = false;
        _statsPanel = null; _allIn = _leave = _statsButton = null;
        Build();
        if (_game == "craps") DiceImpactAudio.Preload();
        if (_artworkReady)
        {
            Fetch("state");
            CasinoPlugin.Instance.StartCoroutine(RefreshControlsAfterLayout(_root));
        }
    }
    private static IEnumerator RefreshControlsAfterLayout(GameObject owner)
    {
        // Let native Selectable/Canvas initialization finish before applying the loaded seat.
        yield return null;
        yield return null;
        if (owner == null || _root != owner || _busy || _state == null) yield break;
        Canvas.ForceUpdateCanvases();
        foreach (var button in _walletButtons.Values)
        {
            if (button == null) continue;
            button.interactable = false;
            button.interactable = !_showingStats;
        }
        if (_walletLabel != null)
        {
            var currency = _walletLabel.GetComponentInParent<Button>();
            if (currency != null) { currency.interactable = false; currency.interactable = true; }
        }
        Refresh();
    }
    private static string S(JsonObject obj, string key, string fallback = "") => obj?[key]?.GetValue<string>() ?? fallback;
    private static int I(JsonObject obj, string key) => obj?[key]?.GetValue<int>() ?? 0;
    private static long L(JsonObject obj, string key) => obj?[key]?.GetValue<long>() ?? 0;

    private static JsonObject Fetch(string action, int first = 0, int second = 0)
    {
        try
        {
            var digits = new string((_wager?.text ?? "").Where(char.IsDigit).ToArray());
            long.TryParse(digits, out var stake);
            var body = new JsonObject { ["Action"] = action, ["Game"] = _game, ["Wallet"] = _wallet,
                ["Stake"] = stake, ["Revision"] = _revision, ["Physical"] = _game == "craps", ["Die1"] = first, ["Die2"] = second,
                ["WheelDistributionId"] = FortuneWheel.DistributionId };
            var response = JsonNode.Parse(RequestHandler.PostJson("/casino/extra/play", body.ToJsonString()))?.AsObject();
            if (response == null) throw new Exception("Empty reply");
            _wheelRulesMatched = S(response, "WheelDistributionId") == FortuneWheel.DistributionId;
            _physicalSupported = (response["SupportsPhysicalDice"]?.GetValue<bool>() ?? false)
                && (_game != "craps" || (I(response, "PointReturnNumerator") == 7 && I(response, "PointReturnDenominator") == 2
                    && response["SupportsUncappedCraps"]?.GetValue<bool>() == true));
            _state = response["State"]?.AsObject(); _revision = I(_state, "Revision");
            if (ExtraGameCurrency.HoldsWallet(_game, S(_state, "Game"), S(_state, "Phase"), L(_state, "Stake")))
            {
                _wallet = S(_state, "Wallet", "Roubles");
                _wager.SetTextWithoutNotify(L(_state, "Stake").ToString("N0"));
            }
            if (_walletLabel != null) _walletLabel.text = _wallet;
            var balances = response["Balances"]?.AsObject();
            if (balances != null && balances.Count > 0) _balances = balances;
            _balanceAfter = _game == "craps" ? "you have " + Balance().ToString("N0")
                : "BALANCE  " + Balance().ToString("N0") + " " + _wallet;
            if (action == "state") _balance.text = _balanceAfter;
            if (response["Ok"]?.GetValue<bool>() == false)
            {
                _status.text = S(response, "Error", "Request refused."); Refresh(); return null;
            }
            if (action == "state")
            {
                _status.text = _game == "craps" ? "READY TO ROLL." : "Place a wager to begin.";
                Render();
                if (_game == "craps" && !_physicalSupported) _status.text = "Install the matching 1.5.6 Extra Games server extension for uncapped craps.";
                if (_game == "wheel" && !_wheelRulesMatched) _status.text = "Install the matching 1.6.5 Extra Games server extension for the new wheel odds.";
            }
            return response;
        }
        catch (Exception ex)
        {
            CasinoPlugin.Log.LogError("[ExtraGames] " + ex);
            _status.text = "Connection interrupted. Refresh to check your table before betting again.";
            return null;
        }
    }
    private static void Play()
    {
        if (_busy || !_artworkReady) return;
        if (_game == "wheel" && !_wheelRulesMatched) { _status.text = "Install the matching 1.6.5 Extra Games server extension before spinning."; return; }
        if (_game == "craps" && !_physicalSupported) { _status.text = "Install the matching 1.5.6 Extra Games server extension before rolling."; return; }
        _busy = true; Refresh();
        // Busy is set before the request. The server also checks the table revision.
        var reply = S(_state, "Phase") == "Rolling" ? new JsonObject() : Fetch(S(_state, "Phase") == "Point" && _game == "craps" ? "roll" : "bet");
        if (reply == null) { _busy = false; Refresh(); return; }
        if (_game == "craps")
        {
            try
            {
                if (S(_state, "Phase") != "Rolling") throw new Exception("Install the matching 1.5.6 Extra Games server extension for physical dice.");
                _physicalRoll = new PhysicalDiceRoll(I(_state, "RollSeed"));
                _crapsTable.Begin(I(_state, "Stake"), S(_state, "Wallet"));
            }
            catch (Exception ex)
            {
                CasinoPlugin.Log.LogError("[ExtraGames] Physical dice: " + ex);
                _status.text = ex.Message; _busy = false; Refresh(); return;
            }
        }
        _animation = CasinoPlugin.Instance.StartCoroutine(AnimateSafely());
    }
    private static IEnumerator AnimateSafely()
    {
        var animation = Animate();
        try
        {
            while (true)
            {
                bool next = false;
                Exception failure = null;
                try { next = animation.MoveNext(); }
                catch (Exception ex) { failure = ex; }
                if (failure != null)
                {
                    CasinoPlugin.Log.LogError("[ExtraGames] Roll animation interrupted: " + failure);
                    if (_status != null) _status.text = "Roll interrupted. Reopen the table to check or resume your wager.";
                    yield break;
                }
                if (!next) yield break;
                yield return animation.Current;
            }
        }
        finally { WheelSpinAudio.Stop(); (animation as IDisposable)?.Dispose(); _busy = false; _animation = null; if (_root != null) Refresh(); }
    }
    internal static void CloseForRaid()
    {
        if (_animation != null && CasinoPlugin.Instance != null) CasinoPlugin.Instance.StopCoroutine(_animation);
        _animation = null; _busy = false;
        Close(); _physicalRoll = null;
    }
    internal static void RecoverDetachedCanvas()
    {
        if (_root == null && _busy) CloseForRaid();
    }
    private static IEnumerator Animate()
    {
        _status.text = _game == "wheel" ? "SPINNING..." : "ROLLING...";
        float duration = _game == "wheel" ? FortuneWheelPresentation.SpinSeconds : _physicalRoll.Duration / DicePlaybackRate;
        if (_game == "wheel") BeginWheelSpin();
        if (_game == "craps") DiceImpactAudio.Play(_physicalRoll, DicePlaybackRate);
        float startAngle = _wheel == null ? 0 : _wheel.localEulerAngles.z;
        int sector = I(_state, "Sector");
        float desired = FortuneWheelPresentation.LandingAngle(sector);
        float travel = 360f * 5 + Mathf.Repeat(desired - startAngle, 360f);
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            if (_root == null) yield break;
            float p = Mathf.Clamp01(t / duration); float ease = FortuneWheelPresentation.SpinProgress(p);
            if (_game == "wheel" && _wheel != null)
            {
                float angle = startAngle + travel * ease;
                _wheel.localEulerAngles = new Vector3(0, 0, angle); _wheelView.Frame(angle);
            }
            if (_game == "craps") _crapsTable.PhysicalFrame(_physicalRoll, t * DicePlaybackRate);
            yield return null;
        }
        if (_root == null) yield break;
        if (_wheel != null) _wheel.localEulerAngles = new Vector3(0, 0, desired);
        if (_game == "craps")
        {
            _crapsTable.PhysicalFrame(_physicalRoll, _physicalRoll.Duration);
            _crapsTable.PhysicalResult(_physicalRoll.First, _physicalRoll.Second);
            var finished = Fetch("finish", _physicalRoll.First, _physicalRoll.Second);
            if (finished == null) { _busy = false; Refresh(); yield break; }
            _physicalShownRevision = _revision;
        }
        ProfileSync.Request("CasinoSync");
        _balance.text = _balanceAfter;
        _busy = false; Render();
    }
    private static void Render()
    {
        if (_state == null) return;
        if (_game == "wheel") ShowWheelResult();
        if (_game == "wheel" && S(_state, "Game") == "wheel" && S(_state, "Phase") == "Settled"
            && S(_state, "WheelDistributionId") != FortuneWheel.DistributionId)
        {
            _status.text = "New wheel ready. Choose a wager."; Refresh(); return;
        }
        bool point = S(_state, "Phase") == "Point";
        if (_game == "craps")
        {
            if (_physicalShownRevision != _revision) _crapsTable.Rest(I(_state, "Die1"), I(_state, "Die2"), I(_state, "Die1") != 0);
            _crapsTable.SetPoint(I(_state, "Point"), I(_state, "Stake"), S(_state, "Wallet"), point);
            _point.text = point ? "POINT  " + I(_state, "Point") + "  |  BET HELD  " + I(_state, "Stake").ToString("N0") : "COME-OUT ROLL";
        }
        if (S(_state, "Game") != _game && point)
            _status.text = "A craps point is still active. Finish it at the craps table first.";
        else if (S(_state, "Phase") == "Rolling")
            _status.text = "Your wager is held. Resume your unfinished dice roll.";
        else if (S(_state, "Phase") == "Pending")
            _status.text = "Interrupted transaction: ask the server administrator to review it.";
        else if (point)
            _status.text = "Roll " + I(_state, "Point") + " to win. Only 7 loses. Bet and currency stay held until this point ends.";
        else if (S(_state, "Game") == _game && S(_state, "Phase") == "Settled")
            _status.text = S(_state, "Outcome") + "  |  RETURNED " + L(_state, "Paid").ToString("N0") + " " + S(_state, "Wallet");
        Refresh();
    }
    private static void Refresh()
    {
        if (_play == null) return;
        bool point = S(_state, "Phase") == "Point";
        bool rolling = S(_state, "Phase") == "Rolling";
        _play.interactable = _artworkReady && !_busy && S(_state, "Phase") != "Pending" && !((point || rolling) && _game != "craps");
        _play.GetComponentInChildren<TextMeshProUGUI>().text = rolling && _game == "craps" ? "RESUME ROLL" : point && _game == "craps" ? "ROLL FOR POINT" : _game == "craps" ? "ROLL" : "SPIN";
        _wager.interactable = CanEditBet;
        if (_game == "craps") RefreshCrapsControls(point, rolling);
        else RefreshWheelControls();
    }
    private static void Build()
    {
        if (_game == "craps") BuildCraps();
        else BuildFortuneWheel();
    }
    private static TextMeshProUGUI Label(string name, string text, float x, float y, float size, float width, float height)
    {
        var label = CasinoLobby.NewText(name, _root.transform, text, size);
        label.rectTransform.sizeDelta = new Vector2(width, height); label.rectTransform.anchoredPosition = new Vector2(x, y); return label;
    }
}
