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
    int next;

    void Awake() => Bind();

    internal void Bind()
    {
        bool active = tap != null && tap.enabled;
        tap?.Dispose();
        presses.Clear();
        // PassThrough preserves quick alternating presses even if another key is held.
        tap = new InputAction("Hit", InputActionType.PassThrough);
        tap.AddBinding("<Mouse>/leftButton");
        var prefs = GosuSettings.Current;
        string PathFor(Key key) => "<Keyboard>/" + (Keyboard.current?[key].name ?? key.ToString());
        tap.AddBinding(PathFor(prefs.first));
        tap.AddBinding(PathFor(prefs.second));
        tap.performed += OnTap;
        if (active) tap.Enable();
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
        if (!songManager || songManager.Finished || songManager.Paused) return;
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

        if (songManager.Orbits.Count > 0) gameObject.AddComponent<OrbitBreak>().Setup(songManager);
        if (songManager.Chart == null) Debug.LogError("Audio analysis did not produce a chart.");
    }

    void Update()
    {
        if (songManager.Finished || songManager.Paused || songManager.Chart == null ||
            (songManager.Custom == null && AudioSettings.dspTime < songManager.songStartDSPTime))
        {
            presses.Clear();
            return;
        }

        activeNotes.RemoveAll(note => !note);
        if (!playCamera) playCamera = Camera.main;
        SpawnDueBeats();
        // Keep accepting late hits on the last notes after playback stops.
        if (presses.Count > 0) ProcessPresses();
    }

    void ProcessPresses()
    {
        // Input timestamps use realtime, not DSP time. Subtract the event's age
        // from the audio clock instead of grading at the end of the render frame.
        double dspElapsed = songManager.ChartTime;
        double now = Time.realtimeSinceStartupAsDouble;
        var plane = new Plane(Vector3.forward, Vector3.zero);
        while (presses.Count > 0)
        {
            var press = presses.Dequeue();
            if (!playCamera || !playCamera.pixelRect.Contains(press.screen)) continue;
            Ray ray = playCamera.ScreenPointToRay(press.screen);
            if (!plane.Raycast(ray, out float distance)) continue;
            Vector2 point = ray.GetPoint(distance);
            double when = dspElapsed - System.Math.Max(0, now - press.time) * songManager.Rate;
            foreach (var note in activeNotes)
                if (note.TryPress(point, when, press.button)) break;
        }
    }

    static void Link(Note previous, Vector2 end, bool stream)
    {
        Vector2 start = previous.transform.position;
        Vector2 inset = (end-start).normalized * Note.HitRadius;
        var line = new GameObject("Pattern guide").AddComponent<LineRenderer>();
        line.transform.SetParent(previous.transform, false);
        line.sharedMaterial = previous.GetComponent<SpriteRenderer>().sharedMaterial;
        line.positionCount = 2;
        line.SetPosition(0, start + inset);
        line.SetPosition(1, end - inset);
        line.startColor = stream ? GosuPalette.Lilac : GosuPalette.Gold;
        line.endColor = new Color(1,1,1,.28f);
        line.startWidth = .055f;
        line.endWidth = .02f;
        line.sortingOrder = -10;
    }

    void SpawnDueBeats()
    {
        var chart = songManager.Chart;
        while (next < chart.Count && songManager.songTime >= chart[next].time - songManager.Approach)
        {
            var item = chart[next++];
            // A frame hitch can cross both approach and expiry. Process queued
            // timestamped presses first, then let LateUpdate resolve the miss.
            if (item.fake && songManager.songTime - item.time > Note.LateWindow * songManager.Rate && presses.Count == 0) continue;
            var note = Instantiate(notePrefab, item.head, Quaternion.identity).GetComponent<Note>();
            note.isFakeNote = item.fake;
            // Keep close neighbours readable without changing the tap window.
            if (item.stream && note.GetComponentInChildren<ApproachRing>() is ApproachRing ring)
                ring.startScale = 1.75f;
            note.Initialize(songManager, item.time);
            if (item.duration > 0) note.AddSlider(item.tail, item.duration, item.returns);
            if (item.part > 0 && activeNotes.Count > 0)
            {
                var previous = activeNotes[activeNotes.Count-1];
                if (previous && (Vector2)previous.transform.position == chart[next-2].head)
                    Link(previous, item.head, item.stream);
            }
            activeNotes.Add(note);
        }
    }
}
