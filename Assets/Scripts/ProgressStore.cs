using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

internal static class ProgressStore
{
    [Serializable]
    internal sealed class Entry
    {
        public int score, combo;
        public float accuracy;
        public string rank, date;
    }

    [Serializable]
    internal sealed class Board
    {
        public string id, bestRank, songId;
        public Difficulty level;
        public int clears;
        public List<Entry> top = new List<Entry>();
        public List<Entry> recent = new List<Entry>();
    }

    [Serializable]
    internal sealed class Profile
    {
        public int plays, clears, highestCombo;
        public List<Board> boards = new List<Board>();
    }

    static Profile profile;
    static string FileName => Path.Combine(Application.persistentDataPath, "gosu-progress-v1.json");
    internal static Profile Data => profile ??= Load();
    internal static bool SaveFailed { get; private set; }
    static bool recovered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Initialize()
    {
        SaveFailed = recovered = false;
        profile = Load();
    }

    static Profile Load()
    {
        foreach (var path in new[] { FileName, FileName + ".bak" })
        {
            if (!File.Exists(path)) continue;
            try
            {
                var data = JsonUtility.FromJson<Profile>(File.ReadAllText(path));
                if (data?.boards == null || data.boards.Exists(b => b == null || b.top == null || b.recent == null))
                    throw new InvalidDataException("Incomplete profile");
                return data;
            }
            catch (Exception e)
            {
                recovered = true;
                Debug.LogWarning($"Cannot read {path}: {e.Message}");
            }
        }
        return new Profile();
    }

    static void Save()
    {
        string path = FileName;
        try
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllText(path + ".tmp", JsonUtility.ToJson(Data));
            if (File.Exists(path))
                File.Replace(path + ".tmp", path, recovered ? path + ".damaged" : path + ".bak");
            else File.Move(path + ".tmp", path);
            SaveFailed = recovered = false;
        }
        catch (Exception e)
        {
            SaveFailed = true;
            Debug.LogError($"Could not save Gosu progress: {e.Message}");
        }
    }

    internal static Board Find(string id, Difficulty level) =>
        Data.boards.Find(b => b.id == id && b.level == level);

    internal static void Begin()
    {
        Data.plays++;
        Save();
    }

    internal static void KeepCombo(int combo)
    {
        if (combo <= Data.highestCombo) return;
        Data.highestCombo = combo;
        Save();
    }

    internal static bool Complete(string id, Difficulty level, GameManager stats, string songId = null)
    {
        if (string.IsNullOrEmpty(id) || !stats || stats.currentHP <= 0 ||
            stats.perfectHits + stats.greatHits + stats.goodHits + stats.okHits + stats.misses == 0)
            return false;

        var board = Find(id, level);
        if (board == null)
        {
            board = new Board { id = id, level = level, bestRank = "D" };
            Data.boards.Add(board);
        }
        board.songId = songId ?? id;
        var result = new Entry
        {
            score = stats.score, combo = stats.maxCombo, accuracy = stats.CalculateAccuracy(),
            date = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
        };
        result.rank = ResultsFlow.Rank(result.accuracy);
        const string grades = "SABCD";
        if (grades.IndexOf(result.rank) < grades.IndexOf(board.bestRank)) board.bestRank = result.rank;
        bool best = board.top.Count == 0 || result.score > board.top[0].score;
        board.top.Add(result);
        board.top.Sort((a,b) =>
        {
            int order = b.score.CompareTo(a.score);
            if (order == 0) order = b.accuracy.CompareTo(a.accuracy);
            return order == 0 ? b.combo.CompareTo(a.combo) : order;
        });
        board.recent.Insert(0, result);
        if (board.top.Count > 10) board.top.RemoveAt(10);
        if (board.recent.Count > 10) board.recent.RemoveAt(10);
        board.clears++;
        Data.clears++;
        Data.highestCombo = Math.Max(Data.highestCombo, result.combo);
        Save();
        return best;
    }
}
