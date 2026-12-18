using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class SaveData
{
    public string scene = "";
    public Vector2 benchPosition;
    public bool hasBench;
    public List<Ability> abilities = new();
    public List<string> defeatedBosses = new();
    public List<string> openedWalls = new();     // сломанные корневые двери (короткие пути)
    public List<string> collectedSeeds = new();  // подобранные семена жизни
    public int bonusHealth;                      // +здоровье от семян
}

/// <summary>Сохранение прогресса в JSON-файл (Application.persistentDataPath/save.json).</summary>
public static class SaveSystem
{
    static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

    static SaveData data;
    public static SaveData Data => data ??= Load();

    public static bool HasSave => File.Exists(FilePath);

    public static void Save()
    {
        File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
        GameEvents.GameSaved();
        Debug.Log($"Игра сохранена: {FilePath}");
    }

    static SaveData Load()
    {
        if (!File.Exists(FilePath)) return new SaveData();
        try { return JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) ?? new SaveData(); }
        catch (Exception e)
        {
            Debug.LogWarning($"Не удалось прочитать сохранение: {e.Message}");
            return new SaveData();
        }
    }

    public static void DeleteSave()
    {
        if (File.Exists(FilePath)) File.Delete(FilePath);
        data = new SaveData();
    }
}
