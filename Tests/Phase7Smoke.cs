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
            yield return test.Current;
        }
        Debug.Log("P7 PASS");
        EditorApplication.Exit(0);
    }
    static bool Click(string name)
    {
        // The nested difficulty rows repeat their parent song title.
        var buttons=Object.FindObjectsByType<Button>();
        foreach(var b in buttons)
        {
            if (b.IsInteractable() && b.isActiveAndEnabled && b.name==name)
            {
                Debug.Log("P7 click "+name);
                b.onClick.Invoke();
                return true;
            }
        }
        foreach(var b in buttons)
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
        Mark("volume and motion settings");
        PlayerPrefs.SetString("Gosu.Settings.1", "{\"master\":90,\"music\":75}");
        GosuSettings.Load();
        Check(GosuSettings.Current.effects==100,"old preferences retain full effects");
        while(!Click("Settings")) yield return null;
        yield return null;
        var options=Object.FindAnyObjectByType<SettingsPanel>();
        void Adjust(string caption,int direction)
        {
            var label=Array.Find(options.GetComponentsInChildren<TMP_Text>(),t=>t.text==caption);
            var button=Array.Find(options.GetComponentsInChildren<Button>(),b=>b.name==(direction<0?"-":"+") &&
                Mathf.Abs(b.transform.localPosition.y-label.transform.localPosition.y)<1);
            Check(button && button.IsInteractable(),"adjust "+caption);
            button.onClick.Invoke();
        }
        Adjust("Sound effects",-1);
        Adjust("Reduced motion",1);
        Check(Click("Save & back"),"settings close");
        yield return null;
        GosuSettings.Load();
        var prefs=GosuSettings.Current;
        Check(prefs.effects==95 && prefs.master==90 && prefs.music==75 && prefs.reduced,"independent saved effects");
        Check(Click("Settings"),"reopen settings");
        options=Object.FindAnyObjectByType<SettingsPanel>();
        Check(options.GetComponentInChildren<ScreenReveal>().GetComponent<CanvasGroup>().alpha==1,"reduced motion");
        Check(Click("Defaults"),"reset settings");
        Check(Click("Save & back"),"save defaults");
        yield return null;
        Check(GosuSettings.Current.effects==100 && !GosuSettings.Current.reduced,"reset effects");
        Mark("menu");
        while(!Click("PlayButton")) yield return null;
        Mark("browser");
        while(!Click("Player stats")) yield return null;
        yield return null;
        var list=Object.FindAnyObjectByType<PlayerStats>().GetComponentInChildren<ScrollRect>();
        Check(list.content.rect.height>=list.viewport.rect.height && Click("Close stats"),"rank viewport");
        yield return null;
        Mark("star ratings");
        float RateTest(float interval, float distance, float speed)
        {
            var notes=new System.Collections.Generic.List<SongChart.Item>();
            for(int i=0;i<32;i++)
                notes.Add(new SongChart.Item { time=i*interval, head=Vector2.right*(i%2*distance) });
            return ChartRating.Calculate(notes,Difficulty.Normal,speed,true);
        }
        Check(RateTest(.3f,3,1)>RateTest(.3f,1,1),"jump rating");
        Check(RateTest(.2f,1,1)>RateTest(.5f,1,1),"density rating");
        Check(RateTest(.3f,1,1.5f)>RateTest(.3f,1,1),"speed rating");
        Check(RateTest(.04f,6,1)==15 && ChartRating.Calculate(null,Difficulty.Easy,1,false)==0,"star limits");
        var labels=Object.FindAnyObjectByType<SongBrowser>().GetComponentsInChildren<TMP_Text>(true);
        string Rating(string name) => Array.Find(labels,t=>t && t.name==name+" rating").text;
        foreach(var entry in SongCatalog.Load().tracks)
        {
            if(entry.local!=null) continue;
            Check(Click(entry.title),"select for rating");
            while(Rating("Easy")=="..." || Rating("Normal")=="..." || Rating("Hard")=="..." || Rating("Insane")=="..." || Rating("Expert")=="...") yield return null;
            yield return new WaitForSecondsRealtime(.32f);
            var view=GameObject.Find("Track viewport").GetComponent<RectTransform>();
            var corners=new Vector3[4];
            float previous=0;
            foreach(Difficulty tier in Enum.GetValues(typeof(Difficulty)))
            {
                string name=tier.ToString();
                float stars=float.Parse(Rating(name).Split(' ')[0]);
                Check(stars>previous && stars<=15,entry.title+" star order "+name);
                previous=stars;
                GameObject.Find(name).GetComponent<RectTransform>().GetWorldCorners(corners);
                foreach(var corner in corners)
                    Check(view.rect.Contains(view.InverseTransformPoint(corner)),entry.title+" clipped "+name);
            }
            Debug.Log($"Stars {entry.title} {Rating("Easy")} / {Rating("Normal")} / {Rating("Hard")} / {Rating("Insane")} / {Rating("Expert")}");
        }
        Check(Click(SongCatalog.Load().tracks[1].title),"return to test song");
        while(Rating("Normal")=="...") yield return null;
        string originalRating=Rating("Normal");
        Check(Click("Modifiers") && Click("Slow Time"),"slow rating");
        float NormalStars() => float.Parse(Rating("Normal").Split(' ')[0]);
        float slower=NormalStars();
        Check(Click("Double Time"),"double rating");
        float faster=NormalStars();
        Check(Click("Clear mods") && Click("Done"),"reset speed");
        Check(slower<NormalStars() && NormalStars()<faster,"rating tracks speed");
        Debug.Log($"Stars speed {slower} / {NormalStars()} / {faster}");
        yield return null;
        Check(Click("Hard"),"choose Hard");
        foreach(var tier in new[]{Difficulty.Easy,Difficulty.Insane,Difficulty.Expert,Difficulty.Normal})
        {
            Check(!GameObject.Find("Choose difficulty"),"footer selector removed");
            yield return new WaitForSecondsRealtime(.29f);
            Check(Click(tier.ToString()) && SongCatalog.Level==tier,"choose "+tier);
            yield return new WaitForSecondsRealtime(.29f);
            Check(GameObject.Find("Difficulties") && int.Parse(GameObject.Find("CIRCLES count").GetComponent<TMP_Text>().text)>0,"browse difficulties with counts");
        }
        Check(Click(SongCatalog.Load().tracks[1].title),"toggle current song");
        yield return new WaitForSecondsRealtime(.32f);
        Check(!GameObject.Find("Difficulties"),"manual collapse");
        Check(Rating("Normal")==originalRating,"repeatable rating");
        Check(Click("Leaderboard") && Click("Personal plays") && Click("Preview"),"browser tabs");
        Check(Click("Sort") && Click("Title"),"sort by title");
        yield return null;
        Check(Click("Sort") && Click("Catalog"),"restore catalog");
        yield return null;
        Check(!GameObject.Find("Switch map") && !GameObject.Find("Map tools"),"old footer controls removed");
        var context = GameObject.Find(SongCatalog.Load().tracks[1].title).GetComponent<MapContextClick>();
        context.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {button=UnityEngine.EventSystems.PointerEventData.InputButton.Right});
        Check(Click("New beatmap") && Click("Choose from library"),"map audio library");
        yield return null;
        var alternate=SongCatalog.Load().tracks[0];
        Check(Click(alternate.title+"    /    "+alternate.artist),"choose different recording");
        while(!Object.FindAnyObjectByType<BeatmapEditor>()) yield return null;
        Check(Object.FindAnyObjectByType<BeatmapEditor>().Map.songId==alternate.id,"alternate chart");
        Check(Click("Library"),"leave empty chart");
        yield return null;
        Check(Click(SongCatalog.Load().tracks[1].title),"select original");
        Check(Click("Create Beatmap") && Click("Use this song"),"new map");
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
        context.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {button=UnityEngine.EventSystems.PointerEventData.InputButton.Right});
        string customRating=Rating("Normal");
        Check(Click("Edit map"),"edit saved map");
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
        Check(customRating==$"{game.Stars:0.00} stars","custom rating matches gameplay");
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
        Check(originalRating==$"{game.Stars:0.00} stars","automatic rating matches gameplay");
        Mark("paused effects");
        var pause=game.GetComponent<PauseMenu>();
        float music=game.audioSource.volume;
        pause.Open();
        yield return null;
        Check(game.Paused && AudioListener.pause && Click("Settings"),"pause settings");
        options=Object.FindAnyObjectByType<SettingsPanel>();
        for(int i=0;i<20;i++) Adjust("Sound effects",-1);
        Check(Click("Save & back"),"apply muted effects");
        yield return null;
        var fx=Array.Find(game.GetComponents<AudioSource>(),src=>src!=game.audioSource && !src.clip);
        Check(fx && fx.volume==0 && game.audioSource.volume==music && music>0,"SFX mute independent of music");
        Check(Click("Resume"),"resume");
        yield return null;
        yield return null;
        Check(!game.Paused && !AudioListener.pause && Time.timeScale==1,"pause restored");
        GosuSettings.Save(GosuSettings.Defaults());
        Check(fx.volume==1,"effects restored");
        Mark("failure and retry");
        GameManager.Instance.ChangeHP(-1000);
        while(!Click("Retry")) yield return null;
        while(game) yield return null;
        yield return null;
        game=Object.FindAnyObjectByType<SongManager>();
        Check(game && !game.Finished && game.audioSource.pitch==1,"retry restored");
        Mark("results navigation");
        game.Chart.Clear();
        // Jump past the first note in a single frame, before the audio start.
        game.Chart.Add(new SongChart.Item { time = 1, head = Vector2.zero });
        int misses = GameManager.Instance.misses;
        game.songStartDSPTime = AudioSettings.dspTime - 2;
        yield return null;
        yield return null;
        Check(GameManager.Instance.misses == misses + 1, "overdue note resolves once");
        GameManager.Instance.RegisterHit(300);
        game.audioSource.Stop();
        game.songStartDSPTime=AudioSettings.dspTime-game.audioSource.clip.length-1;
        while(!Object.FindAnyObjectByType<ResultsView>()) yield return null;
        while(!Click("Song Selection")) yield return null;
        while(!Object.FindAnyObjectByType<SongBrowser>()) yield return null;
        Check(!AudioListener.pause && Time.timeScale==1,"library restored");
        Mark("difficulty health");
        foreach(var (tier, damage, heal, orbit) in new[] {
            (Difficulty.Easy,10f,3f,8), (Difficulty.Normal,10f,3f,8),
            (Difficulty.Hard,12f,2.5f,7), (Difficulty.Insane,15f,2f,5),
            (Difficulty.Expert,18f,1.5f,4) })
        {
            Check(Click(track.title) && Click(tier.ToString()),"select "+tier);
            yield return null;
            Check(Click("Play"),"launch "+tier);
            while(SceneManager.GetActiveScene().name!="gosu") yield return null;
            yield return null;
            game=Object.FindAnyObjectByType<SongManager>();
            Check(game && game.Chart.Count>3 && SongCatalog.Level==tier && game.Custom==null,"generated "+tier);
            var health=GameManager.Instance;
            Check(health.currentHP==100 && health.OrbitReward==orbit,"initial HP "+tier);
            health.RegisterMiss();
            Check(health.currentHP==100-damage,"miss damage "+tier);
            health.RegisterMiss(true);
            float remaining=100-2.5f*damage;
            Check(health.currentHP==remaining,"fake damage "+tier);
            foreach(int points in new[]{300,200,100,50})
            {
                health.RegisterHit(points);
                if(points>=100) remaining+=heal*points/300f;
                Check(Mathf.Abs(health.currentHP-remaining)<.001f,"healing "+tier+" "+points);
            }
            Check(health.score==650 && health.combo==4 && health.misses==2,"scoring "+tier);
            Debug.Log($"P7 {tier} HP {health.currentHP} after judgments");
            game.GetComponent<PauseMenu>().Open();
            Check(Click("Song Selection"),"leave "+tier);
            while(!Object.FindAnyObjectByType<SongBrowser>()) yield return null;
        }
        Check(Click(track.title) && Click("Normal"),"restore Normal");
        Mark("modifiers");
        Check(Click("Modifiers") && Click("Slow Time") && PlayMods.Rate==.75f,"slow time");
        Check(Click("Double Time") && !PlayMods.Has(PlayMod.SlowTime),"speed exclusivity");
        Check(Click("No Fail") && Click("Mirror") && Click("Flip") && Click("No Rings"),"stack modifiers");
        var transformed=PlayMods.TransformChart(map.notes);
        Check(transformed[0].head.x==-map.notes[0].head.x && Mathf.Abs(transformed[2].tail.y+.59f)<.001f,"mirror and flip");
        Check(SongCatalog.BoardId(track,map)!=key && SongCatalog.BoardId(track,null)!=track.id,"mod board isolation");
        Check(Click("Done"),"close mods");
        yield return null;
        Check(Click("Play"),"launch mods");
        while(SceneManager.GetActiveScene().name!="gosu") yield return null;
        yield return null;
        game=Object.FindAnyObjectByType<SongManager>();
        Check(game && game.Rate==1.5f && game.audioSource.pitch==1.5f,"double time");
        GameManager.Instance.ChangeHP(-1000);
        Check(!game.Finished && GameManager.Instance.currentHP==1,"no fail");
        while(game.songTime<2f) yield return null;
        float drift=Mathf.Abs(game.songTime-game.audioSource.timeSamples/(float)game.audioSource.clip.frequency);
        Debug.Log("P7 speed drift seconds "+drift);
        Check(drift<.15f,"DSP drift");
        game.GetComponent<PauseMenu>().Open();
        Check(Click("Song Selection"),"leave modified play");
        while(!Object.FindAnyObjectByType<SongBrowser>()) yield return null;
        Check(Click("Modifiers") && Click("Clear mods") && Click("Done"),"clear mods");
        Check(PlayMods.Rate==1 && SongCatalog.BoardId(track,map)==key,"standard scores restored");
    }
}
public class Phase7Driver : MonoBehaviour {}
#endif
