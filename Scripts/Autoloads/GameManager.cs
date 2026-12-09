using System;
using System.Collections.Generic;
using System.Text.Json;
using EmberDown.Data;
using Godot;

namespace EmberDown.Autoloads;

public partial class GameManager : Node
{
    public static GameManager Instance { get; private set; }

    private const string SavePath = "user://emberdown_save.json";

    [Signal] public delegate void SaveDataChangedEventHandler();
    [Signal] public delegate void RequestStartStageEventHandler(int stageNumber);
    [Signal] public delegate void RequestStartDungeonRunEventHandler();
    [Signal] public delegate void RequestReturnHubEventHandler();

    public PlayerSaveData Save { get; private set; } = new();
    public int CurrentStageNumber { get; private set; } = 1;
    public CharacterData SelectedCharacter => GameCatalog.GetCharacter(Save.SelectedCharacterId);

    public override void _Ready()
    {
        Instance = this;
        GameCatalog.EnsureInitialized();
        LoadGame();
    }

    public int GetPlayerMaxHp() => 100 + Math.Max(0, Save.PlayerHpLevel - 1) * 20;
    public int GetHpUpgradeCost() => 60 + Math.Max(0, Save.PlayerHpLevel - 1) * 45;

    public bool IsGunUnlocked(string gunId) => Save.UnlockedGunIds.Contains(gunId);

    public int GetGunLevel(string gunId) =>
        Save.GunLevels.TryGetValue(gunId, out int lv) ? lv : 1;

    public List<GunData> GetUnlockedGuns()
    {
        var list = new List<GunData>();
        foreach (var gun in GameCatalog.Guns)
        {
            if (IsGunUnlocked(gun.Id))
                list.Add(gun);
        }
        if (list.Count == 0 && GameCatalog.Guns.Count > 0)
            list.Add(GameCatalog.Guns[0]);
        return list;
    }

    public bool TryUnlockGun(string gunId)
    {
        if (!GameCatalog.GunMap.TryGetValue(gunId, out var gun)) return false;
        if (IsGunUnlocked(gunId)) return false;
        if (Save.Coins < gun.UnlockCost) return false;

        Save.Coins -= gun.UnlockCost;
        Save.UnlockedGunIds.Add(gunId);
        Save.GunLevels[gunId] = 1;
        Save.EquippedGunId = gunId;
        SaveGame();
        AudioManager.Instance?.PlaySfx("buy");
        EmitSignal(SignalName.SaveDataChanged);
        return true;
    }

    public bool TryUpgradeGun(string gunId)
    {
        if (!GameCatalog.GunMap.TryGetValue(gunId, out var gun)) return false;
        if (!IsGunUnlocked(gunId)) return false;

        int lv = GetGunLevel(gunId);
        int cost = gun.GetUpgradeCost(lv);
        if (Save.Coins < cost) return false;

        Save.Coins -= cost;
        Save.GunLevels[gunId] = lv + 1;
        SaveGame();
        AudioManager.Instance?.PlaySfx("buy");
        EmitSignal(SignalName.SaveDataChanged);
        return true;
    }

    public bool TryUpgradeMelee()
    {
        var melee = GameCatalog.DefaultMelee;
        int cost = melee.GetUpgradeCost(Save.MeleeLevel);
        if (Save.Coins < cost) return false;

        Save.Coins -= cost;
        Save.MeleeLevel++;
        SaveGame();
        AudioManager.Instance?.PlaySfx("buy");
        EmitSignal(SignalName.SaveDataChanged);
        return true;
    }

    public bool TryUpgradeHp()
    {
        int cost = GetHpUpgradeCost();
        if (Save.Coins < cost) return false;

        Save.Coins -= cost;
        Save.PlayerHpLevel++;
        SaveGame();
        AudioManager.Instance?.PlaySfx("buy");
        EmitSignal(SignalName.SaveDataChanged);
        return true;
    }

    public void CompleteStage(int stageNumber, int pickedCoins, bool victory)
    {
        int bonus = 0;
        if (victory)
        {
            var stage = GameCatalog.GetStage(stageNumber);
            bonus = stage.ClearBonusCoins;
            if (stageNumber >= Save.HighestUnlockedStage && stageNumber < GameCatalog.Stages.Count)
                Save.HighestUnlockedStage = stageNumber + 1;
        }

        Save.Coins += pickedCoins + bonus;
        SaveGame();
        EmitSignal(SignalName.SaveDataChanged);
    }

    public void SelectCharacter(string characterId)
    {
        var ch = GameCatalog.GetCharacter(characterId);
        if (!ch.IsPlayable) return;
        Save.SelectedCharacterId = ch.Id;
        EnsureCharacterLoadout(ch);
        SaveGame();
    }

    public void StartRun(string characterId)
    {
        var ch = GameCatalog.GetCharacter(characterId);
        if (!ch.IsPlayable) return;
        Save.SelectedCharacterId = ch.Id;
        EnsureCharacterLoadout(ch);
        SaveGame();
        EmitSignal(SignalName.RequestStartDungeonRun);
    }

    public void RestartDungeonRun()
    {
        EnsureCharacterLoadout(SelectedCharacter);
        EmitSignal(SignalName.RequestStartDungeonRun);
    }

    private void EnsureCharacterLoadout(CharacterData ch)
    {
        if (!string.IsNullOrEmpty(ch.PrimaryWeaponId))
        {
            if (!Save.UnlockedGunIds.Contains(ch.PrimaryWeaponId))
                Save.UnlockedGunIds.Add(ch.PrimaryWeaponId);
            if (!Save.GunLevels.ContainsKey(ch.PrimaryWeaponId))
                Save.GunLevels[ch.PrimaryWeaponId] = 1;
            Save.EquippedGunId = ch.PrimaryWeaponId;
        }
        if (!string.IsNullOrEmpty(ch.SecondaryWeaponId))
        {
            if (!Save.UnlockedGunIds.Contains(ch.SecondaryWeaponId))
                Save.UnlockedGunIds.Add(ch.SecondaryWeaponId);
            if (!Save.GunLevels.ContainsKey(ch.SecondaryWeaponId))
                Save.GunLevels[ch.SecondaryWeaponId] = 1;
        }
    }

    public void StartStage(int stageNumber)
    {
        EnsureCharacterLoadout(SelectedCharacter);
        CurrentStageNumber = Math.Clamp(stageNumber, 1, GameCatalog.Stages.Count);
        EmitSignal(SignalName.RequestStartStage, CurrentStageNumber);
    }

    public void ReturnToHub()
    {
        EmitSignal(SignalName.RequestReturnHub);
    }

    public void ResetSave()
    {
        Save = new PlayerSaveData();
        SaveGame();
        EmitSignal(SignalName.SaveDataChanged);
    }

    public void SaveGame()
    {
        try
        {
            string json = JsonSerializer.Serialize(Save, new JsonSerializerOptions { WriteIndented = true });
            using var file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            file?.StoreString(json);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[GameManager] 存档写入失败: {ex.Message}");
        }
    }

    public void LoadGame()
    {
        if (!FileAccess.FileExists(SavePath))
        {
            Save = new PlayerSaveData();
            return;
        }

        try
        {
            using var file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            string json = file?.GetAsText() ?? "";
            var loaded = JsonSerializer.Deserialize<PlayerSaveData>(json);
            if (loaded != null)
            {
                Save = loaded;
                if (Save.UnlockedGunIds == null || Save.UnlockedGunIds.Count == 0)
                    Save.UnlockedGunIds = new List<string> { "m4a1", "pistol" };
                if (Save.GunLevels == null)
                    Save.GunLevels = new Dictionary<string, int> { ["m4a1"] = 1, ["pistol"] = 1 };
                if (!Save.GunLevels.ContainsKey("pistol"))
                    Save.GunLevels["pistol"] = 1;
                if (string.IsNullOrEmpty(Save.SelectedCharacterId))
                    Save.SelectedCharacterId = "ash";
                EnsureCharacterLoadout(SelectedCharacter);
                if (Save.HighestUnlockedStage < 1)
                    Save.HighestUnlockedStage = 1;
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[GameManager] 存档读取失败，重置默认档: {ex.Message}");
            Save = new PlayerSaveData();
        }
    }
}
