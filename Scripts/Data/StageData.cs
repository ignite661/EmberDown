using Godot;
using Godot.Collections;

namespace EmberDown.Data;

[GlobalClass]
public partial class WaveEntry : Resource
{
    [Export] public string EnemyId { get; set; } = "zombie_melee";
    [Export] public int Count { get; set; } = 3;
    [Export] public float SpawnInterval { get; set; } = 0.6f;
    [Export] public bool SpawnFromBothSides { get; set; } = true;
}

[GlobalClass]
public partial class EncounterData : Resource
{
    [Export] public float TriggerX { get; set; } = 320f;
    [Export] public string BannerText { get; set; } = "敌袭警报！";
    [Export] public Array<WaveEntry> Waves { get; set; } = new();
}

[GlobalClass]
public partial class StageData : Resource
{
    [Export] public int StageNumber { get; set; } = 1;
    [Export] public string StageName { get; set; } = "余烬地牢 1-1";
    [Export] public float CorridorLength { get; set; } = 1650f;
    [Export] public float EnemyHpMultiplier { get; set; } = 1.0f;
    [Export] public float EnemyDamageMultiplier { get; set; } = 1.0f;
    [Export] public int ClearBonusCoins { get; set; } = 95;
    [Export] public Color AmbientTint { get; set; } = Colors.White;
    [Export] public Array<EncounterData> Encounters { get; set; } = new();
}
