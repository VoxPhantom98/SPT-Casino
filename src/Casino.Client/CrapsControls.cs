using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Casino.Shared;
using SPTushonka.Common.Http;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Casino.Client;

internal static partial class ExtraGamesPanel
{
    private static readonly Dictionary<string, Button> _walletButtons = new();
    private static JsonObject _balances;
    private static Button _allIn, _leave, _statsButton;
    private static TextMeshProUGUI _statsHint;
    private static TextMeshProUGUI[] _statsValues;
    private static TextMeshProUGUI[,] _moneyRows;
    private static GameObject _statsPanel;
    private static bool _showingStats, _formattingWager;
    private static readonly Color Ink = new(.92f, .91f, .86f, 1);
    private static readonly Color Faint = new(.66f, .72f, .64f, 1);
    private static readonly Color BrassInk = new(.10f, .09f, .06f, 1);

    private static string ShortWallet(string wallet) => wallet switch { "Roubles" => "RUB", "Dollars" => "USD", "Euros" => "EUR", _ => wallet };
    private static int Minimum() => _game == "craps" ? 2 : _wallet == "Roubles" ? 5000 : 50;
    private static long Maximum() => _game == "craps" ? Casino.Arcade.ArcadeWagers.MaximumCrapsWager(Balance()) : Casino.Arcade.FortuneWheel.MaximumWager(_wallet == "Roubles");
    private static long Balance() => _balances?[_wallet]?.GetValue<long>() ?? 0;
    private static long WagerAmount() => long.TryParse(new string((_wager?.text ?? "").Where(char.IsDigit).ToArray()), out var amount) ? amount : 0;
    private static bool CanEditBet => ExtraGameCurrency.CanChoose(_game, S(_state, "Game"), S(_state, "Phase"), L(_state, "Stake"), _busy, _showingStats);

    private static void BuildCraps()
    {
        _root = UnityObjects.Create("CasinoExtraGames", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = _root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 3100;
        var scaler = _root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1;
        var bg = CasinoLobby.NewBox("Backdrop", _root.transform, new Color(.035f, .033f, .028f, .995f));
        bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
        Label("Title", "CRAPS", 0, 500, 50, 1000, 60).color = Gold;
        Label("Rules", "HIT YOUR POINT BEFORE A 7.  |  POINT WIN: 2.5x PROFIT + YOUR STAKE", 0, 454, 18, 1200, 30);

        var betting = Panel("Betting", _root.transform, 0, -344, 880, 118);
        for (int i = 0; i < Wallets.Length; i++)
        {
            string wallet = Wallets[i];
            _walletButtons[wallet] = Control("Currency_" + wallet, ShortWallet(wallet), betting,
                -140 + i * 140, 28, 132, () => ChooseCrapsWallet(wallet));
        }
        LocalLabel("BetLabel", betting, "BET", -385, -28, 20, 56, 44, Faint);
        var field = CasinoLobby.NewBox("Wager", betting, Color.white);
        field.anchoredPosition = new Vector2(-180, -28); field.sizeDelta = new Vector2(340, 44);
        var image = field.GetComponent<Image>(); image.sprite = Textures.ButtonFace(8, new Color(.05f, .05f, .06f), new Color(.11f, .11f, .12f), new Color(.30f, .28f, .24f)); image.type = Image.Type.Sliced;
        var viewport = UnityObjects.Create("TextArea", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(field, false); viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(10, 5); viewport.offsetMax = new Vector2(-10, -5);
        var text = CasinoLobby.NewText("Amount", viewport, "", 22);
        text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero; text.raycastTarget = true;
        _wager = field.gameObject.AddComponent<TMP_InputField>(); _wager.textViewport = viewport; _wager.textComponent = text;
        _wager.fontAsset = text.font; _wager.pointSize = 22; _wager.targetGraphic = image;
        _wager.contentType = TMP_InputField.ContentType.Standard;
        _wager.onValidateInput = (Func<string, int, char, char>)MoneyField.DigitsOnly;
        _wager.characterLimit = 19; _wager.text = (_wallet == "Roubles" ? 5000 : 50).ToString("N0");
        _wager.onValueChanged.AddListener((string typed) =>
        {
            if (_formattingWager) return;
            _formattingWager = true;
            try { MoneyField.Reformat(_wager, typed); } finally { _formattingWager = false; }
            Refresh();
        });
        MoneyField.MakeCaretVisible(_wager, Gold);
        _allIn = Control("AllIn", "ALL IN", betting, 64, -28, 120, FillAllIn);
        _balance = LocalLabel("Balance", betting, "", 280, -28, 19, 300, 44, Faint);
        _balance.alignment = TextAlignmentOptions.Left;
        _status = Label("Status", "Connecting...", 0, -421, 18, 1450, 28);
        _play = Control("Play", "ROLL", _root.transform, 0, -461, 200, Play, true);
        _statsButton = Control("Stats", "STATS", _root.transform, -115, -516, 180, ToggleCrapsStats);
        _leave = Control("Leave", "LEAVE TABLE", _root.transform, 95, -516, 220, () =>
        {
            if (_busy) return;
            Close(); CasinoLobby.Show(true);
        });
        _point = Label("PointState", "", 0, 0, 1, 1, 1); _point.gameObject.SetActive(false);
        try { _crapsTable = new CrapsTableView(_root.transform); BuildCrapsStats(); }
        catch (Exception ex)
        {
            CasinoPlugin.Log.LogError("[ExtraGames] Craps artwork failed: " + ex);
            _status.text = "Table artwork failed to load. Leave Table returns to the lobby.";
            _artworkReady = false;
        }
        Refresh();
    }

    private static void ChooseCrapsWallet(string wallet)
    {
        ChooseExtraWallet(wallet);
    }
    private static void ChooseExtraWallet(string wallet)
    {
        if (_state == null || _busy || _showingStats) return;
        if (!CanEditBet)
        {
            _status.text = S(_state, "Phase") == "Pending" ? "An interrupted wager needs server review before changing currency."
                : "Your " + L(_state, "Stake").ToString("N0") + " " + ShortWallet(S(_state, "Wallet"))
                    + " wager is still active. Finish or resume it before changing currency.";
            return;
        }
        if (Array.IndexOf(Wallets, wallet) < 0 || wallet == _wallet) return;
        _wallet = wallet;
        _wager.SetTextWithoutNotify((_wallet == "Roubles" ? 5000 : 50).ToString("N0"));
        if (_walletLabel != null) _walletLabel.text = _wallet;
        _balanceAfter = _game == "craps" ? "you have " + Balance().ToString("N0") : "BALANCE  " + Balance().ToString("N0") + " " + _wallet;
        _balance.text = _balanceAfter;
        _status.text = "Selected " + ShortWallet(_wallet) + ".";
        Refresh();
    }
    private static void FillAllIn()
    {
        if (!CanEditBet) return;
        long amount = Casino.Arcade.ArcadeWagers.AllIn(Balance(), Maximum());
        if (amount < Minimum()) { _status.text = "Not enough currency for the minimum wager."; return; }
        _wager.SetTextWithoutNotify(amount.ToString("N0"));
        _status.text = Balance() > Maximum() ? "Wager reduced to fit the bank's supported payout size."
            : Balance() % 2 != 0 ? "ALL IN set; 1 unit remains so the wager is even. Press ROLL to play." : "ALL IN set. Press ROLL to play.";
        Refresh();
    }
    private static void RefreshCrapsControls(bool point, bool rolling)
    {
        foreach (var entry in _walletButtons)
        {
            bool selected = entry.Key == _wallet;
            // An active wager explains its lock when clicked instead of silently ignoring input.
            entry.Value.interactable = !_busy && !_showingStats && _state != null;
            Hover.CasinoButton(entry.Value.GetComponent<Image>(), selected);
            entry.Value.GetComponentInChildren<TextMeshProUGUI>().color = selected ? BrassInk : Ink;
        }
        if (_allIn != null) _allIn.interactable = CanEditBet && Balance() >= Minimum();
        if (_statsButton != null) _statsButton.interactable = !_busy && _statsPanel != null && _artworkReady;
        if (_leave != null) _leave.interactable = !_busy;
        long amount = WagerAmount();
        bool legal = amount >= Minimum() && amount <= Maximum() && amount <= Balance() && amount % 2 == 0;
        _play.interactable &= !_showingStats && _state != null && _physicalSupported && (point || rolling || legal);
        if (CanEditBet && _state != null && _physicalSupported && _wager.isFocused)
            _status.text = amount < 2 || amount % 2 != 0 ? "Enter an even wager of at least 2 for exact payouts."
                : amount > Balance() ? "Not enough currency." : amount > Maximum() ? "That wager exceeds the bank's supported payout size." : "READY TO ROLL.";
    }

    private static void BuildCrapsStats()
    {
        var panel = Panel("CrapsStatistics", _root.transform, 0, 95, 1120, 660);
        panel.GetComponent<Image>().color = Color.white;
        _statsPanel = panel.gameObject;
        LocalLabel("Heading", panel, "CRAPS STATISTICS", 0, 250, 32, 1000, 48, Gold);
        string[] captions = { "WAGERS", "WINS", "LOSSES", "WIN RATE", "ROLLS" };
        _statsValues = new TextMeshProUGUI[captions.Length];
        for (int i = 0; i < captions.Length; i++)
        {
            var tile = Panel("Statistic_" + i, panel, -392 + i * 196, 150, 180, 94);
            LocalLabel("Caption", tile, captions[i], 0, 23, 16, 170, 28, Faint);
            _statsValues[i] = LocalLabel("Value", tile, "0", 0, -15, 30, 170, 44, Ink);
        }
        float[] columns = { -365, -130, 110, 350 };
        string[] headings = { "CURRENCY", "STAKED", "RETURNED", "NET" };
        for (int col = 0; col < columns.Length; col++) LocalLabel("Column_" + col, panel, headings[col], columns[col], 45, 17, 210, 30, Faint);
        _moneyRows = new TextMeshProUGUI[3, 4];
        for (int row = 0; row < 3; row++) for (int col = 0; col < 4; col++)
            _moneyRows[row, col] = LocalLabel("Money_" + row + "_" + col, panel, col == 0 ? ShortWallet(Wallets[row]) : "0",
                columns[col], -20 - row * 62, 22, 210, 40, Ink);
        _statsHint = LocalLabel("Hint", panel, "", 0, -245, 18, 1000, 50, Faint);
        panel.gameObject.SetActive(false);
    }
    private static void ToggleCrapsStats()
    {
        if (_busy || _statsPanel == null) return;
        _showingStats = !_showingStats;
        _crapsTable.SetVisible(!_showingStats); _statsPanel.SetActive(_showingStats);
        _statsButton.GetComponentInChildren<TextMeshProUGUI>().text = _showingStats ? "BACK TO GAME" : "STATS";
        if (_showingStats) PopulateCrapsStats();
        Refresh();
    }
    private static void PopulateCrapsStats()
    {
        try
        {
            var body = new JsonObject { ["Action"] = "stats", ["Game"] = "craps" };
            var reply = JsonNode.Parse(RequestHandler.PostJson("/casino/extra/play", body.ToJsonString()))?.AsObject();
            if (reply?["SupportsStatistics"]?.GetValue<bool>() != true)
            { _statsHint.text = "Install the matching 1.5.6 Extra Games server extension for saved stats."; return; }
            if (reply["Ok"]?.GetValue<bool>() != true) { _statsHint.text = S(reply, "Error", "Stats unavailable."); return; }
            var stats = reply["Statistics"]?.AsObject();
            long rounds = L(stats, "RoundsPlayed"), wins = L(stats, "Wins"), losses = L(stats, "Losses");
            string[] values = { rounds.ToString("N0"), wins.ToString("N0"), losses.ToString("N0"),
                wins + losses == 0 ? "0.0%" : (100d * wins / (wins + losses)).ToString("0.0") + "%", L(stats, "Rolls").ToString("N0") };
            for (int i = 0; i < values.Length; i++) _statsValues[i].text = values[i];
            for (int row = 0; row < Wallets.Length; row++)
            {
                var money = stats?["ByCurrency"]?[Wallets[row]]?.AsObject();
                long staked = L(money, "Staked"), returned = L(money, "Returned"), net = returned - staked;
                _moneyRows[row, 1].text = staked.ToString("N0"); _moneyRows[row, 2].text = returned.ToString("N0");
                _moneyRows[row, 3].text = (net > 0 ? "+" : "") + net.ToString("N0");
                _moneyRows[row, 3].color = net > 0 ? new Color(.55f, .82f, .45f) : net < 0 ? new Color(.92f, .42f, .36f) : Ink;
            }
            _statsHint.text = rounds == 0 ? "No completed wagers recorded yet." : "Completed wagers only. A point stays one wager across all of its rolls.";
        }
        catch (Exception ex) { CasinoPlugin.Log.LogError("[ExtraGames] Stats: " + ex); _statsHint.text = "Could not load saved statistics."; }
    }

    private static RectTransform Panel(string name, Transform parent, float x, float y, float width, float height)
    {
        var box = CasinoLobby.NewBox(name, parent, Color.white); box.anchoredPosition = new Vector2(x, y); box.sizeDelta = new Vector2(width, height);
        var image = box.GetComponent<Image>(); image.sprite = Textures.RoundedBox(12, new Color(.04f, .05f, .04f, .95f), new Color(.31f, .20f, .11f, .85f), 2); image.type = Image.Type.Sliced;
        return box;
    }
    private static TextMeshProUGUI LocalLabel(string name, Transform parent, string text, float x, float y, float size, float width, float height, Color color)
    {
        var label = CasinoLobby.NewText(name, parent, text, size); label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.rectTransform.sizeDelta = new Vector2(width, height); label.color = color; return label;
    }
    private static Button Control(string name, string text, Transform parent, float x, float y, float width, Action action, bool primary = false)
    {
        var box = CasinoLobby.NewBox(name, parent, Color.white); box.anchoredPosition = new Vector2(x, y); box.sizeDelta = new Vector2(width, 44);
        var label = LocalLabel("Label", box, text, 0, 0, 19, width, 44, primary ? BrassInk : Ink); label.characterSpacing = 4;
        var button = box.gameObject.AddComponent<Button>(); button.onClick.AddListener(action);
        Hover.CasinoButton(box.GetComponent<Image>(), primary); return button;
    }
}
