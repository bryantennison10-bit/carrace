using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class PlayerPrefsCloudSaveData
{
    public int schemaVersion = 1;
    public string appVersion;
    public string unityVersion;
    public long updatedUtcTicks;
    public List<PlayerPrefsCloudSaveEntry> entries = new List<PlayerPrefsCloudSaveEntry>();

    public DateTime UpdatedUtc
    {
        get { return new DateTime(updatedUtcTicks, DateTimeKind.Utc); }
        set { updatedUtcTicks = value.ToUniversalTime().Ticks; }
    }

    public string ToJson()
    {
        return JsonUtility.ToJson(this);
    }

    public static PlayerPrefsCloudSaveData FromJson(string json)
    {
        if (string.IsNullOrEmpty(json))
            return null;

        try
        {
            return JsonUtility.FromJson<PlayerPrefsCloudSaveData>(json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[CloudSave] Could not parse save data: " + ex.Message);
            return null;
        }
    }
}

[Serializable]
public sealed class PlayerPrefsCloudSaveEntry
{
    public string key;
    public PlayerPrefsCloudSaveValueType type;
    public int intValue;
    public float floatValue;
    public string stringValue;
}

public enum PlayerPrefsCloudSaveValueType
{
    Int,
    Float,
    String
}
