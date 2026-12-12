using System;
using System.Collections;
using UnityEngine;

[Serializable]
public sealed class PotRegion {
    public string source,province,city;
    public string Display {
        get {
            if(source=="hidden")return "不显示";
            if(string.IsNullOrEmpty(province))return "未提供";
            var name=string.IsNullOrEmpty(city)||city==province?province:province+" · "+city;
            return source=="ip"?name+"（IP）":name;
        }
    }
}

[Serializable]
public sealed class PotProvince {
    public string province;
    public string[] cities;
}

public sealed partial class Match3DInvitations {
    [Serializable] class PotRegionBody {public string mode,province,city;}
    PotProvince[] regionOptions;

    public void LoadPotRegions(Action<PotProvince[]> done){
        if(regionOptions!=null){done(regionOptions);return;}
        if(!Ready||Busy||logging){done(null);return;}
        StartCoroutine(RegionRequest(null,ok=>done(ok?regionOptions:null)));
    }

    public void SavePotRegion(string mode,string province,string city,Action<bool> done){
        if(!Ready||Busy||logging){done(false);return;}
        StartCoroutine(RegionRequest(new PotRegionBody{mode=mode,province=province,city=city},done));
    }

    IEnumerator RegionRequest(PotRegionBody body,Action<bool> done){
        Busy=true;
        Changed?.Invoke();
        string owner=State.inviteCode;
        Reply reply=null;
        bool saving=body!=null;
        yield return Request(saving?"pot-region":"pot-regions",saving?JsonUtility.ToJson(body):"{}",r=>reply=r);
        bool ok=Ready&&State.inviteCode==owner&&reply!=null&&reply.inviteCode==owner;
        if(saving){
            ok=ok&&reply.potRegion?.source==body.mode;
            if(ok)Apply(reply);
        }else{
            ok=ok&&reply.potRegions!=null&&reply.potRegions.Length>0;
            if(ok)regionOptions=reply.potRegions;
        }
        Busy=false;
        Changed?.Invoke();
        done(ok);
    }
}
