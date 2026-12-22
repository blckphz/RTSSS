using System;
using System.IO;
using UnityEngine;

// Writes and reads the run save (save.json in persistentDataPath).
//
// - Saving is cheap to call: the data is kept in memory and written to
//   disk once at the end of the frame, so several saves in one frame
//   (choosing a node, a victory, a reward) become one write. Pending
//   data is written right away when the game quits, loses focus or
//   this object goes away, and Flush() forces it.
// - Loading reads and parses the file once, then reuses that copy until
//   the file changes. The main menu asks "is there a save?" several
//   times and every SaveMap looked at the previous save: before, each
//   of those read and parsed the whole file.
// - The file is written compact (no pretty print) to a temp file first
//   and then swapped in, so a crash mid-write never breaks the save.
public class GameSaverScript : MonoBehaviour
{
    public static GameSaverScript Instance { get; private set; }

    private string SavePath =>
        Path.Combine(Application.persistentDataPath, "save.json");

    // The last data saved or loaded, and the file time it belongs to.
    private GameSaveData cachedData;
    private DateTime cachedWriteTime;
    private bool cacheValid;

    // Data waiting to be written at the end of the frame.
    private GameSaveData pendingData;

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

        // Written in LateUpdate (or right away when quitting).
        pendingData = data;
        cachedData = data;
        cacheValid = true;
    }

    private void LateUpdate()
    {
        if (pendingData != null)
            Flush();
    }

    // Writes pending save data to disk now.
    public void Flush()
    {
        GameSaveData data = pendingData;
        pendingData = null;

        if (data != null)
            WriteToDisk(data);
    }

    private void WriteToDisk(GameSaveData data)
    {
        string tempPath = SavePath + ".tmp";

        try
        {
            string json = JsonUtility.ToJson(data, false);

            File.WriteAllText(tempPath, json);

            if (File.Exists(SavePath))
            {
                try
                {
                    File.Replace(tempPath, SavePath, null);
                }
                catch (PlatformNotSupportedException)
                {
                    File.Delete(SavePath);
                    File.Move(tempPath, SavePath);
                }
            }
            else
            {
                File.Move(tempPath, SavePath);
            }

            cachedData = data;
            cachedWriteTime = File.GetLastWriteTimeUtc(SavePath);
            cacheValid = true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not write the save file: " + exception.Message);

            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch (Exception)
            {
                // Best effort.
            }

            // Nothing on disk matches the cache any more.
            cacheValid = false;
        }
    }

    // Load
    public GameSaveData LoadGame()
    {
        // Saved this frame, not written yet.
        if (pendingData != null)
            return pendingData;

        if (!File.Exists(SavePath))
        {
            cachedData = null;
            cacheValid = false;
            return null;
        }

        try
        {
            DateTime writeTime = File.GetLastWriteTimeUtc(SavePath);

            if (cacheValid && cachedData != null && writeTime == cachedWriteTime)
                return cachedData;

            string json = File.ReadAllText(SavePath);

            GameSaveData data =
                JsonUtility.FromJson<GameSaveData>(json);

            cachedData = data;
            cachedWriteTime = writeTime;
            cacheValid = data != null;

            return data;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not read the save file: " + exception.Message);
            cacheValid = false;
            return null;
        }
    }

    // Check save
    public bool HasSaveFile()
    {
        return pendingData != null || File.Exists(SavePath);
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
        pendingData = null;
        cachedData = null;
        cacheValid = false;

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

    // Never lose a save that was made this frame.
    private void OnApplicationQuit()
    {
        Flush();
        PlayerPrefs.Save();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            Flush();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            Flush();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Flush();
            Instance = null;
        }
    }
}