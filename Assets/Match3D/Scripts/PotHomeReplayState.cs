using System;
using UnityEngine;

// Graduation is scoped to the account and day. Replay IDs come from the server.
public static class PotHomeReplayState {
    public static bool IsTier(string tier)=>tier=="bachelor"||tier=="elite"||tier=="elementary";
    static string Key(string owner,string tier)=>"pot.home-replay.win."+owner+"."+tier;
    public static bool Won(string owner,string date,string tier)=>!string.IsNullOrEmpty(owner)&&!string.IsNullOrEmpty(date)&&PlayerPrefs.GetString(Key(owner,tier),"")==date;
    internal static bool WonToday(string tier)=>Won(PotMasterReplayAccess.Account(),Match3DFlow.Today,tier);
    public static void MarkWin(string owner,Match3DGameRecords.Record record){
        if(string.IsNullOrEmpty(owner)||record==null||record.status!="win"||record.stage!=2||record.levelSeed==0||!IsTier(record.challengeTier)||string.IsNullOrEmpty(record.levelDate))return;
        MarkGraduated(owner,record.levelDate,record.challengeTier);
    }
    internal static void MarkGraduated(string owner,string date,string tier){
        if(string.IsNullOrEmpty(owner)||string.IsNullOrEmpty(date)||!IsTier(tier)||Won(owner,date,tier))return;
        PlayerPrefs.SetString(Key(owner,tier),date);PlayerPrefs.Save();
    }
    internal static bool IsWin(PotReplayService.Summary row,string date,string tier)=>row!=null&&row.status=="win"&&row.stage==2&&row.date==date&&row.tier==tier;
    public static bool Matches(PotReplayService.Summary row,string date,string tier)=>IsWin(row,date,tier)&&!string.IsNullOrEmpty(row.id)&&(row.resourceVersion==PotReplayData.Resources||row.resourceVersion=="pot-replay-resources-1");
}
