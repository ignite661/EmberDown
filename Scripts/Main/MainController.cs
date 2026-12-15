using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Data;
using EmberDown.Dungeon;
using EmberDown.UI;
using Godot;

namespace EmberDown.Main;

public partial class MainController : Node
{
    private Node _activeView;

    public override void _Ready()
    {
        GameManager.Instance.RequestStartStage += OnStartStage;
        GameManager.Instance.RequestStartDungeonRun += OnRequestStartDungeonRun;
        GameManager.Instance.RequestReturnHub += ShowHub;

        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg == "--dungeon")
            {
                OnStartDungeonRun();
                return;
            }
            if (arg == "--boss")
            {
                OnStartDungeonRun(startAtBoss: true);
                return;
            }
            if (arg.StartsWith("--stage=") && int.TryParse(arg.Substring(8), out int stageNum))
            {
                OnStartStage(stageNum);
                return;
            }
        }

        ShowTitle();
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RequestStartStage -= OnStartStage;
            GameManager.Instance.RequestStartDungeonRun -= OnRequestStartDungeonRun;
            GameManager.Instance.RequestReturnHub -= ShowHub;
        }
    }

    private void ClearActiveView()
    {
        if (GetTree() != null && GetTree().Paused)
            GetTree().Paused = false;

        if (_activeView != null && IsInstanceValid(_activeView))
        {
            _activeView.QueueFree();
            _activeView = null;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.F11)
        {
            var mode = DisplayServer.WindowGetMode();
            DisplayServer.WindowSetMode(
                mode == DisplayServer.WindowMode.Fullscreen
                    ? DisplayServer.WindowMode.Windowed
                    : DisplayServer.WindowMode.Fullscreen
            );
            GetViewport().SetInputAsHandled();
        }
    }

    private void ShowTitle(bool startExpanded = false)
    {
        ClearActiveView();
        var layer = new CanvasLayer { Name = "TitleScreenLayer" };
        AddChild(layer);
        var titleUi = new TitleScreenUi { StartExpanded = startExpanded };
        titleUi.RequestEnterCharacterSelect += ShowHub;
        layer.AddChild(titleUi);
        _activeView = layer;
    }

    private void ShowHub()
    {
        ClearActiveView();
        var layer = new CanvasLayer { Name = "CharacterSelectLayer" };
        AddChild(layer);
        var selectUi = new CharacterSelectUi();
        selectUi.RequestReturnTitle += () => ShowTitle(startExpanded: true);
        layer.AddChild(selectUi);
        _activeView = layer;
    }

    private void OnRequestStartDungeonRun() => OnStartDungeonRun();

    private void OnStartDungeonRun(bool startAtBoss = false)
    {
        ClearActiveView();
        AudioManager.Instance?.StopBgm(0.45f);

        var container = new Node { Name = "DungeonRunSession" };
        AddChild(container);
        _activeView = container;

        var dungeon = new DungeonSessionController { Name = "DungeonSessionController" };
        container.AddChild(dungeon);
        dungeon.StartNewRun(startAtBoss: startAtBoss);

        var hud = new CombatHud { Name = "CombatHud" };
        container.AddChild(hud);
        hud.BindDungeon(dungeon);

        var pause = new PauseOverlay { Name = "PauseOverlay" };
        container.AddChild(pause);
        pause.BindDungeon(dungeon);
    }

    private void OnStartStage(int stageNumber)
    {
        ClearActiveView();
        AudioManager.Instance?.StopBgm(0.45f);

        var container = new Node { Name = "CombatSession" };
        AddChild(container);
        _activeView = container;

        var stageData = GameCatalog.GetStage(stageNumber);
        var stage = new StageController { Name = "StageController" };
        container.AddChild(stage);
        stage.StartStage(stageData);

        var hud = new CombatHud { Name = "CombatHud" };
        container.AddChild(hud);
        hud.Bind(stage);

        var pause = new PauseOverlay { Name = "PauseOverlay" };
        container.AddChild(pause);
        pause.Bind(stage);
    }
}
