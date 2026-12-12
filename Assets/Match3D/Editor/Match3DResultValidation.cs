using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
[InitializeOnLoad]
public static class Match3DResultValidation {
    const string Output="work/result-ui";
    static Match3DResultValidation(){EditorApplication.playModeStateChanged+=Changed;}
    public static void Run(){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/validation.txt","");SessionState.SetBool("result-ui-validation",true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.isPlaying=true;}
    static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("result-ui-validation",false))new GameObject("Validation").AddComponent<BoardValidationDriver>().StartCoroutine(Check());}
    static void Assert(bool pass,string message){if(!pass)throw new Exception(message);File.AppendAllText(Output+"/validation.txt","PASS "+message+"\n");}
    static IEnumerator Check(){
        var steps=Steps();while(true){object current;try{if(!steps.MoveNext())break;current=steps.Current;}catch(Exception e){File.AppendAllText(Output+"/validation.txt","FAIL "+e);Debug.LogException(e);SessionState.SetBool("result-ui-validation",false);EditorApplication.Exit(1);yield break;}yield return current;}
        SessionState.SetBool("result-ui-validation",false);EditorApplication.Exit(0);
    }
    static void CheckAttempts(){
        string owner=Guid.NewGuid().ToString("N");
        const string date="2026-12-12";
        try{
            foreach(string tier in new[]{"bachelor","elite","elementary","bachelor","elite","elite"})
                PotDailyAttempts.Record(owner,tier,date);
            Assert(PotDailyAttempts.Read(owner,"elementary",date)==1&&PotDailyAttempts.Read(owner,"bachelor",date)==2&&
                PotDailyAttempts.Read(owner,"elite",date)==3,"interleaved attempts count separately for all three modes");
            Assert(PotDailyAttempts.Read(owner+"2","elite",date)==0,"attempts do not cross accounts");
            Assert(PotDailyAttempts.Read(owner,"elite","2026-12-13")==0,"the next day starts empty");
            PotDailyAttempts.Record(owner,"elite","2026-12-13");
            Assert(PotDailyAttempts.Read(owner,"elite","2026-12-13")==1,"first retry on a new day counts once");
        }finally{
            foreach(string tier in new[]{"elementary","bachelor","elite"}){
                string key="pot.result.attempts."+owner+"."+tier;
                PlayerPrefs.DeleteKey(key);PlayerPrefs.DeleteKey(key+".date");
            }
        }
    }
    static IEnumerator Steps(){
        CheckAttempts();
        var camera=new GameObject("Camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.22f,.25f);camera.orthographic=true;
        var canvas=new GameObject("Canvas",typeof(RectTransform)).AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=10;
        var scaler=canvas.gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(720,1280);scaler.matchWidthOrHeight=0;canvas.gameObject.AddComponent<GraphicRaycaster>();
        foreach(bool win in new[]{false,true}){
            var view=Match3DUIView.Load(win?"ResultSuccess":"ResultFailure",canvas.transform);var skin=view.GetComponent<Match3DResultView>();int clicks=0;
            Time.timeScale=0;
            if(!win){
                skin.Configure(6,.62f,null,null,null);
                Assert(!skin.rewardGoal.gameObject.activeSelf,"no cash goal for practice");
                Assert(!skin.animatedContent.Find("Message"),"no failure message");
                view.gameObject.AddComponent<PotMasterReplayEntry>().Configure(null,skin,"bachelor");
            }else Assert(!skin.rewardGoal&&skin.animatedContent.Find("Message"),"success artwork unchanged");
            skin.Configure(7,win?1:.3f,()=>clicks++,()=>clicks++,()=>clicks++,"bachelor");
            Assert(!skin.contentGroup.interactable,"input disabled during entrance");yield return new WaitForSecondsRealtime(.9f);
            Assert(skin.contentGroup.interactable&&Mathf.Abs(skin.animatedContent.localScale.x-1)<.001f,"unscaled entrance animation settles");
            Assert(Mathf.Abs(skin.fill.fillAmount-(win?1:.3f))<.001f,"real progress reaches target");Assert(skin.best.text==(win?"100%":"30%"),"percentage follows the current attempt");Assert(skin.attempts.text=="今日已挑战7次","dynamic daily attempts");
            if(!win)Assert(skin.marker.Find("Round progress label").GetComponent<Text>().text=="本局进度","failure labels this attempt");
            skin.primary.onClick.Invoke();if(!win)skin.secondary.onClick.Invoke();skin.share.onClick.Invoke();Assert(clicks==(win?2:3),"buttons invoke callbacks once");
            Capture(camera,canvas,view,win?"success":"failure",720,1280);
            Capture(camera,canvas,view,win?"success-tall":"failure-tall",720,1560);
            if(!win){
                var packet=skin.rewardGoal.GetComponentInChildren<Spine.Unity.SkeletonGraphic>();
                var track=packet.AnimationState.GetCurrent(0);
                Assert(track.Loop&&track.TrackTime>0&&!packet.raycastTarget,"Spine packet loops with paused game clock and ignores input");
                Assert(skin.rewardAmount.text=="2元"&&skin.rewardAmount.font.HasCharacter('元'),"bachelor amount and currency glyph");
                skin.Configure(1,.21f,null,null,null,"elementary");
                yield return new WaitForSecondsRealtime(.9f);
                Assert(skin.rewardAmount.text=="0.1元","elementary amount");
                Capture(camera,canvas,view,"failure-elementary",720,1280);
                skin.Configure(3,.99f,null,null,null,"elite");
                yield return new WaitForSecondsRealtime(.9f);
                Assert(skin.rewardAmount.text=="10元"&&skin.rewardGoal.anchoredPosition.y>0,"elite amount clears rabbit at 99%");
                Capture(camera,canvas,view,"failure-elite",720,1560);
            }
            UnityEngine.Object.Destroy(view.gameObject);yield return null;
        }
        Time.timeScale=1;
    }
    static void Capture(Camera camera,Canvas canvas,Match3DUIView view,string name,int w,int h){
        var rt=new RenderTexture(w,h,24);rt.Create();camera.targetTexture=rt;Canvas.ForceUpdateCanvases();view.GetComponent<Match3DUIFitContent>().Fit();Canvas.ForceUpdateCanvases();Assert(view.GetComponent<Match3DResultView>().best.cachedTextGenerator.characterCountVisible>0,"percentage has rendered glyphs");camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(w,h,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();File.WriteAllBytes(Output+"/"+name+".png",tex.EncodeToPNG());RenderTexture.active=previous;camera.targetTexture=null;UnityEngine.Object.Destroy(tex);rt.Release();UnityEngine.Object.Destroy(rt);
    }
}
