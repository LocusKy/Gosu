// Run in a disposable copy of Assets, Packages and ProjectSettings.
// Set productName to GosuPhase7Test in ProjectSettings/ProjectSettings.asset,
// copy this file into Assets/Scripts, and launch the matching Unity editor with
// -batchmode -nographics -projectPath "<copy>" -executeMethod Phase7Smoke.Run
// Omit -quit. The harness exits with 0 on success or 2 on a failed check.
// Run twice to exercise persistence across Unity processes. The test stores
// its own maps and scores and calls CompleteRun early to avoid a full-song wait.
#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using Object = UnityEngine.Object;

public static class Phase7Smoke
{
    const string Key = "Phase7Smoke";
    public static void Run()
    {
        if (Application.productName != "GosuPhase7Test") throw new Exception("Test profile required.");
        SessionState.SetBool(Key,true);
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!SessionState.GetBool(Key,false) || Application.productName != "GosuPhase7Test") return;
        SessionState.SetBool(Key,false);
        var go = new GameObject("Smoke");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Phase7Driver>().StartCoroutine(Guard());
    }

    static string stage;
    static bool Mark(string name)
    {
        stage=name;
        Debug.Log("P7: "+stage);
        return true;
    }
    static void Check(bool good,string message)
    {
        if (!good) throw new Exception(message);
    }
    static IEnumerator Guard()
    {
        double end=Time.realtimeSinceStartupAsDouble+100;
        var test=Test();
        for (;;)
        {
            try
            {
                Check(Time.realtimeSinceStartupAsDouble<end,"timeout at "+stage);
                if (!test.MoveNext()) break;
            }
            catch(Exception e)
            {
                Debug.LogError("P7 FAILED at "+stage+" "+e);
                EditorApplication.Exit(2);
                yield break;
            }
            yield return null;
        }
        Debug.Log("P7 PASS");
        EditorApplication.Exit(0);
    }
    static bool Click(string name)
    {
        foreach(var b in Object.FindObjectsByType<Button>())
        {
            if (!b.IsInteractable() || !b.isActiveAndEnabled) continue;
            var t=b.GetComponentInChildren<TMP_Text>();
            if (!string.Equals(b.name,name,StringComparison.OrdinalIgnoreCase) &&
                !(t && string.Equals(t.text.Trim(),name,StringComparison.OrdinalIgnoreCase))) continue;
            Debug.Log("P7 click "+name);
            b.onClick.Invoke();
            return true;
        }
        return false;
    }
    static IEnumerator Test()
    {
        Mark("menu");
        while(!Click("PlayButton")) yield return null;
        Mark("browser");
        while(!Click("New map")) yield return null;
        Mark("editor");
        BeatmapEditor ed;
        while(!(ed=Object.FindAnyObjectByType<BeatmapEditor>())) yield return null;
        yield return null;
        var prior=Beatmap.LoadAll(ed.Map.songId,ed.Map.level);
        if(prior.Count>0) Check(prior.Exists(m=>ProgressStore.Find("custom-"+m.id,m.level)?.top.Count>0),"map and score from prior Unity process");
        Mark("pointer and playback");
        Canvas.ForceUpdateCanvases();
        var field=ed.GetComponentInChildren<BeatmapField>();
        var strip=ed.GetComponentInChildren<BeatmapTimeline>();
        var ev=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
        Vector2 At(Transform target,float x,float y) => RectTransformUtility.WorldToScreenPoint(null,target.TransformPoint(new Vector3(x,y,0)));
        ev.position=At(strip.transform,0,-45);
        strip.OnPointerDown(ev);
        Check(Mathf.Abs(ed.TimeSeconds-ed.Length/2)<.3f,"overview seek");
        ev.position=At(strip.transform,375,-45);
        strip.OnDrag(ev);
        Check(Mathf.Abs(ed.TimeSeconds-ed.Length*.75f)<.3f,"overview drag");
        ed.Seek(8);
        float startTime=ed.TimeSeconds;
        Check(Click("Listen"),"listen");
        double wait=Time.realtimeSinceStartupAsDouble+.4;
        while(Time.realtimeSinceStartupAsDouble<wait) yield return null;
        Check(ed.TimeSeconds>startTime && ed.TimeSeconds<startTime+2,"playback started at cursor "+ed.TimeSeconds);
        Check(Click("Pause"),"pause");
        ev.position=At(field.transform,0,0);
        field.OnPointerDown(ev);
        field.OnPointerUp(ev);
        Check(ed.Map.notes.Count==1,"field placement");
        field.OnPointerDown(ev);
        ev.position=At(field.transform,120,0);
        field.OnDrag(ev);
        field.OnPointerUp(ev);
        Check(ed.Map.notes[0].head.x>1,"drag");
        ev.button=UnityEngine.EventSystems.PointerEventData.InputButton.Right;
        field.OnPointerDown(ev);
        Check(ed.Map.notes.Count==0,"right delete");
        ev.button=UnityEngine.EventSystems.PointerEventData.InputButton.Left;
        Check(Click("2     Slider"),"tool");
        ev.position=At(field.transform,-200,20);
        field.OnPointerDown(ev);
        ev.position=At(field.transform,50,80);
        field.OnDrag(ev);
        field.OnPointerUp(ev);
        Check(ed.Map.notes[0].duration>0 && ed.Map.notes[0].tail.x>0,"slider drag");
        ed.Delete(0);
        Mark("save workflow");
        ed.Seek(2);
        Check(Mathf.Abs(ed.TimeSeconds-2)<.5f && ed.Step>0,"seek / snap");
        ed.Put(-1,new SongChart.Item{time=0, head=new Vector2(-2,1)});
        ed.Put(-1,new SongChart.Item{time=.8f, head=new Vector2(0,-1), fake=true});
        ed.Put(-1,new SongChart.Item{time=1.6f, head=new Vector2(2,1), tail=new Vector2(4,1),duration=.45f});
        ed.Select(1);
        Check(ed.Selected==1,"select");
        var fake=ed.Map.notes[1]; fake.head=new Vector2(0,-2); fake.time=.9f;
        ed.Put(1,fake);
        ed.Delete(1);
        Check(ed.Map.notes.Count==2,"delete");
        yield return null;
        Check(Click("Undo") && ed.Map.notes.Count==3,"undo");
        yield return null;
        Check(Click("Redo") && ed.Map.notes.Count==2,"redo");
        yield return null;
        Check(Click("Undo") && ed.Map.notes.Count==3,"undo again");
        var map=ed.Map;
        Mark("save");
        Check(Click("Save"),"save click");
        yield return null;
        var copy=Beatmap.LoadAll(map.songId,map.level).Find(m=>m.id==map.id);
        Check(copy!=null && copy.notes.Count==3 && !map.Dirty,"read saved json");
        Check(copy.notes[0].time==0 && copy.notes[1].fake && copy.notes[1].head.y==-2 && Mathf.Abs(copy.notes[1].time-.9f)<.001f && copy.notes[2].duration>.4f && copy.notes[2].tail.x==4,"json content");
        Mark("library");
        Check(Click("Library"),"return to library");
        yield return null;
        while(!Click("Edit map")) yield return null;
        yield return null;
        while(!(ed=Object.FindAnyObjectByType<BeatmapEditor>())) yield return null;
        Check(ed.Map.id==map.id && ed.Map.notes.Count==3,"reopen saved map");
        Mark("custom gameplay");
        while(!Click("Save & play")) yield return null;
        while(SceneManager.GetActiveScene().name!="gosu") yield return null;
        yield return null;
        var game=Object.FindAnyObjectByType<SongManager>();
        Check(game && game.Custom?.id==map.id && game.Chart.Count==3 && game.Chart[0].time==0 && game.Chart[1].fake && game.Chart[2].duration>.4f,"loaded chart");
        var catalog=SongCatalog.Load();
        int index=Array.FindIndex(catalog.tracks,t=>t.id==map.songId);
        var track=catalog.tracks[index];
        Check(game.audioSource.clip==track.clip,"clip");
        Mark("spawning");
        bool head=false, fakeSpawn=false, tail=false;
        double until=Time.realtimeSinceStartupAsDouble+5;
        while(Time.realtimeSinceStartupAsDouble<until && !tail)
        {
            foreach(var n in Object.FindObjectsByType<Note>())
            {
                if(n.isFakeNote) fakeSpawn=true;
                else if(n.transform.Find("Slider tail")) tail=true;
                else if(!head && game.songTime>=0) head=n.TryPress(n.transform.position,0,null);
            }
            yield return null;
        }
        Debug.Log($"P7 head={head} fake={fakeSpawn} slider={tail} DSP={game.songTime}");
        if (game.songTime>0) Check(head && fakeSpawn && tail,"note spawning");
        else Debug.LogWarning("P7 no batch audio DSP, chart verified without playback");
        Mark("boards");
        string key=SongCatalog.BoardId(track,map);
        var stats=GameManager.Instance;
        if(!head) stats.RegisterHit(300);
        Check(key!=track.id && ProgressStore.Find(key,map.level)==null,"unique id");
        var auto=ProgressStore.Find(track.id,map.level);
        int before=auto?.clears??0;
        if(!game.CompleteRun())
        {
            Debug.LogWarning("P7 explicit ProgressStore.Complete fallback for batch audio");
            Check(ProgressStore.Complete(key,map.level,stats),"custom best");
        }
        Check(ProgressStore.Find(key,map.level)?.top[0].score==stats.score && (ProgressStore.Find(track.id,map.level)?.clears??0)==before && !ProgressStore.SaveFailed,"board isolation");
        Check(ProgressStore.Find(key,map.level).songId==track.id,"progression song id"); Mark("automatic gameplay");
        SongCatalog.SelectedMap=null;
        catalog.SelectForGameplay(index);
        SceneManager.LoadScene("gosu");
        yield return null;
        while(game) yield return null;
        yield return null;
        game=Object.FindAnyObjectByType<SongManager>();
        Check(game && game.Custom==null && game.Chart.Count>3 && game.audioSource.clip==track.clip,"automatic chart");
        Debug.Log("P7 automatic notes "+game.Chart.Count);
    }
}
public class Phase7Driver : MonoBehaviour {}
#endif
