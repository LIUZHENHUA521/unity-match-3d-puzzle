using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class Match3DUIPrefabValidation {
    static int step;static double due,deadline;static string report;static float pausedTime;
    static Match3DFlow Flow=>Match3DFlow.Instance;
    static Match3DUIView View(string name)=>UnityEngine.Object.FindObjectsOfType<Match3DUIView>().First(v=>v.name==name+"(Clone)");
    static void Check(bool success,string message){if(!success)throw new Exception(message);report+="PASS "+message+"\n";}
    static void Click(string view,string key){View(view).Get<Button>(key).onClick.Invoke();}
    [MenuItem("Goose/UI/Validate prefab UI in Play Mode")]
    public static void Run(){
        if(!Application.isPlaying||!Flow)throw new Exception("Start Match3D first");
        report="";step=0;due=0;deadline=EditorApplication.timeSinceStartup+60;Directory.CreateDirectory("Temp/ui-migration");EditorApplication.update+=Tick;
    }
    static void Tick(){
        if(EditorApplication.timeSinceStartup<due)return;
        due=EditorApplication.timeSinceStartup+.3;
        try{
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Prefab validation timed out at step "+step);
            if(!Flow||!Flow.StartupComplete)return;
            switch(step){
            case 0:
                foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Match3D/Resources/Match3D/UI"})){
                    var asset=AssetDatabase.LoadAssetAtPath<Match3DUIView>(AssetDatabase.GUIDToAssetPath(guid));
                    Check(asset && asset.bindings.All(b=>b.target) && asset.bindings.Select(b=>b.key).Distinct().Count()==asset.bindings.Length,"references "+asset.name);
                    Check(asset.GetComponentsInChildren<Transform>(true).All(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0),"no missing scripts "+asset.name);
                }
                Flow.Home();break;
            case 1:Check(Flow.ScreenName=="home","home opens from prefab");Click("Home","Tab Team");break;
            case 2:
                var tips=UnityEngine.Object.FindObjectOfType<Match3DTips>();
                Check(Flow.ScreenName=="home"&&tips&&tips.GetComponent<Match3DUIView>().Get<Text>("Message").text=="尽情期待",
                    "team shows a notice and stays on home");
                break;
            case 3:Click("Home","Settings");break;
            case 4:Click("HomeMenu","Settings");break;
            case 5:
                Check(Time.timeScale==1 && !View("PauseSettings").Get<Transform>("Home").gameObject.activeSelf,"home settings does not pause / hides return-home");
                bool prior=Flow.SettingsEffects;Click("PauseSettings","Effects");Check(Flow.SettingsEffects!=prior,"effects toggle updates preference");Click("PauseSettings","Effects");
                Click("PauseSettings","Close");Flow.Begin(0);break;
            case 6:
                if(Flow.CreationInProgress||(Match3DInvitations.Instance&&Match3DInvitations.Instance.Busy))return;
                Check(Flow.ScreenName=="game"&&Flow.Stage==1,"begin gameplay binding");
                Check(LevelGenerator.Instance.objectsOnScene.Count>0,"first stage items are available");
                var hud=View("GameHUD");var authored=Resources.Load<Match3DUIView>("Match3D/UI/GameHUD");
                Check(hud.Get<RectTransform>("Pause").anchoredPosition==authored.Get<RectTransform>("Pause").anchoredPosition,"authored pause position preserved");
                Check(hud.Get<Image>("Pause").sprite==authored.Get<Image>("Pause").sprite,"authored pause sprite preserved");
                Check(!hud.Get<Transform>("Freeze").gameObject.activeSelf,"art HUD omits legacy freeze button");Click("GameHUD","Pause");break;
            case 7:
                Check(Time.timeScale==0 && Flow.BlocksGameplay,"pause freezes game and blocks picking");pausedTime=GameManager.Instance.currentLevelTime;
                ScreenCapture.CaptureScreenshot("Temp/ui-migration/pause.png");due=EditorApplication.timeSinceStartup+.8;break;
            case 8:
                Check(Mathf.Approximately(pausedTime,GameManager.Instance.currentLevelTime),"timer frozen while paused");
                Click("PauseSettings","Close");Check(Time.timeScale==1&&!Flow.BlocksGameplay,"continue resumes game");
                Flow.HandleResult(true);break;
            case 9:Check(Flow.Stage==2,"first-stage win advances without legacy result page");break;
            case 10:if(Flow.CreationInProgress)return;Check(Flow.Stage==2,"result continue starts second stage");Check(!View("GameHUD").Get<Transform>("Freeze").gameObject.activeSelf,"stage2 hides freeze");Flow.ShowModelSize();break;
            case 11:
                var slider=View("ModelSize").Get<Slider>("Slider");float value=slider.value;Click("ModelSize","Minus");Check(slider.value==value-1,"model slider minus binding");Click("ModelSize","Plus");Click("ModelSize","Close");
                Flow.ShowCollection();break;
            case 12:Check(Flow.ScreenName=="collection","collection page opens");Click("Collection","Back");break;
            case 13:ScreenCapture.CaptureScreenshot("Temp/ui-migration/home-final.png");Flow.Begin(0);break;
            case 14:
                if(Flow.CreationInProgress||(Match3DInvitations.Instance&&Match3DInvitations.Instance.Busy))return;
                Click("GameHUD","Pause");break;
            case 15:View("PauseSettings").GetComponent<Match3DSettingsSkin>().support.onClick.Invoke();break;
            case 16:
                Check(Flow.ScreenName=="home"&&Time.timeScale==1&&!Flow.BlocksGameplay,"pause return-home restores time and input");
                Check(LevelGenerator.Instance.objectsOnScene.Count==0,"return-home clears gameplay");Finish(null);return;
            }
            step++;
        }catch(Exception e){Finish(e);}
    }
    static void Finish(Exception e){EditorApplication.update-=Tick;report+=e==null?"ALL CHECKS PASSED\n":"FAIL "+e+"\n";File.WriteAllText("Temp/ui-migration/validation.txt",report);Debug.Log(report);}
}
