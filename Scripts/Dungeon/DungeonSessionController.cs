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
    [Signal] public delegate void StarMapReadyChangedEventHandler(bool readyToChoose);
    [Signal] public delegate void BossEncounterChangedEventHandler(EnemyController boss);
    [Signal] public delegate void RunEndedEventHandler(bool victory, int runCoins, int bonusCoins);

    public ActMapGraph ActMap { get; private set; }
    public ActMapNode CurrentMapNode { get; private set; }
    public DungeonFloorData Floor { get; private set; }
    public RoomNodeData CurrentRoom { get; private set; }
    public PlayerController Player { get; private set; }
    public StageCamera Camera { get; private set; }
    public Node2D WorldEntities { get; private set; }
    public RelicRuntime Relics { get; private set; }
    public int CurrentSubFloor { get; private set; } = 1;
    public int RunCoins { get; private set; }
    public int TotalRunKills { get; private set; }

    public bool IsStarMapOpen => _starMapUi != null && _starMapUi.IsOpen;
    public bool IsModalOpen => _choiceModal != null && _choiceModal.IsOpen;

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
    private float _autoOpenMapTimer = -1f;
    private bool _bossVictoryPending;
    private float _bossVictoryDelayTimer = -1f;

    private CanvasLayer _overlayLayer;
    private ColorRect _fadeRect;
    private Label _tideTimerLabel;
    private Label _interactPrompt;
    private ActStarMapUi _starMapUi;
    private DungeonChoiceModal _choiceModal;

    private sealed class InteractiveProp
    {
        public Node2D Visual;
        public Vector2 Position;
        public string PromptText;
        public Func<bool> CanUse;
        public Action OnInteract;
    }

    public void StartNewRun(int? seed = null, bool startAtBoss = false)
    {
        _runSeed = seed ?? (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF);
        CurrentSubFloor = 1;
        RunCoins = 0;
        TotalRunKills = 0;
        _bossVictoryPending = false;
        _bossVictoryDelayTimer = -1f;

        ActMap = ActMapGenerator.GenerateAct1(_runSeed);
        // 兼容旧字段引用（当前整幕以 ActMap 11 列横向星图为主驱动）
        Floor = new DungeonFloorData
        {
            ActNumber = ActMap.ActNumber,
            SubFloor = 1,
            ActTitle = $"{ActMap.ActRoman} · {ActMap.ActName}",
            Seed = _runSeed,
            FloorEnemyHpScale = 1.0f
        };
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
            GlobalPosition = new Vector2(210f, 238f),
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

        _starMapUi = new ActStarMapUi { Name = "ActStarMapUi" };
        _starMapUi.NodeSelected += OnStarMapNodeSelected;
        _starMapUi.MapClosed += OnStarMapClosed;
        AddChild(_starMapUi);

        ActMapNode firstNode = ActMap.CurrentNode;
        if (startAtBoss && ActMap != null)
        {
            ActMapNode bossNode = null;
            foreach (var column in ActMap.Columns)
            {
                foreach (ActMapNode candidate in column)
                {
                    if (candidate != null && candidate.IsBossNode)
                    {
                        bossNode = candidate;
                        break;
                    }
                }
                if (bossNode != null) break;
            }
            if (bossNode == null && ActMap.NodeById.TryGetValue(ActMap.BossNodeId, out var fallbackBoss))
                bossNode = fallbackBoss;
            if (bossNode != null)
            {
                ActMap.CurrentNodeId = bossNode.Id;
                ActMap.PendingNextNodeId = -1;
                if (!ActMap.VisitedOrder.Contains(bossNode.Id))
                    ActMap.VisitedOrder.Add(bossNode.Id);
                firstNode = bossNode;
            }
            Player?.RefillAmmo(999);
        }

        EnterMapNode(firstNode);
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

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_runFinished || _transitioning || Player == null || Player.IsDead)
            return;
        if (_choiceModal != null && _choiceModal.IsOpen)
            return;

        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Tab)
        {
            ToggleStarMapFromUi();
            GetViewport().SetInputAsHandled();
        }
    }

    public void ToggleStarMapFromUi()
    {
        if (_runFinished || _transitioning || _starMapUi == null || ActMap == null)
            return;
        if (_choiceModal != null && _choiceModal.IsOpen)
            return;

        if (_starMapUi.IsOpen)
        {
            _starMapUi.Close();
            return;
        }

        _autoOpenMapTimer = -1f;
        bool canSelect = CanSelectNextStarNow();
        OpenStarMap(canSelect);
    }

    private bool CanSelectNextStarNow()
    {
        if (_inCombat || _runFinished || CurrentMapNode == null || CurrentRoom == null)
            return false;
        if (CurrentMapNode.IsBossNode || CurrentMapNode.NextNodeIds.Count == 0)
            return false;
        return CurrentRoom.Cleared;
    }

    private void OpenStarMap(bool allowSelection, string customHint = null)
    {
        if (_starMapUi == null || ActMap == null || _starMapUi.IsOpen)
            return;

        _interactPrompt.Visible = false;
        Player?.SetCombatInputEnabled(false);
        _starMapUi.Open(ActMap, allowSelection, customHint);
    }

    private void OnStarMapClosed()
    {
        _doorGraceTimer = 0.28f;
        if (!_runFinished && !_transitioning && Player != null && !Player.IsDead && (_choiceModal == null || !_choiceModal.IsOpen))
            Player.SetCombatInputEnabled(true);
    }

    private void OnStarMapNodeSelected(ActMapNode chosen)
    {
        if (chosen == null || _runFinished) return;

        // 清除可能残余的旧门，随后在庭院北拱中央轰然破土升起专属哥特巨门！
        foreach (var old in _doors)
        {
            if (IsInstanceValid(old))
                old.QueueFree();
        }
        _doors.Clear();

        var risingGate = new RoomDoor { Name = $"RisingGate_{chosen.Id}" };
        Vector2 gatePos = new(_roomWidth * 0.5f, 124f);
        risingGate.InitializeRisingGate(chosen, gatePos);
        _roomVisualRoot.AddChild(risingGate);
        _doors.Add(risingGate);

        // 若玩家恰好站在门底正中央，轻柔向下让出半步空间方便观摩破土演出
        if (Player != null && Player.GlobalPosition.DistanceTo(gatePos) < 42f)
            Player.GlobalPosition = new Vector2(Player.GlobalPosition.X, MathF.Max(Player.GlobalPosition.Y, WalkMinY + 46f));

        EmitSignal(SignalName.StarMapReadyChanged, false);
        EmitSignal(SignalName.BannerMessage, $"命运之门破土开启 → 前往【{chosen.Room.DisplayName}】", 2.4f);

        risingGate.PlayRiseFromGround(Camera, () =>
        {
            _doorGraceTimer = 0.15f;
        });
    }

    private void ScheduleAutoStarMap(float delaySec)
    {
        if (!CanSelectNextStarNow()) return;
        if (ActMap != null && ActMap.PendingNextNodeId >= 0) return;
        _autoOpenMapTimer = delaySec;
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

    private void EnterMapNode(ActMapNode node)
    {
        if (node == null) return;

        CurrentMapNode = node;
        CurrentRoom = node.Room;
        CurrentRoom.Visited = true;
        CurrentRoom.Discovered = true;
        ActMap.CurrentNodeId = node.Id;
        ActMap.PendingNextNodeId = -1;
        if (!ActMap.VisitedOrder.Contains(node.Id))
            ActMap.VisitedOrder.Add(node.Id);

        // 随横向推进列数平滑提升难度基准（Col 0 轻松热身 -> Col 10 关底守棺苦行王）
        CurrentSubFloor = Math.Clamp(1 + node.Column / 2, 1, 5);
        Floor.FloorEnemyHpScale = node.Column switch
        {
            0 => 0.80f,
            1 => 0.90f,
            2 => 0.98f,
            3 => 1.06f,
            4 => 1.10f,
            5 => 1.15f,
            6 => 1.22f,
            7 => 1.30f,
            8 => 1.38f,
            _ => 1.45f
        };

        // 清理上一房间的环境、门、残余子弹/尸体/预警（保留唯一主角！）
        ClearCurrentRoomObjects();
        _autoOpenMapTimer = -1f;
        EmitSignal(SignalName.BossEncounterChanged, (EnemyController)null);
        EmitSignal(SignalName.StarMapReadyChanged, false);

        _roomWidth = CurrentRoom.Type is RoomType.Boss or RoomType.Elite or RoomType.BloodTide ? 800f : 740f;
        Camera.Unlock();
        Camera.MinX = 320f;
        Camera.MaxX = MathF.Max(320f, _roomWidth - 320f);
        Camera.FixedY = 180f;

        Color roomTint = CurrentRoom.Type switch
        {
            RoomType.Treasure  => new Color(1.08f, 1.00f, 0.86f),
            RoomType.Campfire  => new Color(1.08f, 0.94f, 0.86f),
            RoomType.Shop      => new Color(0.90f, 0.96f, 1.08f),
            RoomType.Event     => new Color(0.96f, 0.88f, 1.08f),
            RoomType.Oracle    => new Color(1.04f, 0.95f, 1.12f),
            RoomType.BloodTide => new Color(1.12f, 0.84f, 0.88f),
            RoomType.Boss      => new Color(1.10f, 0.82f, 0.84f),
            _ => node.Column >= 6 ? new Color(1.04f, 0.88f, 0.92f) : Colors.White
        };

        var env = new CemeteryEnvironment { Name = "CourtyardEnv" };
        _roomVisualRoot.AddChild(env);
        env.BuildCourtyard(_roomWidth, roomTint, Camera, CurrentRoom.RoomSeed);

        // 玩家从庭院偏左下方稳稳入场，重置物理插值防止拖影
        Player.SetWalkBounds(28f, _roomWidth - 28f, WalkMinY, WalkMaxY);
        Player.GlobalPosition = new Vector2(180f, 246f);
        Player.ResetPhysicsInterpolation();
        Camera.SnapTo(new Vector2(Mathf.Clamp(Player.GlobalPosition.X, Camera.MinX, Camera.MaxX), Camera.FixedY));
        _doorGraceTimer = 0.55f;

        // 构建房间功能设施或开战（星图选路后再从地底升起大门！）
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
            Player.SetExplorationSpeedBoost(true);
            BuildRoomFeatures();
            EmitSignal(SignalName.StarMapReadyChanged, true);

            string roomBanner = CurrentRoom.Type switch
            {
                RoomType.Treasure => "中期喘息圣棺 · 开启圣坛择取质变遗物",
                RoomType.Oracle   => "稀世神谕圣堂 · 参悟神谕三赐",
                RoomType.Shop     => "暗影黑市 · 补给完成后按 [Tab] 展星图启门",
                RoomType.Campfire => "余烬篝火 · 休整回血或铸魂武器改造",
                RoomType.Event    => "《神曲》碎片祭坛 · 走近按 [E] 审视",
                _ => CurrentRoom.DisplayName
            };
            EmitSignal(SignalName.BannerMessage, roomBanner, 2.3f);
        }

        int stepIdx = node.Column + 1;
        EmitSignal(SignalName.RoomChanged, $"{ActMap.ActRoman} · {stepIdx}/{ActMapGraph.TotalColumns} · {CurrentRoom.DisplayName}", stepIdx, ActMapGraph.TotalColumns);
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
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "cinder_cage",
                StartTime = 2.2f, EndTime = 32.0f,
                Interval = 5.8f, IntervalDecay = 0.22f, MinInterval = 2.8f,
                MinCount = 1, MaxCount = 2, ClusterRadius = 68f, NextSpawnAt = 2.2f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "bell_penitent",
                StartTime = 5.8f, EndTime = 31.5f,
                Interval = 9.5f, IntervalDecay = 0.25f, MinInterval = 6.2f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 64f, NextSpawnAt = 5.8f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "flayer_seraph",
                StartTime = 9.2f, EndTime = 31.0f,
                Interval = 8.8f, IntervalDecay = 0.22f, MinInterval = 5.4f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 118f, NextSpawnAt = 9.2f
            });

            EmitSignal(SignalName.BannerMessage, "血月潮汐！坚守 34 秒并尽可能收割掠金！", 2.4f);
        }
        else if (CurrentRoom.Type == RoomType.Boss)
        {
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            _maxConcurrentEnemies = 5;
            _tokenPool.Configure(maxMelee: 2, maxRanged: 1, meleeStagger: 0.32f, rangedStagger: 0.50f);

            // 守棺苦行王居中隆重登场：前 10 秒纯粹 1v1 读招，之后仅极低频率补充火笼/血墓剑骸提供补给
            SpawnTelegraphedEnemy("brute_boss", new Vector2(_roomWidth * 0.68f, 232f), new Color("#f2c97d"), asElite: false);
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 12.0f, EndTime = 54.0f,
                Interval = 15.0f, IntervalDecay = 0f, MinInterval = 15.0f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 68f, NextSpawnAt = 12.0f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "cinder_cage",
                StartTime = 20.0f, EndTime = 52.0f,
                Interval = 17.0f, IntervalDecay = 0f, MinInterval = 17.0f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 68f, NextSpawnAt = 20.0f
            });

            EmitSignal(SignalName.BannerMessage, "【Act I 关底】守棺苦行王降临！", 2.8f);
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
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "cinder_cage",
                StartTime = 2.0f, EndTime = 14.0f + CurrentSubFloor * 1.2f,
                Interval = 6.2f, IntervalDecay = 0.18f, MinInterval = 4.2f,
                MinCount = 1, MaxCount = CurrentSubFloor >= 4 ? 2 : 1, ClusterRadius = 68f, NextSpawnAt = 2.0f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "bell_penitent",
                StartTime = 4.2f, EndTime = 14.0f + CurrentSubFloor * 1.2f,
                Interval = 9.2f, IntervalDecay = 0.20f, MinInterval = 6.6f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 64f, NextSpawnAt = 4.2f
            });
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "flayer_seraph",
                StartTime = 5.0f, EndTime = 14.0f + CurrentSubFloor * 1.2f,
                Interval = 9.0f, IntervalDecay = 0.20f, MinInterval = 6.2f,
                MinCount = 1, MaxCount = 1, ClusterRadius = 118f, NextSpawnAt = 5.0f
            });

            EmitSignal(SignalName.BannerMessage, "猩红死斗！狂化精英小队来袭！", 2.2f);
        }
        else
        {
            // 普通清剿战斗房：Col 0 利落暖手两波速战 -> 随横向推进平滑抬升兵种协同！
            _isTimedRoom = false;
            _tideTimerLabel.Visible = false;
            int col = CurrentMapNode?.Column ?? 0;
            int tier = CurrentSubFloor + (col >= 5 ? 1 : 0);
            _maxConcurrentEnemies = col == 0 ? 6 : Math.Clamp(5 + tier, 6, 10);
            _tokenPool.Configure(maxMelee: 2, maxRanged: 2, meleeStagger: 0.30f, rangedStagger: 0.45f);

            float endT = col == 0 ? 4.4f : (7.0f + col * 0.85f);
            _tracks.Add(new ActiveTrack
            {
                EnemyId = "zombie_melee",
                StartTime = 0.35f, EndTime = endT,
                Interval = col == 0 ? 3.2f : MathF.Max(2.6f, 4.1f - CurrentSubFloor * 0.22f),
                IntervalDecay = 0.16f, MinInterval = 2.2f,
                MinCount = 2, MaxCount = tier >= 3 ? 3 : 2, ClusterRadius = 48f, NextSpawnAt = 0.35f
            });

            if (col >= 1)
            {
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "skeleton_ranged",
                    StartTime = 2.0f, EndTime = endT,
                    Interval = MathF.Max(4.2f, 6.4f - CurrentSubFloor * 0.32f), IntervalDecay = 0.20f, MinInterval = 3.8f,
                    MinCount = 1, MaxCount = tier >= 4 ? 2 : 1, ClusterRadius = 125f, NextSpawnAt = 2.0f
                });
            }

            if (col >= 2)
            {
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "hell_hound",
                    StartTime = 3.4f, EndTime = endT,
                    Interval = MathF.Max(4.0f, 6.5f - CurrentSubFloor * 0.35f), IntervalDecay = 0.22f, MinInterval = 3.6f,
                    MinCount = 1, MaxCount = tier >= 5 ? 2 : 1, ClusterRadius = 100f, NextSpawnAt = 3.4f
                });
            }

            if (col == 0)
            {
                // 开局第一间普通房：血墓剑骸 + 三只新怪全部提前登场，进本 10 秒内即可体验三套新机制
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "cinder_cage",
                    StartTime = 0.75f, EndTime = endT,
                    Interval = 4.4f, IntervalDecay = 0.18f, MinInterval = 2.8f,
                    MinCount = 1, MaxCount = 2, ClusterRadius = 68f, NextSpawnAt = 0.75f
                });
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "bell_penitent",
                    StartTime = 1.35f, EndTime = endT,
                    Interval = 6.8f, IntervalDecay = 0.20f, MinInterval = 4.8f,
                    MinCount = 1, MaxCount = 1, ClusterRadius = 64f, NextSpawnAt = 1.35f
                });
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "flayer_seraph",
                    StartTime = 1.95f, EndTime = endT,
                    Interval = 6.6f, IntervalDecay = 0.20f, MinInterval = 4.6f,
                    MinCount = 1, MaxCount = 1, ClusterRadius = 118f, NextSpawnAt = 1.95f
                });
            }
            else
            {
                // 后续普通房持续混编：四足火笼、吊钟守卫、中距鞭魔随层数递进增强存在感
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "cinder_cage",
                    StartTime = 1.0f, EndTime = endT,
                    Interval = MathF.Max(4.2f, 6.8f - CurrentSubFloor * 0.30f), IntervalDecay = 0.22f, MinInterval = 3.4f,
                    MinCount = 1, MaxCount = tier >= 4 ? 2 : 1, ClusterRadius = 68f, NextSpawnAt = 1.0f
                });
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "bell_penitent",
                    StartTime = 2.4f, EndTime = endT,
                    Interval = MathF.Max(6.2f, 9.4f - CurrentSubFloor * 0.28f), IntervalDecay = 0.20f, MinInterval = 5.4f,
                    MinCount = 1, MaxCount = 1, ClusterRadius = 64f, NextSpawnAt = 2.4f
                });
                _tracks.Add(new ActiveTrack
                {
                    EnemyId = "flayer_seraph",
                    StartTime = 3.0f, EndTime = endT,
                    Interval = MathF.Max(5.8f, 8.8f - CurrentSubFloor * 0.28f), IntervalDecay = 0.20f, MinInterval = 5.0f,
                    MinCount = 1, MaxCount = 1, ClusterRadius = 118f, NextSpawnAt = 3.0f
                });
            }

            string combatMsg = col == 0
                ? "ACT I · 万魔殿 — 肃清裂土魔物后展开命运星图（随时按 Tab 预览）"
                : $"{CurrentRoom.DisplayName} — 肃清裂土魔物！";
            EmitSignal(SignalName.BannerMessage, combatMsg, col == 0 ? 2.8f : 1.7f);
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
            : enemyId switch
            {
                "hell_hound" => new Color("#ff7e29"),
                "skeleton_ranged" => new Color("#c084fc"),
                "bell_penitent" => new Color("#d49a45"),
                "cinder_cage" => new Color("#ff5e2b"),
                "flayer_seraph" => new Color("#e83868"),
                _ => new Color("#ff3b5c")
            };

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
            // Act I 关底守棺苦行王：基础 110 HP × 1.65 = 182 HP（91 HP 触发 50% 锁血爆甲转阶段）
            hpMult = 1.65f;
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
        enemy.Camera = Camera;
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
        if (enemy.Data != null && enemy.Data.AiType == EnemyAiType.CoffinKingBoss
            && CurrentRoom != null && CurrentRoom.Type == RoomType.Boss && !_bossVictoryPending)
        {
            BeginBossVictorySequence();
        }
    }

    private void BeginBossVictorySequence()
    {
        if (_bossVictoryPending) return;
        _bossVictoryPending = true;
        _bossVictoryDelayTimer = 2.75f;
        _inCombat = false;
        _isTimedRoom = false;
        _tideTimerLabel.Visible = false;
        _tracks.Clear();
        _tokenPool.Reset();

        foreach (Node child in WorldEntities.GetChildren())
        {
            if (child is EnemyController enemy && !enemy.IsDead)
                enemy.ForceVanishInEmbers();
            else if (child is Projectile projectile && !projectile.FromPlayer)
                projectile.QueueFree();
        }
        _aliveEnemies = 0;
        _pendingTelegraphs = 0;
        EmitSignal(SignalName.BossEncounterChanged, (EnemyController)null);
        Player?.SetCombatInputEnabled(false);
    }

    private void CompleteBossVictorySequence()
    {
        _bossVictoryPending = false;
        _bossVictoryDelayTimer = -1f;
        if (_runFinished) return;
        _runFinished = true;
        if (CurrentRoom != null)
            CurrentRoom.Cleared = true;
        Floor.ClearedCombatRooms++;
        Relics?.OnRoomCleared();
        EmitSignal(SignalName.BossEncounterChanged, (EnemyController)null);
        EmitSignal(SignalName.StarMapReadyChanged, false);
        Player?.SetCombatInputEnabled(false);
        AudioManager.Instance?.PlaySfx("stage_clear", 0f, -4f);
        int bonus = 25;
        GameManager.Instance?.CompleteStage(1, RunCoins, victory: true);
        EmitSignal(SignalName.BannerMessage, "守棺苦行王伏诛！Act I 万魔殿全破！", 3.4f);
        EmitSignal(SignalName.RunEnded, true, RunCoins, bonus);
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
            if (!_bossVictoryPending)
                BeginBossVictorySequence();
            return;
        }

        if (CurrentRoom.Type == RoomType.Elite)
        {
            // 精英房通关：必掉 +1 血心、高额赏金（炽焰精英额外加赏），升起猩红遗物石台，拾完自动展星图！
            int bounty = (CurrentMapNode != null && CurrentMapNode.HasFlameSeal) ? 10 : 6;
            SpawnPickup(PickupType.Health, 1, new Vector2(_roomWidth * 0.5f - 44f, 238f), magnet: false);
            SpawnPickup(PickupType.Coin, bounty, new Vector2(_roomWidth * 0.5f + 44f, 238f), magnet: true);
            BuildEliteRelicAltar(new Vector2(_roomWidth * 0.5f, 224f));
        }

        Player.SetExplorationSpeedBoost(true);
        AudioManager.Instance?.PlaySfx("pickup", 0.04f, -6f);
        EmitSignal(SignalName.StarMapReadyChanged, true);

        if (CurrentRoom.Type == RoomType.Elite)
        {
            EmitSignal(SignalName.BannerMessage, "猩红精英伏诛！拾取遗物后自动展开命运星图", 2.4f);
        }
        else
        {
            EmitSignal(SignalName.BannerMessage, "庭院肃清！命运星图即将展开……", 1.8f);
            ScheduleAutoStarMap(0.95f);
        }

        int stepIdx = (CurrentMapNode?.Column ?? 0) + 1;
        EmitSignal(SignalName.RoomChanged, $"{ActMap.ActRoman} · {stepIdx}/{ActMapGraph.TotalColumns} · {CurrentRoom.DisplayName}", stepIdx, ActMapGraph.TotalColumns);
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

            case RoomType.Oracle:
                BuildOracleAltar(new Vector2(midX, midY));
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
                    ScheduleAutoStarMap(0.60f);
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
                        ScheduleAutoStarMap(0.60f);
                    },
                    onSkipped: () =>
                    {
                        EndModalInteraction();
                        ScheduleAutoStarMap(0.55f);
                    });
            }
        });
    }

    private void BuildOracleAltar(Vector2 pos)
    {
        var holder = new Node2D { Position = pos };
        _roomVisualRoot.AddChild(holder);

        // 圣金神谕祭台 + 悬浮全视星眼徽章 + 圣洁光柱
        holder.AddChild(new ColorRect { Position = new Vector2(-28, -4), Size = new Vector2(56, 14), Color = new Color("#1d162c") });
        holder.AddChild(new ColorRect { Position = new Vector2(-22, -8), Size = new Vector2(44, 6), Color = new Color("#6e593e") });

        var beam = new ColorRect
        {
            Position = new Vector2(-14, -72),
            Size = new Vector2(28, 66),
            Color = new Color("#ffe08a", CurrentRoom.FeatureConsumed ? 0.04f : 0.16f)
        };
        holder.AddChild(beam);

        var oracleTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/StarMap/icon_node_oracle.png");
        TextureRect emblem = null;
        if (oracleTex != null)
        {
            emblem = GothicUiTheme.CreateSizedTextureRect(oracleTex, new Vector2(-18, -46), new Vector2(36, 36));
            emblem.Modulate = CurrentRoom.FeatureConsumed ? new Color(0.45f, 0.42f, 0.52f, 0.5f) : Colors.White;
            holder.AddChild(emblem);
        }

        if (!CurrentRoom.FeatureConsumed && emblem != null)
        {
            var tw = emblem.CreateTween().SetLoops();
            tw.TweenProperty(emblem, "position:y", -52f, 1.15f).SetTrans(Tween.TransitionType.Sine);
            tw.TweenProperty(emblem, "position:y", -44f, 1.15f).SetTrans(Tween.TransitionType.Sine);
        }

        _interactables.Add(new InteractiveProp
        {
            Visual = holder,
            Position = pos,
            PromptText = "[E] 聆听《神曲》神谕（稀世三赐 · 择一铭刻）",
            CanUse = () => !CurrentRoom.FeatureConsumed,
            OnInteract = () =>
            {
                BeginModalInteraction();
                AudioManager.Instance?.PlaySfx("starmap_star_oracle", 0.02f, -5f);
                _choiceModal.ShowOracleBlessing(
                    Player,
                    Relics,
                    addCoins: amt => OnCoinPicked(amt),
                    summary =>
                    {
                        CurrentRoom.FeatureConsumed = true;
                        beam.Color = new Color("#ffe08a", 0.04f);
                        if (emblem != null)
                            emblem.Modulate = new Color(0.45f, 0.42f, 0.52f, 0.5f);
                        FloatingText.Spawn(WorldEntities, Player.GlobalPosition + new Vector2(0, -36), summary, new Color("#ffe08a"), 11);
                        EmitSignal(SignalName.BannerMessage, summary, 2.6f);
                        EndModalInteraction();
                        ScheduleAutoStarMap(0.65f);
                    });
            }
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
                        ScheduleAutoStarMap(0.60f);
                    },
                    onSkipped: () =>
                    {
                        EndModalInteraction();
                        ScheduleAutoStarMap(0.55f);
                    });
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
                    onFinished: () =>
                    {
                        EndModalInteraction();
                        ScheduleAutoStarMap(0.60f);
                    });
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
                                ScheduleAutoStarMap(0.60f);
                            },
                            onSkipped: () =>
                            {
                                EndModalInteraction();
                                ScheduleAutoStarMap(0.55f);
                            });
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
        if (_bossVictoryPending)
        {
            _bossVictoryDelayTimer -= dt;
            if (_bossVictoryDelayTimer <= 0f)
                CompleteBossVictorySequence();
            return;
        }
        if (_doorGraceTimer > 0f)
            _doorGraceTimer = MathF.Max(0f, _doorGraceTimer - dt);

        if (_inCombat)
        {
            UpdateCombatDirector(dt);
            return;
        }

        if (_transitioning || (_choiceModal != null && _choiceModal.IsOpen) || (_starMapUi != null && _starMapUi.IsOpen))
            return;

        // 清房/搜刮完成后顺滑自动展开命运星图择路
        if (_autoOpenMapTimer > 0f)
        {
            _autoOpenMapTimer -= dt;
            if (_autoOpenMapTimer <= 0f)
            {
                _autoOpenMapTimer = -1f;
                if (CanSelectNextStarNow() && ActMap.PendingNextNodeId < 0)
                {
                    OpenStarMap(allowSelection: true);
                    return;
                }
            }
        }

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

        // 检查破土升起的哥特巨门穿行
        if (_doorGraceTimer <= 0f)
        {
            foreach (var door in _doors)
            {
                if (door.IsPlayerInsideTrigger(Player.GlobalPosition) && door.TargetMapNode != null)
                {
                    TransitionToMapNode(door.TargetMapNode);
                    break;
                }
            }
        }
    }

    private void TransitionToMapNode(ActMapNode targetNode)
    {
        if (targetNode == null || _transitioning) return;
        _transitioning = true;
        _autoOpenMapTimer = -1f;
        Player.SetCombatInputEnabled(false);

        var tw = CreateTween();
        tw.TweenProperty(_fadeRect, "color:a", 1f, 0.16f);
        tw.TweenCallback(Callable.From(() =>
        {
            EnterMapNode(targetNode);
        }));
        tw.TweenProperty(_fadeRect, "color:a", 0f, 0.18f);
        tw.TweenCallback(Callable.From(() =>
        {
            _transitioning = false;
            if (!_runFinished && Player != null && !Player.IsDead && !IsStarMapOpen && !IsModalOpen)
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
