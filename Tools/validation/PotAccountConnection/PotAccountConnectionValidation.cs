using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
public static class PotAccountConnectionValidation {
    static string Failure(UnityWebRequest.Result result,long code,string error)=>(string)typeof(Match3DInvitations).GetMethod("PotRequestFailure",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{result,code,error});
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void CommunityGift(){
        var root=new GameObject("Pot community scan");
        try{
            var account=root.AddComponent<Match3DInvitations>();
            var type=typeof(Match3DInvitations);
            const BindingFlags hidden=BindingFlags.NonPublic|BindingFlags.Instance;
            var busy=type.GetField("<Busy>k__BackingField",hidden);
            var pending=type.GetField("communityRefreshPending",hidden);
            var tick=type.GetMethod("Update",hidden);
            busy.SetValue(account,true);
            account.OnInvitationBridge("{\"refresh\":true}");
            Check(!(bool)pending.GetValue(account),"ordinary resume should not queue a login");
            account.OnInvitationBridge("{\"refresh\":true,\"communityCode\":\"fixture-code-fixture-code-10\"}");
            tick.Invoke(account,null);
            Check((bool)pending.GetValue(account),"scan must wait for inventory sync");
            busy.SetValue(account,false);
            tick.Invoke(account,null);
            Check(!(bool)pending.GetValue(account),"pending scan triggers one refresh");
            var status=type.GetMethod("CommunityGiftStatus",BindingFlags.NonPublic|BindingFlags.Static);
            string Message(Match3DRewards.Reply r)=>(string)status.Invoke(null,new object[]{r});
            Check(Message(null).Contains("未确认"),"unknown wallet");
            var state=new Match3DRewards.Reply{ok=true};
            Check(Message(state).Contains("暂未开放"),"disabled campaign");
            state.communityQr="https://example.test/qr.jpg";
            Check(Message(state).Contains("无效"),"rejected code");
            state.communityClaimed=true;
            Check(Message(state).Contains("10 片"),"confirmed gift");
        }finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    public static void Run(){try{
        CommunityGift();
        LoginReadinessValidation.Run();
        Check(Failure(UnityWebRequest.Result.ProtocolError,503,null).Contains("服务暂时繁忙"),"503 is a server failure");
        Check(Failure(UnityWebRequest.Result.ConnectionError,0,"Request timeout").Contains("超时"),"timeout has actionable message");
        Check(Failure(UnityWebRequest.Result.ConnectionError,0,"Cannot resolve host").Contains("连接账号服务失败"),"connection errors do not assert device is offline");
        Check(Failure(UnityWebRequest.Result.Success,200,null).Contains("返回异常"),"malformed 200 is not labeled offline");
        File.WriteAllText("../result.txt","PASS community scans, account failures and login readiness; full game compiled.\n");EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText("../result.txt","FAIL "+e);Debug.LogException(e);EditorApplication.Exit(1);}}
}
