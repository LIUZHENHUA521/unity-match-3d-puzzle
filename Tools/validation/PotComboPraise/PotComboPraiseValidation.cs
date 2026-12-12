using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
[InitializeOnLoad]
public static class PotComboPraiseValidation {
 const string Key="pot-praise-validation", Output="work/pot-praise-results";
 static readonly BindingFlags Flags=BindingFlags.Static|BindingFlags.NonPublic;
 static PotComboPraiseValidation(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))EditorApplication.delayCall+=()=>new GameObject("Pot validation").AddComponent<BoardValidationDriver>().StartCoroutine(Guard());};}
 public static void Run(){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/checks.txt","");SessionState.SetBool(Key,true);EditorSceneManager.OpenScene(Match3DBuilder.Scene);EditorApplication.isPlaying=true;}
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);File.AppendAllText(Output+"/checks.txt","PASS "+name+"\n");}
 static IEnumerator Guard(){
  var deadline=Time.realtimeSinceStartup+60;while((!Match3DFlow.Instance||!Match3DFlow.Instance.StartupComplete)&&Time.realtimeSinceStartup<deadline)yield return null;
  var baseline=new RenderTexture(720,1565,24);baseline.Create();Camera.main.targetTexture=baseline;Camera.main.aspect=720f/1565;
  string error=null;var steps=Core();while(true){bool more=false;try{more=steps.MoveNext();}catch(Exception e){error=e.ToString();}if(!more||error!=null)break;yield return steps.Current;}
  Time.timeScale=1;File.AppendAllText(Output+"/checks.txt",error==null?"COMPLETE\n":"FAIL "+error+"\n");SessionState.SetBool(Key,false);EditorApplication.Exit(error==null?0:1);
 }
 static void Start(){typeof(ComboProbeValidation).GetMethod("Start",Flags).Invoke(null,new object[]{2});}
 static IEnumerator Core(){
  Start();
  yield return new WaitForSeconds(3);
  var owner=ComboProbeController.Instance;
  var dummy=new GameObject("Accepted match fixture");
  for(int combo=1;combo<=5;combo++){
   owner.PickAccepted(dummy,ProbePickSource.Manual,true);
   Check(owner.State.Combo==combo,"match increments combo to "+combo);
   Check(!HasPraise(owner.View),"no text renderer at combo "+combo);
  }

  var snapshot=PotReplayPresentation.Capture();
  snapshot.praiseVisible=true;
  snapshot.praise="appear4";
  snapshot.praiseTime=.25f;
  owner.View.ApplyReplay(snapshot,new Dictionary<int,GameObject>(),0);
  Check(!HasPraise(owner.View),"legacy replay does not display praise");
  Object.Destroy(dummy);
 }
 static bool HasPraise(ComboProbeView view){
  foreach(var child in view.GetComponentsInChildren<Transform>(true))
   if(child.name=="Pot combo praise")return true;
  return false;
 }
}
