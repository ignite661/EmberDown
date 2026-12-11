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
    [Signal] public delegate void FloorChangedEventHandler(string floorTitle, int subFloor, int totalRooms);
    [Signal] public delegate void BossEncounterChangedEventHandler(EnemyController boss);
    [Signal] public delegate void RunEndedEventHandler(bool victory, int runCoins, int bonusCoins);

    public DungeonFloorData Floor { get; private set; }
    public RoomNodeData CurrentRoom { get; private set; }
    public PlayerController Player { get; private set; }
    public StageCamera Camera { get; private set; }
    public Node2D WorldEntities { get; private set; }
    public RelicRuntime Relics { get; private set; }
    public int CurrentSubFloor { get; private set; } = 1;
    public int RunCoins { get; private set; }
    public int TotalRunKills { get; private set; }

    private int _runSeed;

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
        public bool SpawnAsElite;
        public bool Finished;
    }

    private readonly List<ActiveTrack> _tracks = new();
    private readonly AttackTokenPool _tokenPool = new();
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
    private DungeonChoiceModal _choiceModal;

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
        _runSeed = seed ?? (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF);
        CurrentSubFloor = 1;
        RunCoins = 0;
        TotalRunKills = 0;

        Floor = DungeonFloorGenerator.GenerateFloor(FloorBlueprint.CreateAct1Floor(CurrentSubFloor), _runSeed);
        Relics = new RelicRuntime(_runSeed);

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

        Relics.CombatRoot = WorldEntities;
        Relics.Camera = Camera;
        Relics.GetCurrentCoins = () => RunCoins;
        Relics.OnDropCoinsPenalty = loss =>
        {
            if (loss <= 0) return;
            AddRunCoins(-loss);
        };

        Player = new PlayerController
        {
            GlobalPosition = new Vector2(370f, 232f),
            CombatRoot = WorldEntities,
            Camera = Camera,
            Relics = Relics,
            UseRunLocalProgression = true
        };
        Player.SetWalkBounds(28f, _roomWidth - 28f, WalkMinY, WalkMaxY);
        Player.PlayerDied += OnPlayerDied;
        WorldEntities.AddChild(Player);
        Camera.Target = Player;

        BuildOverlays();

        _choiceModal = new DungeonChoiceModal { Name = "DungeonChoiceModal" };
        AddChild(_choiceModal);

        _minimap = new DungeonMinimapHud { Name = "DungeonMinimapHud" };
        _minimap.RequestFastTravel += OnFastTravelRequested;
        AddChild(_minimap);
        _minimap.Bind(Floor, Floor.StartPos);

        EnterRoom(Floor.StartPos, DoorDirection.None);
    }

    private void AddRunCoins(int delta)
    {
        RunCoins = Math.Max(0, RunCoins + delta);
        if (Floor != null) Floor.RunCoins = RunCoins;
        EmitSignal(SignalName.CoinsChanged, RunCoins);
    }

    private bool TrySpendRunCoins(int cost)
    {
        if (RunCoins < cost) return false;
        AddRunCoins(-cost);
        return true;
    }

    private void DescendToNextFloor()
    {
        if (_transitioning || _runFinished || CurrentSubFloor >= FloorBlueprint.Act1TotalFloors) return;
        _transitioning = true;
        Player.SetCombatInputEnabled(false);
        AudioManager.Instance?.PlaySfx("stage_clear", 0.04f, -6f);

        var tw = CreateTween();
        tw.TweenProperty(_fadeRect, "color:a", 1f, 0.24f);
        tw.TweenCallback(Callable.From(() =>
        {
            CurrentSubFloor++;
            var bp = FloorBlueprint.CreateAct1Floor(CurrentSubFloor);
            Floor = DungeonFloorGenerator.GenerateFloor(bp, _runSeed + CurrentSubFloor * 104729);
            Floor.RunCoins = RunCoins;
            _minimap?.Bind(Floor, Floor.StartPos);
            EmitSignal(SignalName.FloorChanged, Floor.ActTitle, CurrentSubFloor, Floor.Rooms.Count);
            EnterRoom(Floor.StartPos, DoorDirection.None);
        }));
        tw.TweenProperty(_fadeRect, "color:a", 0f, 0.28f);
        tw.TweenCallback(Callable.From(() =>
        {
            _transitioning = false;
            if (!_runFinished && Player != null && !Player.IsDead)
                Player.SetCombatInputEnabled(true);
        }));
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
        EmitSignal(SignalName.BossEncounterChanged, (EnemyController)null);

        _roomWidth = CurrentRoom.Type is RoomType.Boss or RoomType.Elite or RoomType.BloodTide or RoomType.Descent ? 800f : 740f;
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
            RoomType.Descent   => new Color(1.08f, 0.90f, 0.84f),
            RoomType.Boss      => new Color(1.10f, 0.82f, 0.84f),
            _ => CurrentSubFloor switch
            {
                2 => new Color(0.98f, 0.95f, 0.98f),
                3 => new Color(1.03f, 0.92f, 0.94f),
                4 => new Color(0.92f, 0.90f, 1.02f),
                5 => new Color(1.06f, 0.86f, 0.88f),
                _ => Colors.White
            }
        };

        var env = new CemeteryEnvironment { Name = "CourtyardEnv" };
        _roomVisualRoot.AddChild(env);
        env.BuildCourtyard(_roomWidth, roomTint, Camera, CurrentRoom.RoomSeed);

        // 生成四向实体哥特门
        BuildRoomDoors();

        // 根据推开的门放置玩家入口站位（重置物理插值防止跨房瞬间拖影！）
        Player.SetWalkBounds(28f, _roomWidth - 28f, WalkMinY, WalkMaxY);
        Player.GlobalPosition = GetEntryPosition(enteredFromDoor);
        Player.ResetPhysicsInterpolation();
        Camera.SnapTo(new Vector2(Mathf.Clamp(Player.GlobalPosition.X, Camera.MinX, Camera.MaxX), Camera.FixedY));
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
            {
                string floorBanner = CurrentSubFloor == 1
                    ? $"{Floor.ActTitle} (1/5) — 推开哥特门探索地牢（Tab 地图传送）"
                    : $"踏入 {Floor.ActTitle} ({CurrentSubFloor}/{FloorBlueprint.Act1TotalFloors})";
                EmitSignal(SignalName.BannerMessage, floorBanner, CurrentSubFloor == 1 ? 3.0f : 2.2f);
            }
            else
            {
                EmitSignal(SignalName.BannerMessage, $"{CurrentRoom.DisplayName}", 1.5f);
            }
        }

        _minimap?.UpdateState(CurrentRoom.GridPos, _inCombat);
        EmitSignal(SignalName.RoomChanged, $"{Floor.ActNumber}-{Floor.SubFloor} · {CurrentRoom.DisplayName}", Floor.CountClearedRooms(), Floor.Rooms.Count);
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
        _tokenPool.Reset();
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
        _tokenPool.Reset();
        Relics?.OnRoomCombatStart();

        SetDoorsUnlocked(false);
        Player.SetExplorationSpeedBoost(false);

        int depth = Math.Max(1, CurrentRoom.DepthFromStart);

        if (CurrentRoom.Type == RoomType.BloodTide)
        {
            _isTimedRoom = true;
            _timedRemaining = 34f;
            _maxConcurrentEnemies = 13;
            _tideTimerLabel.Visible = true;
            _tokenPool.Configure(maxMelee: 2, maxRanged: 2, meleeStagger: 0.26f, rangedStagger: 0.38f);

            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 0.3f, EndTime = 32.5f,
                Interval = 3.1f, IntervalDecay = 0.16f, MinInterval = 1.45f,
                MinCount = 2, MaxCount = 3, ClusterRadius = 48f, NextSpawnAt = 0.3f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "hell_hound",
                StartTime = 6.5f, EndTime = 32.0f,
                Interval = 5.6f, IntervalDecay = 0.25f, MinInterval = 3.0f,
                MinCount = 1, MaxCount = 2, ClusterRadius = 92f, NextSpawnAt = 6.5f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "skeleton_ranged",
                StartTime = 12.5f, EndTime = 31.0f,
                Interval = 7.2f, IntervalDecay = 0.22f, MinInterval = 4.6f,
                MinCount = 1, MaxCount = 2, ClusterRadius = 145f, NextSpawnAt = 12.5f
            });

            EmitSignal(SignalName.BannerMessage, "血月潮汐！坚守 34 秒并尽可能收割掠金！", 2.4f);
        }
        else if (CurrentRoom.Type == RoomType.Boss)
        {
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            _maxConcurrentEnemies = 5;
            _tokenPool.Configure(maxMelee: 2, maxRanged: 1, meleeStagger: 0.32f, rangedStagger: 0.50f);

            // 关底 Boss 熔炉屠夫居中隆重登场：前 6 秒纯粹 1v1 读招，之后穿插少量补给小怪
            SpawnTelegraphedEnemy("brute_boss", new Vector2(_roomWidth * 0.68f, 232f), new Color("#ff2244"), asElite: false);
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 6.5f, EndTime = 30.0f,
                Interval = 11.0f, IntervalDecay = 0f, MinInterval = 11.0f,
                MinCount = 2, MaxCount = 2, ClusterRadius = 75f, NextSpawnAt = 6.5f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "skeleton_ranged",
                StartTime = 14.0f, EndTime = 26.0f,
                Interval = 12.5f, IntervalDecay = 0f, MinInterval = 12.5f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 60f, NextSpawnAt = 14.0f
            });

            EmitSignal(SignalName.BannerMessage, "【Act I 关底】熔炉屠夫降临！", 2.8f);
        }
        else if (CurrentRoom.Type == RoomType.Descent)
        {
            // 1-1 ~ 1-4 深渊守关房：随层数递进的守门猩红精英小队，清场升起深渊下潜传送门！
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            _maxConcurrentEnemies = 6 + CurrentSubFloor;
            _tokenPool.Configure(maxMelee: 2, maxRanged: 2, meleeStagger: 0.28f, rangedStagger: 0.42f);

            string leadEnemy = CurrentSubFloor switch
            {
                1 => "zombie_melee",
                2 => "hell_hound",
                3 => "zombie_melee",
                _ => "hell_hound"
            };
            _tracks.Add(new ActiveTrack
            {
                EnemyId = leadEnemy,
                StartTime = 0.45f, EndTime = 1.0f,
                Interval = 10f, IntervalDecay = 0f, MinInterval = 10f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 40f, NextSpawnAt = 0.45f,
                SpawnAsElite = true
            });
            if (CurrentSubFloor >= 3)
            {
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "skeleton_ranged",
                    StartTime = 3.8f, EndTime = 4.4f,
                    Interval = 10f, IntervalDecay = 0f, MinInterval = 10f,
                    MinCount = 1, MaxCount = 1, ClusterRadius = 50f, NextSpawnAt = 3.8f,
                    SpawnAsElite = true
                });
            }

            float guardEnd = 8.5f + CurrentSubFloor * 2.2f;
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 1.0f, EndTime = guardEnd,
                Interval = 4.4f - CurrentSubFloor * 0.25f, IntervalDecay = 0.16f, MinInterval = 2.6f,
                MinCount = 2, MaxCount = CurrentSubFloor >= 3 ? 3 : 2, ClusterRadius = 52f, NextSpawnAt = 1.0f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "skeleton_ranged",
                StartTime = 2.6f, EndTime = guardEnd,
                Interval = 6.2f - CurrentSubFloor * 0.30f, IntervalDecay = 0.18f, MinInterval = 4.0f,
                MinCount = 1, MaxCount = CurrentSubFloor >= 4 ? 2 : 1, ClusterRadius = 135f, NextSpawnAt = 2.6f
            });
            if (CurrentSubFloor >= 2)
            {
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "hell_hound",
                    StartTime = 4.2f, EndTime = guardEnd,
                    Interval = 6.0f - CurrentSubFloor * 0.25f, IntervalDecay = 0.20f, MinInterval = 3.8f,
                    MinCount = 1, MaxCount = CurrentSubFloor >= 4 ? 2 : 1, ClusterRadius = 100f, NextSpawnAt = 4.2f
                });
            }

            EmitSignal(SignalName.BannerMessage, $"深渊守关！击败 {Floor.ActNumber}-{Floor.SubFloor} 守门魔物开启下潜之门！", 2.4f);
        }
        else if (CurrentRoom.Type == RoomType.Elite)
        {
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            _maxConcurrentEnemies = 7 + Math.Min(3, CurrentSubFloor / 2);
            _tokenPool.Configure(maxMelee: 2, maxRanged: 2, meleeStagger: 0.25f, rangedStagger: 0.40f);

            // 猩红狂化精英领队（高血量 + 猩红气场 + 丰厚掉金）
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "hell_hound",
                StartTime = 0.5f, EndTime = 1.0f,
                Interval = 10f, IntervalDecay = 0f, MinInterval = 10f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 40f, NextSpawnAt = 0.5f,
                SpawnAsElite = true
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 5.2f, EndTime = 5.8f,
                Interval = 10f, IntervalDecay = 0f, MinInterval = 10f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 40f, NextSpawnAt = 5.2f,
                SpawnAsElite = true
            });
            // 协同小队轨道
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 1.2f, EndTime = 13.5f + CurrentSubFloor * 1.2f,
                Interval = 4.6f, IntervalDecay = 0.2f, MinInterval = 3.2f,
                MinCount = 2, MaxCount = 3, ClusterRadius = 52f, NextSpawnAt = 1.2f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "skeleton_ranged",
                StartTime = 2.4f, EndTime = 14.0f + CurrentSubFloor * 1.2f,
                Interval = 6.0f, IntervalDecay = 0.2f, MinInterval = 4.2f,
                MinCount = 1, MaxCount = 2, ClusterRadius = 150f, NextSpawnAt = 2.4f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "hell_hound",
                StartTime = 6.8f, EndTime = 13.5f + CurrentSubFloor * 1.2f,
                Interval = 5.8f, IntervalDecay = 0.2f, MinInterval = 4.0f,
                MinCount = 1, MaxCount = 2, ClusterRadius = 95f, NextSpawnAt = 6.8f
            });

            EmitSignal(SignalName.BannerMessage, "猩红死斗！狂化精英小队来袭！", 2.2f);
        }
        else
        {
            // 普通清剿战斗房（按层数与深度平滑抬升：1-1 轻松暖手 -> 1-2 冥犬入场 -> 1-4/1-5 高压三兵种协同）
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            int tier = CurrentSubFloor + (depth >= 3 ? 1 : 0);
            _maxConcurrentEnemies = Math.Clamp(5 + tier, 6, 10);
            _tokenPool.Configure(maxMelee: 2, maxRanged: 2, meleeStagger: 0.30f, rangedStagger: 0.45f);

            float endT = 7.5f + CurrentSubFloor * 1.6f + depth * 1.4f;
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 0.35f, EndTime = endT,
                Interval = MathF.Max(2.6f, 4.1f - CurrentSubFloor * 0.22f), IntervalDecay = 0.16f, MinInterval = 2.2f,
                MinCount = 2, MaxCount = tier >= 3 ? 3 : 2, ClusterRadius = 48f, NextSpawnAt = 0.35f
            });

            if (CurrentSubFloor >= 1 && (depth >= 2 || CurrentSubFloor >= 2))
            {
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "skeleton_ranged",
                    StartTime = 2.2f, EndTime = endT,
                    Interval = MathF.Max(4.2f, 6.5f - CurrentSubFloor * 0.32f), IntervalDecay = 0.20f, MinInterval = 3.8f,
                    MinCount = 1, MaxCount = tier >= 4 ? 2 : 1, ClusterRadius = 125f, NextSpawnAt = 2.2f
                });
            }

            if (CurrentSubFloor >= 2 || depth >= 3)
            {
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "hell_hound",
                    StartTime = 3.6f, EndTime = endT,
                    Interval = MathF.Max(4.0f, 6.6f - CurrentSubFloor * 0.35f), IntervalDecay = 0.22f, MinInterval = 3.6f,
                    MinCount = 1, MaxCount = tier >= 5 ? 2 : 1, ClusterRadius = 100f, NextSpawnAt = 3.6f
                });
            }

            EmitSignal(SignalName.BannerMessage, $"{CurrentRoom.DisplayName} — 肃清裂土魔物！", 1.7f);
        }
    }

    private void UpdateCombatDirector(float dt)
    {
        _combatElapsed += dt;
        _tokenPool.Update(dt);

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
                    SpawnClusterWithTelegraph(tr.EnemyId, count, tr.ClusterRadius, tr.SpawnAsElite);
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

    private void SpawnClusterWithTelegraph(string enemyId, int count, float clusterRadius, bool asElite = false)
    {
        Vector2 anchor = PickSafeSpawnPoint(110f);
        Color col = asElite
            ? new Color("#ff1e42")
            : (enemyId == "hell_hound"
                ? new Color("#ff7e29")
                : (enemyId == "skeleton_ranged" ? new Color("#c084fc") : new Color("#ff3b5c")));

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

            SpawnTelegraphedEnemy(enemyId, pos, col, asElite);
        }
    }

    private void SpawnTelegraphedEnemy(string enemyId, Vector2 pos, Color runeColor, bool asElite = false)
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

            SpawnEnemyNow(enemyId, spawnPos, asElite);
        });
        _roomVisualRoot.AddChild(tel);
    }

    private void SpawnEnemyNow(string enemyId, Vector2 pos, bool asElite = false)
    {
        if (!GameCatalog.EnemyMap.TryGetValue(enemyId, out var data))
            data = GameCatalog.EnemyMap["zombie_melee"];

        int depthStep = Math.Max(0, CurrentRoom.DepthFromStart - 1);
        float hpMult;
        float dmgMult;

        if (data.IsBoss)
        {
            // 1-5 关底熔炉屠夫：基础 80 HP × 1.875 = 150 HP（75 HP 触发二阶段熔炉过载 + 冲锋火球！），普攻 1 / 冲锋 2
            hpMult = 1.875f;
            dmgMult = 1.0f;
        }
        else
        {
            float depthHp = 1.0f + depthStep * 0.05f;
            float roomMult = asElite ? 1.55f : 1.0f;
            hpMult = depthHp * roomMult * Floor.FloorEnemyHpScale;
            dmgMult = 1.0f; // 严格归一化：所有常规与精英伤害恒定为 1 滴血！
        }

        var enemy = new EnemyController { GlobalPosition = pos };
        enemy.MinWalkY = WalkMinY;
        enemy.MaxWalkY = WalkMaxY;
        enemy.TokenPool = _tokenPool;
        enemy.Initialize(
            data,
            hpMult,
            dmgMult,
            WorldEntities,
            26f,
            _roomWidth - 26f,
            OnCoinPicked
        );
        if (asElite)
            enemy.PromoteToEliteVariant();
        enemy.EnemyDied += OnEnemyDied;
        WorldEntities.AddChild(enemy);
        _aliveEnemies++;
        if (data.IsBoss)
            EmitSignal(SignalName.BossEncounterChanged, enemy);
    }

    private void OnEnemyDied(EnemyController enemy)
    {
        _aliveEnemies = Math.Max(0, _aliveEnemies - 1);
        Floor.TotalKills++;
        TotalRunKills++;
        Relics?.OnEnemyKilled(enemy, Player);
    }

    private void FinishTimedBloodTide()
    {
        _tideTimerLabel.Visible = false;
        // 潮汐倒计时归零：全图残余小怪集体余烬魂爆化灰 + 屏幕震动 + 潮汐赏金爆发！
        int purged = 0;
        foreach (Node child in WorldEntities.GetChildren())
        {
            if (child is EnemyController e && !e.IsDead)
            {
                e.ForceVanishInEmbers();
                purged++;
            }
        }
        if (purged > 0)
        {
            Camera?.AddShake(5.5f);
            AudioManager.Instance?.PlaySfx("enemy_die", 0.05f, -4f);
        }
        SpawnPickup(PickupType.Coin, 6, new Vector2(_roomWidth * 0.5f, 232f), magnet: true);
        _aliveEnemies = 0;
        _pendingTelegraphs = 0;
        _tokenPool.Reset();
        FinishRoomCombat();
    }

    private void FinishRoomCombat()
    {
        _inCombat = false;
        _isTimedRoom = false;
        _tideTimerLabel.Visible = false;
        CurrentRoom.Cleared = true;
        Floor.ClearedCombatRooms++;
        Relics?.OnRoomCleared();

        // 全图金币与掉落自动高速磁吸进兜（Brotato 灵魂爽感！）
        foreach (Node child in WorldEntities.GetChildren())
        {
            if (child is PickupItem item)
                item.ActivateGlobalMagnet();
        }

        if (CurrentRoom.Type == RoomType.Boss)
        {
            _runFinished = true;
            EmitSignal(SignalName.BossEncounterChanged, (EnemyController)null);
            Player?.SetCombatInputEnabled(false);
            AudioManager.Instance?.PlaySfx("stage_clear", 0f, -4f);
            int bonus = 25;
            GameManager.Instance?.CompleteStage(1, RunCoins, victory: true);
            EmitSignal(SignalName.BannerMessage, "熔炉屠夫伏诛！Act I 五层血月地狱全破！", 3.2f);
            EmitSignal(SignalName.RunEnded, true, RunCoins, bonus);
            return;
        }

        if (CurrentRoom.Type == RoomType.Descent)
        {
            SpawnPickup(PickupType.Coin, 5, new Vector2(_roomWidth * 0.5f + 46f, 238f), magnet: true);
            if (CurrentSubFloor % 2 == 0)
                SpawnPickup(PickupType.Health, 1, new Vector2(_roomWidth * 0.5f - 46f, 238f), magnet: false);
            BuildDescentPortal(new Vector2(_roomWidth * 0.5f, 224f));
        }

        if (CurrentRoom.Type == RoomType.Elite)
        {
            // 精英房通关：必掉 +1 血心、+6G 赏金，并升起猩红遗物石台（3 选 1 质变遗物！）
            SpawnPickup(PickupType.Health, 1, new Vector2(_roomWidth * 0.5f - 44f, 238f), magnet: false);
            SpawnPickup(PickupType.Coin, 6, new Vector2(_roomWidth * 0.5f + 44f, 238f), magnet: true);
            BuildEliteRelicAltar(new Vector2(_roomWidth * 0.5f, 224f));
        }

        SetDoorsUnlocked(true);
        Player.SetExplorationSpeedBoost(true);
        AudioManager.Instance?.PlaySfx("pickup", 0.04f, -6f);
        string clearMsg = CurrentRoom.Type switch
        {
            RoomType.Descent => $"守关肃清！深渊传送门已开启（按 E 下潜至 1-{CurrentSubFloor + 1}）",
            RoomType.Elite => "猩红精英伏诛！拾取石台遗物（移速 +35%）",
            _ => "庭院肃清！哥特门符文已点亮（移速 +35%）"
        };
        EmitSignal(SignalName.BannerMessage, clearMsg, 2.3f);
        _minimap?.UpdateState(CurrentRoom.GridPos, combatLocked: false);
        EmitSignal(SignalName.RoomChanged, $"{Floor.ActNumber}-{Floor.SubFloor} · {CurrentRoom.DisplayName}", Floor.CountClearedRooms(), Floor.Rooms.Count);
    }

    private void SpawnPickup(PickupType type, int val, Vector2 pos, bool magnet)
    {
        var p = new PickupItem();
        p.Initialize(type, val, pos, OnCoinPicked);
        if (magnet) p.ActivateGlobalMagnet();
        WorldEntities.AddChild(p);
    }

    // ==================== 场景化功能房间交互（篝火铸魂 / 金色遗物坛 / 黑市遗物地摊 / 碎片奇遇） ====================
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

            case RoomType.Elite:
                if (!CurrentRoom.EliteRewardClaimed)
                    BuildEliteRelicAltar(new Vector2(midX, midY));
                break;

            case RoomType.Descent:
                if (CurrentSubFloor < FloorBlueprint.Act1TotalFloors)
                    BuildDescentPortal(new Vector2(midX, midY));
                break;

            case RoomType.Shop:
                BuildShopRoom(midX, midY);
                break;

            case RoomType.Event:
                BuildMysteryObelisk(new Vector2(midX, midY));
                break;
        }
    }

    private void BeginModalInteraction()
    {
        _interactPrompt.Visible = false;
        Player?.SetCombatInputEnabled(false);
    }

    private void EndModalInteraction()
    {
        _doorGraceTimer = 0.35f;
        if (!_runFinished && Player != null && !Player.IsDead)
            Player.SetCombatInputEnabled(true);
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
            PromptText = "[E] 余烬篝火（休整回血 +3 HP 或 铸魂武器质变）",
            CanUse = () => !CurrentRoom.FeatureConsumed,
            OnInteract = () =>
            {
                BeginModalInteraction();
                _choiceModal.ShowCampfireChoice(Player, Relics, summary =>
                {
                    CurrentRoom.FeatureConsumed = true;
                    var flame = holder.GetNodeOrNull<Node>("Flame");
                    flame?.QueueFree();
                    FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -34), summary, new Color("#ffd166"), 11);
                    EmitSignal(SignalName.BannerMessage, summary, 2.2f);
                    EndModalInteraction();
                });
            }
        });
    }

    private void BuildTreasureAltar(Vector2 pos)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        holder.AddChild(new ColorRect { Position = new Vector2(-22, -4), Size = new Vector2(44, 14), Color = new Color("#2c233a") });
        var chest = new ColorRect
        {
            Name = "Chest",
            Position = new Vector2(-14, -20),
            Size = new Vector2(28, 18),
            Color = CurrentRoom.FeatureConsumed ? new Color("#453d54") : new Color("#ffd166")
        };
        holder.AddChild(chest);
        var glyph = new Label
        {
            Text = "★",
            Position = new Vector2(-14, -20),
            Size = new Vector2(28, 18),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        GothicUiTheme.StyleLabel(glyph, 11, new Color("#24170c"), 0);
        holder.AddChild(glyph);

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = "[E] 开启金色遗物圣坛（3 选 1 质变遗物）",
            CanUse = () => !CurrentRoom.FeatureConsumed,
            OnInteract = () =>
            {
                var choices = Relics.RollRelicChoices(3, allowCurse: true);
                if (choices.Count == 0)
                {
                    CurrentRoom.FeatureConsumed = true;
                    chest.Color = new Color("#453d54");
                    OnCoinPicked(12);
                    FloatingText.Spawn(WorldEntities, pos + new Vector2(0, -30), "遗物全齐! 赐予 +12G", new Color("#ffd166"), 11);
                    return;
                }

                BeginModalInteraction();
                _choiceModal.ShowRelicDraft(
                    "◆ 金色遗物圣坛 ◆",
                    "从 3 件改变战斗规则的遗物中择一携行",
                    choices,
                    picked =>
                    {
                        CurrentRoom.FeatureConsumed = true;
                        chest.Color = new Color("#453d54");
                        Relics.AddRelic(picked.Id, Player);
                        FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -34), $"获得遗物：{picked.DisplayName}", picked.AccentColor, 11);
                        EmitSignal(SignalName.BannerMessage, $"已铭刻遗物【{picked.DisplayName}】", 2.2f);
                        EndModalInteraction();
                    },
                    onSkipped: () => EndModalInteraction());
            }
        });
    }

    private void BuildDescentPortal(Vector2 pos)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        // 深渊石环 + 炽橙漩涡占位传送门（可先回头逛完本层再按 E 下潜！）
        holder.AddChild(new ColorRect { Position = new Vector2(-26, -8), Size = new Vector2(52, 18), Color = new Color("#1c142a") });
        holder.AddChild(new ColorRect { Position = new Vector2(-22, -5), Size = new Vector2(44, 12), Color = new Color("#3c233a") });
        var vortex = new ColorRect { Position = new Vector2(-16, -3), Size = new Vector2(32, 8), Color = new Color("#ff7e29", 0.88f) };
        holder.AddChild(vortex);

        var beam = new ColorRect { Position = new Vector2(-12, -48), Size = new Vector2(24, 46), Color = new Color("#ff922b", 0.22f) };
        holder.AddChild(beam);

        var nextBp = FloorBlueprint.CreateAct1Floor(CurrentSubFloor + 1);
        var tag = new Label
        {
            Text = $"▼ 深渊入口 · {nextBp.Title}",
            Position = new Vector2(-84, -64),
            Size = new Vector2(168, 16),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleLabel(tag, 10, new Color("#ffd166"), 2);
        holder.AddChild(tag);

        var tw = vortex.CreateTween().SetLoops();
        tw.TweenProperty(vortex, "modulate:a", 0.45f, 0.55f);
        tw.TweenProperty(vortex, "modulate:a", 1.0f, 0.55f);

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = $"[E] 踏入深渊传送门 → 前往 {nextBp.Title}",
            CanUse = () => !_transitioning && CurrentSubFloor < FloorBlueprint.Act1TotalFloors,
            OnInteract = DescendToNextFloor
        });
    }

    private void BuildEliteRelicAltar(Vector2 pos)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        holder.AddChild(new ColorRect { Position = new Vector2(-20, -4), Size = new Vector2(40, 12), Color = new Color("#331824") });
        var gem = new ColorRect
        {
            Position = new Vector2(-11, -20),
            Size = new Vector2(22, 16),
            Color = new Color("#ff3b5c")
        };
        holder.AddChild(gem);
        var gLbl = new Label
        {
            Text = "精",
            Position = new Vector2(-11, -20),
            Size = new Vector2(22, 16),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        GothicUiTheme.StyleLabel(gLbl, 10, Colors.White, 1);
        holder.AddChild(gLbl);

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = "[E] 拾取猩红精英战利品（3 选 1 质变遗物）",
            CanUse = () => !CurrentRoom.EliteRewardClaimed,
            OnInteract = () =>
            {
                var choices = Relics.RollRelicChoices(3, allowCurse: true);
                if (choices.Count == 0)
                {
                    CurrentRoom.EliteRewardClaimed = true;
                    gem.Color = new Color("#453d54");
                    OnCoinPicked(10);
                    return;
                }

                BeginModalInteraction();
                _choiceModal.ShowRelicDraft(
                    "◆ 猩红精英战利品 ◆",
                    "强者陨落，择一遗物承接其权能",
                    choices,
                    picked =>
                    {
                        CurrentRoom.EliteRewardClaimed = true;
                        gem.Color = new Color("#453d54");
                        Relics.AddRelic(picked.Id, Player);
                        FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -34), $"获得遗物：{picked.DisplayName}", picked.AccentColor, 11);
                        EmitSignal(SignalName.BannerMessage, $"已铭刻遗物【{picked.DisplayName}】", 2.2f);
                        EndModalInteraction();
                    },
                    onSkipped: () => EndModalInteraction());
            }
        });
    }

    private void BuildShopRoom(float midX, float midY)
    {
        // 首次进入黑市时固定摇出 2 件未持有遗物并缓存，回头光顾货架保持一致！
        if (CurrentRoom.CachedShopRelicIds.Count == 0)
        {
            var rolled = Relics.RollRelicChoices(2, allowCurse: true);
            foreach (var r in rolled)
                CurrentRoom.CachedShopRelicIds.Add(r.Id);
        }

        float[] xs = { midX - 156f, midX - 52f, midX + 52f, midX + 156f };

        for (int i = 0; i < 2; i++)
        {
            int slotIdx = i;
            RelicDefinition relic = i < CurrentRoom.CachedShopRelicIds.Count
                ? RelicCatalog.GetRelic(CurrentRoom.CachedShopRelicIds[i])
                : null;

            if (relic != null && !Relics.HasRelic(relic.Id))
            {
                BuildShopPedestal(
                    slotIdx,
                    new Vector2(xs[i], midY),
                    shortTag: relic.Glyph,
                    label: $"【{relic.DisplayName}】({relic.CategoryLabel}) {relic.Description}",
                    cost: relic.ShopPrice,
                    glowColor: relic.AccentColor,
                    applyBuy: () =>
                    {
                        Relics.AddRelic(relic.Id, Player);
                        FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -32), $"购得：{relic.DisplayName}", relic.AccentColor, 11);
                    });
            }
            else
            {
                // 若该遗物已在别处取得，补位为余烬强心剂 (+2 MaxHP)
                BuildShopPedestal(
                    slotIdx,
                    new Vector2(xs[i], midY),
                    shortTag: "心",
                    label: "余烬强心剂（最大生命 +2 并回复 2 HP）",
                    cost: 12,
                    glowColor: new Color("#68c2ff"),
                    applyBuy: () =>
                    {
                        Player.Health.IncreaseMaxHp(2, healGained: true);
                        FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -28), "最大生命 +2!", new Color("#68c2ff"), 11);
                    });
            }
        }

        BuildShopPedestal(2, new Vector2(xs[2], midY), "血", "血瓶（回复 2 HP）", 6, new Color("#ff4d6d"), () =>
        {
            int h = Player.Health.Heal(2);
            FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -28), h > 0 ? $"+{h} HP" : "HP 已满", new Color("#7ee787"), 11);
        });

        BuildShopPedestal(3, new Vector2(xs[3], midY), "弹", "军械弹药箱（补满备弹）", 5, new Color("#ffd166"), () =>
        {
            Player.RefillAmmo(999);
            FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -28), "弹药补满!", new Color("#ffd166"), 11);
        });
    }

    private void BuildShopPedestal(int idx, Vector2 pos, string shortTag, string label, int cost, Color glowColor, Action applyBuy)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        bool sold = CurrentRoom.PurchasedShopIndices.Contains(idx);
        holder.AddChild(new ColorRect { Position = new Vector2(-16, -2), Size = new Vector2(32, 10), Color = new Color("#211b30") });
        var itemBox = new ColorRect
        {
            Position = new Vector2(-10, -20),
            Size = new Vector2(20, 18),
            Color = sold ? new Color("#363042", 0.4f) : glowColor
        };
        holder.AddChild(itemBox);

        var glyphLbl = new Label
        {
            Text = sold ? "×" : shortTag,
            Position = new Vector2(-10, -20),
            Size = new Vector2(20, 18),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        GothicUiTheme.StyleLabel(glyphLbl, 10, new Color("#16101f"), 0);
        holder.AddChild(glyphLbl);

        var priceLbl = new Label
        {
            Text = sold ? "已售罄" : $"{cost} G",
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
                if (!TrySpendRunCoins(cost))
                {
                    AudioManager.Instance?.PlaySfx("empty_click", 0.04f, -6f);
                    FloatingText.Spawn(WorldEntities, pos + new Vector2(0, -24), "金币不足！", new Color("#ff4d6d"), 11);
                    return;
                }
                CurrentRoom.PurchasedShopIndices.Add(idx);
                itemBox.Color = new Color("#363042", 0.4f);
                glyphLbl.Text = "×";
                priceLbl.Text = "已售罄";
                AudioManager.Instance?.PlaySfx("buy", 0.04f, -5f);
                applyBuy();
            }
        });
    }

    private void BuildMysteryObelisk(Vector2 pos)
    {
        if (string.IsNullOrEmpty(CurrentRoom.CachedEventId))
            CurrentRoom.CachedEventId = DungeonEventCatalog.PickBySeed(CurrentRoom.RoomSeed).Id;
        var ev = DungeonEventCatalog.GetById(CurrentRoom.CachedEventId);

        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        holder.AddChild(new ColorRect { Position = new Vector2(-12, -36), Size = new Vector2(24, 44), Color = new Color("#241b36") });
        var rune = new ColorRect
        {
            Position = new Vector2(-7, -28),
            Size = new Vector2(14, 20),
            Color = CurrentRoom.FeatureConsumed ? new Color("#4c4260") : ev.BannerColor
        };
        holder.AddChild(rune);
        var gLbl = new Label
        {
            Text = "?",
            Position = new Vector2(-7, -28),
            Size = new Vector2(14, 20),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        GothicUiTheme.StyleLabel(gLbl, 11, Colors.White, 1);
        holder.AddChild(gLbl);

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = $"[E] 审视「{ev.Title}」",
            CanUse = () => !CurrentRoom.FeatureConsumed,
            OnInteract = () =>
            {
                BeginModalInteraction();
                _choiceModal.ShowEventChoice(
                    ev,
                    canChoose: optIdx => CanChooseEventOption(ev.Id, optIdx),
                    resolveOption: optIdx => ResolveEventOption(ev, optIdx, rune),
                    onFinished: () => EndModalInteraction());
            }
        });
    }

    private bool CanChooseEventOption(string eventId, int optIdx)
    {
        return (eventId, optIdx) switch
        {
            ("blood_confessional", 0) => Player.Health.CurrentHp > 1,
            ("blood_confessional", 1) => RunCoins >= 8,
            ("nameless_pilgrim", 0) => Player.Health.MaxHp > 2,
            ("scale_of_greed", 0) => RunCoins >= 8,
            ("scale_of_greed", 1) => Player.Health.CurrentHp > 1,
            ("dying_candelabra", 1) => RunCoins >= 10,
            ("inverted_mirror", 1) => Player.Health.CurrentHp > 1,
            _ => true
        };
    }

    private (string ResultText, bool OpenedFollowupModal) ResolveEventOption(DungeonEventDef ev, int optIdx, ColorRect rune)
    {
        CurrentRoom.FeatureConsumed = true;
        rune.Color = new Color("#4c4260");

        switch (ev.Id)
        {
            case "blood_confessional":
                if (optIdx == 0)
                {
                    Player.Health.LoseHpDirect(1, minRemain: 1);
                    var rolled = Relics.RollRelicChoices(1, allowCurse: true);
                    if (rolled.Count > 0)
                    {
                        Relics.AddRelic(rolled[0].Id, Player);
                        AudioManager.Instance?.PlaySfx("stage_clear", 0.04f, -6f);
                        return ($"鲜血滴落忏悔席，你获得了【{rolled[0].DisplayName}】！\n{rolled[0].Description}", false);
                    }
                    OnCoinPicked(12);
                    return ("暗格空无遗物，只滑出 12 枚血染金币。", false);
                }
                if (optIdx == 1)
                {
                    TrySpendRunCoins(8);
                    int h = Player.Health.Heal(2);
                    Player.RefillAmmo(999);
                    AudioManager.Instance?.PlaySfx("pickup", 0.04f, -5f);
                    return ($"低沉祷词回响，你回复了 {h} 点生命并补满备弹。", false);
                }
                return ("你转身离开，木格后的呼吸也随之沉寂。", false);

            case "nameless_pilgrim":
                if (optIdx == 0)
                {
                    Player.Health.ReduceMaxHp(1, minCap: 2);
                    var choices = Relics.RollRelicChoices(3, allowCurse: true);
                    if (choices.Count > 0)
                    {
                        _choiceModal.ShowRelicDraft(
                            "◆ 巡礼者的铁匣 ◆",
                            "你已付出 1 点最大生命，择一遗物继承他的遗志",
                            choices,
                            picked =>
                            {
                                Relics.AddRelic(picked.Id, Player);
                                FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -34), $"继承遗物：{picked.DisplayName}", picked.AccentColor, 11);
                                EndModalInteraction();
                            },
                            onSkipped: () => EndModalInteraction());
                        return ("", true);
                    }
                    OnCoinPicked(14);
                    return ("铁匣里只余 14 G 金币。", false);
                }
                if (optIdx == 1)
                {
                    OnCoinPicked(10);
                    Player.RefillAmmo(999);
                    if (GD.Randf() < 0.50f && Player.Health.CurrentHp > 1)
                    {
                        Player.Health.LoseHpDirect(1, minRemain: 1);
                        AudioManager.Instance?.PlaySfx("player_hurt", 0.04f, -6f);
                        return ("你搜出 +10 G 与全满备弹，却被残余冷火灼伤 -1 HP！", false);
                    }
                    AudioManager.Instance?.PlaySfx("coin", 0.04f, -6f);
                    return ("你顺利取走 +10 G 与全满备弹，骸骨安静无声。", false);
                }
                {
                    int h = Player.Health.Heal(1);
                    AudioManager.Instance?.PlaySfx("pickup", 0.04f, -6f);
                    return (h > 0 ? "你向逝者微微颔首，心火沉静回复 +1 HP。" : "你向逝者微微颔首，继续踏上登途。", false);
                }

            case "scale_of_greed":
                if (optIdx == 0)
                {
                    TrySpendRunCoins(8);
                    if (GD.Randf() < 0.70f)
                    {
                        OnCoinPicked(22);
                        AudioManager.Instance?.PlaySfx("stage_clear", 0.04f, -6f);
                        return ("天平剧烈偏向你的一侧！金币如雨倾泻，净赚 +14 G！", false);
                    }
                    AudioManager.Instance?.PlaySfx("empty_click", 0.04f, -6f);
                    return ("秤盘轰然坠底，8 G 金币瞬间化为黑灰……", false);
                }
                if (optIdx == 1)
                {
                    Player.Health.LoseHpDirect(1, minRemain: 1);
                    OnCoinPicked(14);
                    AudioManager.Instance?.PlaySfx("coin", 0.04f, -5f);
                    return ("暗血注满右盘，天平吐出 14 枚滚烫金币！", false);
                }
                return ("你推开沉重铁秤，不向贪婪低头。", false);

            case "dying_candelabra":
                if (optIdx == 0)
                {
                    string gunId = Player.CurrentGun.Id;
                    int lv = Player.UpgradeGunInRun(gunId, 1);
                    AudioManager.Instance?.PlaySfx("stage_clear", 0.04f, -5f);
                    return ($"苍白圣火缠绕枪管，{Player.CurrentGun.DisplayName} 升至 Lv.{lv}！", false);
                }
                if (optIdx == 1)
                {
                    TrySpendRunCoins(10);
                    Player.Health.IncreaseMaxHp(1, healGained: true);
                    Player.Health.Heal(Player.Health.MaxHp);
                    AudioManager.Instance?.PlaySfx("pickup", 0.04f, -4f);
                    return ("圣火没入胸膛：最大生命 +1，伤势彻底痊愈！", false);
                }
                OnCoinPicked(4);
                return ("你将最后一缕烛火留给后来者，顺手拾起烛台下的 4 G。", false);

            case "inverted_mirror":
                if (optIdx == 0)
                {
                    OnCoinPicked(8);
                    var cursed = Relics.RollRelicChoices(1, allowCurse: true, onlyCurse: true);
                    if (cursed.Count > 0)
                    {
                        Relics.AddRelic(cursed[0].Id, Player);
                        AudioManager.Instance?.PlaySfx("stage_clear", 0.05f, -5f);
                        return ($"镜中倒影与你十指相扣！获得【{cursed[0].DisplayName}】与 +8 G。\n{cursed[0].Description}", false);
                    }
                    return ("诅咒之力已尽数归你所有，镜面只滑落 +8 G。", false);
                }
                if (optIdx == 1)
                {
                    Player.Health.LoseHpDirect(1, minRemain: 1);
                    var normal = Relics.RollRelicChoices(1, allowCurse: false);
                    if (normal.Count > 0)
                    {
                        Relics.AddRelic(normal[0].Id, Player);
                        AudioManager.Instance?.PlaySfx("crit_melee", 0.05f, -5f);
                        return ($"碎银割伤手掌（-1 HP），你从裂镜中夺得【{normal[0].DisplayName}】！\n{normal[0].Description}", false);
                    }
                    return ("镜面粉碎（-1 HP），里面已无遗物残留。", false);
                }
                return ("你垂下视线，从炼狱镜前从容走过。", false);
        }

        return ("祭坛恢复了沉默。", false);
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

        if (_transitioning || (_choiceModal != null && _choiceModal.IsOpen))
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
        if (_inCombat || _transitioning || _runFinished || (_choiceModal != null && _choiceModal.IsOpen)) return;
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
        AddRunCoins(amount);
    }

    private void OnPlayerDied()
    {
        if (_runFinished) return;
        _runFinished = true;
        _inCombat = false;
        _tideTimerLabel.Visible = false;
        EmitSignal(SignalName.BossEncounterChanged, (EnemyController)null);
        Player?.SetCombatInputEnabled(false);
        GameManager.Instance?.CompleteStage(1, RunCoins, victory: false);
        EmitSignal(SignalName.RunEnded, false, RunCoins, 0);
    }
}
