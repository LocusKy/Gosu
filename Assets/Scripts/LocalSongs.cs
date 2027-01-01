using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;

internal static class LocalSongs
{
    [Serializable]
    internal sealed class Info
    {
        public string hash, extension, title, artist;
        public float seconds, bpm, offset;
        [NonSerialized] internal string pending;
        internal string Audio => Path.Combine(Root, hash + extension);
        internal string Metadata => Path.Combine(Root, hash + ".json");
    }

    internal sealed class Grid
    {
        internal float[] energy, onsets;
        internal float bpm, offset, chunk;
    }

    static string Root => Path.Combine(Application.persistentDataPath, "Songs");
    static AudioType Format(string extension) => extension switch
    {
        ".wav" => AudioType.WAV,
        ".mp3" => AudioType.MPEG,
        ".ogg" => AudioType.OGGVORBIS,
        _ => AudioType.UNKNOWN
    };

    static SongCatalog.Track Track(Info info, SongCatalog library)
    {
        var entry = library.importDefaults == null ? null :
            Array.Find(library.importDefaults, t => t.fingerprint == info.hash);
        if (entry != null && (info.pending != null || info.artist == "Unknown artist"))
        {
            info.artist = entry.artist;
            if (info.pending != null) info.title = entry.title;
        }
        return new SongCatalog.Track {
            id = "local-" + info.hash, fingerprint = info.hash, local = info,
            title = info.title, artist = info.artist, artwork = entry?.artwork
        };
    }

    internal static void Restore(SongCatalog library)
    {
        if (!Directory.Exists(Root)) return;
        var tracks = new List<SongCatalog.Track>(library.tracks);
        try
        {
            foreach (var path in Directory.EnumerateFiles(Root, "*.json"))
            {
                try
                {
                    var item = JsonUtility.FromJson<Info>(File.ReadAllText(path));
                    if (item?.hash == null || item.hash.Length != 64 || !Array.TrueForAll(item.hash.ToCharArray(), Uri.IsHexDigit)
                        || Path.GetFileNameWithoutExtension(path) != item.hash || Format(item.extension) == AudioType.UNKNOWN
                        || string.IsNullOrWhiteSpace(item.title) || !File.Exists(item.Audio)) continue;
                    tracks.Add(Track(item, library));
                }
                catch (Exception e) { Debug.LogWarning("Skipping unreadable song record: " + e.Message); }
            }
        }
        catch (IOException e) { Debug.LogWarning(e.Message); }
        catch (UnauthorizedAccessException e) { Debug.LogWarning(e.Message); }
        library.tracks = tracks.ToArray();
    }

    // Work on a private copy. The path chosen in the dialog is read only.
    internal static SongCatalog.Track Stage(string path, SongCatalog library)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (Format(ext) == AudioType.UNKNOWN) throw new InvalidDataException("Choose an MP3, WAV or Ogg Vorbis file.");
        using var input = File.OpenRead(path);
        if (input.Length < 44 || input.Length > 96L * 1024 * 1024)
            throw new InvalidDataException("Choose a non-empty audio file up to 96 MB.");
        using var sha = SHA256.Create();
        string hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        if (Array.Exists(library.tracks, t => t.fingerprint == hash))
            throw new InvalidDataException("This recording is already in your library.");
        string name = Path.GetFileNameWithoutExtension(path);
        int split = name.IndexOf(" - ", StringComparison.Ordinal);
        var info = new Info { extension = ext, hash = hash,
            title = split > 0 ? name.Substring(split+3) : name,
            artist = split > 0 ? name.Substring(0,split) : "Unknown artist" };
        Directory.CreateDirectory(Root);
        if (File.Exists(info.Metadata) || File.Exists(info.Audio))
            throw new IOException("An existing library copy needs attention.");
        input.Position = 0;
        info.pending = Path.Combine(Root, Guid.NewGuid().ToString("N") + ".pending" + ext);
        try
        {
            using var output = new FileStream(info.pending, FileMode.CreateNew, FileAccess.Write);
            input.CopyTo(output);
        }
        catch
        {
            File.Delete(info.pending);
            throw;
        }
        return Track(info, library);
    }

    internal static IEnumerator Decode(SongCatalog.Track track, Action<string> done)
    {
        using var work = Read(track);
        while (true)
        {
            bool more;
            try { more = work.MoveNext(); }
            catch (Exception e)
            {
                Debug.LogWarning(e.Message);
                done(e is InvalidDataException ? e.Message : "Could not read this recording. Check its audio format.");
                yield break;
            }
            if (!more) break;
            yield return work.Current;
        }
        done(null);
    }

    static IEnumerator<object> Read(SongCatalog.Track track)
    {
        var info = track.local;
        using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(info.pending ?? info.Audio).AbsoluteUri, Format(info.extension));
        request.timeout = 45;
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success)
            throw new InvalidDataException("Could not decode this recording. Try another audio file.");
        var clip = DownloadHandlerAudioClip.GetContent(request);
        if (!clip) throw new InvalidDataException("This file has no playable audio.");
        try
        {
            while (clip.loadState == AudioDataLoadState.Loading) yield return null;
            if (clip.loadState != AudioDataLoadState.Loaded || clip.length < 5 || clip.length > 900 ||
                clip.channels < 1 || clip.channels > 2 || clip.frequency < 8000 || clip.frequency > 96000)
                throw new InvalidDataException("Use 5 seconds to 15 minutes of mono or stereo audio (8-96 kHz).");
            clip.name = track.id;
            var grid = new Grid();
            using var analysis = Analyze(track, clip, grid);
            while (analysis.MoveNext()) yield return analysis.Current;
            info.seconds = clip.length;
            info.bpm = grid.bpm;
            info.offset = grid.offset;
            track.grid = grid;
            track.clip = clip;
        }
        finally { if (track.clip != clip) UnityEngine.Object.Destroy(clip); }
    }

    internal static IEnumerator<object> Analyze(SongCatalog.Track track, AudioClip clip, Grid grid)
    {
        int frames = clip.frequency / 100;
        grid.chunk = (float)frames / clip.frequency;
        int chunks = clip.samples / frames;
        grid.energy = new float[chunks];
        grid.onsets = new float[chunks];
        int stride = frames * clip.channels;
        var buffer = new float[stride * 100];
        int attacks = 0;
        for (int i = 0; i < chunks; i++)
        {
            if (i % 100 == 0)
            {
                if (i % 1500 == 0) yield return null;
                if (!clip.GetData(buffer, i * frames))
                    throw new InvalidDataException("Could not read audio samples.");
            }
            int start = i % 100 * stride;
            float sum = 0;
            for (int j = start; j < start + stride; j++) sum += buffer[j] * buffer[j];
            if (float.IsNaN(sum) || float.IsInfinity(sum)) throw new InvalidDataException("Invalid audio samples.");
            grid.energy[i] = sum / stride;
            if (i == 0) continue;
            grid.onsets[i] = Mathf.Max(0, grid.energy[i] - grid.energy[i-1]);
            if (grid.onsets[i] > .00001f) attacks++;
        }
        if (attacks < 4) throw new InvalidDataException("No usable rhythm detected. Try a different recording.");
        grid.bpm = track.bpmOverride >= 60 && track.bpmOverride <= 240 ? track.bpmOverride :
            AudioAnalyzer.DetectBPM(grid.onsets, grid.chunk, 100, 200);
        grid.offset = AudioAnalyzer.DetectBeatOffset(grid.onsets, grid.chunk, grid.bpm);
    }

    internal static void Release(SongCatalog.Track track)
    {
        if (track?.local == null) return;
        if (track.clip) UnityEngine.Object.Destroy(track.clip);
        track.clip = null;
        track.grid = null;
    }

    internal static void Save(SongCatalog.Track track, string title, string artist)
    {
        var info = track.local;
        var next = JsonUtility.FromJson<Info>(JsonUtility.ToJson(info));
        next.title = title;
        next.artist = artist;
        var path = info.Metadata;
        File.WriteAllText(path + ".tmp", JsonUtility.ToJson(next));
        if (info.pending != null)
        {
            File.Move(info.pending, info.Audio);
            try { File.Move(path + ".tmp", path); }
            catch
            {
                File.Move(info.Audio, info.pending);
                throw;
            }
        }
        else File.Replace(path + ".tmp", path, null);
        track.local = next;
        track.title = title;
        track.artist = artist;
    }

    internal static void Remove(SongCatalog.Track track)
    {
        if (track?.local == null) return;
        if (track.local.pending != null) File.Delete(track.local.pending);
        else
        {
            File.Delete(track.local.Audio);
            File.Delete(track.local.Metadata);
        }
        Release(track);
    }
}
