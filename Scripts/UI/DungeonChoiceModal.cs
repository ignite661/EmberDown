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
            Color = new Color(0.02f, 0.024f, 0.052f, 0.84f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_backdrop);

        _center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _backdrop.AddChild(_center);

        _card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(560, 260),
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        _card.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelModalVeil(20, 16));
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
        ResetContent(new Vector2(588, 286), GothicUiTheme.PanelModalVeil(20, 16));

        AddHeader(title, subtitle, new Color("#f6d294"));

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
            GothicUiTheme.StyleCinemaLabel(nameLbl, 11, relic.Rarity == RelicRarity.Cursed ? new Color("#ff6882") : new Color("#f2ece4"), glyphSpacing: 1);
            metaCol.AddChild(nameLbl);

            string rarityTag = relic.Rarity switch
            {
                RelicRarity.Cursed => $"诅咒 · {relic.CategoryLabel}",
                RelicRarity.Rare => $"稀有 · {relic.CategoryLabel}",
                _ => $"常规 · {relic.CategoryLabel}"
            };
            var tagLbl = new Label { Text = rarityTag };
            GothicUiTheme.StyleCinemaLabel(tagLbl, 8, relic.AccentColor, glyphSpacing: 1);
            metaCol.AddChild(tagLbl);

            // 机制效果描述
            var descLbl = new Label
            {
                Text = relic.Description,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill
            };
            GothicUiTheme.StyleCinemaLabel(descLbl, 9, new Color("#e2dad0"), glyphSpacing: 0);
            col.AddChild(descLbl);

            // 碎片化世界观短句
            var quoteLbl = new Label
            {
                Text = relic.FlavorQuote,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            GothicUiTheme.StyleCinemaLabel(quoteLbl, 8, new Color("#9f99ac"), glyphSpacing: 0);
            col.AddChild(quoteLbl);

            var btn = GothicUiTheme.CreateGothicButton($"[{keyNum}] 携入行囊", 9, accentEmber: relic.Rarity != RelicRarity.Cursed, glyphSpacing: 2);
            btn.CustomMinimumSize = new Vector2(0, 25);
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
        ResetContent(new Vector2(476, 238), GothicUiTheme.PanelModalVeil(20, 16));
        AddHeader("余烬篝火", "在下一场血战前，择一赐福", new Color("#f6ba72"));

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
        ResetContent(new Vector2(566, 250), GothicUiTheme.PanelModalVeil(20, 16));
        AddHeader("选择要重铸的武装", "升级伤害 · 解锁专属机制质变改造", new Color("#f6d294"));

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
        ResetContent(new Vector2(502, 250), GothicUiTheme.PanelModalVeil(20, 16));
        AddHeader($"{weaponName} · 质变分支", "重铸同时提升武器等级 +1，彻底改变战斗手感", new Color("#f6d294"));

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
        ResetContent(new Vector2(486, 276), GothicUiTheme.PanelModalVeil(22, 16));

        // 顶部：左侧占位画框（后续可无缝替换为 flat-color-v3 事件插画）+ 右侧标题与叙述
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 12);
        _content.AddChild(topRow);

        var artPlaceholder = MakeGlyphTile(ev.Glyph, ev.BannerColor, 64, fontSize: 26);
        topRow.AddChild(artPlaceholder);

        var storyCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        storyCol.AddThemeConstantOverride("separation", 4);
        topRow.AddChild(storyCol);

        var titleLbl = new Label { Text = ev.Title };
        GothicUiTheme.StyleCinemaLabel(titleLbl, 14, ev.BannerColor, glyphSpacing: 3);
        storyCol.AddChild(titleLbl);

        var subLbl = new Label { Text = ev.Subtitle };
        GothicUiTheme.StyleCinemaLabel(subLbl, 9, new Color("#a8a2b4"), glyphSpacing: 1);
        storyCol.AddChild(subLbl);

        var bodyLbl = new Label
        {
            Text = ev.Narrative,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        GothicUiTheme.StyleCinemaLabel(bodyLbl, 10, new Color("#e6dfd6"), glyphSpacing: 0);
        storyCol.AddChild(bodyLbl);

        _content.AddChild(GothicUiTheme.CreateCenterDivider(360f, 8f));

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
        ResetContent(new Vector2(424, 186), GothicUiTheme.PanelModalVeil(20, 16));
        AddHeader(ev.Title, "抉择已落定", ev.BannerColor);

        var resLbl = new Label
        {
            Text = resultText,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        GothicUiTheme.StyleCinemaLabel(resLbl, 11, new Color("#f2ece4"), glyphSpacing: 1);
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
        var okBtn = GothicUiTheme.CreateGothicButton("[Space] 继续前行", 10, accentEmber: true, glyphSpacing: 2);
        okBtn.CustomMinimumSize = new Vector2(132, 28);
        okBtn.Pressed += done;
        btnRow.AddChild(okBtn);
    }

    // ==================== 内部 UI 构建小工具 ====================
    private void AddHeader(string title, string subtitle, Color titleColor)
    {
        string cleanTitle = title.Replace("◆", "").Trim();
        var titleLbl = new Label { Text = cleanTitle, HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleCinemaLabel(titleLbl, 14, titleColor, glyphSpacing: 4);
        _content.AddChild(titleLbl);

        _content.AddChild(GothicUiTheme.CreateCenterDivider(240f, 8f));

        if (!string.IsNullOrEmpty(subtitle))
        {
            var subLbl = new Label { Text = subtitle, HorizontalAlignment = HorizontalAlignment.Center };
            GothicUiTheme.StyleCinemaLabel(subLbl, 9, new Color("#aea7b8"), glyphSpacing: 1);
            _content.AddChild(subLbl);
        }
    }

    // ==================== 4. 稀世「神谕圣堂」巨额神谕恩赐（3 选 1 超级质变！） ====================
    public void ShowOracleBlessing(
        PlayerController player,
        RelicRuntime relics,
        Action<int> addCoins,
        Action<string> onResolved)
    {
        ResetContent(new Vector2(582, 272), GothicUiTheme.PanelModalVeil(20, 16));
        AddHeader("神谕圣堂", "「众生于深渊平视星辰；余烬者，自掌命运」", new Color("#ffe08a"));

        var quote = new Label
        {
            Text = "Per me si va nella città dolente  ·  神谕三赐，择一铭刻",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleCinemaLabel(quote, 8, new Color("#cbb696", 0.72f), glyphSpacing: 1, useCinzel: true);
        _content.AddChild(quote);

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 10);
        _content.AddChild(row);

        // 恩赐 1：双生星辰启示 —— 直接连得 2 件高共鸣质变遗物！
        Action pickTwinRelics = () =>
        {
            var rolled = relics.RollRelicChoices(2, allowCurse: false);
            var names = new List<string>();
            foreach (var r in rolled)
            {
                relics.AddRelic(r.Id, player);
                names.Add(r.DisplayName);
            }
            if (names.Count == 0)
            {
                addCoins?.Invoke(24);
                AudioManager.Instance?.PlaySfx("starmap_select_hell", 0.03f, -5f);
                Close();
                onResolved?.Invoke("神谕赐金 +24 G");
                return;
            }
            AudioManager.Instance?.PlaySfx("starmap_select_hell", 0.03f, -4.5f);
            Close();
            onResolved?.Invoke($"神谕双星降临：获得【{string.Join("】+【", names)}】！");
        };
        _hotkeyActions.Add(pickTwinRelics);
        row.AddChild(MakeActionCard(
            glyph: "星",
            accent: new Color("#ffe08a"),
            title: "双生星辰启示",
            desc: "神谕直接赐予 2 件同流派高共鸣质变遗物，瞬间让当前构筑跨阶成型。",
            buttonText: "[1] 承接双遗物",
            onClick: pickTwinRelics,
            cardWidth: 174f));

        // 恩赐 2：熔炉圣火双阶 —— 主副双枪同时升级 + 全血全弹痊愈！
        Action pickTwinForge = () =>
        {
            int lv1 = player.UpgradeGunInRun("m4a1", 1);
            int lv2 = player.UpgradeGunInRun("pistol", 1);
            player.Health.IncreaseMaxHp(1, healGained: true);
            player.Health.Heal(player.Health.MaxHp);
            player.RefillAmmo(999);
            AudioManager.Instance?.PlaySfx("starmap_select_hell", 0.03f, -4.5f);
            Close();
            onResolved?.Invoke($"圣火重铸：M4A1 Lv.{lv1} & USP-S Lv.{lv2} · 全满痊愈！");
        };
        _hotkeyActions.Add(pickTwinForge);
        row.AddChild(MakeActionCard(
            glyph: "铸",
            accent: new Color("#ff9848"),
            title: "圣火双阶重铸",
            desc: "主副双枪同时升阶 +1，最大生命 +1 且完全回复至满血、补满全部备弹。",
            buttonText: "[2] 圣火重铸",
            onClick: pickTwinForge,
            cardWidth: 174f));

        // 恩赐 3：舍望血契 —— 压血换取 强力遗物 + 匕首升阶 + 18G 巨额赏金！
        Action pickBloodPact = () =>
        {
            int targetHp = Math.Min(player.Health.CurrentHp, 2);
            int hpLoss = Math.Max(0, player.Health.CurrentHp - targetHp);
            if (hpLoss > 0)
                player.Health.LoseHpDirect(hpLoss, minRemain: 1);

            int meleeLv = player.UpgradeMeleeInRun(1);
            addCoins?.Invoke(18);
            var cursed = relics.RollRelicChoices(1, allowCurse: true, onlyCurse: true);
            if (cursed.Count == 0)
                cursed = relics.RollRelicChoices(1, allowCurse: true);

            string relicNote = "";
            if (cursed.Count > 0)
            {
                relics.AddRelic(cursed[0].Id, player);
                relicNote = $" + 【{cursed[0].DisplayName}】";
            }

            AudioManager.Instance?.PlaySfx("starmap_star_elite", 0.02f, -4f);
            Close();
            onResolved?.Invoke($"舍望血契达成！近战 Lv.{meleeLv}{relicNote} + 18 G");
        };
        _hotkeyActions.Add(pickBloodPact);
        row.AddChild(MakeActionCard(
            glyph: "契",
            accent: new Color("#ff4d6d"),
            title: "舍望血契",
            desc: "将当前生命压至 2 HP，换取近战武器 +1 阶、1 件高阶/诅咒遗物与 +18 G 巨额赏金。",
            buttonText: "[3] 缔结血契",
            onClick: pickBloodPact,
            cardWidth: 174f));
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
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(cardWidth, 148) };
        panel.AddThemeStyleboxOverride("panel", MakeAccentCardStyle(accent));

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        panel.AddChild(col);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 8);
        col.AddChild(head);

        head.AddChild(MakeGlyphTile(glyph, accent, 28));
        var tLbl = new Label { Text = title, VerticalAlignment = VerticalAlignment.Center };
        GothicUiTheme.StyleCinemaLabel(tLbl, 11, new Color("#f2ece4"), glyphSpacing: 1);
        head.AddChild(tLbl);

        var dLbl = new Label
        {
            Text = desc,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        GothicUiTheme.StyleCinemaLabel(dLbl, 9, new Color("#dad2c8"), glyphSpacing: 0);
        col.AddChild(dLbl);

        var btn = GothicUiTheme.CreateGothicButton(buttonText, 9, accentEmber: true, glyphSpacing: 1);
        btn.CustomMinimumSize = new Vector2(0, 25);
        btn.Pressed += onClick;
        col.AddChild(btn);

        return panel;
    }

    private static PanelContainer MakeGlyphTile(string glyph, Color accent, int size, int fontSize = 15)
    {
        var box = new PanelContainer
        {
            CustomMinimumSize = new Vector2(size, size),
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        var frame = GothicUiTheme.PanelSlotFrame(selected: false, pad: 2);
        frame.ModulateColor = new Color(
            Mathf.Lerp(0.82f, accent.R, 0.55f),
            Mathf.Lerp(0.80f, accent.G, 0.55f),
            Mathf.Lerp(0.86f, accent.B, 0.55f),
            1f);
        box.AddThemeStyleboxOverride("panel", frame);

        var lbl = new Label
        {
            Text = glyph,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        GothicUiTheme.StyleCinemaLabel(lbl, fontSize, new Color("#f6efe4"), glyphSpacing: 0);
        box.AddChild(lbl);
        return box;
    }

    private static StyleBoxFlat MakeAccentCardStyle(Color accent) =>
        GothicUiTheme.PanelObsidianFrame(
            new Color(accent.R, accent.G, accent.B, 0.58f),
            padX: 10,
            padY: 9,
            bgAlpha: 0.90f,
            topBorderWidth: 2);
}
