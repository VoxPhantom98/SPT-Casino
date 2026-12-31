using System;
using Casino.Arcade;
using Casino.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Casino.Client;

internal sealed class FortuneWheelView
{
    internal RectTransform Rotor { get; }
    internal Button SpinButton { get; }
    private readonly RectTransform _pointer;
    private readonly Image _highlight;
    private readonly TextMeshProUGUI _value, _caption;
    private float _kick;
    private int _previousSector = -1;
    private static Sprite _face, _wedge, _pointerArt, _hub;

    internal FortuneWheelView(Transform parent, Action spin)
    {
        var frame = UnityObjects.Create("FortuneWheel", typeof(RectTransform)).GetComponent<RectTransform>();
        frame.SetParent(parent, false); frame.anchoredPosition = new Vector2(-320, 0); frame.sizeDelta = new Vector2(830, 830);
        Picture("Shadow", frame, 8, -10, 838, Textures.Ring(new Color(0, 0, 0, .48f), .045f));
        Picture("SteelRim", frame, 0, 0, 824, Textures.Ring(new Color(.29f, .27f, .22f), .025f));
        Picture("BrassRim", frame, 0, 0, 810, Textures.Ring(new Color(.72f, .62f, .40f), .012f));
        if (_face == null) _face = Face();
        Rotor = Picture("Rotor", frame, 0, 0, 800, _face);
        if (_wedge == null) _wedge = Wedge();
        _highlight = Picture("Winner", Rotor, 0, 0, 800, _wedge).GetComponent<Image>();
        _highlight.gameObject.SetActive(false);
        for (int sector = 0; sector < 100; sector++)
        {
            float angle = FortuneWheelPresentation.LandingAngle(sector);
            float radians = angle * Mathf.Deg2Rad;
            int twice = FortuneWheel.TwiceMultiplierAt(sector);
            var text = CasinoLobby.NewText("Sector_" + sector, Rotor, FortuneWheelPresentation.Multiplier(twice).Replace("x", ""), 13);
            text.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(radians) * 348, Mathf.Cos(radians) * 348);
            text.rectTransform.sizeDelta = new Vector2(40, 20); text.rectTransform.localEulerAngles = new Vector3(0, 0, -angle);
            text.enableAutoSizing = true; text.fontSizeMin = 8; text.fontSizeMax = 13;
            text.color = twice == 2000 ? new Color(.12f, .10f, .06f) : new Color(.94f, .92f, .85f);
        }
        if (_hub == null) _hub = Hub();
        var hub = Picture("Hub", frame, 0, 0, 184, _hub);
        hub.GetComponent<Image>().raycastTarget = true;
        SpinButton = hub.gameObject.AddComponent<Button>(); SpinButton.targetGraphic = hub.GetComponent<Image>();
        SpinButton.onClick.AddListener(() => spin()); SpinButton.interactable = false;
        _value = CasinoLobby.NewText("Multiplier", hub, "SPIN", 34); _value.rectTransform.sizeDelta = new Vector2(170, 60);
        _value.rectTransform.anchoredPosition = new Vector2(0, 7);
        _caption = CasinoLobby.NewText("Caption", hub, "FORTUNE", 12); _caption.rectTransform.anchoredPosition = new Vector2(0, -37);
        _caption.rectTransform.sizeDelta = new Vector2(160, 24);
        _value.raycastTarget = false; _caption.raycastTarget = false;
        if (_pointerArt == null) _pointerArt = Pointer();
        _pointer = Picture("Pointer", frame, 0, 418, 36, _pointerArt);
    }
    internal void Begin()
    {
        _highlight.gameObject.SetActive(false); _previousSector = -1;
        _caption.text = "SPINNING";
    }
    internal void Frame(float angle)
    {
        int sector = FortuneWheelPresentation.SectorAtPointer(angle);
        if (sector != _previousSector)
        {
            _previousSector = sector; _kick = 6; WheelSpinAudio.Tick();
            int twice = FortuneWheel.TwiceMultiplierAt(sector);
            _value.text = FortuneWheelPresentation.Multiplier(twice); _value.color = ReadableColor(twice);
        }
        _pointer.localEulerAngles = new Vector3(0, 0, _kick);
        _kick = Math.Max(0, _kick - Time.unscaledDeltaTime * 95);
    }
    internal void Result(int sector)
    {
        int twice = FortuneWheel.TwiceMultiplierAt(sector);
        Rotor.localEulerAngles = new Vector3(0, 0, FortuneWheelPresentation.LandingAngle(sector));
        _highlight.rectTransform.localEulerAngles = new Vector3(0, 0, -sector * FortuneWheelPresentation.SectorDegrees);
        _highlight.gameObject.SetActive(true);
        _value.text = FortuneWheelPresentation.Multiplier(twice); _value.color = ReadableColor(twice);
        _caption.text = FortuneWheelPresentation.ResultTitle(twice); _pointer.localEulerAngles = Vector3.zero;
    }
    internal static Color ReadableColor(int twice)
    {
        if (twice == 0) return new Color(.78f, .79f, .80f);
        var c = FortuneWheelPresentation.Palette(twice);
        return new Color(Math.Min(1, c.X + .18f), Math.Min(1, c.Y + .18f), Math.Min(1, c.Z + .18f));
    }
    private static RectTransform Picture(string name, Transform parent, float x, float y, float size, Sprite sprite)
    {
        var rect = CasinoLobby.NewBox(name, parent, Color.white); rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(size, size);
        var image = rect.GetComponent<Image>(); image.sprite = sprite; image.raycastTarget = false; return rect;
    }
    private static Sprite Raster(int size, Func<int, int, Color> pixel)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) pixels[y * size + x] = pixel(x, y);
        texture.SetPixels(pixels); texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
    }
    private static Sprite Face() => Raster(768, (x, y) =>
    {
        float dx = x - 383.5f, dy = y - 383.5f, r = MathF.Sqrt(dx * dx + dy * dy);
        if (r > 382) return Color.clear;
        float angle = (MathF.Atan2(dx, dy) * 180 / MathF.PI + 360) % 360;
        int sector = Math.Min(99, (int)(angle / 3.6f));
        var c = FortuneWheelPresentation.Palette(FortuneWheel.TwiceMultiplierAt(sector));
        float grain = ((x * 73 + y * 41) % 31) / 31f * .025f;
        float light = .82f + .18f * r / 384 + grain;
        if (r > 376) return new Color(.62f, .53f, .33f);
        if (r < 369 && r > 95 && angle % 3.6f < .12f) return new Color(.09f, .085f, .07f);
        return new Color(c.X * light, c.Y * light, c.Z * light);
    });
    private static Sprite Wedge() => Raster(512, (x, y) =>
    {
        float dx = x - 255.5f, dy = y - 255.5f, r = MathF.Sqrt(dx * dx + dy * dy);
        float angle = (MathF.Atan2(dx, dy) * 180 / MathF.PI + 360) % 360;
        return r > 60 && r < 251 && angle < 3.6f ? new Color(1, .94f, .66f, angle < .3f || angle > 3.3f ? .95f : .28f) : Color.clear;
    });
    private static Sprite Hub() => Raster(256, (x, y) =>
    {
        float r = MathF.Sqrt((x - 127.5f) * (x - 127.5f) + (y - 127.5f) * (y - 127.5f));
        return r > 127 ? Color.clear : r > 122 ? new Color(.69f, .58f, .36f) : new Color(.075f, .08f, .075f);
    });
    private static Sprite Pointer() => Raster(64, (x, y) => MathF.Abs(x - 31.5f) <= y * .5f ? new Color(.92f, .81f, .55f) : Color.clear);
}
