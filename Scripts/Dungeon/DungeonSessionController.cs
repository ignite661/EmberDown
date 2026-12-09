using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Data;
using EmberDown.Enemy;
using EmberDown.Player;
using EmberDown.UI;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Dungeon;

/// <summary>
/// EmberDown 以撒式网格地牢主控（Milestone 1 完整可玩版）：
/// - 管理单层 5×5 连通地牢（10 间房）与唯一持久主角（血量/弹药/金币跨房无缝继承）；
/// - 房间为开阔 2.5D 暗黑庭院（纵向可行走宽度拓宽至 212px，无生硬弹出铁栏杆！）；
/// - 战斗房内置土豆兄弟式并行刷怪轨道 + 0.85s 地面裂土法阵预警（踩中自动挪位）+ 血月限时割草 + 清房全图磁吸金币；
/// - 场景内直接交互篝火 / 金色宝箱 / 黑市地摊 / 暗黑奇遇祭坛（走近按 E 触发）。
/// </summary>
public partial class DungeonSessionController : Node2D
{
    [Signal] public delegate void CoinsChangedEventHandler(int runCoins);
    [Signal] public delegate void BannerMessageEventHandler(string message, float duration);
    [Signal] public delegate void RoomChangedEventHandler(string roomLabel, int clearedCount, int totalCount);
    [Signal] public delegate void RunEndedEventHandler(bool victory, int runCoins, int bonusCoins);

    public DungeonFloorData Floor { get; private set; }
    public RoomNodeData CurrentRoom { get; private set; }
    public PlayerController Player { get; private set; }
    public StageCamera Camera { get; private set; }
    public Node2D WorldEntities { get; private set; }

    private const float WalkMinY = 126f;
    private const float WalkMaxY = 338f;

    private float _roomWidth = 740f;
    private Node2D _roomVisualRoot;
    private readonly List<RoomDoor> _doors = new();
    private readonly List<InteractiveProp> _interactables = new();

    // 土豆兄弟式并行刷怪轨道运行时状态
    private sealed class ActiveTrack
    {
        public string EnemyId;
        public float StartTime;
        public float EndTime;
        public float Interval;
        public float IntervalDecay;
        public float MinInterval;
        public int MinCount;
        public int MaxCount;
        public float ClusterRadius;
        public float NextSpawnAt;
        public bool Finished;
    }

    private readonly List<ActiveTrack> _tracks = new();
    private bool _inCombat;
    private bool _isTimedRoom;
    private float _combatElapsed;
    private float _timedRemaining;
    private int _maxConcurrentEnemies = 7;
    private int _aliveEnemies;
    private int _pendingTelegraphs;

    private bool _runFinished;
    private bool _transitioning;
    private float _doorGraceTimer;

    private CanvasLayer _overlayLayer;
    private ColorRect _fadeRect;
    private Label _tideTimerLabel;
    private Label _interactPrompt;
    private DungeonMinimapHud _minimap;

    private sealed class InteractiveProp
    {
        public Node2D Visual;
        public Vector2 Position;
        public string PromptText;
        public Func<bool> CanUse;
        public Action OnInteract;
    }

    public void StartNewRun(int? seed = null)
    {
        Floor = DungeonFloorGenerator.GenerateAct1Floor(seed);

        Camera = new StageCamera
        {
            MinX = 320f,
            MaxX = 420f,
            FixedY = 180f
        };
        AddChild(Camera);

        _roomVisualRoot = new Node2D { Name = "RoomVisualRoot" };
        AddChild(_roomVisualRoot);

        WorldEntities = new Node2D
        {
            Name = "WorldEntities",
            YSortEnabled = true
        };
        AddChild(WorldEntities);

        Player = new PlayerController
        {
            GlobalPosition = new Vector2(370f, 232f),
            CombatRoot = WorldEntities,
            Camera = Camera
        };
        Player.SetWalkBounds(28f, _roomWidth - 28f, WalkMinY, WalkMaxY);
        Player.PlayerDied += OnPlayerDied;
        WorldEntities.AddChild(Player);
        Camera.Target = Player;

        BuildOverlays();

        _minimap = new DungeonMinimapHud { Name = "DungeonMinimapHud" };
        _minimap.RequestFastTravel += OnFastTravelRequested;
        AddChild(_minimap);
        _minimap.Bind(Floor, Floor.StartPos);

        EnterRoom(Floor.StartPos, DoorDirection.None);
    }

    private void BuildOverlays()
    {
        _overlayLayer = new CanvasLayer { Layer = 32 };
        AddChild(_overlayLayer);

        // 血月潮汐限时房顶部倒计时
        _tideTimerLabel = new Label
        {
            Position = new Vector2(210, 10),
            Size = new Vector2(220, 24),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_tideTimerLabel, 14, new Color("#ff5c8a"), 3);
        _overlayLayer.AddChild(_tideTimerLabel);

        // 场内交互浮标（篝火 / 宝箱 / 黑市 / 奇遇）
        _interactPrompt = new Label
        {
            Position = new Vector2(180, 326),
            Size = new Vector2(280, 20),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_interactPrompt, 11, GothicUiTheme.TextGold, 2);
        _overlayLayer.AddChild(_interactPrompt);

        // 丝滑切房黑幕
        _fadeRect = new ColorRect
        {
            Color = new Color(0.03f, 0.02f, 0.06f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _fadeRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _overlayLayer.AddChild(_fadeRect);
    }

    private void EnterRoom(Vector2I targetPos, DoorDirection enteredFromDoor)
    {
        var next = Floor.GetRoom(targetPos);
        if (next == null) return;

        CurrentRoom = next;
        CurrentRoom.Visited = true;
        CurrentRoom.Discovered = true;
        DungeonFloorGenerator.DiscoverNeighbors(Floor, CurrentRoom);

        // 清理上一房间的环境、门、残余子弹/尸体/预警（保留唯一主角！）
        ClearCurrentRoomObjects();

        _roomWidth = CurrentRoom.Type is RoomType.Boss or RoomType.Elite or RoomType.BloodTide ? 800f : 740f;
        Camera.Unlock();
        Camera.MinX = 320f;
        Camera.MaxX = MathF.Max(320f, _roomWidth - 320f);
        Camera.FixedY = 180f;

        Color roomTint = CurrentRoom.Type switch
        {
            RoomType.Treasure  => new Color(1.06f, 0.98f, 0.88f),
            RoomType.Campfire  => new Color(1.08f, 0.94f, 0.86f),
            RoomType.Shop      => new Color(0.90f, 0.96f, 1.08f),
            RoomType.Event     => new Color(0.96f, 0.88f, 1.08f),
            RoomType.BloodTide => new Color(1.12f, 0.84f, 0.88f),
            RoomType.Boss      => new Color(1.10f, 0.82f, 0.84f),
            _ => Colors.White
        };

        var env = new CemeteryEnvironment { Name = "CourtyardEnv" };
        _roomVisualRoot.AddChild(env);
        env.BuildCourtyard(_roomWidth, roomTint, Camera, CurrentRoom.RoomSeed);

        // 生成四向实体哥特门
        BuildRoomDoors();

        // 根据推开的门放置玩家入口站位
        Player.SetWalkBounds(28f, _roomWidth - 28f, WalkMinY, WalkMaxY);
        Player.GlobalPosition = GetEntryPosition(enteredFromDoor);
        Camera.GlobalPosition = new Vector2(Mathf.Clamp(Player.GlobalPosition.X, Camera.MinX, Camera.MaxX), Camera.FixedY);
        _doorGraceTimer = 0.55f;

        // 构建房间功能设施或开战
        if (CurrentRoom.IsHostileRoom && !CurrentRoom.Cleared)
        {
            StartRoomCombat();
        }
        else
        {
            _inCombat = false;
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            CurrentRoom.Cleared = true;
            SetDoorsUnlocked(true);
            Player.SetExplorationSpeedBoost(true);
            BuildRoomFeatures();

            if (CurrentRoom.Type == RoomType.Start)
                EmitSignal(SignalName.BannerMessage, "Act I · 血月墓园 — 推开哥特门探索地牢（Tab 地图传送）", 3.0f);
            else
                EmitSignal(SignalName.BannerMessage, $"{CurrentRoom.DisplayName}", 1.6f);
        }

        _minimap?.UpdateState(CurrentRoom.GridPos, _inCombat);
        EmitSignal(SignalName.RoomChanged, CurrentRoom.DisplayName, Floor.CountClearedRooms(), Floor.Rooms.Count);
    }

    private Vector2 GetEntryPosition(DoorDirection enteredFromDoor)
    {
        float midX = _roomWidth * 0.5f;
        float midY = (WalkMinY + WalkMaxY) * 0.5f;
        return enteredFromDoor switch
        {
            DoorDirection.North => new Vector2(midX, WalkMinY + 24f),
            DoorDirection.South => new Vector2(midX, WalkMaxY - 24f),
            DoorDirection.West  => new Vector2(56f, midY),
            DoorDirection.East  => new Vector2(_roomWidth - 56f, midY),
            _                   => new Vector2(midX, midY)
        };
    }

    private void ClearCurrentRoomObjects()
    {
        _doors.Clear();
        _interactables.Clear();
        _tracks.Clear();
        _aliveEnemies = 0;
        _pendingTelegraphs = 0;
        _interactPrompt.Visible = false;

        foreach (Node child in _roomVisualRoot.GetChildren())
            child.QueueFree();

        foreach (Node child in WorldEntities.GetChildren())
        {
            if (child == Player) continue;
            child.QueueFree();
        }
    }

    private void BuildRoomDoors()
    {
        float midX = _roomWidth * 0.5f;
        float midY = (WalkMinY + WalkMaxY) * 0.5f;

        foreach (var dir in DoorDirectionExtensions.AllCardinals)
        {
            if ((CurrentRoom.Doors & dir) == 0) continue;
            var neighbor = Floor.GetRoom(CurrentRoom.GridPos + dir.ToOffset());
            if (neighbor == null) continue;

            Vector2 pos = dir switch
            {
                DoorDirection.North => new Vector2(midX, 122f),
                DoorDirection.South => new Vector2(midX, 344f),
                DoorDirection.West  => new Vector2(18f, midY),
                DoorDirection.East  => new Vector2(_roomWidth - 18f, midY),
                _ => Vector2.Zero
            };

            var door = new RoomDoor { Name = $"Door_{dir}" };
            door.Initialize(dir, neighbor, pos);
            _roomVisualRoot.AddChild(door);
            _doors.Add(door);
        }
    }

    private void SetDoorsUnlocked(bool unlocked)
    {
        foreach (var door in _doors)
            door.SetUnlocked(unlocked);
    }

    // ==================== 土豆兄弟式并行刷怪导演 ====================
    private void StartRoomCombat()
    {
        _inCombat = true;
        _combatElapsed = 0f;
        _aliveEnemies = 0;
        _pendingTelegraphs = 0;
        _tracks.Clear();

        SetDoorsUnlocked(false);
        Player.SetExplorationSpeedBoost(false);

        int depth = Math.Max(1, CurrentRoom.DepthFromStart);

        if (CurrentRoom.Type == RoomType.BloodTide)
        {
            _isTimedRoom = true;
            _timedRemaining = 32f;
            _maxConcurrentEnemies = 12;
            _tideTimerLabel.Visible = true;

            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 0.3f, EndTime = 30.5f,
                Interval = 3.2f, IntervalDecay = 0.14f, MinInterval = 1.6f,
                MinCount = 2, MaxCount = 3, ClusterRadius = 46f, NextSpawnAt = 0.3f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "hell_hound",
                StartTime = 5.5f, EndTime = 30.0f,
                Interval = 5.8f, IntervalDecay = 0.25f, MinInterval = 3.2f,
                MinCount = 1, MaxCount = 2, ClusterRadius = 90f, NextSpawnAt = 5.5f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "skeleton_ranged",
                StartTime = 11.0f, EndTime = 29.0f,
                Interval = 7.5f, IntervalDecay = 0.2f, MinInterval = 5.0f,
                MinCount = 1, MaxCount = 2, ClusterRadius = 140f, NextSpawnAt = 11.0f
            });

            EmitSignal(SignalName.BannerMessage, "血月潮汐！坚持 32 秒并尽可能清怪掠金！", 2.4f);
        }
        else if (CurrentRoom.Type == RoomType.Boss)
        {
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            _maxConcurrentEnemies = 6;

            // 关底 Boss 熔炉屠夫居中隆重登场 + 少量助战游魂
            SpawnTelegraphedEnemy("brute_boss", new Vector2(_roomWidth * 0.68f, 232f), new Color("#ff2244"));
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 7.5f, EndTime = 26.0f,
                Interval = 9.0f, IntervalDecay = 0f, MinInterval = 9.0f,
                MinCount = 2, MaxCount = 2, ClusterRadius = 70f, NextSpawnAt = 7.5f
            });

            EmitSignal(SignalName.BannerMessage, "【Act I 关底】熔炉屠夫降临！", 2.8f);
        }
        else if (CurrentRoom.Type == RoomType.Elite)
        {
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            _maxConcurrentEnemies = 8;

            _tracks.Add(new ActiveTrack
            {
                EnemyId = "hell_hound",
                StartTime = 0.4f, EndTime = 14.0f,
                Interval = 5.5f, IntervalDecay = 0.3f, MinInterval = 3.8f,
                MinCount = 2, MaxCount = 2, ClusterRadius = 95f, NextSpawnAt = 0.4f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "skeleton_ranged",
                StartTime = 1.8f, EndTime = 16.0f,
                Interval = 6.2f, IntervalDecay = 0.2f, MinInterval = 4.5f,
                MinCount = 2, MaxCount = 2, ClusterRadius = 150f, NextSpawnAt = 1.8f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 3.0f, EndTime = 15.0f,
                Interval = 5.2f, IntervalDecay = 0.2f, MinInterval = 3.6f,
                MinCount = 2, MaxCount = 3, ClusterRadius = 52f, NextSpawnAt = 3.0f
            });

            EmitSignal(SignalName.BannerMessage, "猩红死斗！高危精英小队来袭！", 2.2f);
        }
        else
        {
            // 普通清剿战斗房（按深度自动抬升编组强度）
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            _maxConcurrentEnemies = 7;

            float endT = 8.5f + depth * 2.2f;
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 0.35f, EndTime = endT,
                Interval = 4.2f, IntervalDecay = 0.15f, MinInterval = 2.6f,
                MinCount = 2, MaxCount = depth >= 3 ? 3 : 2, ClusterRadius = 48f, NextSpawnAt = 0.35f
            });

            if (depth >= 1)
            {
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "skeleton_ranged",
                    StartTime = 2.2f, EndTime = endT,
                    Interval = 6.4f, IntervalDecay = 0.2f, MinInterval = 4.5f,
                    MinCount = 1, MaxCount = depth >= 3 ? 2 : 1, ClusterRadius = 120f, NextSpawnAt = 2.2f
                });
            }

            if (depth >= 2)
            {
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "hell_hound",
                    StartTime = 4.2f, EndTime = endT,
                    Interval = 6.8f, IntervalDecay = 0.2f, MinInterval = 4.5f,
                    MinCount = 1, MaxCount = 2, ClusterRadius = 100f, NextSpawnAt = 4.2f
                });
            }

            EmitSignal(SignalName.BannerMessage, $"{CurrentRoom.DisplayName} — 肃清裂土魔物！", 1.8f);
        }
    }

    private void UpdateCombatDirector(float dt)
    {
        _combatElapsed += dt;

        if (_isTimedRoom)
        {
            _timedRemaining = MathF.Max(0f, _timedRemaining - dt);
            _tideTimerLabel.Text = $"血月潮汐  {_timedRemaining:0.0}s";
            if (_timedRemaining <= 0f)
            {
                FinishTimedBloodTide();
                return;
            }
        }

        // 零冷场加速：场上清光且尚有未结束轨道时，立刻将最近轨道压到 0.35s 内进场！
        int totalThreat = _aliveEnemies + _pendingTelegraphs;
        if (totalThreat == 0)
        {
            float soonest = float.MaxValue;
            ActiveTrack nextTr = null;
            foreach (var tr in _tracks)
            {
                if (tr.Finished) continue;
                if (tr.NextSpawnAt < soonest)
                {
                    soonest = tr.NextSpawnAt;
                    nextTr = tr;
                }
            }
            if (nextTr != null && nextTr.NextSpawnAt > _combatElapsed + 0.35f)
                nextTr.NextSpawnAt = _combatElapsed + 0.35f;
        }

        bool anyTrackRemaining = false;
        foreach (var tr in _tracks)
        {
            if (tr.Finished) continue;
            if (_combatElapsed > tr.EndTime)
            {
                tr.Finished = true;
                continue;
            }

            anyTrackRemaining = true;
            if (_combatElapsed >= tr.NextSpawnAt)
            {
                if (_aliveEnemies + _pendingTelegraphs < _maxConcurrentEnemies)
                {
                    int count = (int)GD.RandRange(tr.MinCount, tr.MaxCount);
                    SpawnClusterWithTelegraph(tr.EnemyId, count, tr.ClusterRadius);
                    tr.Interval = MathF.Max(tr.MinInterval, tr.Interval - tr.IntervalDecay);
                    tr.NextSpawnAt = _combatElapsed + tr.Interval;
                }
                else
                {
                    // 满编时稍延 0.6s 再试
                    tr.NextSpawnAt = _combatElapsed + 0.6f;
                }
            }
        }

        if (!_isTimedRoom && !anyTrackRemaining && _aliveEnemies <= 0 && _pendingTelegraphs <= 0)
        {
            FinishRoomCombat();
        }
    }

    private void SpawnClusterWithTelegraph(string enemyId, int count, float clusterRadius)
    {
        Vector2 anchor = PickSafeSpawnPoint(110f);
        Color col = enemyId == "hell_hound"
            ? new Color("#ff7e29")
            : (enemyId == "skeleton_ranged" ? new Color("#c084fc") : new Color("#ff3b5c"));

        for (int i = 0; i < count; i++)
        {
            if (_aliveEnemies + _pendingTelegraphs >= _maxConcurrentEnemies)
                break;

            Vector2 offset = i == 0
                ? Vector2.Zero
                : new Vector2(
                    (float)GD.RandRange(-clusterRadius, clusterRadius),
                    (float)GD.RandRange(-clusterRadius * 0.45f, clusterRadius * 0.45f));

            Vector2 pos = ClampToArena(anchor + offset);
            if (Player != null && pos.DistanceTo(Player.GlobalPosition) < 88f)
                pos = PickSafeSpawnPoint(108f);

            SpawnTelegraphedEnemy(enemyId, pos, col);
        }
    }

    private void SpawnTelegraphedEnemy(string enemyId, Vector2 pos, Color runeColor)
    {
        _pendingTelegraphs++;
        var tel = new SpawnTelegraph();
        tel.Initialize(pos, 0.85f, runeColor, finalPos =>
        {
            _pendingTelegraphs = Math.Max(0, _pendingTelegraphs - 1);
            if (!_inCombat || _runFinished) return;

            // 借鉴 Brotato 踩中红叉自动安全挪位机制，彻底杜绝贴脸瞬刷！
            Vector2 spawnPos = finalPos;
            if (Player != null && spawnPos.DistanceTo(Player.GlobalPosition) < 44f)
                spawnPos = PickSafeSpawnPoint(104f);

            SpawnEnemyNow(enemyId, spawnPos);
        });
        _roomVisualRoot.AddChild(tel);
    }

    private void SpawnEnemyNow(string enemyId, Vector2 pos)
    {
        if (!GameCatalog.EnemyMap.TryGetValue(enemyId, out var data))
            data = GameCatalog.EnemyMap["zombie_melee"];

        float depthScale = 1f + Math.Max(0, CurrentRoom.DepthFromStart - 1) * 0.08f;
        float eliteMult = CurrentRoom.Type == RoomType.Elite ? 1.25f : 1.0f;

        var enemy = new EnemyController { GlobalPosition = pos };
        enemy.MinWalkY = WalkMinY;
        enemy.MaxWalkY = WalkMaxY;
        enemy.Initialize(
            data,
            depthScale * eliteMult,
            1.0f + Math.Max(0, CurrentRoom.DepthFromStart - 1) * 0.05f,
            WorldEntities,
            26f,
            _roomWidth - 26f,
            OnCoinPicked
        );
        enemy.EnemyDied += OnEnemyDied;
        WorldEntities.AddChild(enemy);
        _aliveEnemies++;
    }

    private void OnEnemyDied(EnemyController enemy)
    {
        _aliveEnemies = Math.Max(0, _aliveEnemies - 1);
        Floor.TotalKills++;
    }

    private void FinishTimedBloodTide()
    {
        _tideTimerLabel.Visible = false;
        // 潮汐倒计时归零：全图残余小怪灰飞烟灭！
        foreach (Node child in WorldEntities.GetChildren())
        {
            if (child is EnemyController e && !e.IsDead)
                e.QueueFree();
        }
        _aliveEnemies = 0;
        _pendingTelegraphs = 0;
        FinishRoomCombat();
    }

    private void FinishRoomCombat()
    {
        _inCombat = false;
        _isTimedRoom = false;
        _tideTimerLabel.Visible = false;
        CurrentRoom.Cleared = true;
        Floor.ClearedCombatRooms++;

        // 全图金币与掉落自动高速磁吸进兜（Brotato 灵魂爽感！）
        foreach (Node child in WorldEntities.GetChildren())
        {
            if (child is PickupItem item)
                item.ActivateGlobalMagnet();
        }

        if (CurrentRoom.Type == RoomType.Boss)
        {
            _runFinished = true;
            Player?.SetCombatInputEnabled(false);
            AudioManager.Instance?.PlaySfx("stage_clear", 0f, -4f);
            int bonus = 150;
            GameManager.Instance?.CompleteStage(1, Floor.RunCoins, victory: true);
            EmitSignal(SignalName.BannerMessage, "熔炉屠夫伏诛！Act I · 血月地狱通关！", 3.0f);
            EmitSignal(SignalName.RunEnded, true, Floor.RunCoins, bonus);
            return;
        }

        if (CurrentRoom.Type == RoomType.Elite)
        {
            // 精英房通关额外掉血瓶 + 大堆金币
            SpawnPickup(PickupType.Health, 30, new Vector2(_roomWidth * 0.5f - 22f, 232f), magnet: false);
            SpawnPickup(PickupType.Coin, 45, new Vector2(_roomWidth * 0.5f + 22f, 232f), magnet: true);
        }

        SetDoorsUnlocked(true);
        Player.SetExplorationSpeedBoost(true);
        AudioManager.Instance?.PlaySfx("pickup", 0.04f, -6f);
        EmitSignal(SignalName.BannerMessage, "庭院肃清！哥特门符文已点亮（移速 +35%）", 2.0f);
        _minimap?.UpdateState(CurrentRoom.GridPos, combatLocked: false);
        EmitSignal(SignalName.RoomChanged, CurrentRoom.DisplayName, Floor.CountClearedRooms(), Floor.Rooms.Count);
    }

    private void SpawnPickup(PickupType type, int val, Vector2 pos, bool magnet)
    {
        var p = new PickupItem();
        p.Initialize(type, val, pos, OnCoinPicked);
        if (magnet) p.ActivateGlobalMagnet();
        WorldEntities.AddChild(p);
    }

    // ==================== 场景化功能房间交互（篝火 / 宝箱 / 黑市 / 奇遇） ====================
    private void BuildRoomFeatures()
    {
        float midX = _roomWidth * 0.5f;
        float midY = 228f;

        switch (CurrentRoom.Type)
        {
            case RoomType.Campfire:
                BuildCampfireProp(new Vector2(midX, midY));
                break;

            case RoomType.Treasure:
                BuildTreasureAltar(new Vector2(midX, midY));
                break;

            case RoomType.Shop:
                BuildShopPedestal(0, new Vector2(midX - 110f, midY), "血瓶 (回 45 HP)", 35, new Color("#ff4d6d"), () =>
                {
                    Player.Health.Heal(45);
                    FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -28), "+45 HP", new Color("#7ee787"), 12);
                });
                BuildShopPedestal(1, new Vector2(midX, midY), "军械弹药箱 (补满备弹)", 25, new Color("#ffd166"), () =>
                {
                    Player.RefillAmmo(999);
                    FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -28), "弹药补满!", new Color("#ffd166"), 12);
                });
                BuildShopPedestal(2, new Vector2(midX + 110f, midY), "余烬强心剂 (+20 最大生命)", 65, new Color("#68c2ff"), () =>
                {
                    Player.Health.IncreaseMaxHp(20, healGained: true);
                    FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -28), "最大生命 +20!", new Color("#68c2ff"), 12);
                });
                break;

            case RoomType.Event:
                BuildMysteryObelisk(new Vector2(midX, midY));
                break;
        }
    }

    private void BuildCampfireProp(Vector2 pos)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        holder.AddChild(new ColorRect { Position = new Vector2(-18, 4), Size = new Vector2(36, 10), Color = new Color("#1d162b") });
        holder.AddChild(new ColorRect { Position = new Vector2(-14, 2), Size = new Vector2(28, 6), Color = new Color("#3c2a24") });

        if (!CurrentRoom.FeatureConsumed && ResourceLoader.Exists("res://Assets/Sprites/Environment/Cemetery/brazier_flame.res"))
        {
            var frames = ResourceLoader.Load<SpriteFrames>("res://Assets/Sprites/Environment/Cemetery/brazier_flame.res");
            if (frames != null)
            {
                var flame = new AnimatedSprite2D
                {
                    Name = "Flame",
                    SpriteFrames = frames,
                    Centered = false,
                    Offset = new Vector2(-56f, -136f),
                    Position = new Vector2(0, 2),
                    Scale = new Vector2(1.05f, 1.05f),
                    TextureFilter = TextureFilterEnum.Nearest
                };
                flame.Play("default");
                holder.AddChild(flame);
            }
        }

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = "[E] 围炉休整（回复 40% 最大生命）",
            CanUse = () => !CurrentRoom.FeatureConsumed,
            OnInteract = () =>
            {
                CurrentRoom.FeatureConsumed = true;
                int healAmt = Mathf.RoundToInt(Player.Health.MaxHp * 0.40f);
                int gained = Player.Health.Heal(healAmt);
                AudioManager.Instance?.PlaySfx("pickup", 0.03f, -4f);
                FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -30), $"余烬回温 +{gained} HP", new Color("#ffae42"), 12);
                var flame = holder.GetNodeOrNull<Node>("Flame");
                flame?.QueueFree();
            }
        });
    }

    private void BuildTreasureAltar(Vector2 pos)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        holder.AddChild(new ColorRect { Position = new Vector2(-20, -4), Size = new Vector2(40, 14), Color = new Color("#2c233a") });
        var chest = new ColorRect
        {
            Name = "Chest",
            Position = new Vector2(-13, -18),
            Size = new Vector2(26, 16),
            Color = CurrentRoom.FeatureConsumed ? new Color("#453d54") : new Color("#ffd166")
        };
        holder.AddChild(chest);

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = "[E] 开启金色遗物宝箱（+25 最大生命 · 满血 · +50G）",
            CanUse = () => !CurrentRoom.FeatureConsumed,
            OnInteract = () =>
            {
                CurrentRoom.FeatureConsumed = true;
                chest.Color = new Color("#453d54");
                Player.Health.IncreaseMaxHp(25, healGained: true);
                Player.Health.Heal(Player.Health.MaxHp);
                Player.RefillAmmo(999);
                OnCoinPicked(50);
                AudioManager.Instance?.PlaySfx("stage_clear", 0.04f, -6f);
                FloatingText.Spawn(WorldEntities, pos + new Vector2(0, -30), "圣坛赐福！生命+25 & +50G", new Color("#ffd166"), 12);
            }
        });
    }

    private void BuildShopPedestal(int idx, Vector2 pos, string label, int cost, Color glowColor, Action applyBuy)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        holder.AddChild(new ColorRect { Position = new Vector2(-16, -2), Size = new Vector2(32, 10), Color = new Color("#211b30") });
        var itemBox = new ColorRect
        {
            Position = new Vector2(-8, -16),
            Size = new Vector2(16, 14),
            Color = CurrentRoom.PurchasedShopIndices.Contains(idx) ? new Color("#363042", 0.4f) : glowColor
        };
        holder.AddChild(itemBox);

        var priceLbl = new Label
        {
            Text = CurrentRoom.PurchasedShopIndices.Contains(idx) ? "已售罄" : $"{cost} G",
            Position = new Vector2(-28, 10),
            Size = new Vector2(56, 14),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleLabel(priceLbl, 9, GothicUiTheme.TextGold, 2);
        holder.AddChild(priceLbl);

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = $"[E] 购买 {label} — {cost} G",
            CanUse = () => !CurrentRoom.PurchasedShopIndices.Contains(idx),
            OnInteract = () =>
            {
                if (Floor.RunCoins < cost)
                {
                    AudioManager.Instance?.PlaySfx("empty_click", 0.04f, -6f);
                    FloatingText.Spawn(WorldEntities, pos + new Vector2(0, -24), "金币不足！", new Color("#ff4d6d"), 11);
                    return;
                }
                Floor.RunCoins -= cost;
                EmitSignal(SignalName.CoinsChanged, Floor.RunCoins);
                CurrentRoom.PurchasedShopIndices.Add(idx);
                itemBox.Color = new Color("#363042", 0.4f);
                priceLbl.Text = "已售罄";
                AudioManager.Instance?.PlaySfx("buy", 0.04f, -5f);
                applyBuy();
            }
        });
    }

    private void BuildMysteryObelisk(Vector2 pos)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        holder.AddChild(new ColorRect { Position = new Vector2(-10, -34), Size = new Vector2(20, 42), Color = new Color("#241b36") });
        var rune = new ColorRect
        {
            Position = new Vector2(-4, -24),
            Size = new Vector2(8, 18),
            Color = CurrentRoom.FeatureConsumed ? new Color("#4c4260") : new Color("#c084fc")
        };
        holder.AddChild(rune);

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = "[E] 触碰血月石碑（献祭 18 HP 换取 +95 G 与弹药补满）",
            CanUse = () => !CurrentRoom.FeatureConsumed,
            OnInteract = () =>
            {
                if (Player.Health.CurrentHp <= 20)
                {
                    FloatingText.Spawn(WorldEntities, pos + new Vector2(0, -36), "鲜血不足以回应祭坛…", new Color("#c084fc"), 11);
                    return;
                }
                CurrentRoom.FeatureConsumed = true;
                rune.Color = new Color("#4c4260");
                Player.Health.TakeDamage(18, Vector2.Zero);
                Player.RefillAmmo(999);
                OnCoinPicked(95);
                AudioManager.Instance?.PlaySfx("pickup", 0.05f, -4f);
                FloatingText.Spawn(WorldEntities, pos + new Vector2(0, -36), "血契成立！+95 G", new Color("#c084fc"), 12);
            }
        });
    }

    // ==================== 主循环：战斗调度 / 实体门穿行 / 场景交互 ====================
    public override void _Process(double delta)
    {
        if (_runFinished || Player == null || Player.IsDead)
            return;

        float dt = (float)delta;
        if (_doorGraceTimer > 0f)
            _doorGraceTimer = MathF.Max(0f, _doorGraceTimer - dt);

        if (_inCombat)
        {
            UpdateCombatDirector(dt);
            return;
        }

        if (_transitioning)
            return;

        // 检查最近可交互机关（按 E 触发）
        InteractiveProp nearest = null;
        float bestDist = 48f;
        foreach (var prop in _interactables)
        {
            if (!prop.CanUse()) continue;
            float d = Player.GlobalPosition.DistanceTo(prop.Position);
            if (d < bestDist)
            {
                bestDist = d;
                nearest = prop;
            }
        }

        if (nearest != null)
        {
            _interactPrompt.Text = nearest.PromptText;
            _interactPrompt.Visible = true;
            if (Input.IsPhysicalKeyPressed(Key.E) && _doorGraceTimer <= 0f)
            {
                _doorGraceTimer = 0.35f;
                nearest.OnInteract();
            }
        }
        else
        {
            _interactPrompt.Visible = false;
        }

        // 检查实体门穿行
        if (_doorGraceTimer <= 0f)
        {
            foreach (var door in _doors)
            {
                if (door.IsPlayerInsideTrigger(Player.GlobalPosition))
                {
                    TransitionToRoom(door.TargetRoom.GridPos, door.Direction.Opposite());
                    break;
                }
            }
        }
    }

    private void OnFastTravelRequested(Vector2I targetGridPos)
    {
        if (_inCombat || _transitioning || _runFinished) return;
        var room = Floor.GetRoom(targetGridPos);
        if (room == null || !room.Cleared || targetGridPos == CurrentRoom.GridPos) return;

        AudioManager.Instance?.PlaySfx("dodge_roll", 0.04f, -6f);
        TransitionToRoom(targetGridPos, DoorDirection.None);
    }

    private void TransitionToRoom(Vector2I targetGridPos, DoorDirection enteredFromDoor)
    {
        _transitioning = true;
        Player.SetCombatInputEnabled(false);

        var tw = CreateTween();
        tw.TweenProperty(_fadeRect, "color:a", 1f, 0.14f);
        tw.TweenCallback(Callable.From(() =>
        {
            EnterRoom(targetGridPos, enteredFromDoor);
        }));
        tw.TweenProperty(_fadeRect, "color:a", 0f, 0.16f);
        tw.TweenCallback(Callable.From(() =>
        {
            _transitioning = false;
            if (!_runFinished && Player != null && !Player.IsDead)
                Player.SetCombatInputEnabled(true);
        }));
    }

    private Vector2 PickSafeSpawnPoint(float minDistFromPlayer)
    {
        for (int i = 0; i < 16; i++)
        {
            Vector2 cand = new(
                (float)GD.RandRange(54.0, _roomWidth - 54.0),
                (float)GD.RandRange(WalkMinY + 14.0, WalkMaxY - 14.0));
            if (Player == null || cand.DistanceTo(Player.GlobalPosition) >= minDistFromPlayer)
                return cand;
        }
        return new Vector2(_roomWidth * 0.72f, 232f);
    }

    private Vector2 ClampToArena(Vector2 p) => new(
        Mathf.Clamp(p.X, 46f, _roomWidth - 46f),
        Mathf.Clamp(p.Y, WalkMinY + 12f, WalkMaxY - 12f));

    private void OnCoinPicked(int amount)
    {
        Floor.RunCoins += amount;
        EmitSignal(SignalName.CoinsChanged, Floor.RunCoins);
    }

    private void OnPlayerDied()
    {
        if (_runFinished) return;
        _runFinished = true;
        _inCombat = false;
        _tideTimerLabel.Visible = false;
        Player?.SetCombatInputEnabled(false);
        GameManager.Instance?.CompleteStage(1, Floor.RunCoins, victory: false);
        EmitSignal(SignalName.RunEnded, false, Floor.RunCoins, 0);
    }
}
