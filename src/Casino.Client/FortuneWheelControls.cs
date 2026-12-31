using System;
using System.Collections.Generic;
using Casino.Arcade;
using Casino.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Casino.Client;

internal static partial class ExtraGamesPanel
{
    private static FortuneWheelView _wheelView;
    private static TextMeshProUGUI _wheelResult, _wheelReturn, _wheelNet;
    private static readonly List<int> _wheelHistory = new();
    private static TextMeshProUGUI[] _wheelHistoryLabels;
    private static Image[] _wheelHistoryFaces;
    private static bool _wheelSpinning;
    private static int _wheelHistoryRevision;

    private static void BuildFortuneWheel()
    {
        _wheelHistory.Clear(); _wheelHistoryRevision = -1; _wheelSpinning = false;
        _root = UnityObjects.Create("CasinoExtraGames", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = _root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 3100;
        var scale = _root.GetComponent<CanvasScaler>(); scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1920, 1080); scale.matchWidthOrHeight = 1;
        var bg = CasinoLobby.NewBox("Backdrop", _root.transform, new Color(.035f, .033f, .028f, .995f));
        bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
        Label("Title", "FORTUNE WHEEL", 0, 488, 52, 1300, 70).color = Gold;
        LocalLabel("Odds", _root.transform, "20% PROFIT  |  20% STAKE BACK  |  60% LOSS", -320, 449, 16, 800, 28, Faint);
        LocalLabel("LegendHeading", _root.transform, "RETURNS INCLUDE YOUR WAGER", 400, 389, 18, 520, 30, Faint);
        var legend = Panel("ColorLegend", _root.transform, 400, 258, 520, 222);
        for (int i = 0; i < FortuneWheel.TwiceMultipliers.Length; i++)
        {
            int twice = FortuneWheel.TwiceMultipliers[i];
            var tile = Panel("Payout_" + twice, legend, -164 + i % 3 * 164, 68 - i / 3 * 68, 154, 58);
            var color = FortuneWheelView.ReadableColor(twice);
            tile.GetComponent<Image>().sprite = Textures.RoundedBox(7, new Color(color.r * .13f, color.g * .13f, color.b * .13f), color, 2);
            LocalLabel("Multiplier", tile, FortuneWheelPresentation.Multiplier(twice), 0, 11, 23, 148, 30, color);
            LocalLabel("Count", tile, FortuneWheel.Weights[i] + " / 100 slots", 0, -15, 13, 148, 24, Faint);
        }
        var result = Panel("SpinResult", _root.transform, 400, 48, 520, 150);
        _wheelResult = LocalLabel("Result", result, "READY TO SPIN", -130, 9, 31, 230, 65, Gold);
        _wheelReturn = LocalLabel("Returned", result, "", 115, 28, 21, 260, 44, Ink);
        _wheelNet = LocalLabel("Net", result, "", 115, -24, 21, 260, 40, Faint);
        _status = Label("Status", "Connecting...", 400, -84, 17, 520, 64); _status.enableWordWrapping = true;

        var betting = Panel("WheelBetting", _root.transform, 400, -205, 520, 126);
        for (int i = 0; i < Wallets.Length; i++)
        {
            string wallet = Wallets[i];
            _walletButtons[wallet] = Control("Currency_" + wallet, ShortWallet(wallet), betting, -146 + i * 146, 30, 138, () => ChooseExtraWallet(wallet));
        }
        LocalLabel("BetLabel", betting, "BET", -220, -30, 18, 46, 40, Faint);
        var field = CasinoLobby.NewBox("WheelWager", betting, Color.white); field.anchoredPosition = new Vector2(-76, -30); field.sizeDelta = new Vector2(232, 44);
        var image = field.GetComponent<Image>(); image.sprite = Textures.ButtonFace(8, new Color(.05f, .05f, .06f), new Color(.11f, .11f, .12f), new Color(.30f, .28f, .24f)); image.type = Image.Type.Sliced;
        var amount = CasinoLobby.NewText("Amount", field, "", 22); amount.rectTransform.sizeDelta = new Vector2(212, 40); amount.raycastTarget = true;
        _wager = field.gameObject.AddComponent<TMP_InputField>(); _wager.textViewport = field; _wager.textComponent = amount;
        _wager.fontAsset = amount.font; _wager.pointSize = 22; _wager.targetGraphic = image;
        _wager.contentType = TMP_InputField.ContentType.Standard; _wager.onValidateInput = (Func<string, int, char, char>)MoneyField.DigitsOnly;
        _wager.characterLimit = 19; _wager.text = (_wallet == "Roubles" ? 5000 : 50).ToString("N0");
        _wager.onValueChanged.AddListener((string typed) =>
        {
            if (_formattingWager) return;
            _formattingWager = true;
            try { MoneyField.Reformat(_wager, typed); } finally { _formattingWager = false; }
            Refresh();
        });
        MoneyField.MakeCaretVisible(_wager, Gold);
        _allIn = Control("MaxBet", "MAX BET", betting, 151, -30, 126, FillWheelMaximum);
        _balance = Label("Balance", "", 400, -296, 21, 520, 30);
        LocalLabel("Limits", _root.transform, "Even wagers  |  RUB 5,000-100,000  |  USD / EUR 50-500", 400, -329, 14, 550, 25, Faint);
        _play = Control("Play", "SPIN", _root.transform, 400, -380, 260, Play, true);
        Control("Refresh", "REFRESH", _root.transform, 285, -454, 160, () => { if (!_busy) Fetch("state"); });
        _leave = Control("Leave", "LEAVE TABLE", _root.transform, 485, -454, 220, () => { if (!_busy) { Close(); CasinoLobby.Show(true); } });
        LocalLabel("HistoryHeading", _root.transform, "LAST SPINS THIS VISIT", -320, -448, 16, 700, 26, Faint);
        _wheelHistoryLabels = new TextMeshProUGUI[5]; _wheelHistoryFaces = new Image[5];
        for (int i = 0; i < 5; i++)
        {
            var box = Panel("History_" + i, _root.transform, -544 + i * 112, -493, 96, 44);
            _wheelHistoryFaces[i] = box.GetComponent<Image>();
            _wheelHistoryLabels[i] = LocalLabel("Value", box, "-", 0, 0, 22, 92, 40, Faint);
        }
        try { _wheelView = new FortuneWheelView(_root.transform, () => { if (_play != null && _play.interactable) Play(); }); _wheel = _wheelView.Rotor; }
        catch (Exception ex)
        {
            CasinoPlugin.Log.LogError("[Wheel] Artwork failed: " + ex); _artworkReady = false;
            _status.text = "Wheel artwork failed to load. Leave Table returns to the lobby.";
        }
        Refresh();
    }

    private static void FillWheelMaximum()
    {
        if (!CanEditBet) return;
        long amount = ArcadeWagers.AllIn(Balance(), Maximum());
        if (amount < Minimum()) { _status.text = "Not enough currency for the minimum wheel wager."; return; }
        _wager.SetTextWithoutNotify(amount.ToString("N0"));
        _status.text = "Wager set to " + amount.ToString("N0") + " " + ShortWallet(_wallet) + "."; Refresh();
    }
    private static void RefreshWheelControls()
    {
        foreach (var entry in _walletButtons)
        {
            bool selected = entry.Key == _wallet;
            entry.Value.interactable = !_busy && _state != null;
            Hover.CasinoButton(entry.Value.GetComponent<Image>(), selected);
            entry.Value.GetComponentInChildren<TextMeshProUGUI>().color = selected ? BrassInk : Ink;
        }
        long amount = WagerAmount();
        _play.interactable &= _wheelRulesMatched && _state != null && amount >= Minimum() && amount <= Maximum() && amount <= Balance() && amount % 2 == 0;
        if (_wheelView != null) _wheelView.SpinButton.interactable = _play.interactable;
        if (_allIn != null) _allIn.interactable = CanEditBet && Balance() >= Minimum();
        if (_leave != null) _leave.interactable = !_busy;
    }
    private static void BeginWheelSpin()
    {
        _wheelSpinning = true; _wheelView.Begin(); WheelSpinAudio.Begin();
        _wheelResult.text = "SPINNING"; _wheelResult.color = Gold; _wheelReturn.text = ""; _wheelNet.text = "";
    }
    private static void ShowWheelResult()
    {
        if (_wheelView == null || S(_state, "Game") != "wheel" || S(_state, "Phase") != "Settled") return;
        if (S(_state, "WheelDistributionId") != FortuneWheel.DistributionId) return;
        int sector = I(_state, "Sector"); if (sector is < 0 or >= 100) return;
        int twice = FortuneWheel.TwiceMultiplierAt(sector);
        _wheelView.Result(sector);
        _wheelResult.text = FortuneWheelPresentation.Multiplier(twice) + "\n" + FortuneWheelPresentation.ResultTitle(twice);
        _wheelResult.fontSize = 26; _wheelResult.color = FortuneWheelView.ReadableColor(twice);
        long paid = L(_state, "Paid"), net = paid - L(_state, "Stake");
        _wheelReturn.text = "RETURNED\n" + paid.ToString("N0") + " " + ShortWallet(S(_state, "Wallet"));
        _wheelNet.text = "NET " + (net > 0 ? "+" : "") + net.ToString("N0");
        _wheelNet.color = net > 0 ? new Color(.55f, .82f, .45f) : net < 0 ? new Color(.92f, .42f, .36f) : Faint;
        if (_wheelSpinning && _wheelHistoryRevision != _revision)
        {
            _wheelHistoryRevision = _revision; _wheelHistory.Insert(0, twice);
            if (_wheelHistory.Count > 5) _wheelHistory.RemoveAt(5);
            for (int i = 0; i < _wheelHistory.Count; i++)
            {
                var color = FortuneWheelView.ReadableColor(_wheelHistory[i]);
                _wheelHistoryLabels[i].text = FortuneWheelPresentation.Multiplier(_wheelHistory[i]); _wheelHistoryLabels[i].color = color;
                _wheelHistoryFaces[i].sprite = Textures.RoundedBox(8, new Color(.06f, .065f, .06f), color, 2);
            }
        }
        _wheelSpinning = false;
    }
}
