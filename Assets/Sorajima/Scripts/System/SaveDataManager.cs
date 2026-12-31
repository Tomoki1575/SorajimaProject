using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary> セーブデータの中身。項目を増やしても、前のセーブデータはそのまま読める（増えた項目は初期値になる） </summary>
[Serializable]
public class SaveData
{
    public bool HasPlayer;              // 主人公の位置などを、一度でも保存したか
    public Vector3 PlayerPosition;
    public float PlayerYaw;             // 主人公の体の向き（度）
    public int Health;
    public float Hour;                  // ゲームの中の時刻

    public List<string> Feathers = new List<string>();      // 集めた風の羽根の名前
    public List<string> Places = new List<string>();        // 見つけた場所の名前

    public int StoryStage;              // 物語の進み具合。StoryStage の番号
    public List<string> StartedQuests = new List<string>();     // 引き受けた配達
    public List<string> FoundItems = new List<string>();        // 品物を見つけた配達
    public List<string> DoneQuests = new List<string>();        // 終わった配達
    public bool IsGreatLauncherBuilt;   // 山頂の大飛射機に、部品を取り付けたか
}

/// <summary> セーブデータを持ち、ファイルに読み書きする。いつ保存するかは AutoSaveScript が決める </summary>
public static class SaveDataManager
{
    private const string FileName = "sorajima_save.json";
    private const string BackupFileName = "sorajima_save_backup.json";

    /// <summary> 今のセーブデータ。中身を変えただけではファイルに残らないため、最後に Save を呼ぶこと </summary>
    public static SaveData Data { get; private set; } = new SaveData();

    /// <summary> 再生中に、データが丸ごと入れ替えられたか。この時は、保存しない設定でも、入れ替えたデータの続きから始める </summary>
    public static bool WasReplaced { get; private set; }

    /// <summary> 物語を移す前の、進み具合の控えがあるか </summary>
    public static bool HasBackup => File.Exists(BackupPath);

    /// <summary> 控えの中身が、いつ保存された物か </summary>
    public static DateTime BackupTime => File.GetLastWriteTime(BackupPath);

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);
    private static string BackupPath => Path.Combine(Application.persistentDataPath, BackupFileName);

    /// <summary> ファイルの中身が Data に入る。ファイルがない・壊れている時は、最初からの状態になる。再生が始まる時に Unity から呼ばれる </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        Data = new SaveData();
        WasReplaced = false;
        if (!File.Exists(FilePath)) return;

        try
        {
            Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) ?? new SaveData();
            Debug.Log("[SaveData] 続きから始めます : " + FilePath);
        }

        catch (Exception exception)
        {
            // 上書きすると直せなくなるため、壊れたファイルは名前を変えて残す
            File.Copy(FilePath, FilePath + ".broken", overwrite: true);
            Debug.LogWarning("[SaveData] 読み込めなかったため、最初から始めます : " + exception.Message);
        }
    }

    /// <summary> Data の中身がファイルに残る。失敗しても、ゲームは止まらない </summary>
    public static void Save()
    {
        try
        {
            // 書いている途中で電源が切れても前のデータが残るように、別のファイルに書いてから入れ替える
            string temporaryPath = FilePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(Data, prettyPrint: true));
            File.Copy(temporaryPath, FilePath, overwrite: true);
            File.Delete(temporaryPath);
        }

        catch (Exception exception)
        {
            Debug.LogWarning("[SaveData] 保存できませんでした : " + exception.Message);
        }
    }

    /// <summary> 今回の再生だけ、最初からの状態になる。ファイルは消えない </summary>
    public static void UseEmptyData() => Data = new SaveData();

    /// <summary> 中身が data に入れ替わる。ファイルに残るのは、次に自動で保存された時 </summary>
    public static void Replace(SaveData data)
    {
        Data = data;
        WasReplaced = true;
    }

    /// <summary> 今のファイルの控えを取る。すでに控えがある時は、何もしない。続けて物語を移しても、最初の控えが残るようにするため </summary>
    public static void BackUp()
    {
        if (!HasBackup && File.Exists(FilePath)) File.Copy(FilePath, BackupPath);
    }

    /// <summary> 控えの中身に入れ替わり、true を返す。控えは消える。控えがない・壊れている時は、何も変わらずに false を返す </summary>
    public static bool TryRestoreBackup()
    {
        if (!HasBackup) return false;

        try
        {
            Replace(JsonUtility.FromJson<SaveData>(File.ReadAllText(BackupPath)));
            // 控えを消した後に電源が切れても失われないように、先にファイルへ書いておく
            File.Copy(BackupPath, FilePath, overwrite: true);
            File.Delete(BackupPath);
            return true;
        }

        catch (Exception exception)
        {
            Debug.LogWarning("[SaveData] 控えを読み込めませんでした : " + exception.Message);
            return false;
        }
    }

    /// <summary> セーブデータのファイルが、控えも一緒に消え、次に再生した時に最初から始まる。元には戻せない </summary>
    public static void DeleteAll()
    {
        Data = new SaveData();
        if (File.Exists(FilePath)) File.Delete(FilePath);
        if (HasBackup) File.Delete(BackupPath);
    }
}
