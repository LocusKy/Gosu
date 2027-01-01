using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Item = SongChart.Item;

internal sealed class Beatmap
{
    public string id, songId, title;
    public Difficulty level;
    public float bpm, offset;
    public readonly List<Item> notes = new();

    // Keep generator-only flags and editor history out of the file format.
    [Serializable]
    struct SavedNote
    {
        public Vector2 head, tail;
        public float time, duration;
        public bool fake;
    }

    [Serializable]
    sealed class Document
    {
        public int version;
        public string id, songId, title;
        public Difficulty level;
        public float bpm, offset, length;
        public List<SavedNote> notes;
    }

    // A move may change both the note and its position in the time-ordered list.
    struct Change
    {
        public int from, to;
        public Item before, after;
        public string oldTitle, newTitle;
    }

    readonly List<Change> history = new();
    int cursor, saved;
    public bool Dirty => saved != cursor;

    public static Beatmap Create(SongCatalog.Track track, Difficulty level, float bpm, float offset) =>
        new Beatmap {
            id = Guid.NewGuid().ToString("N"), songId = track.id, level = level,
            title = "New beatmap", bpm = bpm, offset = offset
        };

    void Record(Change change)
    {
        if (saved > cursor) saved = -1;
        history.RemoveRange(cursor, history.Count - cursor);
        history.Add(change);
        cursor++;
    }

    public int Put(int index, Item item)
    {
        if (index < -1 || index >= notes.Count) return -1;
        if (item.duration == 0) item.tail = item.head;
        Item before = index < 0 ? default : notes[index];
        if (index >= 0)
        {
            if (before.Equals(item)) return index;
            notes.RemoveAt(index);
        }
        int to = notes.Count;
        while (to > 0 && notes[to - 1].time > item.time) to--;
        notes.Insert(to, item);
        Record(new Change { from = index, before = before, to = to, after = item });
        return to;
    }

    public void Remove(int index)
    {
        if (index < 0 || index >= notes.Count) return;
        Record(new Change { from = index, before = notes[index], to = -1 });
        notes.RemoveAt(index);
    }

    public void Rename(string value)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value) || value == title) return;
        Record(new Change { from = -1, to = -1, oldTitle = title, newTitle = value });
        title = value;
    }

    public bool Undo()
    {
        if (cursor == 0) return false;
        var c = history[--cursor];
        if (c.to >= 0) notes.RemoveAt(c.to);
        if (c.from >= 0) notes.Insert(c.from, c.before);
        if (c.oldTitle != null) title = c.oldTitle;
        return true;
    }

    public bool Redo()
    {
        if (cursor == history.Count) return false;
        var c = history[cursor++];
        if (c.from >= 0) notes.RemoveAt(c.from);
        if (c.to >= 0) notes.Insert(c.to, c.after);
        if (c.newTitle != null) title = c.newTitle;
        return true;
    }

    static bool Inside(Vector2 p) =>
        Mathf.Abs(p.x) <= 5.55f && p.y >= -2.55f && p.y <= 2.96f;

    string Validate(float length)
    {
        if (!Guid.TryParseExact(id, "N", out _) || string.IsNullOrWhiteSpace(songId) ||
            string.IsNullOrWhiteSpace(title)) return "Missing beatmap details.";
        if (!(length > 0 && length < float.PositiveInfinity && bpm > 0 &&
            bpm < float.PositiveInfinity && Mathf.Abs(offset) < float.PositiveInfinity))
            return "Check the audio and tempo.";
        bool playable = false;
        float previous = -1;
        for (int i = 0; i < notes.Count; i++)
        {
            Item n = notes[i];
            if (!(n.time >= 0 && n.time < length && n.duration >= 0 && n.time + n.duration <= length))
                return $"Note {i + 1} extends outside the song.";
            if (n.time <= previous) return $"Move note {i + 1} to a different time.";
            if (!Inside(n.head) || (n.duration > 0 && !Inside(n.tail)))
                return $"Move note {i + 1} inside the playfield.";
            if (n.returns || (n.duration > 0 && (n.fake || n.head == n.tail)))
                return $"Check the slider at note {i + 1}.";
            previous = n.time;
            playable |= !n.fake;
        }
        return playable ? null : "Place at least one circle or slider.";
    }

    static string Folder => Path.Combine(Application.persistentDataPath, "Beatmaps");

    public bool Save(float clipLength, out string error)
    {
        error = Validate(clipLength);
        if (error != null) return false;
        try
        {
            var doc = new Document {
                version = 1, songId = songId, id = id, level = level, title = title,
                bpm = bpm, offset = offset, length = clipLength,
                notes = notes.ConvertAll(n => new SavedNote {
                    time = n.time, duration = n.duration, head = n.head, tail = n.tail, fake = n.fake
                })
            };
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, id + ".json");
            File.WriteAllText(path + ".tmp", JsonUtility.ToJson(doc));
            if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
            else File.Move(path + ".tmp", path);
            saved = cursor;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Could not save beatmap: {e.Message}");
            error = "Save failed. Check free space and folder permissions.";
            return false;
        }
    }

    public static List<Beatmap> LoadAll(string songId, Difficulty level)
    {
        var maps = new List<Beatmap>();
        if (!Directory.Exists(Folder)) return maps;
        try
        {
            foreach (string path in Directory.EnumerateFiles(Folder, "*.json"))
            {
                try
                {
                    var doc = JsonUtility.FromJson<Document>(File.ReadAllText(path));
                    if (doc == null || doc.version != 1 || doc.id != Path.GetFileNameWithoutExtension(path) ||
                        doc.songId != songId || doc.level != level || doc.notes == null) continue;
                    var map = new Beatmap {
                        id = doc.id, songId = songId, level = level, title = doc.title,
                        bpm = doc.bpm, offset = doc.offset
                    };
                    foreach (var n in doc.notes)
                        map.notes.Add(new Item {
                            head = n.head, tail = n.duration == 0 ? n.head : n.tail,
                            time = n.time, duration = n.duration, fake = n.fake
                        });
                    string error = map.Validate(doc.length);
                    if (error == null) maps.Add(map);
                    else Debug.LogWarning($"Skipping beatmap {path}: {error}");
                }
                catch (Exception e) { Debug.LogWarning($"Skipping beatmap {path}: {e.Message}"); }
            }
        }
        catch (Exception e) { Debug.LogWarning($"Could not open beatmap library: {e.Message}"); }
        maps.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        return maps;
    }
}
