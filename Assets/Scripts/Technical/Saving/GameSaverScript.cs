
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

    // SAVE
    public void SaveGame(GameSaveData data)
    {
        if (data == null)
        {
            Debug.LogError("[GameSaver] Cannot save null data.");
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

            Debug.Log("[GameSaver] Game saved: " + SavePath);
        }
        catch (Exception e)
        {
            Debug.LogError("[GameSaver] Save failed: " + e);

            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    // LOAD
    public GameSaveData LoadGame()
    {
        if (!File.Exists(SavePath))
        {
            Debug.Log("[GameSaver] No save file found.");
            return null;
        }

        try
        {
            string json = File.ReadAllText(SavePath);

            GameSaveData data =
                JsonUtility.FromJson<GameSaveData>(json);

            if (data == null)
            {
                Debug.LogError("[GameSaver] Invalid save data.");
                return null;
            }

            Debug.Log("[GameSaver] Save loaded.");

            return data;
        }
        catch (Exception e)
        {
            Debug.LogError("[GameSaver] Load failed: " + e);
            return null;
        }
    }

    // CHECK SAVE
    public bool HasSaveFile()
    {
        return File.Exists(SavePath);
    }

    // CHECK SAVE CAN BE CONTINUED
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

    // DELETE SAVE
    public void DeleteSave()
    {
        try
        {
            if (File.Exists(SavePath))
            {
                File.Delete(SavePath);
                Debug.Log("[GameSaver] Save deleted.");
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[GameSaver] Delete failed: " + e);
        }
    }

    // SAVE LOCATION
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
