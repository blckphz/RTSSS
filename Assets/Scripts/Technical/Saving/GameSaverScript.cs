using System;
using System.IO;
using UnityEngine;

public class GameSaverScript : MonoBehaviour
{
    public static GameSaverScript Instance { get; private set; }

    private string SavePath =>
        Path.Combine(Application.persistentDataPath, "save.json");

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // Save
    public void SaveGame(GameSaveData data)
    {
        if (data == null)
        {
            return;
        }

        string tempPath = SavePath + ".tmp";

        try
        {
            string json = JsonUtility.ToJson(data, true);

            File.WriteAllText(tempPath, json);

            if (File.Exists(SavePath))
                File.Replace(tempPath, SavePath, null);
            else
                File.Move(tempPath, SavePath);
        }
        catch (Exception)
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    // Load
    public GameSaveData LoadGame()
    {
        if (!File.Exists(SavePath))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(SavePath);

            GameSaveData data =
                JsonUtility.FromJson<GameSaveData>(json);

            if (data == null)
            {
                return null;
            }

            return data;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // Check save
    public bool HasSaveFile()
    {
        return File.Exists(SavePath);
    }

    // Check save can be continued
    // True only when the file parses and holds a map and a squad,
    // so the Continue button never leads into a broken run.
    public bool HasContinuableSave()
    {
        if (!HasSaveFile())
            return false;

        GameSaveData data = LoadGame();

        return data != null &&
               data.nodes != null &&
               data.nodes.Count > 0 &&
               !string.IsNullOrEmpty(data.selectedSquadId);
    }

    // Delete save
    public void DeleteSave()
    {
        try
        {
            if (File.Exists(SavePath))
            {
                File.Delete(SavePath);
            }
        }
        catch (Exception)
        {
            // Deleting an old save is best effort.
        }
    }

    // Save location
    public string GetSavePath()
    {
        return SavePath;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
