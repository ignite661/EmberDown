using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Data;
using EmberDown.Enemy;
using EmberDown.Player;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Combat;

/// <summary>
/// 关卡主控：生成 2.5D 像素地牢长廊、管理 Y-Sort 实体层、锁屏刷怪波次、金币累计与胜负结算。
/// </summary>
public partial class StageController : Node2D
{
    [Signal] public delegate void CoinsChangedEventHandler(int stageCoins);
    [Signal] public delegate void BannerMessageEventHandler(string message, float duration);
    [Signal] public delegate void GoIndicatorChangedEventHandler(bool visible);
    [Signal] public delegate void ProgressChangedEventHandler(int clearedEncounters, int totalEncounters);
    [Signal] public delegate void StageEndedEventHandler(bool victory, int stageCoins, int clearBonus);

    public StageData Stage { get; private set; }
    public PlayerController Player { get; private set; }
    public StageCamera Camera { get; private set; }
    public Node2D WorldEntities { get; private set; }

    public int StageCoins { get; private set; }

    private const float WalkMinY = 156f;
    private const float WalkMaxY = 328f;

    private int _nextEncounterIndex;
    private bool _inEncounter;
    private bool _stageFinished;
    private float _lockMinX;
    private float _lockMaxX;
    private readonly Queue<(string enemyId, bool bothSides, float interval)> _spawnQueue = new();
    private readonly AttackTokenPool _tokenPool = new();
    private float _spawnTimer;
    private int _aliveEnemies;

    private Sprite2D _leftBarrier;
    private Sprite2D _rightBarrier;
    private CemeteryEnvironment _environment;

    public void StartStage(StageData stage)
    {
        Stage = stage;

        Camera = new StageCamera
        {
            MinX = 320f,
            MaxX = MathF.Max(320f, Stage.CorridorLength - 320f),
            FixedY = 180f
        };
        AddChild(Camera);

        _environment = new CemeteryEnvironment { Name = "CemeteryEnvironment" };
        AddChild(_environment);
        _environment.Build(Stage.CorridorLength, Stage.AmbientTint, Camera);

        WorldEntities = new Node2D
        {
            Name = "WorldEntities",
            YSortEnabled = true
        };
        AddChild(WorldEntities);

        Player = new PlayerController
        {
            GlobalPosition = new Vector2(96f, 244f),
            CombatRoot = WorldEntities,
            Camera = Camera,
            MinWalkX = 24f,
            MaxWalkX = Stage.CorridorLength - 24f,
            MinWalkY = WalkMinY,
            MaxWalkY = WalkMaxY
        };
        Player.PlayerDied += OnPlayerDied;
        WorldEntities.AddChild(Player);
        Camera.Target = Player;

        BuildEncounterBarriers();

        EmitSignal(SignalName.ProgressChanged, 0, Stage.Encounters.Count);
        EmitSignal(SignalName.BannerMessage, $"{Stage.StageName} — 血月墓道，向右推进！", 2.4f);
        EmitSignal(SignalName.GoIndicatorChanged, true);
    }

    private void BuildEncounterBarriers()
    {
        var gateTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/lock_gate.png");
        _leftBarrier = new Sprite2D
        {
            Texture = gateTex,
            Centered = false,
            Visible = false,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 35
        };
        AddChild(_leftBarrier);

        _rightBarrier = new Sprite2D
        {
            Texture = gateTex,
            Centered = false,
            Visible = false,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 35
        };
        AddChild(_rightBarrier);
    }

    public override void _Process(double delta)
    {
        if (_stageFinished || Player == null || Player.IsDead)
            return;

        float dt = (float)delta;

        if (!_inEncounter)
        {
            if (_nextEncounterIndex < Stage.Encounters.Count)
            {
                var nextEnc = Stage.Encounters[_nextEncounterIndex];
                if (Player.GlobalPosition.X >= nextEnc.TriggerX)
                    BeginEncounter(nextEnc);
            }
            return;
        }

        _tokenPool.Update(dt);

        // 波次刷怪调度
        if (_spawnQueue.Count > 0)
        {
            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                var item = _spawnQueue.Dequeue();
                SpawnOneEnemy(item.enemyId, item.bothSides);
                _spawnTimer = item.interval;
            }
        }
        else if (_aliveEnemies <= 0)
        {
            FinishCurrentEncounter();
        }
    }

    private void BeginEncounter(EncounterData enc)
    {
        _inEncounter = true;
        float lockCenter = Mathf.Clamp(enc.TriggerX + 60f, 320f, Stage.CorridorLength - 320f);
        _lockMinX = lockCenter - 296f;
        _lockMaxX = lockCenter + 296f;

        Camera.LockAt(lockCenter);
        Player.SetArenaBounds(_lockMinX + 14f, _lockMaxX - 14f);

        _leftBarrier.Position = new Vector2(_lockMinX - 12f, 146f);
        _rightBarrier.Position = new Vector2(_lockMaxX - 12f, 146f);
        _leftBarrier.Visible = true;
        _rightBarrier.Visible = true;

        _spawnQueue.Clear();
        _tokenPool.Reset();
        foreach (var wave in enc.Waves)
        {
            for (int i = 0; i < wave.Count; i++)
                _spawnQueue.Enqueue((wave.EnemyId, wave.SpawnFromBothSides, wave.SpawnInterval));
        }

        _spawnTimer = 0.35f;
        EmitSignal(SignalName.GoIndicatorChanged, false);
        EmitSignal(SignalName.BannerMessage, enc.BannerText, 2.2f);
    }

    private void SpawnOneEnemy(string enemyId, bool bothSides)
    {
        if (!GameCatalog.EnemyMap.TryGetValue(enemyId, out var data))
            data = GameCatalog.EnemyMap["zombie_melee"];

        bool spawnLeft = bothSides && GD.Randf() < 0.45f;
        float spawnX = spawnLeft ? _lockMinX - 24f : _lockMaxX + 24f;
        float spawnY = (float)GD.RandRange(WalkMinY + 14f, WalkMaxY - 14f);

        var enemy = new EnemyController { GlobalPosition = new Vector2(spawnX, spawnY), TokenPool = _tokenPool };
        enemy.Initialize(
            data,
            Stage.EnemyHpMultiplier,
            Stage.EnemyDamageMultiplier,
            WorldEntities,
            _lockMinX + 12f,
            _lockMaxX - 12f,
            OnCoinPicked
        );
        enemy.EnemyDied += OnEnemyDied;
        WorldEntities.AddChild(enemy);
        _aliveEnemies++;
    }

    private void OnEnemyDied(EnemyController enemy)
    {
        _aliveEnemies = Math.Max(0, _aliveEnemies - 1);
    }

    private void FinishCurrentEncounter()
    {
        _inEncounter = false;
        _nextEncounterIndex++;
        _leftBarrier.Visible = false;
        _rightBarrier.Visible = false;
        Camera.Unlock();
        Player.SetArenaBounds(24f, Stage.CorridorLength - 24f);

        EmitSignal(SignalName.ProgressChanged, _nextEncounterIndex, Stage.Encounters.Count);

        if (_nextEncounterIndex >= Stage.Encounters.Count)
        {
            _stageFinished = true;
            Player?.SetCombatInputEnabled(false); // Bug 2 修复：结算时冻结战斗输入，防止点按钮左键穿透开枪
            AudioManager.Instance?.PlaySfx("stage_clear", 0f, -4f);
            GameManager.Instance.CompleteStage(Stage.StageNumber, StageCoins, victory: true);
            EmitSignal(SignalName.BannerMessage, "区域肃清！关卡胜利！", 2.5f);
            EmitSignal(SignalName.StageEnded, true, StageCoins, Stage.ClearBonusCoins);
        }
        else
        {
            AudioManager.Instance?.PlaySfx("pickup", 0.04f, -6f);
            EmitSignal(SignalName.BannerMessage, "战区肃清！继续向右推进 →", 2.0f);
            EmitSignal(SignalName.GoIndicatorChanged, true);
        }
    }

    private void OnCoinPicked(int amount)
    {
        StageCoins += amount;
        EmitSignal(SignalName.CoinsChanged, StageCoins);
    }

    private void OnPlayerDied()
    {
        if (_stageFinished) return;
        _stageFinished = true;
        Player?.SetCombatInputEnabled(false);
        // 战败保留局内拾取金币，鼓励回去强化再战！
        GameManager.Instance.CompleteStage(Stage.StageNumber, StageCoins, victory: false);
        EmitSignal(SignalName.StageEnded, false, StageCoins, 0);
    }
}
