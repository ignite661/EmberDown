using System.Collections.Generic;

namespace EmberDown.Data;

public class PlayerSaveData
{
    public int Coins { get; set; } = 0;
    public int HighestUnlockedStage { get; set; } = 1;
    public int PlayerHpLevel { get; set; } = 1;
    public int MeleeLevel { get; set; } = 1;
    public List<string> UnlockedGunIds { get; set; } = new() { "m4a1", "pistol" };
    public Dictionary<string, int> GunLevels { get; set; } = new() { ["m4a1"] = 1, ["pistol"] = 1 };
    public string EquippedGunId { get; set; } = "m4a1";
    public string SelectedCharacterId { get; set; } = "ash";
    public float SfxVolume { get; set; } = 0.85f;
}
