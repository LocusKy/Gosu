using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class NoteSpawner : MonoBehaviour
{
    public GameObject notePrefab;
    public SongManager songManager;
    public float minNoteDistance = 1.5f;
    public float maxNoteDistance = 3f;

    readonly List<Note> activeNotes = new List<Note>();
    readonly Queue<(Vector2 screen, double time, ButtonControl button)> presses = new();
    InputAction tap;
    Camera playCamera;
    Vector2 lastPosition;
    bool hasPrevious;
    int nextBeatIndex, nextFakeBeat;
    int untilSlider = 5;

    void Awake()
    {
        // PassThrough preserves quick alternating presses even if another key is held.
        tap = new InputAction("Hit", InputActionType.PassThrough);
        tap.AddBinding("<Mouse>/leftButton");
        tap.AddBinding("<Keyboard>/q");
        tap.AddBinding("<Keyboard>/w");
        tap.performed += OnTap;
    }

    void OnEnable() => tap.Enable();

    void OnDisable()
    {
        tap.Disable();
        presses.Clear();
    }

    void OnDestroy() => tap.Dispose();

    void OnTap(InputAction.CallbackContext context)
    {
        if (!(context.control is ButtonControl button) || !button.isPressed) return;
        var mouse = button.device as Mouse ?? Mouse.current;
        if (mouse == null) return;
        presses.Enqueue((mouse.position.ReadValue(), context.time, button));
    }

    void Start()
    {
        playCamera = Camera.main;
        if (!songManager || !songManager.audioSource || !notePrefab || songManager.bpm <= 0)
        {
            Debug.LogError("NoteSpawner requires a song, positive BPM, audio source and note prefab.", this);
            enabled = false;
            return;
        }

        nextBeatIndex = Mathf.Max(0, Mathf.CeilToInt(
            (songManager.approachTime - songManager.beatOffset) / songManager.SecondsPerBeat));
        nextFakeBeat = nextBeatIndex + Random.Range(3, 8);
    }

    void Update()
    {
        if (AudioSettings.dspTime < songManager.songStartDSPTime)
        {
            presses.Clear();
            return;
        }

        activeNotes.RemoveAll(note => !note);
        if (!playCamera) playCamera = Camera.main;
        if (songManager.audioSource.isPlaying) SpawnDueBeats();
        // Keep accepting late hits on the last notes after playback stops.
        if (presses.Count > 0) ProcessPresses();
    }

    void ProcessPresses()
    {
        // Input timestamps use realtime, not DSP time. Subtract the event's age
        // from the audio clock instead of grading at the end of the render frame.
        double dspElapsed = AudioSettings.dspTime - songManager.songStartDSPTime;
        double now = Time.realtimeSinceStartupAsDouble;
        var plane = new Plane(Vector3.forward, Vector3.zero);
        while (presses.Count > 0)
        {
            var press = presses.Dequeue();
            if (!playCamera || !playCamera.pixelRect.Contains(press.screen)) continue;
            Ray ray = playCamera.ScreenPointToRay(press.screen);
            if (!plane.Raycast(ray, out float distance)) continue;
            Vector2 point = ray.GetPoint(distance);
            double when = dspElapsed - System.Math.Max(0, now - press.time);
            foreach (var note in activeNotes)
                if (note.TryPress(point, when, press.button)) break;
        }
    }

    void SpawnDueBeats()
    {
        float period = songManager.SecondsPerBeat;
        float length = songManager.audioSource.clip.length;
        while (true)
        {
            float hit = songManager.beatOffset + nextBeatIndex * period;
            if (hit >= length || songManager.songTime < hit - songManager.approachTime) return;

            // One beat owns one slot, including catch-up after a delayed frame.
            bool fake = nextBeatIndex == nextFakeBeat;
            if (fake) nextFakeBeat += Random.Range(3, 8);
            nextBeatIndex++;
            if (songManager.songTime - hit > Note.LateWindow) continue;
            if (!TryPosition(out var position))
            {
                Debug.LogWarning("No legal note position within the configured spacing.", this);
                continue;
            }

            var note = Instantiate(notePrefab, position, Quaternion.identity).GetComponent<Note>();
            note.isFakeNote = fake;
            note.Initialize(songManager, hit);
            // A slider occupies a head beat and a tail beat. Never consume a fake slot.
            if (!fake && --untilSlider <= 0 && nextBeatIndex != nextFakeBeat &&
                hit + period < length && TryTail(position, out var tail))
            {
                note.AddSlider(tail, period);
                position = tail;
                nextBeatIndex++;
                untilSlider = 6;
            }
            activeNotes.Add(note);
            lastPosition = position;
            hasPrevious = true;
        }
    }

    bool IsValid(Vector2 candidate)
    {
        if (!hasPrevious) return true;
        float minSquared = minNoteDistance * minNoteDistance;
        float jump = (candidate - lastPosition).sqrMagnitude;
        if (jump < minSquared || jump > maxNoteDistance * maxNoteDistance) return false;
        foreach (var note in activeNotes)
            if (note.DistanceSquared(candidate) < minSquared) return false;
        return true;
    }

    bool TryTail(Vector2 head, out Vector2 tail)
    {
        float angle = Random.Range(0f, 2 * Mathf.PI);
        for (int i = 0; i < 16; i++, angle += Mathf.PI / 8)
        {
            tail = head + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 1.8f;
            if (Mathf.Abs(tail.x) > 3 || Mathf.Abs(tail.y) > 2) continue;
            if (playCamera && playCamera.WorldToViewportPoint(tail).x is < .08f or > .92f) continue;
            bool clear = true;
            foreach (var other in activeNotes)
            {
                if (SliderPath.DistanceSquared(head, tail, other.transform.position) >= minNoteDistance * minNoteDistance) continue;
                clear = false;
                break;
            }
            if (clear) return true;
        }
        tail = default;
        return false;
    }

    bool TryPosition(out Vector2 position)
    {
        float halfWidth = 3, halfHeight = 2;
        if (playCamera)
        {
            float depth = playCamera.WorldToViewportPoint(Vector3.zero).z;
            Vector3 corner = playCamera.ViewportToWorldPoint(new Vector3(1, 1, depth));
            halfWidth = Mathf.Clamp(corner.x - Note.HitRadius, 0, halfWidth);
            halfHeight = Mathf.Clamp(corner.y - Note.HitRadius, 0, halfHeight);
        }
        for (int i = 0; i < 100; i++)
        {
            position = new Vector2(Random.Range(-halfWidth, halfWidth), Random.Range(-halfHeight, halfHeight));
            if (IsValid(position)) return true;
        }

        // A tight corner need not lose a beat just because random sampling failed.
        for (int y = 0; y <= 16; y++)
        for (int x = 0; x <= 24; x++)
        {
            position = new Vector2((x / 12f - 1) * halfWidth, (y / 8f - 1) * halfHeight);
            if (IsValid(position)) return true;
        }
        position = default;
        return false;
    }
}
