using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run with -batchmode -executeMethod PotBubbleValidation.Run in a disposable project copy.
public static class PotBubbleValidation {
    const string Output="work/pot-bubble/";
    static double deadline;
    static RenderTexture screen;
    static bool started;

    public static void Run(){
        Directory.CreateDirectory(Output);
        EditorSettings.enterPlayModeOptionsEnabled=true;
        EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorSceneManager.OpenScene(Match3DBuilder.Scene);
        deadline=EditorApplication.timeSinceStartup+150;
        EditorApplication.update+=Tick;
        EditorApplication.isPlaying=true;
    }
    static void Tick(){
        if(EditorApplication.timeSinceStartup>deadline){Finish("timeout");return;}
        if(started || !EditorApplication.isPlaying || !Match3DFlow.Instance || !Match3DFlow.Instance.StartupComplete)return;
        started=true;
        new GameObject("Pot bubble test").AddComponent<BoardValidationDriver>().StartCoroutine(Guard());
    }
    static void Finish(string error){
        EditorApplication.update-=Tick;
        Time.timeScale=1;
        Time.captureDeltaTime=0;
        if(error!=null)Debug.LogError("Pot bubble FAIL "+error);
        else Debug.Log("Pot bubble COMPLETE");
        EditorApplication.Exit(error==null?0:1);
    }
    static IEnumerator Guard(){
        var core=CheckFrames();
        while(true){
            bool more;
            try{more=core.MoveNext();}
            catch(Exception e){Finish(e.ToString());yield break;}
            if(!more)break;
            yield return core.Current;
        }
        Finish(null);
    }
    static void Check(bool ok,string reason){
        if(!ok)throw new Exception(reason);
        Debug.Log("Pot bubble PASS "+reason);
    }
    static void Capture(string stage){
        Canvas.ForceUpdateCanvases();
        Camera.main.Render();
        var previous=RenderTexture.active;
        RenderTexture.active=screen;
        var image=new Texture2D(screen.width,screen.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,screen.width,screen.height),0,0);
        image.Apply();
        File.WriteAllBytes(Output+stage+".png",image.EncodeToPNG());
        RenderTexture.active=previous;
        UnityEngine.Object.Destroy(image);
    }
    static GameObject[] Triple(){
        return LevelGenerator.Instance.objectsOnScene.Where(o=>o&&o.activeInHierarchy)
            .GroupBy(o=>o.name).First(g=>g.Count()>=3).Take(3).ToArray();
    }
    static IEnumerator CheckFrames(){
        var flow=Match3DFlow.Instance;
        var input=InputController.Instance;
        screen=new RenderTexture(720,1560,24);
        screen.Create();
        Camera.main.targetTexture=screen;
        flow.Begin(0);
        BoardCreationTestSupport.FinishPending(flow);
        yield return new WaitForSeconds(.7f);
        var effect=UnityEngine.Object.FindObjectOfType<PotBubbleEffect>();
        Check(effect && effect.mainTexture && !effect.raycastTarget,"non-interactive bubble atlas loaded");
        var ui=effect.canvas.rootCanvas;
        ui.renderMode=RenderMode.ScreenSpaceCamera;
        ui.worldCamera=Camera.main;
        ui.planeDistance=1;
        Time.captureDeltaTime=1f/60;
        yield return null;
        var items=Triple();
        int before=LevelGenerator.Instance.objectsOnScene.Count;
        input.AddObjectOnStack(items[0]);input.AddObjectOnStack(items[1]);
        yield return new WaitForSeconds(.42f);
        Check(effect.ActiveCount==0 && input.objectsOnStack.Count==2,"pair stays in tray without feedback");
        input.AddObjectOnStack(items[2]);
        Check(input.objectsOnStack.Count==0 && LevelGenerator.Instance.objectsOnScene.Count==before-3,"immediate triple settlement");
        while(effect.ActiveCount==0)yield return null;
        yield return new WaitForSeconds(.27f);
        Check(effect.ActiveCount==1 && effect.PoppedCount==0,"one film during shrink");
        Capture("film");
        Time.timeScale=0;
        for(int i=0;i<32;i++)yield return null;
        Check(effect.ActiveCount==1 && effect.PoppedCount==0,"freeze with pause");
        Time.timeScale=1;
        while(effect.PoppedCount==0)yield return null;
        yield return new WaitForSeconds(.09f);
        Capture("burst");
        yield return new WaitForSeconds(.46f);
        Check(effect.ActiveCount==0 && !input.HasPendingVisuals,"tail ends without blocking tray");
        flow.NextStage();
        BoardCreationTestSupport.FinishPending(flow);
        yield return new WaitForSeconds(.65f);
        effect=UnityEngine.Object.FindObjectOfType<PotBubbleEffect>();
        GameManager.Instance.gameStatus=GameManager.GameStatus.PLAY;
        foreach(var item in Triple())input.AddObjectOnStack(item);
        yield return new WaitForSeconds(.16f);
        foreach(var item in Triple())input.AddObjectOnStack(item);
        yield return new WaitForSeconds(.42f);
        Check(effect.ActiveCount==2,"overlapping triples on stage two");
        yield return new WaitForSeconds(.24f);
        Check(effect.PoppedCount==1 && effect.ActiveCount==2,"independent burst times");
        flow.RestartStage();
        BoardCreationTestSupport.FinishPending(flow);
        yield return new WaitForSeconds(.7f);
        effect=UnityEngine.Object.FindObjectOfType<PotBubbleEffect>();
        Check(effect && effect.ActiveCount==0,"restart removes active effects");
        GameManager.Instance.gameStatus=GameManager.GameStatus.PLAY;
        foreach(var item in Triple())input.AddObjectOnStack(item,true,true);
        yield return new WaitForSeconds(.52f);
        Check(effect.ActiveCount==0,"magnet waits for landing");
        yield return new WaitForSeconds(.32f);
        Check(effect.ActiveCount==1,"magnet triggers one bubble");
        yield return new WaitForSeconds(.85f);
        items=Triple();
        input.AddObjectOnStack(items[0]);input.AddObjectOnStack(items[1]);
        input.AddObjectOnStack(items[2],source:ProbePickSource.Probe,potProbeOrigin:Match3DTray.Instance.SlotPosition(3));
        yield return new WaitForSeconds(.75f);
        Check(effect.ActiveCount==0,"probe waits for emergence and landing");
        yield return new WaitForSeconds(.54f);
        Check(effect.ActiveCount==1 && effect.PoppedCount==0,"probe triggers one film");
        flow.Home();
        yield return null;
        Check(!UnityEngine.Object.FindObjectOfType<PotBubbleEffect>(),"exit removes effect layer");
    }
}
