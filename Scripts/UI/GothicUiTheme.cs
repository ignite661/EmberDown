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
    private static FontFile _notoSerif;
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

        _notoSerif = LoadFontFile("res://Assets/Fonts/NotoSerifSC-UI.ttf", crispVector: true);
        if (_notoSerif != null)
        {
            var serifFallbacks = new Godot.Collections.Array<Font>();
            if (_wenKai != null) serifFallbacks.Add(_wenKai);
            if (_pixelFallback != null) serifFallbacks.Add(_pixelFallback);
            _notoSerif.Fallbacks = serifFallbacks;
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
    /// 古典雕版思源宋体（专供主菜单、开屏与高定界面排版，自带文楷 Fallback 永不缺字）。
    /// </summary>
    public static Font GetSerifMenuFont(int extraGlyphSpacing = 0)
    {
        EnsureFontsLoaded();
        Font baseFont = (Font)_notoSerif ?? (Font)_wenKai ?? _pixelFallback;
        if (baseFont == null || extraGlyphSpacing == 0)
            return baseFont;

        return new FontVariation
        {
            BaseFont = baseFont,
            SpacingGlyph = extraGlyphSpacing
        };
    }

    /// <summary>
    /// 电影级去 AI 味排版文字：零粗硬黑描边，仅用干净柔和的下沉投影自然浮于画作或墨幕之上。
    /// </summary>
    public static void StyleCinemaLabel(Label label, int fontSize, Color color, int glyphSpacing = 2, bool useCinzel = false)
    {
        Font font = useCinzel ? GetDisplayTitleFont() : GetSerifMenuFont(glyphSpacing);
        if (font != null)
            label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", System.Math.Max(8, fontSize));
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeConstantOverride("outline_size", 0);
        label.AddThemeColorOverride("font_shadow_color", new Color("#050710", 0.82f));
        label.AddThemeConstantOverride("shadow_offset_x", 0);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        label.AddThemeConstantOverride("shadow_outline_size", 0);
        label.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
    }

    /// <summary>
    /// Godot 4 TextureRect 安全构造器（自由坐标定位用）：
    /// 必须先设 ExpandMode=IgnoreSize 与 StretchMode，再赋 Texture 与 Size，
    /// 彻底杜绝高分辨率贴图把控件撑回原始像素尺寸！
    /// </summary>
    public static TextureRect CreateSizedTextureRect(
        Texture2D tex,
        Vector2 pos,
        Vector2 size,
        TextureRect.StretchModeEnum stretch = TextureRect.StretchModeEnum.Scale,
        CanvasItem.TextureFilterEnum filter = CanvasItem.TextureFilterEnum.Linear)
    {
        var rect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = stretch,
            TextureFilter = filter,
            CustomMinimumSize = Vector2.Zero,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        rect.Texture = tex;
        rect.Position = pos;
        rect.Size = size;
        return rect;
    }

    /// <summary>
    /// 容器内使用的安全高分装饰/图标 TextureRect（支持 VBox/HBox 自动排版，零尺寸错乱）。
    /// </summary>
    public static TextureRect CreateOrnamentIcon(
        string resPath,
        Vector2 minSize,
        TextureRect.StretchModeEnum stretch = TextureRect.StretchModeEnum.KeepAspectCentered,
        CanvasItem.TextureFilterEnum filter = CanvasItem.TextureFilterEnum.Linear)
    {
        var rect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = stretch,
            TextureFilter = filter,
            CustomMinimumSize = minSize,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        rect.Texture = PixelArtFactory.LoadExternalTexture(resPath);
        return rect;
    }

    /// <summary>
    /// 高清 2x~4x 精绘 UI 贴图的无九宫膨胀拉伸 StyleBoxTexture（零像素糊边、零圆角 SaaS 味）。
    /// </summary>
    public static StyleBoxTexture MakeStretchedTextureBox(string resPath, int padLeft, int padRight, int padTop, int padBottom)
    {
        var tex = PixelArtFactory.LoadExternalTexture(resPath);
        return new StyleBoxTexture
        {
            Texture = tex,
            TextureMarginLeft = 0,
            TextureMarginRight = 0,
            TextureMarginTop = 0,
            TextureMarginBottom = 0,
            ContentMarginLeft = padLeft,
            ContentMarginRight = padRight,
            ContentMarginTop = padTop,
            ContentMarginBottom = padBottom,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch
        };
    }

    /// <summary>
    /// 电影级宽幅古典墨染羽化弹窗底幕（上下消融古铜细线 + 顶部中央微菱饰）。
    /// </summary>
    public static StyleBoxTexture PanelModalVeil(int padX = 18, int padY = 14) =>
        MakeStretchedTextureBox("res://Assets/Sprites/UI/Gothic/modal_veil_panel.png", padX, padX, padY, padY);

    /// <summary>
    /// 零圆角哑光曜石锻铁浮层框（用于紧凑 HUD、遗物卡片、小地图等，彻底告别圆角半透明方框）。
    /// </summary>
    public static StyleBoxFlat PanelObsidianFrame(Color? borderAccent = null, int padX = 8, int padY = 6, float bgAlpha = 0.84f, int topBorderWidth = 1)
    {
        Color border = borderAccent ?? new Color("#6e5f4b", 0.72f);
        return new StyleBoxFlat
        {
            BgColor = new Color(0.035f, 0.042f, 0.075f, bgAlpha),
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = topBorderWidth,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomLeft = 0,
            CornerRadiusBottomRight = 0,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY,
            ShadowColor = new Color(0.01f, 0.015f, 0.03f, 0.48f),
            ShadowSize = 3,
            ShadowOffset = new Vector2(0f, 1f)
        };
    }

    /// <summary>
    /// 锻铁切角方形槽位框（角色槽位 / 遗物徽章 / 奇遇纹章通用）。
    /// </summary>
    public static StyleBoxTexture PanelSlotFrame(bool selected, int pad = 3) =>
        MakeStretchedTextureBox(
            selected
                ? "res://Assets/Sprites/UI/Gothic/slot_frame_selected.png"
                : "res://Assets/Sprites/UI/Gothic/slot_frame_idle.png",
            pad, pad, pad, pad);

    /// <summary>
    /// 居中消融古铜雕花分割线（彻底取代 Unicode ◆ 与生硬 ColorRect 横线）。
    /// </summary>
    public static TextureRect CreateCenterDivider(float width = 220f, float height = 10f)
    {
        var div = CreateOrnamentIcon("res://Assets/Sprites/UI/Gothic/ornament_divider_center.png", new Vector2(width, height), TextureRect.StretchModeEnum.Scale);
        div.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        return div;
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

    public static StyleBoxTexture PanelGothic(int padX = 14, int padY = 12) =>
        PanelModalVeil(padX, padY);

    public static StyleBoxFlat PanelCard(int padX = 7, int padY = 5) =>
        PanelObsidianFrame(new Color("#70604c", 0.68f), padX, padY, 0.82f);

    public static StyleBoxTexture PanelEmber(int padX = 14, int padY = 12) =>
        PanelModalVeil(padX, padY);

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

    public static Button CreateGothicButton(string text, int fontSize = 10, bool accentEmber = false, int glyphSpacing = 2)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };

        var normal = MakeStretchedTextureBox(
            accentEmber
                ? "res://Assets/Sprites/UI/Gothic/btn_plaque_ember.png"
                : "res://Assets/Sprites/UI/Gothic/btn_plaque_normal.png",
            10, 10, 4, 4);
        var hover = MakeStretchedTextureBox("res://Assets/Sprites/UI/Gothic/btn_plaque_hover.png", 10, 10, 4, 4);
        var pressed = MakeStretchedTextureBox("res://Assets/Sprites/UI/Gothic/btn_plaque_pressed.png", 10, 10, 5, 3);
        var disabled = MakeStretchedTextureBox("res://Assets/Sprites/UI/Gothic/btn_plaque_disabled.png", 10, 10, 4, 4);

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", pressed);
        btn.AddThemeStyleboxOverride("disabled", disabled);
        btn.AddThemeStyleboxOverride("focus", hover);

        var serif = GetSerifMenuFont(glyphSpacing);
        if (serif != null)
            btn.AddThemeFontOverride("font", serif);
        btn.AddThemeFontSizeOverride("font_size", System.Math.Max(8, fontSize));
        btn.AddThemeColorOverride("font_color", accentEmber ? new Color("#f6dca6") : new Color("#e6ded4"));
        btn.AddThemeColorOverride("font_hover_color", new Color("#fff0cc"));
        btn.AddThemeColorOverride("font_pressed_color", new Color("#ffae52"));
        btn.AddThemeColorOverride("font_disabled_color", new Color("#6e697a"));
        btn.AddThemeConstantOverride("outline_size", 0);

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
        var rect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            CustomMinimumSize = minSize,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        rect.Texture = PixelArtFactory.LoadExternalTexture($"res://Assets/Sprites/UI/{uiFileName}");
        return rect;
    }
}
