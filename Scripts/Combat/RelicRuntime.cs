using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Data;
using EmberDown.Enemy;
using EmberDown.Player;
using Godot;

namespace EmberDown.Combat;

public sealed class ShootContext
{
    public PlayerController Player { get; init; }
    public string WeaponId { get; init; }
    public Vector2 MuzzleGroundPos { get; init; }
    public float MuzzleHeight { get; init; }
    public Vector2 Direction { get; init; }
    public float BulletSpeed { get; init; }
    public int Damage { get; init; }
    public float Knockback { get; init; }
    public bool IsCrit { get; init; }
    public bool IsPrimaryTrigger { get; init; } = true;
    public float MinX { get; init; }
    public float MaxX { get; init; }

    // 钩子可叠加修正字段
    public int BonusPierces { get; set; }
    public bool IsExplosive { get; set; }
    public bool RequestDoubleTap { get; set; }
    public float BulletScale { get; set; } = 1.4f;
    public Color? BulletTint { get; set; }
}

public sealed class BulletHitContext
{
    public Projectile Projectile { get; init; }
    public EnemyController Target { get; init; }
    public Vector2 HitGroundPos { get; init; }
    public float MuzzleHeight { get; init; }
    public Vector2 VelocityDir { get; init; }
    public string SourceWeaponId { get; init; }
    public int Damage { get; init; }
    public bool IsCrit { get; init; }
    public bool CanRicochet { get; init; }
    public bool IsExplosive { get; init; }
    public float MinX { get; init; }
    public float MaxX { get; init; }
}

public sealed class MeleeSwingContext
{
    public PlayerController Player { get; init; }
    public int Facing { get; init; }
    public bool CanceledReload { get; init; }
    public bool RequestLunge { get; set; }
}

/// <summary>
/// 局内构筑核心（RunState + 战斗事件钩子总线）：
/// - 统一管理已持有遗物、武器质变改造、流派共鸣随机抽池（Synergy Bias）；
/// - 通过结构化事件钩子驱动 12 件质变遗物与 6 项武器改造，拒绝在主角/怪物脚本中堆砌散乱 if！
/// </summary>
public sealed class RelicRuntime
{
    public event Action RelicsChanged;
    public event Action<bool> ShieldStateChanged;

    public List<string> OwnedRelicIds { get; } = new();
    private readonly HashSet<string> _ownedSet = new();
    public Dictionary<string, WeaponModId> WeaponMods { get; } = new();

    public Func<int> GetCurrentCoins { get; set; }
    public Action<int> OnDropCoinsPenalty { get; set; }
    public Node2D CombatRoot { get; set; }
    public StageCamera Camera { get; set; }

    private readonly Random _rng;
    private int _shotCounter;
    private int _m4ShotCounter;
    private int _snapCritShotsRemaining;
    private float _snapCritTimer;
    private float _twinTriggerBuffTimer;
    private float _twinTriggerCooldown;
    private bool _boneShieldAvailable;
    private int _sheathHealsThisRoom;

    public bool IsBoneShieldActive => _boneShieldAvailable;
    public int SnapCritShotsRemaining => _snapCritTimer > 0f ? _snapCritShotsRemaining : 0;
    public bool IsTwinTriggerActive => _twinTriggerBuffTimer > 0f;

    public RelicRuntime(int seed)
    {
        _rng = new Random(seed ^ 0x51A7BEEF);
    }

    public bool HasRelic(string id) => _ownedSet.Contains(id);

    public WeaponModId GetWeaponMod(string weaponId) =>
        WeaponMods.TryGetValue(weaponId, out var mod) ? mod : WeaponModId.None;

    public bool HasWeaponMod(string weaponId, WeaponModId mod) =>
        GetWeaponMod(weaponId) == mod;

    public bool AddRelic(string relicId, PlayerController player)
    {
        var def = RelicCatalog.GetRelic(relicId);
        if (def == null || !_ownedSet.Add(relicId))
            return false;

        OwnedRelicIds.Add(relicId);

        // 拾取即时生效钩子
        if (relicId == "furnace_blood_pact" && player != null)
        {
            player.Health.ReduceMaxHp(2, minCap: 2);
            if (CombatRoot != null)
                FloatingText.Spawn(CombatRoot, player.GlobalPosition + new Vector2(0, -44), "血契成立! 上限-2 射速+45%", def.AccentColor, 11);
        }
        else if (relicId == "charred_bone_charm")
        {
            _boneShieldAvailable = true;
            ShieldStateChanged?.Invoke(true);
        }

        RelicsChanged?.Invoke();
        return true;
    }

    public void SetWeaponMod(string weaponId, WeaponModId mod)
    {
        WeaponMods[weaponId] = mod;
        RelicsChanged?.Invoke();
    }

    public void Update(float dt)
    {
        if (_snapCritTimer > 0f)
        {
            _snapCritTimer = MathF.Max(0f, _snapCritTimer - dt);
            if (_snapCritTimer <= 0f)
                _snapCritShotsRemaining = 0;
        }
        if (_twinTriggerBuffTimer > 0f)
            _twinTriggerBuffTimer = MathF.Max(0f, _twinTriggerBuffTimer - dt);
        if (_twinTriggerCooldown > 0f)
            _twinTriggerCooldown = MathF.Max(0f, _twinTriggerCooldown - dt);
    }

    // ==================== 命运共鸣加权抽池（不重复 + 拒绝全诅咒 + 1 个同流派共鸣槽） ====================
    public List<RelicDefinition> RollRelicChoices(int count, bool allowCurse = true, bool onlyCurse = false)
    {
        var candidates = new List<RelicDefinition>();
        foreach (var r in RelicCatalog.AllRelics)
        {
            if (_ownedSet.Contains(r.Id)) continue;
            if (onlyCurse && r.Rarity != RelicRarity.Cursed) continue;
            if (!allowCurse && r.Rarity == RelicRarity.Cursed) continue;
            candidates.Add(r);
        }

        var result = new List<RelicDefinition>();
        if (candidates.Count == 0) return result;

        RelicTag ownedTags = RelicTag.None;
        foreach (var id in OwnedRelicIds)
        {
            var r = RelicCatalog.GetRelic(id);
            if (r != null) ownedTags |= r.Tags;
        }

        int cursedPicked = 0;
        int maxCursed = onlyCurse ? count : Math.Max(1, count - 1);

        for (int slot = 0; slot < count && candidates.Count > 0; slot++)
        {
            // 3 选 1 时：前 2 槽纯随机保证新鲜度，第 3 槽启用 2.6× 同流派共鸣加权制造“命中注定”爽局！
            bool useSynergySlot = !onlyCurse && ownedTags != RelicTag.None && slot == count - 1;

            float totalWeight = 0f;
            var weights = new float[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!onlyCurse && c.Rarity == RelicRarity.Cursed && cursedPicked >= maxCursed)
                {
                    weights[i] = 0f;
                    continue;
                }

                float w = c.Rarity == RelicRarity.Cursed ? 0.85f : 1.0f;
                if (useSynergySlot && (c.Tags & ownedTags) != 0)
                    w *= 2.6f;
                weights[i] = w;
                totalWeight += w;
            }

            int pickIdx = 0;
            if (totalWeight > 0.001f)
            {
                float roll = (float)(_rng.NextDouble() * totalWeight);
                float acc = 0f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    acc += weights[i];
                    if (roll <= acc)
                    {
                        pickIdx = i;
                        break;
                    }
                }
            }

            var picked = candidates[pickIdx];
            if (picked.Rarity == RelicRarity.Cursed) cursedPicked++;
            result.Add(picked);
            candidates.RemoveAt(pickIdx);
        }

        return result;
    }

    // ==================== 数值查询接口（供 PlayerController 无侵入读取） ====================
    public float GetFireRateMultiplier()
    {
        float mult = 1f;
        if (HasRelic("furnace_blood_pact")) mult *= 1.45f;
        if (_twinTriggerBuffTimer > 0f) mult *= 1.35f;
        return mult;
    }

    public float GetMoveSpeedMultiplier()
    {
        return _twinTriggerBuffTimer > 0f ? 1.35f : 1f;
    }

    public float GetBonusCritChance()
    {
        if (!HasRelic("greed_chalice")) return 0f;
        int coins = GetCurrentCoins?.Invoke() ?? 0;
        return MathF.Min(0.48f, (coins / 5) * 0.06f);
    }

    public bool ConsumeGuaranteedGunCrit()
    {
        if (_snapCritTimer > 0f && _snapCritShotsRemaining > 0)
        {
            _snapCritShotsRemaining--;
            if (_snapCritShotsRemaining <= 0)
                _snapCritTimer = 0f;
            return true;
        }
        return false;
    }

    public float GetMeleeCritMultiplier(float baseMultiplier)
    {
        return HasWeaponMod("knife", WeaponModId.KnifeShadowLunge)
            ? MathF.Max(baseMultiplier, 2.25f)
            : baseMultiplier;
    }

    // ==================== 战斗事件钩子总线 ====================
    public void OnRoomCombatStart()
    {
        _sheathHealsThisRoom = 0;
        bool hasShield = HasRelic("charred_bone_charm");
        _boneShieldAvailable = hasShield;
        ShieldStateChanged?.Invoke(_boneShieldAvailable);
    }

    public void OnRoomCleared()
    {
        _snapCritShotsRemaining = 0;
        _snapCritTimer = 0f;
        _twinTriggerBuffTimer = 0f;
    }

    public void OnShoot(ShootContext ctx)
    {
        // 1. 熔炉血契：猩红穿甲大弹丸
        if (HasRelic("furnace_blood_pact"))
        {
            ctx.BonusPierces += 1;
            ctx.BulletScale *= 1.32f;
            ctx.BulletTint = new Color("#ff3855");
        }

        // 2. 武器改造：M4A1 穿甲余烬弹 / 爆裂榴弹匣
        if (ctx.WeaponId == "m4a1")
        {
            if (HasWeaponMod("m4a1", WeaponModId.M4PiercingEmber))
            {
                ctx.BonusPierces += 1;
                ctx.BulletScale *= 1.18f;
                ctx.BulletTint = new Color("#ff5e3a");
            }
            if (ctx.IsPrimaryTrigger && HasWeaponMod("m4a1", WeaponModId.M4ExplosiveMag))
            {
                _m4ShotCounter++;
                if (_m4ShotCounter % 6 == 0)
                {
                    ctx.IsExplosive = true;
                    ctx.BulletScale *= 1.35f;
                    ctx.BulletTint = new Color("#ffaa2b");
                }
            }
        }

        // 3. 武器改造：USP-S 处决双连点
        if (ctx.IsPrimaryTrigger && ctx.WeaponId == "pistol" && HasWeaponMod("pistol", WeaponModId.UspDoubleTap))
        {
            ctx.RequestDoubleTap = true;
        }

        // 4. 遗物：余烬散火膛（每第 3 枪朝 ±14° 喷出 2 颗穿透火星弹）
        if (ctx.IsPrimaryTrigger && HasRelic("ember_scatter") && CombatRoot != null)
        {
            _shotCounter++;
            if (_shotCounter % 3 == 0)
            {
                float[] anglesDeg = { -14f, 14f };
                foreach (float deg in anglesDeg)
                {
                    var bolt = new Projectile();
                    bolt.Initialize(
                        ctx.MuzzleGroundPos,
                        ctx.MuzzleHeight,
                        ctx.Direction.Rotated(Mathf.DegToRad(deg)),
                        speed: 540f,
                        damage: 2,
                        knockback: 28f,
                        fromPlayer: true,
                        isM4: true,
                        minX: ctx.MinX,
                        maxX: ctx.MaxX,
                        isCrit: false,
                        camera: Camera
                    );
                    bolt.ConfigureSpecial(
                        relics: this,
                        sourceWeaponId: "ember_bolt",
                        pierces: 1,
                        canRicochet: false,
                        isExplosive: false,
                        isHoming: false,
                        customTint: new Color("#ff8c2e"),
                        customScale: 1.35f,
                        customLife: 0.95f
                    );
                    CombatRoot.AddChild(bolt);
                }
            }
        }
    }

    public void OnBulletHit(BulletHitContext ctx)
    {
        if (CombatRoot == null || ctx.Target == null) return;

        // 1. M4A1 爆裂榴弹匣
        if (ctx.IsExplosive)
        {
            TriggerAoeBlast(
                ctx.HitGroundPos,
                radius: 56f,
                damage: 4,
                knockbackForce: 140f,
                ringColor: new Color("#ffaa2b"),
                cameraShake: 3.4f,
                stunInterrupt: true,
                excludeTarget: ctx.Target
            );
        }

        // 2. 遗物：血月碎颅匣（枪械爆头触发 58px 血焰爆破）
        if (ctx.IsCrit && HasRelic("bloodmoon_skullbox") && ctx.SourceWeaponId is "m4a1" or "pistol")
        {
            TriggerAoeBlast(
                ctx.HitGroundPos,
                radius: 58f,
                damage: 4,
                knockbackForce: 155f,
                ringColor: new Color("#ff2a55"),
                cameraShake: 3.8f,
                stunInterrupt: true,
                excludeTarget: null
            );
        }

        // 3. 武器改造：USP-S 碎颅追魂弹（爆头分裂 2 颗追踪弹片）
        if (ctx.IsCrit && ctx.SourceWeaponId == "pistol" && HasWeaponMod("pistol", WeaponModId.UspSeekerShards))
        {
            float[] splitAngles = { -38f, 38f };
            ulong srcId = ctx.Target.GetInstanceId();
            foreach (float deg in splitAngles)
            {
                var shard = new Projectile();
                shard.Initialize(
                    ctx.HitGroundPos,
                    ctx.MuzzleHeight,
                    ctx.VelocityDir.Rotated(Mathf.DegToRad(deg)),
                    speed: 360f,
                    damage: 3,
                    knockback: 35f,
                    fromPlayer: true,
                    isM4: false,
                    minX: ctx.MinX,
                    maxX: ctx.MaxX,
                    isCrit: false,
                    camera: Camera
                );
                shard.ConfigureSpecial(
                    relics: this,
                    sourceWeaponId: "seeker",
                    pierces: 0,
                    canRicochet: false,
                    isExplosive: false,
                    isHoming: true,
                    customTint: new Color("#d084ff"),
                    customScale: 1.45f,
                    customLife: 1.15f,
                    excludeEnemyId: srcId
                );
                CombatRoot.AddChild(shard);
            }
        }

        // 4. 遗物：跳弹圣钉（折射弹跳至附近另一目标 1 次）
        if (ctx.CanRicochet && HasRelic("ricochet_nail") && ctx.SourceWeaponId is "m4a1" or "pistol")
        {
            EnemyController nextTarget = FindNearestOtherEnemy(ctx.HitGroundPos, ctx.Target.GetInstanceId(), 230f);
            if (nextTarget != null)
            {
                Vector2 dir = (nextTarget.GlobalPosition - ctx.HitGroundPos).Normalized();
                int bounceDmg = Math.Max(1, Mathf.RoundToInt(ctx.Damage * 0.75f));
                var nail = new Projectile();
                nail.Initialize(
                    ctx.HitGroundPos,
                    ctx.MuzzleHeight,
                    dir,
                    speed: 620f,
                    damage: bounceDmg,
                    knockback: 35f,
                    fromPlayer: true,
                    isM4: false,
                    minX: ctx.MinX,
                    maxX: ctx.MaxX,
                    isCrit: false,
                    camera: Camera
                );
                nail.ConfigureSpecial(
                    relics: this,
                    sourceWeaponId: "ricochet",
                    pierces: 0,
                    canRicochet: false,
                    isExplosive: false,
                    isHoming: false,
                    customTint: new Color("#ffe066"),
                    customScale: 1.35f,
                    customLife: 0.75f,
                    excludeEnemyId: ctx.Target.GetInstanceId()
                );
                CombatRoot.AddChild(nail);
            }
        }
    }

    public void OnMagazineEmpty(PlayerController player, int facing)
    {
        if (!HasRelic("empty_flame_wave") || CombatRoot == null || player == null) return;

        // 宽幅 120px 扇形烈焰冲击波（5 伤 + 强击退 + 打断前摇）
        var enemies = SnapshotLivingEnemies(player.GetTree());
        foreach (var enemy in enemies)
        {
            float signedDx = (enemy.GlobalPosition.X - player.GlobalPosition.X) * facing;
            float dy = MathF.Abs(enemy.GlobalPosition.Y - player.GlobalPosition.Y);
            if (signedDx >= -10f && signedDx <= 122f && dy <= 46f)
            {
                enemy.ReceiveHit(5, new Vector2(facing * 210f, 0f), isMelee: true, isCrit: false);
            }
        }

        SpawnFlameConeVfx(player.GlobalPosition + new Vector2(facing * 14f, -26f), facing);
        Camera?.AddDirectionalKick(new Vector2(facing, 0f), 4.2f);
        AudioManager.Instance?.PlaySfx("crit_melee", 0.06f, -5.5f);
        FloatingText.Spawn(CombatRoot, player.GlobalPosition + new Vector2(0, -48), "空仓炽焰!", new Color("#ff6b35"), 11);
    }

    public void OnMeleeSwing(MeleeSwingContext ctx)
    {
        if (ctx.Player == null) return;

        // 1. 遗物：急停冷锋（快刀打断换弹 -> 下 3 发枪械必暴！）
        if (ctx.CanceledReload && HasRelic("snap_cold_edge"))
        {
            _snapCritShotsRemaining = 3;
            _snapCritTimer = 2.2f;
            if (CombatRoot != null)
                FloatingText.Spawn(CombatRoot, ctx.Player.GlobalPosition + new Vector2(0, -52), "急停冷锋! 3发必暴!", new Color("#8ecae6"), 11, burstPop: true);
        }

        // 2. 武器改造：M9 瞬步背刺（短距前冲）
        if (HasWeaponMod("knife", WeaponModId.KnifeShadowLunge))
        {
            ctx.RequestLunge = true;
        }

        // 3. 武器改造：M9 炽焰剑气波（穿透烈焰斩波）
        if (HasWeaponMod("knife", WeaponModId.KnifeFlameWave) && CombatRoot != null)
        {
            var wave = new Projectile();
            wave.Initialize(
                ctx.Player.GlobalPosition + new Vector2(ctx.Facing * 18f, 0f),
                muzzleHeight: 28f,
                direction: new Vector2(ctx.Facing, 0f),
                speed: 345f,
                damage: 4,
                knockback: 115f,
                fromPlayer: true,
                isM4: true,
                minX: ctx.Player.MinWalkX - 80f,
                maxX: ctx.Player.MaxWalkX + 80f,
                isCrit: false,
                camera: Camera
            );
            wave.ConfigureSpecial(
                relics: this,
                sourceWeaponId: "flame_wave",
                pierces: 6,
                canRicochet: false,
                isExplosive: false,
                isHoming: false,
                customTint: new Color("#ff7e29"),
                customScale: 2.5f,
                customLife: 0.34f,
                depthToleranceOverride: 28f
            );
            CombatRoot.AddChild(wave);
        }
    }

    public void OnMeleeCrit(EnemyController target, bool killed, PlayerController player)
    {
        if (!killed || !HasRelic("bloodthirst_sheath") || player == null) return;

        player.RefillCurrentMagazineInstant();
        int healed = 0;
        if (_sheathHealsThisRoom < 2)
        {
            healed = player.Health.Heal(1);
            if (healed > 0) _sheathHealsThisRoom++;
        }

        if (CombatRoot != null)
        {
            string msg = healed > 0 ? "嗜血满弹 +1 HP!" : "嗜血满弹!";
            FloatingText.Spawn(CombatRoot, player.GlobalPosition + new Vector2(0, -48), msg, new Color("#ff4d6d"), 11);
        }
    }

    public void OnDodgeStart(PlayerController player, Vector2 startPos)
    {
        if (!HasRelic("azure_afterimage_mine") || CombatRoot == null || player == null) return;

        // 放置幽蓝残影雷：0.7s 脉冲蓄能 -> 炸裂 6 伤 + 硬直！
        var mine = new Node2D { GlobalPosition = startPos, ZIndex = 14 };
        var ring = new ColorRect
        {
            Position = new Vector2(-10f, -18f),
            Size = new Vector2(20f, 20f),
            Color = new Color("#68c2ff", 0.58f)
        };
        mine.AddChild(ring);
        var core = new ColorRect
        {
            Position = new Vector2(-5f, -13f),
            Size = new Vector2(10f, 10f),
            Color = new Color("#dff6ff", 0.92f)
        };
        mine.AddChild(core);
        CombatRoot.AddChild(mine);

        var tw = mine.CreateTween();
        tw.TweenProperty(ring, "modulate:a", 0.95f, 0.17f);
        tw.TweenProperty(ring, "modulate:a", 0.35f, 0.17f);
        tw.TweenProperty(ring, "modulate:a", 1.0f, 0.18f);
        tw.TweenProperty(ring, "modulate:a", 0.45f, 0.18f);
        tw.TweenCallback(Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(mine)) return;
            TriggerAoeBlast(
                startPos,
                radius: 66f,
                damage: 6,
                knockbackForce: 175f,
                ringColor: new Color("#68c2ff"),
                cameraShake: 4.2f,
                stunInterrupt: true,
                excludeTarget: null
            );
            mine.QueueFree();
        }));
    }

    public void OnWeaponSwitched(PlayerController player)
    {
        if (!HasRelic("twin_trigger") || _twinTriggerCooldown > 0f || player == null) return;

        _twinTriggerBuffTimer = 1.8f;
        _twinTriggerCooldown = 4.0f;
        if (CombatRoot != null)
            FloatingText.Spawn(CombatRoot, player.GlobalPosition + new Vector2(0, -48), "双子扳机 +35%!", new Color("#c084fc"), 11);
    }

    public void OnEnemyKilled(EnemyController enemy, PlayerController player)
    {
        if (!HasRelic("ember_magnet_ring") || CombatRoot == null || enemy == null || player == null || player.IsDead)
            return;

        if (_rng.NextDouble() >= 0.25) return;

        // 炽热弹核飞向玩家：缩减 0.6s 翻滚冷却 + 补 12 发备弹
        var orb = new ColorRect
        {
            Size = new Vector2(6f, 6f),
            Position = enemy.GlobalPosition + new Vector2(-3f, -24f),
            Color = new Color("#ffae42"),
            ZIndex = 94
        };
        CombatRoot.AddChild(orb);
        var tw = orb.CreateTween();
        tw.TweenProperty(orb, "position", player.GlobalPosition + new Vector2(-3f, -24f), 0.22f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(orb)) orb.QueueFree();
            if (!GodotObject.IsInstanceValid(player) || player.IsDead) return;
            player.ReduceDodgeCooldown(0.60f);
            player.RefillAmmo(12);
            AudioManager.Instance?.PlaySfx("pickup", 0.08f, -8f);
            if (GodotObject.IsInstanceValid(CombatRoot))
                FloatingText.Spawn(CombatRoot, player.GlobalPosition + new Vector2(0, -44), "弹核 -0.6sCD", new Color("#f4a261"), 10);
        }));
    }

    /// <summary>
    /// 玩家即将受到伤害前触发。返回 true 表示本次伤害被完全免疫（如焦骨护符）。
    /// </summary>
    public bool OnPlayerIncomingDamage(PlayerController player, ref int damage, Vector2 knockback)
    {
        if (player == null) return false;

        if (_boneShieldAvailable)
        {
            _boneShieldAvailable = false;
            ShieldStateChanged?.Invoke(false);

            // 焦骨护符：免疫首次伤害 + 76px 震荡击退环 + 给予短保护无敌避免重叠连判
            TriggerAoeBlast(
                player.GlobalPosition,
                radius: 76f,
                damage: 2,
                knockbackForce: 235f,
                ringColor: new Color("#e9ecef"),
                cameraShake: 4.0f,
                stunInterrupt: true,
                excludeTarget: null
            );
            AudioManager.Instance?.PlaySfx("crit_melee", 0.05f, -4f);
            if (CombatRoot != null)
                FloatingText.Spawn(CombatRoot, player.GlobalPosition + new Vector2(0, -46), "焦骨护佑!", new Color("#f8f9fa"), 12, burstPop: true);
            return true;
        }

        if (HasRelic("greed_chalice"))
        {
            OnDropCoinsPenalty?.Invoke(3);
            if (CombatRoot != null)
                FloatingText.Spawn(CombatRoot, player.GlobalPosition + new Vector2(0, -44), "贪婪失金 -3G", new Color("#f9c74f"), 10);
        }

        return false;
    }

    // ==================== 通用范围爆破与特效工具 ====================
    public void TriggerAoeBlast(
        Vector2 center,
        float radius,
        int damage,
        float knockbackForce,
        Color ringColor,
        float cameraShake,
        bool stunInterrupt,
        EnemyController excludeTarget)
    {
        if (CombatRoot == null || !GodotObject.IsInstanceValid(CombatRoot)) return;
        var tree = CombatRoot.GetTree();
        if (tree == null) return;

        var enemies = SnapshotLivingEnemies(tree);
        float rSq = radius * radius;
        foreach (var enemy in enemies)
        {
            if (enemy == excludeTarget) continue;
            Vector2 delta = enemy.GlobalPosition - center;
            float distSq = delta.X * delta.X + (delta.Y * 1.35f) * (delta.Y * 1.35f);
            if (distSq <= rSq)
            {
                Vector2 dir = distSq > 1f ? delta.Normalized() : new Vector2(1f, 0f);
                enemy.ReceiveHit(damage, dir * knockbackForce, isMelee: stunInterrupt, isCrit: false);
            }
        }

        SpawnBlastRingVfx(center + new Vector2(0, -18f), radius, ringColor);
        Camera?.AddShake(cameraShake);
        AudioManager.Instance?.PlaySfx("enemy_die", 0.07f, -6f);
    }

    private EnemyController FindNearestOtherEnemy(Vector2 fromPos, ulong excludeId, float maxRange)
    {
        if (CombatRoot == null) return null;
        var tree = CombatRoot.GetTree();
        if (tree == null) return null;

        EnemyController best = null;
        float bestSq = maxRange * maxRange;
        foreach (Node node in tree.GetNodesInGroup("enemies"))
        {
            if (node is not EnemyController e || e.IsDead) continue;
            if (e.GetInstanceId() == excludeId) continue;
            float dSq = fromPos.DistanceSquaredTo(e.GlobalPosition);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = e;
            }
        }
        return best;
    }

    private static List<EnemyController> SnapshotLivingEnemies(SceneTree tree)
    {
        var list = new List<EnemyController>();
        foreach (Node node in tree.GetNodesInGroup("enemies"))
        {
            if (node is EnemyController e && GodotObject.IsInstanceValid(e) && !e.IsDead)
                list.Add(e);
        }
        return list;
    }

    private void SpawnBlastRingVfx(Vector2 center, float radius, Color color)
    {
        if (CombatRoot == null) return;
        var ring = new ColorRect
        {
            Size = new Vector2(radius * 1.4f, radius * 0.9f),
            Position = center - new Vector2(radius * 0.7f, radius * 0.45f),
            PivotOffset = new Vector2(radius * 0.7f, radius * 0.45f),
            Scale = new Vector2(0.25f, 0.25f),
            Color = new Color(color.R, color.G, color.B, 0.55f),
            ZIndex = 90
        };
        CombatRoot.AddChild(ring);

        var tw = ring.CreateTween();
        tw.SetParallel(true);
        tw.TweenProperty(ring, "scale", new Vector2(1.15f, 1.15f), 0.20f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(ring, "modulate:a", 0f, 0.22f);
        tw.Chain().TweenCallback(Callable.From(() => ring.QueueFree()));

        // 8 颗放射像素火星
        for (int i = 0; i < 8; i++)
        {
            float ang = (i / 8f) * MathF.Tau;
            var sp = new ColorRect
            {
                Size = new Vector2(3f, 3f),
                Position = center - new Vector2(1.5f, 1.5f),
                Color = i % 2 == 0 ? Colors.White : color,
                ZIndex = 92
            };
            CombatRoot.AddChild(sp);
            var stw = sp.CreateTween();
            stw.SetParallel(true);
            stw.TweenProperty(sp, "position", center + new Vector2(MathF.Cos(ang) * radius * 0.85f, MathF.Sin(ang) * radius * 0.55f), 0.22f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            stw.TweenProperty(sp, "modulate:a", 0f, 0.22f);
            stw.Chain().TweenCallback(Callable.From(() => sp.QueueFree()));
        }
    }

    private void SpawnFlameConeVfx(Vector2 origin, int facing)
    {
        if (CombatRoot == null) return;
        for (int i = 0; i < 3; i++)
        {
            float w = 36f + i * 28f;
            float h = 24f + i * 16f;
            var wave = new ColorRect
            {
                Size = new Vector2(w, h),
                Position = new Vector2(facing > 0 ? origin.X : origin.X - w, origin.Y - h * 0.5f),
                Color = i == 0 ? new Color("#fff3b0", 0.72f) : (i == 1 ? new Color("#ff922b", 0.62f) : new Color("#ff4d2e", 0.45f)),
                ZIndex = 88 - i
            };
            CombatRoot.AddChild(wave);
            var tw = wave.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(wave, "position:x", wave.Position.X + facing * (28f + i * 18f), 0.22f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(wave, "modulate:a", 0f, 0.24f);
            tw.Chain().TweenCallback(Callable.From(() => wave.QueueFree()));
        }
    }
}
