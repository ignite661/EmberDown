using EmberDown.Autoloads;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// EmberDown 统一暗黑哥特铸铁 UI 主题工坊：
/// 所有面板、按钮、文字描边、悬停音效统一从这里产出，彻底告别引擎默认灰框。
/// </summary>
public static class GothicUiTheme
{
    public static readonly Color TextPrimary = new("#efe6d8");     // 羊皮纸暖象牙白
    public static readonly Color TextMuted = new("#a89fb8");       // 冷紫石板灰
    public static readonly Color TextEmber = new("#ff7e29");       // 余烬熔橙
    public static readonly Color TextGold = new("#fcce4e");        // 鎏金余烬黄
    public static readonly Color TextCrimson = new("#ff4d6d");     // 血月绯红
    public static readonly Color OutlineDark = new("#0a0810");

    private static FontFile _wenKai;
    private static FontVariation _cinzelDisplay;
    private static FontFile _pixelFallback;

    private static FontFile LoadFontFile(string resPath, bool crispVector)
    {
        FontFile font = null;
        if (ResourceLoader.Exists(resPath))
        {
            var loaded = ResourceLoader.Load<FontFile>(resPath);
            if (loaded != null)
                font = loaded.Duplicate() as FontFile ?? loaded;
        }

        if (font == null && FileAccess.FileExists(resPath))
        {
            byte[] bytes = FileAccess.GetFileAsBytes(resPath);
            if (bytes != null && bytes.Length > 0)
                font = new FontFile { Data = bytes };
        }

        if (font != null)
        {
            if (crispVector)
            {
                font.Antialiasing = TextServer.FontAntialiasing.Gray;
                font.SubpixelPositioning = TextServer.SubpixelPositioning.Auto;
                font.Hinting = TextServer.Hinting.Light;
                font.GenerateMipmaps = false;
                font.MultichannelSignedDistanceField = false;
            }
            else
            {
                font.Antialiasing = TextServer.FontAntialiasing.None;
                font.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
                font.Hinting = TextServer.Hinting.None;
                font.GenerateMipmaps = false;
                font.MultichannelSignedDistanceField = false;
            }
        }
        return font;
    }

    private static void EnsureFontsLoaded()
    {
        if (_wenKai != null)
            return;

        _pixelFallback = LoadFontFile("res://Assets/Fonts/fusion-pixel-12px-proportional-zh_hans.ttf", crispVector: false);
        _wenKai = LoadFontFile("res://Assets/Fonts/LXGWWenKai-Medium.ttf", crispVector: true);

        if (_wenKai != null && _pixelFallback != null)
        {
            _wenKai.Fallbacks = new Godot.Collections.Array<Font> { _pixelFallback };
        }

        var cinzelRaw = LoadFontFile("res://Assets/Fonts/Cinzel-Bold.ttf", crispVector: true);
        if (cinzelRaw != null)
        {
            var fallbacks = new Godot.Collections.Array<Font>();
            if (_wenKai != null) fallbacks.Add(_wenKai);
            if (_pixelFallback != null) fallbacks.Add(_pixelFallback);
            cinzelRaw.Fallbacks = fallbacks;

            _cinzelDisplay = new FontVariation
            {
                BaseFont = cinzelRaw,
                VariationOpentype = new Godot.Collections.Dictionary { { "wght", 700 } },
                SpacingGlyph = 3
            };
        }
    }

    /// <summary>
    /// 统一高清手绘书卷正文字体（霞鹜文楷 Medium + 像素符号 Fallback），
    /// 在 canvas_items 缩放模式下自动以显示器原生分辨率清晰光栅化。
    /// </summary>
    public static (Font font, int snappedSize) GetPixelFont(int requestedSize)
    {
        EnsureFontsLoaded();
        Font chosen = (Font)_wenKai ?? _pixelFallback;
        return (chosen, System.Math.Max(8, requestedSize));
    }

    /// <summary>
    /// 英文主标题雕版哥特衬线体（Cinzel Bold 宽字距）。
    /// </summary>
    public static Font GetDisplayTitleFont()
    {
        EnsureFontsLoaded();
        return (Font)_cinzelDisplay ?? (Font)_wenKai ?? _pixelFallback;
    }

    public static void StyleDisplayTitle(Label label, int fontSize, Color color, int outlineSize = 4)
    {
        var font = GetDisplayTitleFont();
        if (font != null)
            label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", OutlineDark);
        label.AddThemeConstantOverride("outline_size", outlineSize);
        label.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
    }

    public static StyleBoxTexture MakeNineSlice(string uiFileName, int margin = 10, int contentPadX = 8, int contentPadY = 6)
    {
        var tex = PixelArtFactory.LoadExternalTexture($"res://Assets/Sprites/UI/{uiFileName}");
        var sb = new StyleBoxTexture
        {
            Texture = tex,
            TextureMarginLeft = margin,
            TextureMarginRight = margin,
            TextureMarginTop = margin,
            TextureMarginBottom = margin,
            ContentMarginLeft = contentPadX,
            ContentMarginRight = contentPadX,
            ContentMarginTop = contentPadY,
            ContentMarginBottom = contentPadY,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch
        };
        return sb;
    }

    public static StyleBoxTexture PanelGothic(int padX = 8, int padY = 6) =>
        MakeNineSlice("panel_gothic_9slice.png", 10, padX, padY);

    public static StyleBoxTexture PanelCard(int padX = 7, int padY = 5) =>
        MakeNineSlice("panel_card_9slice.png", 8, padX, padY);

    public static StyleBoxTexture PanelEmber(int padX = 8, int padY = 6) =>
        MakeNineSlice("panel_ember_9slice.png", 10, padX, padY);

    public static StyleBoxTexture HpFrame() =>
        MakeNineSlice("hp_frame_9slice.png", 4, 3, 3);

    public static void StyleLabel(Label label, int fontSize, Color color, int outlineSize = 2)
    {
        var (font, snapped) = GetPixelFont(fontSize);
        if (font != null)
            label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", snapped);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", OutlineDark);
        label.AddThemeConstantOverride("outline_size", outlineSize);
        label.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
    }

    public static Button CreateGothicButton(string text, int fontSize = 10, bool accentEmber = false)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };

        var normal = MakeNineSlice(accentEmber ? "panel_ember_9slice.png" : "btn_normal_9slice.png", accentEmber ? 10 : 7, 8, 4);
        var hover = MakeNineSlice("btn_hover_9slice.png", 7, 8, 4);
        var pressed = MakeNineSlice("btn_pressed_9slice.png", 7, 8, 5);
        var disabled = MakeNineSlice("btn_disabled_9slice.png", 7, 8, 4);

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", pressed);
        btn.AddThemeStyleboxOverride("disabled", disabled);
        btn.AddThemeStyleboxOverride("focus", hover);

        var (font, snapped) = GetPixelFont(fontSize);
        if (font != null)
            btn.AddThemeFontOverride("font", font);
        btn.AddThemeFontSizeOverride("font_size", snapped);
        btn.AddThemeColorOverride("font_color", accentEmber ? TextGold : TextPrimary);
        btn.AddThemeColorOverride("font_hover_color", TextGold);
        btn.AddThemeColorOverride("font_pressed_color", TextEmber);
        btn.AddThemeColorOverride("font_disabled_color", new Color("#5b546b"));
        btn.AddThemeColorOverride("font_outline_color", OutlineDark);
        btn.AddThemeConstantOverride("outline_size", 2);

        btn.MouseEntered += () =>
        {
            if (!btn.Disabled)
                AudioManager.Instance?.PlaySfx("ui_hover", 0.06f, -12f);
        };
        btn.Pressed += () => AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);

        return btn;
    }

    public static TextureRect CreatePixelIcon(string uiFileName, Vector2 minSize)
    {
        return new TextureRect
        {
            Texture = PixelArtFactory.LoadExternalTexture($"res://Assets/Sprites/UI/{uiFileName}"),
            CustomMinimumSize = minSize,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
    }
}
