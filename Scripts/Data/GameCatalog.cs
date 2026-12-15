using System.Collections.Generic;
using Godot;
using Godot.Collections;

namespace EmberDown.Data;

/// <summary>
/// 统一数据目录：内置 MVP 完整武器、怪物与 5 关数值表，
/// 并支持在 Data/ 目录下放入同名 .tres 资源直接覆盖配置。
/// </summary>
public static class GameCatalog
{
    private static bool _initialized;

    public static readonly List<GunData> Guns = new();
    public static readonly System.Collections.Generic.Dictionary<string, GunData> GunMap = new();
    public static readonly System.Collections.Generic.Dictionary<string, EnemyData> EnemyMap = new();
    public static readonly List<StageData> Stages = new();
    public static readonly List<CharacterData> Characters = new();
    public static readonly System.Collections.Generic.Dictionary<string, CharacterData> CharacterMap = new();
    public static MeleeData DefaultMelee { get; private set; }

    public static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        InitWeapons();
        InitCharacters();
        InitEnemies();
        InitStages();
    }

    private static T TryLoadOrDefault<T>(string path, T fallback) where T : Resource
    {
        if (ResourceLoader.Exists(path))
        {
            var loaded = ResourceLoader.Load<T>(path);
            if (loaded != null) return loaded;
        }
        return fallback;
    }

    private static void InitWeapons()
    {
        DefaultMelee = TryLoadOrDefault("res://Data/Weapons/knife.tres", new MeleeData
        {
            Id = "knife",
            DisplayName = "M9 军用匕首",
            Description = "军用M9刺刀，短距高风险高暴击（35%暴击率），强击退可打断换弹！",
            BaseDamage = 4,
            DamagePerLevel = 2,
            Cooldown = 0.30f,
            RangeX = 44f,
            DepthToleranceY = 22f,
            KnockbackForce = 215f,
            CritChance = 0.35f,
            CritMultiplier = 1.75f,
            UpgradeBaseCost = 10,
            UpgradeCostStep = 8
        });

        var pistol = TryLoadOrDefault("res://Data/Weapons/pistol.tres", new GunData
        {
            Id = "pistol",
            DisplayName = "USP-S 消音手枪",
            Description = "默认消音配枪，精准高爆头率（2.0×），备弹无限。",
            UnlockCost = 0,
            IsAutomatic = false,
            BaseDamage = 3,
            DamagePerLevel = 1,
            FireRate = 4.6f,
            MagazineSize = 12,
            MaxReserveAmmo = -1,
            ReservePerLevel = 0,
            ReloadTime = 0.95f,
            BulletSpeed = 520f,
            SpreadDegrees = 2.0f,
            KnockbackForce = 55f,
            CameraShake = 1.6f,
            CritChance = 0.25f,
            CritMultiplier = 2.0f,
            UpgradeBaseCost = 10,
            UpgradeCostStep = 8,
            ShootSfxName = "pistol",
            ReloadSfxName = "reload_pistol"
        });

        var m4a1 = TryLoadOrDefault("res://Data/Weapons/m4a1.tres", new GunData
        {
            Id = "m4a1",
            DisplayName = "M4A1 步枪",
            Description = "进阶全自动步枪，高射速强压制，需捡弹药箱补充备弹。",
            UnlockCost = 20,
            IsAutomatic = true,
            BaseDamage = 2,
            DamagePerLevel = 1,
            FireRate = 8.2f,
            MagazineSize = 28,
            MaxReserveAmmo = 150,
            ReservePerLevel = 30,
            ReloadTime = 1.3f,
            BulletSpeed = 620f,
            SpreadDegrees = 3.8f,
            KnockbackForce = 42f,
            CameraShake = 2.0f,
            CritChance = 0.12f,
            CritMultiplier = 1.5f,
            UpgradeBaseCost = 12,
            UpgradeCostStep = 10,
            ShootSfxName = "m4a1",
            ReloadSfxName = "reload_m4a1"
        });

        // 1 号主武器槽：M4A1，2 号副武器槽：USP-S
        RegisterGun(m4a1);
        RegisterGun(pistol);
    }

    private static void InitCharacters()
    {
        Characters.Clear();
        CharacterMap.Clear();

        var ash = new CharacterData
        {
            Id = "ash",
            DisplayName = "灰烬",
            RoleTag = "均衡",
            Tagline = "进退有度的武装行者。",
            BaseMaxHp = 6,
            DashName = "战术翻滚",
            PassiveTitle = "快刀断换",
            PassiveDesc = "特殊近战可瞬间打断换弹并击退贴脸目标。",
            PrimaryWeaponName = "M4A1 步枪",
            PrimaryWeaponDesc = "全自动连发 · 高射速中距压制",
            PrimaryWeaponIcon = "icon_m4a1.png",
            PrimaryWeaponId = "m4a1",
            SecondaryWeaponName = "USP-S 手枪",
            SecondaryWeaponDesc = "无限备弹 · 精准高爆头点射",
            SecondaryWeaponIcon = "icon_pistol.png",
            SecondaryWeaponId = "pistol",
            SpecialWeaponName = "M9 匕首",
            SpecialWeaponDesc = "常驻快刀 · 35% 高暴击强击退",
            SpecialWeaponIcon = "icon_knife.png",
            AvatarIcon = "icon_hero_avatar.png",
            PosterPath = "res://Assets/Sprites/UI/Posters/poster_ash.png",
            IdleSheetPath = "res://Assets/Sprites/Player/Showcase/ember_hunter_idle6_sheet.png",
            IdleFrameCount = 6,
            AccentColor = new Color("#ff7e29"),
            IsPlayable = true
        };

        var swordsman = new CharacterData
        {
            Id = "swordsman",
            DisplayName = "剑士",
            RoleTag = "机动 · 近战",
            Tagline = "以疾步与锋刃撕开阵型。",
            BaseMaxHp = 5,
            DashName = "疾影滑步",
            PassiveTitle = "连斩势能",
            PassiveDesc = "高速近身爆发，闪避后短时强化下一次斩击。",
            PrimaryWeaponName = "长剑",
            PrimaryWeaponDesc = "快速多段连斩 · 宽幅近战主力",
            PrimaryWeaponIcon = "icon_char_swordsman_w1.png",
            PrimaryWeaponId = "",
            SecondaryWeaponName = "投刃",
            SecondaryWeaponDesc = "中距牵制 · 补足远程压制",
            SecondaryWeaponIcon = "icon_char_swordsman_w2.png",
            SecondaryWeaponId = "",
            SpecialWeaponName = "居合斩",
            SpecialWeaponDesc = "突进穿刺 · 高暴击破阵技",
            SpecialWeaponIcon = "icon_char_swordsman_w3.png",
            AvatarIcon = "icon_char_swordsman.png",
            PosterPath = "res://Assets/Sprites/UI/Posters/poster_swordsman.png",
            IdleSheetPath = "res://Assets/Sprites/Player/Showcase/swordsman_idle6_sheet.png",
            IdleFrameCount = 6,
            AccentColor = new Color("#68c2ff"),
            IsPlayable = false,
            LockedHint = "即将实装"
        };

        var slot3 = new CharacterData
        {
            Id = "locked_3",
            DisplayName = "???",
            RoleTag = "未解锁",
            Tagline = "尚未现身的行者。",
            BaseMaxHp = 0,
            DashName = "—",
            PassiveTitle = "未知",
            PassiveDesc = "该角色槽位尚未开启。",
            PrimaryWeaponName = "???",
            PrimaryWeaponDesc = "主武器槽位",
            PrimaryWeaponIcon = "icon_char_locked.png",
            SecondaryWeaponName = "???",
            SecondaryWeaponDesc = "副武器槽位",
            SecondaryWeaponIcon = "icon_char_locked.png",
            SpecialWeaponName = "???",
            SpecialWeaponDesc = "特殊武器槽位",
            SpecialWeaponIcon = "icon_char_locked.png",
            AvatarIcon = "icon_char_locked.png",
            PosterPath = "",
            IdleSheetPath = "",
            AccentColor = new Color("#6e6580"),
            IsPlayable = false,
            LockedHint = "尚未开启"
        };

        var slot4 = new CharacterData
        {
            Id = "locked_4",
            DisplayName = "???",
            RoleTag = "未解锁",
            Tagline = "尚未现身的行者。",
            BaseMaxHp = 0,
            DashName = "—",
            PassiveTitle = "未知",
            PassiveDesc = "该角色槽位尚未开启。",
            PrimaryWeaponName = "???",
            PrimaryWeaponDesc = "主武器槽位",
            PrimaryWeaponIcon = "icon_char_locked.png",
            SecondaryWeaponName = "???",
            SecondaryWeaponDesc = "副武器槽位",
            SecondaryWeaponIcon = "icon_char_locked.png",
            SpecialWeaponName = "???",
            SpecialWeaponDesc = "特殊武器槽位",
            SpecialWeaponIcon = "icon_char_locked.png",
            AvatarIcon = "icon_char_locked.png",
            PosterPath = "",
            IdleSheetPath = "",
            AccentColor = new Color("#6e6580"),
            IsPlayable = false,
            LockedHint = "尚未开启"
        };

        foreach (var ch in new[] { ash, swordsman, slot3, slot4 })
        {
            Characters.Add(ch);
            CharacterMap[ch.Id] = ch;
        }
    }

    public static CharacterData GetCharacter(string id)
    {
        EnsureInitialized();
        if (!string.IsNullOrEmpty(id) && CharacterMap.TryGetValue(id, out var ch))
            return ch;
        return Characters[0];
    }

    private static void RegisterGun(GunData gun)
    {
        Guns.Add(gun);
        GunMap[gun.Id] = gun;
    }

    private static void InitEnemies()
    {
        var zombie = TryLoadOrDefault("res://Data/Enemies/zombie_melee.tres", new EnemyData
        {
            Id = "zombie_melee",
            DisplayName = "血墓剑骸",
            AiType = EnemyAiType.MeleeChase,
            BaseMaxHp = 10,
            BaseDamage = 1,
            MoveSpeed = 60f,
            AttackRange = 38f,
            AttackCooldown = 1.20f,
            CoinDropMin = 1,
            CoinDropMax = 2,
            HealthDropChance = 0.08f,
            AmmoDropChance = 0.28f,
            IsBoss = false,
            VisualScale = 1.65f
        });

        var skeleton = TryLoadOrDefault("res://Data/Enemies/skeleton_ranged.tres", new EnemyData
        {
            Id = "skeleton_ranged",
            DisplayName = "灰烬死灵",
            AiType = EnemyAiType.RangedKite,
            BaseMaxHp = 8,
            BaseDamage = 1,
            MoveSpeed = 48f,
            AttackRange = 195f,
            AttackCooldown = 1.80f,
            ProjectileSpeed = 205f,
            CoinDropMin = 1,
            CoinDropMax = 2,
            HealthDropChance = 0.10f,
            AmmoDropChance = 0.34f,
            IsBoss = false,
            VisualScale = 1.65f
        });

        var boss = TryLoadOrDefault("res://Data/Enemies/brute_boss.tres", new EnemyData
        {
            Id = "brute_boss",
            DisplayName = "守棺苦行王",
            AiType = EnemyAiType.CoffinKingBoss,
            BaseMaxHp = 110,
            BaseDamage = 1,
            MoveSpeed = 52f,
            AttackRange = 76f,
            AttackCooldown = 1.30f,
            CoinDropMin = 10,
            CoinDropMax = 14,
            HealthDropChance = 0.85f,
            AmmoDropChance = 0.90f,
            IsBoss = true,
            VisualScale = 0.84f
        });

        var hound = TryLoadOrDefault("res://Data/Enemies/hell_hound.tres", new EnemyData
        {
            Id = "hell_hound",
            DisplayName = "血月狂战魔",
            AiType = EnemyAiType.FastPouncer,
            BaseMaxHp = 8,
            BaseDamage = 1,
            MoveSpeed = 90f,
            AttackRange = 46f,
            AttackCooldown = 1.15f,
            CoinDropMin = 1,
            CoinDropMax = 2,
            HealthDropChance = 0.08f,
            AmmoDropChance = 0.30f,
            IsBoss = false,
            VisualScale = 0.92f
        });

        var bell = TryLoadOrDefault("res://Data/Enemies/bell_penitent.tres", new EnemyData
        {
            Id = "bell_penitent",
            DisplayName = "吊钟苦刑徒",
            AiType = EnemyAiType.BellGuard,
            BaseMaxHp = 14,
            BaseDamage = 2,
            MoveSpeed = 44f,
            AttackRange = 54f,
            AttackCooldown = 1.65f,
            CoinDropMin = 2,
            CoinDropMax = 3,
            HealthDropChance = 0.14f,
            AmmoDropChance = 0.35f,
            IsBoss = false,
            VisualScale = 1.65f
        });

        var cage = TryLoadOrDefault("res://Data/Enemies/cinder_cage.tres", new EnemyData
        {
            Id = "cinder_cage",
            DisplayName = "衔火殉道笼",
            AiType = EnemyAiType.VolatileCage,
            BaseMaxHp = 5,
            BaseDamage = 1,
            MoveSpeed = 82f,
            AttackRange = 44f,
            AttackCooldown = 1.30f,
            CoinDropMin = 1,
            CoinDropMax = 2,
            HealthDropChance = 0.08f,
            AmmoDropChance = 0.30f,
            IsBoss = false,
            VisualScale = 1.65f
        });

        var seraph = TryLoadOrDefault("res://Data/Enemies/flayer_seraph.tres", new EnemyData
        {
            Id = "flayer_seraph",
            DisplayName = "千眼裂骸鞭魔",
            AiType = EnemyAiType.WhipFlayer,
            BaseMaxHp = 9,
            BaseDamage = 1,
            MoveSpeed = 56f,
            AttackRange = 102f,
            AttackCooldown = 1.85f,
            CoinDropMin = 1,
            CoinDropMax = 2,
            HealthDropChance = 0.10f,
            AmmoDropChance = 0.35f,
            IsBoss = false,
            VisualScale = 1.65f
        });

        EnemyMap[zombie.Id] = zombie;
        EnemyMap[skeleton.Id] = skeleton;
        EnemyMap[hound.Id] = hound;
        EnemyMap[boss.Id] = boss;
        EnemyMap[bell.Id] = bell;
        EnemyMap[cage.Id] = cage;
        EnemyMap[seraph.Id] = seraph;
    }

    private static WaveEntry Wave(string enemyId, int count, float interval = 0.65f, bool bothSides = true)
    {
        return new WaveEntry
        {
            EnemyId = enemyId,
            Count = count,
            SpawnInterval = interval,
            SpawnFromBothSides = bothSides
        };
    }

    private static EncounterData Encounter(float triggerX, string banner, params WaveEntry[] waves)
    {
        var enc = new EncounterData { TriggerX = triggerX, BannerText = banner };
        foreach (var w in waves)
            enc.Waves.Add(w);
        return enc;
    }

    private static void InitStages()
    {
        Stages.Add(TryLoadOrDefault("res://Data/Stages/stage_01.tres", new StageData
        {
            StageNumber = 1,
            StageName = "1-1 余烬入口",
            CorridorLength = 1500f,
            EnemyHpMultiplier = 1.0f,
            EnemyDamageMultiplier = 1.0f,
            ClearBonusCoins = 100,
            AmbientTint = new Color(1.0f, 0.98f, 0.96f),
            Encounters = new Array<EncounterData>
            {
                Encounter(420f, "第 1 战区：清理徘徊尸群",
                    Wave("zombie_melee", 4, 0.65f)),
                Encounter(1080f, "第 2 战区：灰烬哨兵与冥犬埋伏",
                    Wave("zombie_melee", 3, 0.55f),
                    Wave("hell_hound", 2, 0.75f, true),
                    Wave("skeleton_ranged", 2, 0.7f, false))
            }
        }));

        Stages.Add(TryLoadOrDefault("res://Data/Stages/stage_02.tres", new StageData
        {
            StageNumber = 2,
            StageName = "1-2 焦炭长廊",
            CorridorLength = 1900f,
            EnemyHpMultiplier = 1.25f,
            EnemyDamageMultiplier = 1.15f,
            ClearBonusCoins = 145,
            AmbientTint = new Color(1.0f, 0.93f, 0.90f),
            Encounters = new Array<EncounterData>
            {
                Encounter(420f, "第 1 战区：冥犬突袭",
                    Wave("zombie_melee", 3, 0.55f),
                    Wave("hell_hound", 2, 0.65f, true),
                    Wave("skeleton_ranged", 2, 0.7f)),
                Encounter(1040f, "第 2 战区：交叉火力",
                    Wave("zombie_melee", 4, 0.45f),
                    Wave("hell_hound", 2, 0.6f, true),
                    Wave("skeleton_ranged", 3, 0.6f)),
                Encounter(1580f, "关底首领：熔炉屠夫现身！",
                    Wave("brute_boss", 1, 0.5f, false),
                    Wave("hell_hound", 2, 0.9f, true),
                    Wave("zombie_melee", 2, 0.8f))
            }
        }));

        Stages.Add(TryLoadOrDefault("res://Data/Stages/stage_03.tres", new StageData
        {
            StageNumber = 3,
            StageName = "1-3 灰烬兵营",
            CorridorLength = 2050f,
            EnemyHpMultiplier = 1.55f,
            EnemyDamageMultiplier = 1.3f,
            ClearBonusCoins = 210,
            AmbientTint = new Color(0.95f, 0.90f, 1.0f),
            Encounters = new Array<EncounterData>
            {
                Encounter(440f, "第 1 战区：远程压制",
                    Wave("skeleton_ranged", 4, 0.55f),
                    Wave("zombie_melee", 4, 0.5f)),
                Encounter(1120f, "第 2 战区：狂潮突袭",
                    Wave("zombie_melee", 6, 0.4f),
                    Wave("skeleton_ranged", 3, 0.55f)),
                Encounter(1720f, "关底首领：熔炉屠夫与护卫！",
                    Wave("brute_boss", 1, 0.5f, false),
                    Wave("skeleton_ranged", 3, 0.7f))
            }
        }));

        Stages.Add(TryLoadOrDefault("res://Data/Stages/stage_04.tres", new StageData
        {
            StageNumber = 4,
            StageName = "1-4 黑曜深渊",
            CorridorLength = 2150f,
            EnemyHpMultiplier = 1.9f,
            EnemyDamageMultiplier = 1.5f,
            ClearBonusCoins = 290,
            AmbientTint = new Color(0.88f, 0.88f, 1.0f),
            Encounters = new Array<EncounterData>
            {
                Encounter(450f, "第 1 战区：深渊前锋",
                    Wave("zombie_melee", 6, 0.4f),
                    Wave("skeleton_ranged", 4, 0.55f)),
                Encounter(1160f, "第 2 战区：重甲压阵",
                    Wave("brute_boss", 1, 0.5f, false),
                    Wave("zombie_melee", 5, 0.5f)),
                Encounter(1820f, "关底首领：双屠夫处刑场！",
                    Wave("brute_boss", 2, 1.2f, true),
                    Wave("skeleton_ranged", 3, 0.7f))
            }
        }));

        Stages.Add(TryLoadOrDefault("res://Data/Stages/stage_05.tres", new StageData
        {
            StageNumber = 5,
            StageName = "1-5 熔核王座",
            CorridorLength = 2250f,
            EnemyHpMultiplier = 2.35f,
            EnemyDamageMultiplier = 1.75f,
            ClearBonusCoins = 420,
            AmbientTint = new Color(1.0f, 0.86f, 0.82f),
            Encounters = new Array<EncounterData>
            {
                Encounter(460f, "第 1 战区：王座外环",
                    Wave("zombie_melee", 7, 0.35f),
                    Wave("skeleton_ranged", 4, 0.5f)),
                Encounter(1200f, "第 2 战区：禁卫防线",
                    Wave("brute_boss", 1, 0.6f, false),
                    Wave("skeleton_ranged", 5, 0.45f),
                    Wave("zombie_melee", 5, 0.45f)),
                Encounter(1920f, "最终决战：熔核双煞！",
                    Wave("brute_boss", 2, 1.0f, true),
                    Wave("zombie_melee", 6, 0.5f),
                    Wave("skeleton_ranged", 3, 0.7f))
            }
        }));
    }

    public static StageData GetStage(int stageNumber)
    {
        EnsureInitialized();
        foreach (var s in Stages)
        {
            if (s.StageNumber == stageNumber) return s;
        }
        return Stages[0];
    }
}
