using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class Match3DGameplaySkinValidation {
    static int step;static double due,deadline;static string report;
    static Match3DFlow Flow=>Match3DFlow.Instance;
    static Match3DUIView Hud=>UnityEngine.Object.FindObjectOfType<Match3DGameplayHUD>().GetComponent<Match3DUIView>();
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);report+="PASS "+message+"\n";}
    public static void ValidatePauseExit(){
        report="";
        try{
            if(!Application.isPlaying||!Flow)throw new Exception("Start game first");
            Flow.Begin(0);BoardCreationTestSupport.FinishPending(Flow);
            Check(!Hud.Get<Button>("Settings").gameObject.activeSelf,"settings hidden in game");
            Hud.Get<Button>("Pause").onClick.Invoke();
            Check(Time.timeScale==0&&Flow.BlocksGameplay,"pause blocks input and time");
            var view=UnityEngine.Object.FindObjectsOfType<Match3DSettingsSkin>().Single();
            var label=view.support.GetComponentInChildren<Text>();
            Check(view.support.image.sprite.name=="image_btn_blue02"&&label&&label.text=="放弃对局"&&!label.raycastTarget,"abandon button has a blue background and a non-blocking label");
            Check(label.color==Color.white&&label.fontStyle==FontStyle.Bold&&!label.GetComponent<Outline>(),"abandon label is bold white without an outline");
            var ui=view.GetComponent<Match3DUIView>();
            Check(!ui.Get<Button>("Home").gameObject.activeSelf&&!ui.Get<Button>("Continue").gameObject.activeSelf,"legacy buttons hidden");
            ui.Get<Button>("Close").onClick.Invoke();
            Check(Time.timeScale==1&&!Flow.BlocksGameplay,"close resumes gameplay");
            var board=LevelGenerator.Instance.objectsOnScene.ToArray();
            Match3DCommonDialog OpenConfirmation(){
                Hud.Get<Button>("Pause").onClick.Invoke();
                UnityEngine.Object.FindObjectOfType<Match3DSettingsSkin>().support.onClick.Invoke();
                var dialog=UnityEngine.Object.FindObjectsOfType<Match3DCommonDialog>().Single();
                Check(Flow.ScreenName=="game"&&Time.timeScale==0&&Flow.BlocksGameplay,"abandon waits for confirmation while paused");
                Check(dialog.body.text.Contains("不会保存")&&dialog.leftLabel.text=="继续游戏"&&dialog.rightLabel.text=="确认放弃","warning and explicit choices");
                return dialog;
            }
            OpenConfirmation().left.onClick.Invoke();
            Check(Time.timeScale==1&&!Flow.BlocksGameplay&&board.SequenceEqual(LevelGenerator.Instance.objectsOnScene),"continue resumes the same board");
            OpenConfirmation().close.onClick.Invoke();
            Check(Time.timeScale==1&&!Flow.BlocksGameplay&&board.SequenceEqual(LevelGenerator.Instance.objectsOnScene),"close resumes the same board");
            OpenConfirmation().right.onClick.Invoke();
            Check(Flow.ScreenName=="home"&&Time.timeScale==1&&!Flow.BlocksGameplay,"confirmed abandon returns home and restores time");
            Flow.ShowSettings(false);
            view=UnityEngine.Object.FindObjectsOfType<Match3DSettingsSkin>().Last(v=>v.gameObject.activeInHierarchy);
            Check(view.support.image.sprite.name=="联系客服","home retains customer service");
            view.GetComponent<Match3DUIView>().Get<Button>("Close").onClick.Invoke();
        }catch(Exception e){report+="FAIL "+e;}
        File.WriteAllText("Temp/pause-exit-validation.txt",report);Debug.Log(report);
    }
    public static void FinalizeAssets(){
        const string path="Assets/Match3D/Resources/Match3D/UI/CollectionTray.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try{root.GetComponent<Match3DTraySkin>().footerBackground=(RectTransform)root.transform.Find("Toolbar background");PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    [MenuItem("Goose/UI/Validate gameplay art in Play Mode")]
    public static void Run(){
        if(!Application.isPlaying||!Flow)throw new Exception("Start game first");
        step=0;due=0;deadline=EditorApplication.timeSinceStartup+90;report="";EditorApplication.update+=Tick;
    }
    static void Tick(){
        if(EditorApplication.timeSinceStartup<due)return;
        due=EditorApplication.timeSinceStartup+.5;
        try{
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Validation timeout");
            if(step==5 && Flow.CreationInProgress)return;
            switch(step++){
            case 0:Flow.Begin(0);due=EditorApplication.timeSinceStartup+4;break;
            case 1:
                Check(Hud.Get<Text>("Timer").text=="∞","unlimited tutorial timer");
                Check(!Hud.Get<RectTransform>("Settings").gameObject.activeSelf,"gameplay settings button hidden");
                Hud.Get<Button>("Pause").onClick.Invoke();Check(Flow.BlocksGameplay&&Time.timeScale==0,"pause button pauses gameplay");break;
            case 2:
                UnityEngine.Object.FindObjectsOfType<Match3DUIView>().First(v=>v.name=="PauseSettings(Clone)").Get<Button>("Close").onClick.Invoke();
                InputController.Instance.AddObjectOnStack(LevelGenerator.Instance.objectsOnScene[0]);due=EditorApplication.timeSinceStartup+1;break;
            case 3:
                Check(InputController.Instance.objectsOnStack.Count==1,"tutorial item collected");Check(Vector3.Distance(InputController.Instance.objectsOnStack[0].transform.position,Match3DTray.Instance.SlotPosition(0))<.01f,"tutorial item lands at blue slot");
                Hud.Get<Button>("Undo").onClick.Invoke();due=EditorApplication.timeSinceStartup+1;break;
            case 4:Check(InputController.Instance.objectsOnStack.Count==0,"remove button returns tutorial item");Flow.NextStage();break;
            case 5:
                Check(LevelGenerator.Instance.objectsOnScene.Count==300,"challenge generation unchanged");
                Check(Hud.Get<Text>("Timer").text!="∞"&&Hud.Get<Text>("Timer").text.Contains(":"),"challenge uses live timer");
                Check(Hud.GetComponent<Match3DGameplayHUD>().quantities.All(t=>t.text=="1"&&t.transform.parent.gameObject.activeSelf),"all three badges show real initial uses");
                InputController.Instance.AddObjectOnStack(LevelGenerator.Instance.objectsOnScene[0]);due=EditorApplication.timeSinceStartup+1;break;
            case 6:
                Check(Vector3.Distance(InputController.Instance.objectsOnStack[0].transform.position,Match3DTray.Instance.SlotPosition(0))<.01f,"challenge item lands at blue slot");
                Hud.Get<Button>("Undo").onClick.Invoke();due=EditorApplication.timeSinceStartup+1;break;
            case 7:
                Check(BoardTools.UsedCount(0)==1&&InputController.Instance.objectsOnStack.Count==0,"remove button consumes real use and empties tray");
                Check(!Hud.GetComponent<Match3DGameplayHUD>().quantities[0].transform.parent.gameObject.activeSelf,"remove badge hidden after use");
                InputController.Instance.AddObjectOnStack(LevelGenerator.Instance.objectsOnScene.First(o=>!BoardTools.IsStored(o)));due=EditorApplication.timeSinceStartup+1;break;
            case 8:Hud.Get<Button>("Hint").onClick.Invoke();due=EditorApplication.timeSinceStartup+2;break;
            case 9:Check(BoardTools.UsedCount(1)==1,"adsorb button invokes auto-find");Hud.Get<Button>("Shuffle").onClick.Invoke();due=EditorApplication.timeSinceStartup+2;break;
            case 10:Check(BoardTools.UsedCount(2)==1&&!BoardTools.Shuffling,"shuffle button invokes and finishes shuffle");Flow.Home();Flow.Begin(0);due=EditorApplication.timeSinceStartup+4;break;
            case 11:ScreenCapture.CaptureScreenshot("Temp/gameplay-skin/final-tutorial.png");Flow.NextStage();break;
            case 12:if(Flow.CreationInProgress){step--;return;}ScreenCapture.CaptureScreenshot("Temp/gameplay-skin/final-challenge.png");Finish(null);break;
            }
        }catch(Exception e){Finish(e);}
    }
    static void Finish(Exception error){EditorApplication.update-=Tick;report+=error==null?"ALL GAMEPLAY SKIN CHECKS PASSED\n":"FAIL "+error+"\n";File.WriteAllText("Temp/gameplay-skin/validation.txt",report);Debug.Log(report);}
}
