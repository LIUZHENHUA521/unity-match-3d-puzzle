using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Authorized nickname/avatar also label public replays. Account identity stays server-owned.
public sealed class Match3DUserProfileView : MonoBehaviour {
 [Serializable] public class WechatData {public string state,message,nickName,avatarUrl,country,province,city;public int gender;}
 public Text nickname,userId,gender,location,registered,status;
 public RawImage avatar;public Texture defaultAvatar;public Button sync,copy,editNickname,editGender,editLocation;
 PotRegionPicker picker;
 GameObject ProfileContent=>GetComponent<Match3DUIFitContent>().content.gameObject;
 PotRegion Region=>service&&service.Ready&&!string.IsNullOrEmpty(service.State.potRegion?.source)?service.State.potRegion:null;
 Match3DInvitations service;string account,avatarUrl;bool bridgeOpen;float deadline;Rect lastRect;Vector2 lastScreen;Texture2D ownedAvatar;UnityWebRequest avatarRequest;int avatarVersion;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
 [DllImport("__Internal")] static extern void GooseProfileOpen(string target);
 [DllImport("__Internal")] static extern void GooseProfileBounds(float x,float y,float w,float h,float screenW,float screenH);
 [DllImport("__Internal")] static extern void GooseProfileClose();
 [DllImport("__Internal")] static extern void GooseProfileCopy(string value);
#endif
 public void Connect(Match3DInvitations value){
  gameObject.name="UserProfile-"+Guid.NewGuid().ToString("N");service=value;service.Changed+=RefreshAccount;sync.onClick.AddListener(Sync);copy.onClick.AddListener(CopyId);foreach(var edit in new[]{editNickname,editGender})if(edit)edit.onClick.AddListener(ProfileEditHint);Match3DUIView.AddClickListener(editLocation,EditRegion);ResetProfile();RefreshAccount();
 }
 void ResetProfile(){nickname.text="微信玩家";gender.text="未提供";location.text=Region?.Display??"未提供";avatar.texture=defaultAvatar;avatarUrl=null;StopAvatar();}
 void RefreshAccount(){
  bool ready=service&&service.Ready;
  string next=service?service.PlayerId:null;
  copy.interactable=!string.IsNullOrEmpty(next);sync.interactable=!service||!service.Busy;
  if(next!=account){if(picker){picker.gameObject.SetActive(false);Destroy(picker.gameObject);picker=null;ProfileContent.SetActive(true);}CloseBridge();ResetProfile();account=next;}
  editLocation.interactable=Region!=null&&!service.Busy;
  if(Region!=null)location.text=Region.Display;
  userId.text=ShortId(account);
  registered.text=ready&&service.State.createdAt>0?DateTimeOffset.FromUnixTimeMilliseconds(service.State.createdAt).ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm:ss"):"未提供";
  if(!ready){status.text=service!=null?service.Status:"账号服务尚未连接";return;}
  if(!bridgeOpen&&!picker)OpenBridge();
 }
 void EditRegion(){
  if(picker||!service||!service.Ready||service.Busy)return;
  // The transparent WeChat avatar button is above the Unity canvas, even over a dialog.
  CloseBridge();
  ProfileContent.SetActive(false);
  picker=PotRegionPicker.Open(transform,service,()=>{
   ProfileContent.SetActive(true);
   picker=null;
   RefreshAccount();
  });
 }
 public static string ShortId(string id)=>string.IsNullOrEmpty(id)?"未登录":id.Length>18?id.Substring(0,16)+"…":id;
 void OpenBridge(){
  bridgeOpen=true;lastRect=Rect.zero;lastScreen=Vector2.zero;deadline=Time.realtimeSinceStartup+15;status.text="正在读取微信资料…";
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
  GooseProfileOpen(gameObject.name);
#else
  deadline=0;status.text="微信授权需在小游戏中进行";
#endif
 }
 void ProfileEditHint(){Match3DFlow.Instance.HomeClick();status.gameObject.SetActive(true);status.text="请在微信中修改资料，再点击相机同步";}
 void Sync(){status.gameObject.SetActive(true);Match3DFlow.Instance.HomeClick();if(!service||!service.Ready){service?.Refresh();return;}
#if !UNITY_WEBGL || UNITY_EDITOR || DAILY_WEB_PREVIEW
  status.text="微信授权需在小游戏中进行";
#else
  // Normally the native transparent user-info button handles the physical tap.
  if(!bridgeOpen)OpenBridge();
#endif
 }
 void CopyId(){status.gameObject.SetActive(true);if(!service||string.IsNullOrEmpty(account)||service.PlayerId!=account)return;Match3DFlow.Instance.HomeClick();
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
  GooseProfileCopy(account);
#else
  GUIUtility.systemCopyBuffer=account;status.text="用户 ID 已复制";
#endif
 }
 void LateUpdate(){
  if(deadline>0&&Time.realtimeSinceStartup>deadline){deadline=0;status.text="读取超时，可点击头像旁的相机重试";}
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
  if(!bridgeOpen||!sync||!sync.interactable)return;
  var corners=new Vector3[4];((RectTransform)sync.transform).GetWorldCorners(corners);var canvas=GetComponentInParent<Canvas>();var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
  Vector2 a=RectTransformUtility.WorldToScreenPoint(camera,corners[0]),b=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
  var rect=new Rect(a.x,Screen.height-b.y,b.x-a.x,b.y-a.y);var size=new Vector2(Screen.width,Screen.height);
  if(rect!=lastRect||size!=lastScreen){lastRect=rect;lastScreen=size;GooseProfileBounds(rect.x,rect.y,rect.width,rect.height,size.x,size.y);}
#endif
 }
 [UnityEngine.Scripting.Preserve] public void OnWechatProfile(string json){
  if(!isActiveAndEnabled||!bridgeOpen||!service||!service.Ready||service.State.inviteCode!=account)return;
  WechatData data;try{data=JsonUtility.FromJson<WechatData>(json);}catch{return;}if(data==null)return;deadline=0;
  if(data.state=="ready"){
   nickname.text=string.IsNullOrWhiteSpace(data.nickName)?"微信玩家":Limit(data.nickName,64);gender.text=data.gender==1?"男":data.gender==2?"女":"未提供";
   if(Region==null){var parts=new List<string>();foreach(var part in new[]{data.country,data.province,data.city})if(!string.IsNullOrWhiteSpace(part)&&!parts.Contains(part))parts.Add(Limit(part,48));location.text=parts.Count==0?"未提供":string.Join(" / ",parts);}
   status.text="已同步微信资料";LoadAvatar(data.avatarUrl);
   if(PotReplayService.Instance)PotReplayService.Instance.SyncPublicProfile(account,nickname.text,data.avatarUrl);
  }else {if(data.state!="authorize")status.gameObject.SetActive(true);if(data.state=="denied"||data.state=="authorize")ResetProfile();status.text=string.IsNullOrEmpty(data.message)?"微信暂未提供资料":Limit(data.message,120);}
 }
 static string Limit(string s,int count)=>s.Length>count?s.Substring(0,count):s;
 public static bool AllowedAvatar(string url){if(!Uri.TryCreate(url,UriKind.Absolute,out var uri))return false;return uri.Scheme=="https"&&string.IsNullOrEmpty(uri.UserInfo)&&uri.IsDefaultPort&&(uri.Host=="qlogo.cn"||uri.Host.EndsWith(".qlogo.cn",StringComparison.OrdinalIgnoreCase));}
 void LoadAvatar(string url){
  // A failed attempt is not a cached avatar. The next camera tap must retry it.
  if(url==avatarUrl&&(ownedAvatar||avatarRequest!=null))return;
  StopAvatar();avatar.texture=defaultAvatar;
  if(string.IsNullOrEmpty(url)){AvatarFailed("微信未返回头像，可点击相机重试");return;}
  if(!AllowedAvatar(url)){AvatarFailed("头像地址暂不支持，可点击相机重试");return;}
  avatarUrl=url;StartCoroutine(DownloadAvatar(url,avatarVersion));
 }
 void AvatarFailed(string message){avatarUrl=null;status.gameObject.SetActive(true);status.text="昵称已同步，"+message;}
 IEnumerator DownloadAvatar(string url,int version){
  using(var request=UnityWebRequestTexture.GetTexture(url,true)){avatarRequest=request;request.timeout=10;request.redirectLimit=0;yield return request.SendWebRequest();
   if(version!=avatarVersion)yield break;avatarRequest=null;
   if(request.result!=UnityWebRequest.Result.Success){
    // Keep the avatar's private URL out of logs; retain the host and failure details for device diagnosis.
    var error=(request.error??"").Replace(url,"[avatar]");
    Debug.LogWarning("[WechatAvatar] host="+new Uri(url).Host+" result="+request.result+" http="+request.responseCode+" error="+Limit(error,240));
    AvatarFailed("头像加载失败，可点击相机重试");yield break;
   }
   Texture2D texture=null;
   try{texture=DownloadHandlerTexture.GetContent(request);}catch(Exception){Debug.LogWarning("[WechatAvatar] image decoding failed");}
   // WeChat also supports a 640x640 original avatar (URL size suffix 0).
   if(texture&&texture.width<=640&&texture.height<=640){ownedAvatar=texture;avatar.texture=texture;}
   else{if(texture)Destroy(texture);AvatarFailed("头像图片暂不可用，可点击相机重试");}
  }
 }
 void StopAvatar(){avatarVersion++;if(avatarRequest!=null){avatarRequest.Abort();avatarRequest.Dispose();avatarRequest=null;}StopAllCoroutines();avatarUrl=null;if(ownedAvatar){Destroy(ownedAvatar);ownedAvatar=null;}}
 void CloseBridge(){if(!bridgeOpen)return;bridgeOpen=false;deadline=0;
#if UNITY_WEBGL && !UNITY_EDITOR && !DAILY_WEB_PREVIEW
  GooseProfileClose();
#endif
 }
 void OnDisable(){CloseBridge();StopAvatar();}
 void OnDestroy(){if(service)service.Changed-=RefreshAccount;}
}
