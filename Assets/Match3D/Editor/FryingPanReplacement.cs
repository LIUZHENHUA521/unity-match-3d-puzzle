using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class FryingPanReplacement {
    const string Model = "Assets/Match3D/Kitchen/Art/PotCastIron/PotCastIron.asset";
    const string Scene = "Assets/Match3D/Resources/Match3D/Scenes/Match3DBoard.prefab";
    static FryingPanReplacement(){EditorApplication.update+=Poll;}
    static void Poll(){
        const string request="Temp/frying-pan-command";
        if(EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(request))return;
        var command=File.ReadAllText(request).Trim();File.Delete(request);
        try{if(command=="inspect")Inspect();else if(command=="build")Build();File.WriteAllText("Temp/frying-pan-result","OK "+command);}
        catch(Exception e){File.WriteAllText("Temp/frying-pan-result",e.ToString());Debug.LogException(e);}
    }
    [MenuItem("Goose/Art/Replace Match3D frying pan")]
    public static void Build(){
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop play mode before replacing the prefab.");
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Model);
        var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Match3D/Kitchen/Art/PotCastIron/PotCastIron.mat");
        if(!mesh||!mesh.isReadable||!material)throw new InvalidOperationException("Missing cast iron pan mesh or material.");
        var root=PrefabUtility.LoadPrefabContents(Scene);
        try{
            var old=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="skillet");
            if(old)old.gameObject.SetActive(false);
            var previous=root.transform.Find("Grab3D Frying Pan");if(previous)UnityEngine.Object.DestroyImmediate(previous.gameObject);
            var wrapper=new GameObject("Grab3D Frying Pan");wrapper.transform.SetParent(root.transform,false);
            wrapper.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=wrapper.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            // The bowl is centered at the mesh origin. Use its width across Z to exclude the handle.
            wrapper.transform.localScale=Vector3.one*(8.1f/mesh.bounds.size.z);
            wrapper.transform.localRotation=Quaternion.Euler(0,125,0);
            wrapper.transform.localPosition=new Vector3(.05f,.36f,-.04f);
            PrefabUtility.SaveAsPrefabAsset(root,Scene);
            AssetDatabase.SaveAssets();
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void Inspect(){
        var root=AssetDatabase.LoadAssetAtPath<GameObject>(Scene);
        var pan=root.transform.Find("Grab3D Frying Pan");
        var mesh=pan.GetComponent<MeshFilter>().sharedMesh;
        File.WriteAllText("Temp/frying-pan-inspect.txt",mesh.name+" triangles="+mesh.triangles.Length/3+
            " center="+pan.position+" diameter="+mesh.bounds.size.z*pan.lossyScale.z);
    }
}
