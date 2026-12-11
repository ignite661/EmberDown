using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Data;
using EmberDown.Player;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// Milestone 3 局内功能房统一交互弹窗（占位色块 + 清晰排版，支持鼠标点击与 1/2/3/Esc 快捷键）：
/// - 3 选 1 质变遗物（金色宝箱 / 精英房通关 / 奇遇事件）
/// - 篝火锻造（围炉休整 vs 余烬铸魂武器升阶与二选一改造）
/// - 暗黑碎片化奇遇事件（? 祭坛，顶部预留占位画框供后期换入 flat-color-v3 插画）
/// </summary>
public partial class DungeonChoiceModal : CanvasLayer
{
    public bool IsOpen => _backdrop != null && _backdrop.Visible;

    private ColorRect _backdrop;
    private CenterContainer _center;
    private PanelContainer _card;
    private VBoxContainer _content;

    private readonly List<Action> _hotkeyActions = new();
    private Action _cancelAction;

    public override void _Ready()
    {
        Layer = 45;
        ProcessMode = ProcessModeEnum.Always;

        _backdrop = new ColorRect
        {
            Color = new Color(0.03f, 0.02f, 0.06f, 0.80f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_backdrop);

        _center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _backdrop.AddChild(_center);

        _card = new PanelContainer { CustomMinimumSize = new Vector2(560, 260) };
        _card.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelGothic(14, 12));
        _center.AddChild(_card);

        _content = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _content.AddThemeConstantOverride("separation", 8);
        _card.AddChild(_content);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsOpen) return;
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;

        int idx = key.Keycode switch
        {
            Key.Key1 or Key.Kp1 => 0,
            Key.Key2 or Key.Kp2 => 1,
            Key.Key3 or Key.Kp3 => 2,
            _ => -1
        };

        if (idx >= 0 && idx < _hotkeyActions.Count)
        {
            GetViewport().SetInputAsHandled();
            _hotkeyActions[idx]?.Invoke();
            return;
        }

        if ((key.Keycode == Key.Escape || key.Keycode == Key.Space || key.Keycode == Key.Enter) && _cancelAction != null)
        {
            GetViewport().SetInputAsHandled();
            _cancelAction.Invoke();
        }
    }

    public void Close()
    {
        _hotkeyActions.Clear();
        _cancelAction = null;
        if (_backdrop != null)
            _backdrop.Visible = false;
    }

    private void ResetContent(Vector2 minSize, StyleBox panelStyle)
    {
        _hotkeyActions.Clear();
        _cancelAction = null;
        foreach (Node c in _content.GetChildren())
            c.QueueFree();
        _card.CustomMinimumSize = minSize;
        _card.AddThemeStyleboxOverride("panel", panelStyle);
        _backdrop.Visible = true;
    }

    // ==================== 1. 遗物 3 选 1 ====================
    public void ShowRelicDraft(
        string title,
        string subtitle,
        List<RelicDefinition> choices,
        Action<RelicDefinition> onPicked,
        Action onSkipped = null)
    {
        ResetContent(new Vector2(586, 278), GothicUiTheme.PanelEmber(14, 12));

        AddHeader(title, subtitle, GothicUiTheme.TextGold);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 10);
        _content.AddChild(row);

        for (int i = 0; i < choices.Count; i++)
        {
            var relic = choices[i];
            int keyNum = i + 1;

            Action pick = () =>
            {
                AudioManager.Instance?.PlaySfx("stage_clear", 0.04f, -6f);
                Close();
                onPicked?.Invoke(relic);
            };
            _hotkeyActions.Add(pick);

            var itemCard = new PanelContainer { CustomMinimumSize = new Vector2(178, 190) };
            itemCard.AddThemeStyleboxOverride("panel", MakeAccentCardStyle(relic.AccentColor));
            row.AddChild(itemCard);

            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 5);
            itemCard.AddChild(col);

            // 顶部占位图标块 + 稀有度与流派徽章
            var topRow = new HBoxContainer();
            topRow.AddThemeConstantOverride("separation", 7);
            col.AddChild(topRow);

            topRow.AddChild(MakeGlyphTile(relic.Glyph, relic.AccentColor, 32));

            var metaCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            metaCol.AddThemeConstantOverride("separation", 1);
            topRow.AddChild(metaCol);

            var nameLbl = new Label { Text = relic.DisplayName, ClipText = true };
            GothicUiTheme.StyleLabel(nameLbl, 11, relic.Rarity == RelicRarity.Cursed ? new Color("#ff5c77") : Colors.White, 2);
            metaCol.AddChild(nameLbl);

            string rarityTag = relic.Rarity switch
            {
                RelicRarity.Cursed => $"【诅咒】· {relic.CategoryLabel}",
                RelicRarity.Rare => $"稀有 · {relic.CategoryLabel}",
                _ => $"常规 · {relic.CategoryLabel}"
            };
            var tagLbl = new Label { Text = rarityTag };
            GothicUiTheme.StyleLabel(tagLbl, 8, relic.AccentColor, 1);
            metaCol.AddChild(tagLbl);

            // 机制效果描述
            var descLbl = new Label
            {
                Text = relic.Description,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill
            };
            GothicUiTheme.StyleLabel(descLbl, 9, GothicUiTheme.TextPrimary, 1);
            col.AddChild(descLbl);

            // 碎片化世界观短句
            var quoteLbl = new Label
            {
                Text = relic.FlavorQuote,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            GothicUiTheme.StyleLabel(quoteLbl, 8, new Color("#9f94b5"), 1);
            col.AddChild(quoteLbl);

            var btn = GothicUiTheme.CreateGothicButton($"[{keyNum}] 携入行囊", 9, accentEmber: relic.Rarity != RelicRarity.Cursed);
            btn.CustomMinimumSize = new Vector2(0, 24);
            btn.Pressed += pick;
            col.AddChild(btn);
        }

        if (onSkipped != null)
        {
            Action skip = () =>
            {
                Close();
                onSkipped();
            };
            _cancelAction = skip;

            var skipRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            _content.AddChild(skipRow);
            var skipBtn = GothicUiTheme.CreateGothicButton("[Esc] 暂不拾取，留待深渊", 8);
            skipBtn.CustomMinimumSize = new Vector2(150, 20);
            skipBtn.Pressed += skip;
            skipRow.AddChild(skipBtn);
        }
    }

    // ==================== 2. 篝火休整 / 余烬铸魂（武器改造二选一） ====================
    public void ShowCampfireChoice(PlayerController player, RelicRuntime relics, Action<string> onResolved)
    {
        ResetContent(new Vector2(468, 224), GothicUiTheme.PanelEmber(14, 12));
        AddHeader("◆ 余烬篝火 ◆", "在下一场血战前，择一赐福", GothicUiTheme.TextEmber);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 14);
        _content.AddChild(row);

        // 选项 1：围炉休整
        Action doRest = () =>
        {
            int gained = player.Health.Heal(3);
            player.RefillAmmo(999);
            AudioManager.Instance?.PlaySfx("pickup", 0.03f, -4f);
            Close();
            onResolved?.Invoke(gained > 0 ? $"余烬回温 +{gained} HP · 弹药补满" : "状态已满 · 弹药补满");
        };
        _hotkeyActions.Add(doRest);

        row.AddChild(MakeActionCard(
            glyph: "炎",
            accent: new Color("#ff7e29"),
            title: "围炉休整",
            desc: $"在冷灰与余火间包扎伤势。\n回复 3 点生命（当前 {player.Health.CurrentHp}/{player.Health.MaxHp}）并补满全部备弹。",
            buttonText: "[1] 休整回血",
            onClick: doRest));

        // 选项 2：余烬铸魂（武器强化 + 质变改造二选一！）
        Action openForge = () => ShowCampfireWeaponSelect(player, relics, onResolved);
        _hotkeyActions.Add(openForge);

        row.AddChild(MakeActionCard(
            glyph: "铸",
            accent: new Color("#ffd166"),
            title: "余烬铸魂",
            desc: "将武装投入炉火重铸！\n任选一件武装强化 +1 级，并立刻解锁二选一【机制质变改造】！",
            buttonText: "[2] 铸造质变",
            onClick: openForge));
    }

    private void ShowCampfireWeaponSelect(PlayerController player, RelicRuntime relics, Action<string> onResolved)
    {
        ResetContent(new Vector2(560, 236), GothicUiTheme.PanelEmber(14, 12));
        AddHeader("◆ 选择要重铸的武装 ◆", "升级伤害 + 解锁专属机制质变改造", GothicUiTheme.TextGold);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 10);
        _content.AddChild(row);

        var weapons = new (string Id, string Name, string Glyph, Color Col, int Lv, string Role)[]
        {
            ("m4a1", "M4A1 步枪", "枪", new Color("#ff7e29"), player.GetEffectiveGunLevel("m4a1"), "穿甲余烬弹 / 爆裂榴弹匣"),
            ("pistol", "USP-S 手枪", "铳", new Color("#7ee7ff"), player.GetEffectiveGunLevel("pistol"), "处决双连点 / 碎颅追魂弹"),
            ("knife", "M9 军用匕首", "刃", new Color("#ff4d6d"), player.GetEffectiveMeleeLevel(), "炽焰剑气波 / 瞬步背刺")
        };

        for (int i = 0; i < weapons.Length; i++)
        {
            var w = weapons[i];
            int keyNum = i + 1;
            var curMod = relics.GetWeaponMod(w.Id);
            string modNote = curMod == WeaponModId.None
                ? $"可选改造：\n{w.Role}"
                : $"已装改造：{RelicCatalog.GetWeaponMod(curMod)?.DisplayName}\n可再次强化或切换分支";

            Action pickWeapon = () => ShowCampfireModSelect(player, relics, w.Id, w.Name, onResolved);
            _hotkeyActions.Add(pickWeapon);

            row.AddChild(MakeActionCard(
                glyph: w.Glyph,
                accent: w.Col,
                title: $"{w.Name}  Lv.{w.Lv}",
                desc: $"伤害提升至 Lv.{w.Lv + 1}\n{modNote}",
                buttonText: $"[{keyNum}] 投入炉火",
                onClick: pickWeapon,
                cardWidth: 168));
        }

        _cancelAction = () => ShowCampfireChoice(player, relics, onResolved);
        var backRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _content.AddChild(backRow);
        var backBtn = GothicUiTheme.CreateGothicButton("[Esc] 返回篝火选项", 8);
        backBtn.CustomMinimumSize = new Vector2(130, 20);
        backBtn.Pressed += _cancelAction;
        backRow.AddChild(backBtn);
    }

    private void ShowCampfireModSelect(PlayerController player, RelicRuntime relics, string weaponId, string weaponName, Action<string> onResolved)
    {
        var mods = RelicCatalog.GetModsForWeapon(weaponId);
        ResetContent(new Vector2(492, 236), GothicUiTheme.PanelEmber(14, 12));
        AddHeader($"◆ {weaponName} · 质变分支二选一 ◆", "重铸同时提升武器等级 +1，彻底改变战斗手感", GothicUiTheme.TextGold);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 14);
        _content.AddChild(row);

        for (int i = 0; i < mods.Count; i++)
        {
            var mod = mods[i];
            int keyNum = i + 1;
            bool isEquipped = relics.GetWeaponMod(weaponId) == mod.Id;

            int curLv = weaponId == "knife" ? player.GetEffectiveMeleeLevel() : player.GetEffectiveGunLevel(weaponId);
            Action apply = () =>
            {
                int newLv = weaponId == "knife"
                    ? player.UpgradeMeleeInRun(1)
                    : player.UpgradeGunInRun(weaponId, 1);
                player.RefillAmmo(45);
                relics.SetWeaponMod(weaponId, mod.Id);
                AudioManager.Instance?.PlaySfx("stage_clear", 0.05f, -5f);
                Close();
                onResolved?.Invoke($"{weaponName} Lv.{newLv} · [{mod.DisplayName}] 铸成!");
            };
            _hotkeyActions.Add(apply);

            row.AddChild(MakeActionCard(
                glyph: "改",
                accent: mod.AccentColor,
                title: isEquipped ? $"{mod.DisplayName}（已装备）" : mod.DisplayName,
                desc: $"{mod.ShortTag}\n\n{mod.Description}",
                buttonText: isEquipped ? $"[{keyNum}] 强铸 Lv.{curLv + 1}（保留）" : $"[{keyNum}] 铭刻并升至 Lv.{curLv + 1}",
                onClick: apply,
                cardWidth: 214));
        }

        _cancelAction = () => ShowCampfireWeaponSelect(player, relics, onResolved);
        var backRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _content.AddChild(backRow);
        var backBtn = GothicUiTheme.CreateGothicButton("[Esc] 换一把武器", 8);
        backBtn.CustomMinimumSize = new Vector2(120, 20);
        backBtn.Pressed += _cancelAction;
        backRow.AddChild(backBtn);
    }

    // ==================== 3. 碎片化暗黑奇遇事件 (?) ====================
    public void ShowEventChoice(
        DungeonEventDef ev,
        Func<int, bool> canChoose,
        Func<int, (string ResultText, bool KeepModalClosed)> resolveOption,
        Action onFinished)
    {
        ResetContent(new Vector2(476, 268), GothicUiTheme.PanelGothic(16, 12));

        // 顶部：左侧占位画框（后续可无缝替换为 flat-color-v3 事件插画）+ 右侧标题与叙述
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 12);
        _content.AddChild(topRow);

        var artPlaceholder = MakeGlyphTile(ev.Glyph, ev.BannerColor, 64, fontSize: 26);
        topRow.AddChild(artPlaceholder);

        var storyCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        storyCol.AddThemeConstantOverride("separation", 4);
        topRow.AddChild(storyCol);

        var titleLbl = new Label { Text = $"◆ {ev.Title} ◆" };
        GothicUiTheme.StyleLabel(titleLbl, 14, ev.BannerColor, 3);
        storyCol.AddChild(titleLbl);

        var subLbl = new Label { Text = ev.Subtitle };
        GothicUiTheme.StyleLabel(subLbl, 9, GothicUiTheme.TextMuted, 1);
        storyCol.AddChild(subLbl);

        var bodyLbl = new Label
        {
            Text = ev.Narrative,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        GothicUiTheme.StyleLabel(bodyLbl, 10, GothicUiTheme.TextPrimary, 1);
        storyCol.AddChild(bodyLbl);

        var sep = new ColorRect { CustomMinimumSize = new Vector2(0, 1), Color = new Color("#4c3e66", 0.65f) };
        _content.AddChild(sep);

        var optCol = new VBoxContainer();
        optCol.AddThemeConstantOverride("separation", 6);
        _content.AddChild(optCol);

        for (int i = 0; i < ev.Options.Count; i++)
        {
            int idx = i;
            var opt = ev.Options[idx];
            bool allowed = canChoose == null || canChoose(idx);

            Action trigger = () =>
            {
                if (!allowed) return;
                var (resText, openedFollowupModal) = resolveOption(idx);
                if (openedFollowupModal)
                    return; // 例如奇遇触发了 3 选 1 遗物界面，已无缝接管弹窗
                ShowEventOutcome(ev, resText, onFinished);
            };
            _hotkeyActions.Add(trigger);

            var btn = GothicUiTheme.CreateGothicButton($"[{idx + 1}] {opt.Label}   —   {opt.CostHint}", 9, accentEmber: idx == 0 && allowed);
            btn.CustomMinimumSize = new Vector2(0, 28);
            btn.Disabled = !allowed;
            if (!allowed)
                btn.Modulate = new Color(0.62f, 0.58f, 0.70f, 0.72f);
            btn.Pressed += trigger;
            optCol.AddChild(btn);
        }
    }

    private void ShowEventOutcome(DungeonEventDef ev, string resultText, Action onFinished)
    {
        ResetContent(new Vector2(416, 174), GothicUiTheme.PanelGothic(16, 14));
        AddHeader($"◆ {ev.Title} ◆", "抉择已落定", ev.BannerColor);

        var resLbl = new Label
        {
            Text = resultText,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        GothicUiTheme.StyleLabel(resLbl, 11, Colors.White, 2);
        _content.AddChild(resLbl);

        Action done = () =>
        {
            Close();
            onFinished?.Invoke();
        };
        _cancelAction = done;
        _hotkeyActions.Add(done);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _content.AddChild(btnRow);
        var okBtn = GothicUiTheme.CreateGothicButton("[Space] 继续前行", 10, accentEmber: true);
        okBtn.CustomMinimumSize = new Vector2(128, 28);
        okBtn.Pressed += done;
        btnRow.AddChild(okBtn);
    }

    // ==================== 内部 UI 构建小工具 ====================
    private void AddHeader(string title, string subtitle, Color titleColor)
    {
        var titleLbl = new Label { Text = title, HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleLabel(titleLbl, 14, titleColor, 3);
        _content.AddChild(titleLbl);

        if (!string.IsNullOrEmpty(subtitle))
        {
            var subLbl = new Label { Text = subtitle, HorizontalAlignment = HorizontalAlignment.Center };
            GothicUiTheme.StyleLabel(subLbl, 9, GothicUiTheme.TextMuted, 1);
            _content.AddChild(subLbl);
        }
    }

    private PanelContainer MakeActionCard(
        string glyph,
        Color accent,
        string title,
        string desc,
        string buttonText,
        Action onClick,
        float cardWidth = 204f)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(cardWidth, 146) };
        panel.AddThemeStyleboxOverride("panel", MakeAccentCardStyle(accent));

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        panel.AddChild(col);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 8);
        col.AddChild(head);

        head.AddChild(MakeGlyphTile(glyph, accent, 28));
        var tLbl = new Label { Text = title, VerticalAlignment = VerticalAlignment.Center };
        GothicUiTheme.StyleLabel(tLbl, 11, Colors.White, 2);
        head.AddChild(tLbl);

        var dLbl = new Label
        {
            Text = desc,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        GothicUiTheme.StyleLabel(dLbl, 9, GothicUiTheme.TextPrimary, 1);
        col.AddChild(dLbl);

        var btn = GothicUiTheme.CreateGothicButton(buttonText, 9, accentEmber: true);
        btn.CustomMinimumSize = new Vector2(0, 24);
        btn.Pressed += onClick;
        col.AddChild(btn);

        return panel;
    }

    private static PanelContainer MakeGlyphTile(string glyph, Color accent, int size, int fontSize = 15)
    {
        var box = new PanelContainer { CustomMinimumSize = new Vector2(size, size) };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(accent.R * 0.24f, accent.G * 0.22f, accent.B * 0.28f, 0.94f),
            BorderColor = accent,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3
        };
        box.AddThemeStyleboxOverride("panel", style);

        var lbl = new Label
        {
            Text = glyph,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        GothicUiTheme.StyleLabel(lbl, fontSize, Colors.White, 2);
        box.AddChild(lbl);
        return box;
    }

    private static StyleBoxFlat MakeAccentCardStyle(Color accent) => new()
    {
        BgColor = new Color(0.08f, 0.06f, 0.13f, 0.94f),
        BorderColor = new Color(accent.R, accent.G, accent.B, 0.72f),
        BorderWidthLeft = 1,
        BorderWidthRight = 1,
        BorderWidthTop = 2,
        BorderWidthBottom = 1,
        CornerRadiusTopLeft = 4,
        CornerRadiusTopRight = 4,
        CornerRadiusBottomLeft = 4,
        CornerRadiusBottomRight = 4,
        ContentMarginLeft = 9,
        ContentMarginRight = 9,
        ContentMarginTop = 8,
        ContentMarginBottom = 8
    };
}
