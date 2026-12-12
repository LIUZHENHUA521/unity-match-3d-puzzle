using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class PotRegionIntegration {
 const string Key="pot.region.integration",Out="../";
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static Match3DFlow flow;
 static Match3DInvitations account;
 static Match3DUserProfileView card;
 static object Get(object o,string k)=>o.GetType().GetField(k,Flags).GetValue(o);
 static PotRegionIntegration(){
  EditorApplication.playModeStateChanged+=s=>{
   if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))
    EditorApplication.delayCall+=()=>new GameObject("Pot validation driver").AddComponent<BoardValidationDriver>().StartCoroutine(Guard());
  };
 }
 public static void Run(){SessionState.SetBool(Key,true);EditorSceneManager.OpenScene(Match3DBuilder.Scene);EditorApplication.isPlaying=true;}
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);File.AppendAllText(Out+"result.txt","PASS "+message+"\n");}
 static IEnumerator Wait(Func<bool> test,string message){
  float until=Time.realtimeSinceStartup+45;
  while(!test()&&Time.realtimeSinceStartup<until)yield return null;
  Check(test(),message);
 }
 static IEnumerator Guard(){
  string error=null;
  yield return Match3DStartupRunner.Run(Core(),e=>error=e.ToString());
  SessionState.SetBool(Key,false);
  File.AppendAllText(Out+"result.txt",error==null?"COMPLETE\n":"FAIL "+error+"\n");
  EditorApplication.Exit(error==null?0:1);
 }
 static PotRegionPicker Picker()=>Object.FindObjectOfType<PotRegionPicker>();
 static Button Button(string name)=>Picker().GetComponentsInChildren<Button>().First(b=>b.name==name);
 static void Click(Button button,bool enabled=true,bool sound=true){
  var audio=(AudioSource)Get(flow,"effects");
  const string key="goose.effects";
  bool had=PlayerPrefs.HasKey(key);int previous=PlayerPrefs.GetInt(key,1);
  try{
   PlayerPrefs.SetInt(key,sound?1:0);
   audio.Stop();
   if(button.IsInteractable()!=enabled)throw new Exception("interactable "+button.name);
   var prepare=typeof(UnityEngine.Events.UnityEventBase).GetMethod("PrepareInvoke",Flags);
   var listeners=(IList)prepare.Invoke(button.onClick,null);
   if(listeners.Count!=1)throw new Exception("Expected one shared click handler for "+button.name);
   button.OnPointerClick(new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left});
   Check(audio.isPlaying==(enabled&&sound),button.name+" audio "+(enabled&&sound));
  }finally{if(had)PlayerPrefs.SetInt(key,previous);else PlayerPrefs.DeleteKey(key);}
 }
 static IEnumerator Open(){
  yield return Wait(()=>card.editLocation.IsInteractable(),"edit available");
  Click(card.editLocation);yield return null;
  yield return Wait(()=>Picker()&&!account.Busy&&Picker().GetComponentsInChildren<Button>().Length>=38,"picker loads provinces");
  Check(!(bool)Get(card,"bridgeOpen"),"native avatar button closed while choosing");
 }
 static IEnumerator Save(string text){
  Click(Button("保存"));
  yield return Wait(()=>!Picker()&&!account.Busy,"saved and closed");
  Check(card.location.text==text&&account.State.potRegion.Display==text,"region "+text);
 }
 static IEnumerator Login(){
  account.OnInvitationBridge("{\"code\":\"pot-card-fixture\"}");
  yield return Wait(()=>account.Ready&&!account.Busy&&!account.SignInBusy,"login, mail, sign-in complete");
 }
 static IEnumerator Core(){
  yield return Wait(()=>Match3DFlow.Instance&&Match3DFlow.Instance.StartupComplete,"startup");
  flow=Match3DFlow.Instance;
  foreach(var component in flow.GetComponents<MonoBehaviour>())
   component.GetType().GetField("endpoint",Flags)?.SetValue(component,File.ReadAllText(Out+"endpoint"));
  flow.Home();
  account=Match3DInvitations.Instance;
  account.Initialize(File.ReadAllText(Out+"endpoint"));
  typeof(Match3DInvitations).GetField("<PotEditorPlayerId>k__BackingField",Flags).SetValue(account,null);
  yield return Login();
  flow.ShowUserProfile();yield return new WaitForSecondsRealtime(.6f);
  card=Object.FindObjectOfType<Match3DUserProfileView>();
  const string auto="广东省 · 深圳市（IP）",manual="浙江省 · 杭州市";
  Check(card.location.text==auto,"IP without WeChat authorization: "+card.location.text);
  Capture("automatic",720,1280);
  yield return Open();
  Click(Button("保存"),false);
  var zhejiang=Button("浙江省");
  var scroll=zhejiang.GetComponentInParent<ScrollRect>();
  scroll.content.anchoredPosition=Vector2.up*(-zhejiang.GetComponent<RectTransform>().anchoredPosition.y-140);
  yield return null;
  Click(zhejiang);
  Click(Button("杭州市"));
  yield return new WaitForSecondsRealtime(.3f);
  Capture("picker",720,1280);
  Capture("short",720,1050);
  yield return Save(manual);
  card.OnWechatProfile("{\"state\":\"ready\",\"province\":\"江苏省\",\"city\":\"南京市\"}");
  Check(card.location.text==manual,"WeChat sync preserves region");
  card.OnWechatProfile("{\"state\":\"denied\"}");
  Check(card.location.text==manual,"WeChat refusal preserves region");
  yield return Login();
  Check(card.location.text==manual,"manual persists across login");
  yield return Open();
  Click(Button("不显示"));
  yield return Save("不显示");
  yield return Login();
  Check(card.location.text=="不显示","hidden persists across login");
  yield return Open();
  Click(Button("恢复自动"));
  yield return Save(auto);
  yield return Open();
  Click(Button("上海市"),true,false);
  Click(Button("Cancel"));
  Check(card.location.text==auto,"cancel leaves region unchanged");
  yield return Open();
  Click(Button("上海市"));
  yield return Save("上海市");
  yield return Open();
  Click(Button("浙江省"));
  Click(Button("仅显示省份"));
  yield return Save("浙江省");
 }
 static void Capture(string name,int w,int h){
  var canvas=(Canvas)Get(flow,"canvas");var camera=new GameObject("Pot capture").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;
  var rt=new RenderTexture(w,h,24);rt.Create();camera.targetTexture=rt;var old=RenderTexture.active;var mode=canvas.renderMode;
  canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();var home=Object.FindObjectOfType<Match3DHomeView>();if(home)typeof(Match3DHomeView).GetMethod("Layout",Flags).Invoke(home,null);foreach(var fit in Object.FindObjectsOfType<Match3DUIFitContent>())fit.Fit();Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
  var texture=new Texture2D(w,h,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,w,h),0,0);texture.Apply();File.WriteAllBytes(Out+name+".png",texture.EncodeToPNG());canvas.renderMode=mode;canvas.worldCamera=null;RenderTexture.active=old;camera.targetTexture=null;Object.DestroyImmediate(texture);Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);
 }
}
