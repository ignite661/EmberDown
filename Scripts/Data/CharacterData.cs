using Godot;

namespace EmberDown.Data;

/// <summary>
/// 可选角色数据定义：
/// 统一三槽武装架构（主武器 + 副武器 + 特殊武器）+ 专属闪避与被动，
/// 同时预留角色高清海报路径（PosterPath）与动态像素立绘回退（IdleSheetPath）。
/// </summary>
public class CharacterData
{
    public string Id { get; set; } = "ash";
    public string DisplayName { get; set; } = "灰烬";
    public string RoleTag { get; set; } = "均衡";
    public string Tagline { get; set; } = "进退有度的武装行者。";

    public int BaseMaxHp { get; set; } = 100;
    public string DashName { get; set; } = "战术翻滚";
    public string PassiveTitle { get; set; } = "快刀断换";
    public string PassiveDesc { get; set; } = "特殊近战可随时打断换弹，应对突发近身。";

    // 统一三槽位：主武器 / 副武器 / 特殊武器
    public string PrimaryWeaponName { get; set; } = "M4A1 步枪";
    public string PrimaryWeaponDesc { get; set; } = "全自动连发 · 高射速火力压制";
    public string PrimaryWeaponIcon { get; set; } = "icon_m4a1.png";
    public string PrimaryWeaponId { get; set; } = "m4a1";

    public string SecondaryWeaponName { get; set; } = "USP-S 消音手枪";
    public string SecondaryWeaponDesc { get; set; } = "无限备弹 · 高爆头精准点射";
    public string SecondaryWeaponIcon { get; set; } = "icon_pistol.png";
    public string SecondaryWeaponId { get; set; } = "pistol";

    public string SpecialWeaponName { get; set; } = "M9 军用匕首";
    public string SpecialWeaponDesc { get; set; } = "常驻快刀 · 高暴击强击退";
    public string SpecialWeaponIcon { get; set; } = "icon_knife.png";

    // 视觉展示资产
    public string AvatarIcon { get; set; } = "icon_hero_avatar.png";
    public string PosterPath { get; set; } = "res://Assets/Sprites/UI/Posters/poster_ash.png";
    public string IdleSheetPath { get; set; } = "res://Assets/Sprites/Player/Showcase/ember_hunter_idle6_sheet.png";
    public int IdleFrameCount { get; set; } = 6;
    public Color AccentColor { get; set; } = new("#ff7e29");

    public bool IsPlayable { get; set; } = true;
    public string LockedHint { get; set; } = "";
}
