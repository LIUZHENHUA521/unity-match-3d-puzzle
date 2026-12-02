using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public static class BoardToolsValidation {
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    public static void Run(){
        var objects=new List<GameObject>();string report="";
        Func<string,GameObject> make=name=>{var obj=new GameObject(name);objects.Add(obj);return obj;};
        try{
            Check((int)BoardTools.StoreXEase==3&&(int)BoardTools.StoreYEase==26&&(int)BoardTools.StoreZEase==27&&(int)BoardTools.StoreScaleEase==26,"store ease numeric values match WX enum metadata, including InBack not OutElastic");
            var a=make("A");var a2=make("A");var b=make("B");var c=make("C");
            var stack=new List<GameObject>{a,a2,b,c};
            Check(BoardTools.ReturnCandidates(stack).SequenceEqual(new[]{a,a2,b}),"move takes the first three tray items");
            Check(BoardTools.ReturnCandidates(new[]{a}).SequenceEqual(new[]{a}),"return fewer than three");
            var b1=make("B");var b2=make("B");var aa=make("AA");var a3=make("A");
            var board=new List<GameObject>{a,a2,b,c,b1,b2,aa,a3};int draws=0;
            var picked=BoardTools.AutoFindCandidates(stack,board,(low,high)=>{draws++;Check(low==0&&high==3,"draw distinct tray types once");return 1;});
            Check(draws==1&&picked.SequenceEqual(new[]{b2,b1}),"auto-find uses selected distinct type and reverse board order, not most numerous group");
            Check(BoardTools.AutoFindCandidates(new GameObject[0],board).Count==0,"empty tray cannot auto-find");
            Check(!BoardTools.CanAutoFind(new GameObject[0]),"empty tray button disabled");
            var six=new List<GameObject>{a,a2,b,c,make("D"),make("E")};
            picked=BoardTools.AutoFindCandidates(six,board,(x,y)=>{throw new Exception("six-slot pair path must not draw RNG");});
            Check(picked.SequenceEqual(new[]{a3}),"six-slot pair fills one matching item");
            six[1]=make("F");Check(!BoardTools.CanAutoFind(six),"six different types have no safe completion");
            Check(BoardTools.AutoFindCandidates(new[]{a},new[]{aa}).Count==0,"matching uses exact type and refuses malformed incomplete triples");
            var sequence=new List<int>{0,1,2,3};int steps=0;
            BoardTools.ReorderForShuffle(sequence,(x,y)=>{steps++;Check(x==0&&y==4,"shuffle draw bounds remain fixed");return 0;});
            Check(steps==4&&sequence.SequenceEqual(new[]{0,1,2,3}),"source reorder is N remove-append operations, not Fisher-Yates");
            a.AddComponent<MeshRenderer>().enabled=false;
            b.AddComponent<MeshRenderer>();
            c.AddComponent<MeshRenderer>();
            b.transform.position=Vector3.down*20;
            var shuffleBoard=new[]{a,b,c};
            Check(BoardTools.ShuffleCandidates(shuffleBoard,new[]{c}).SequenceEqual(new[]{b}),"shuffle includes low visible item and skips hidden and tray items");
            b.SetActive(false);
            Check(BoardTools.ShuffleCandidates(shuffleBoard,new[]{c}).Count==0,"inactive items cannot enable shuffle");
            Check(Vector3.Distance(BoardTools.ShuffleAxis("CountrysideStove"),new Vector3(0,.99254615f,-.12186936f))<.00001f,"breakfast shuffle axis source transform");
            Check(Vector3.Distance(BoardTools.ShuffleAxis("GroceryStore"),new Vector3(0,.99357186f,-.11320321f))<.00001f,"shop shuffle axis source transform");
            report="PASS source tools: whole-tray return selection; distinct tray-type random completion; six-slot pair/no-RNG path; empty and malformed gates; reverse board search; exact type matching; N remove-append shuffle draws; visible-only shuffle and source per-theme axis. Store/animation runtime lifecycle verified separately.\n";
        }catch(Exception e){report="FAIL "+e+"\n";}
        finally{foreach(var obj in objects)if(obj)UnityEngine.Object.DestroyImmediate(obj);File.WriteAllText("Temp/goose-source-tools-validation.txt",report);Debug.Log(report);}
    }
}
