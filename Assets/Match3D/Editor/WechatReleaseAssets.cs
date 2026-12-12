using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

// Release-only transformations: never change artwork in the working project.
public static class WechatReleaseAssets {
    public const string StartupCoverPath="Assets/Match3D/Art/Startup/WechatCover.jpg";
    public const string StartupShortCoverPath="Assets/Match3D/Art/Startup/WechatCoverShort.jpg";
    public static void Prepare(string scenePath) {
        if (!File.Exists(".goose-build-stage"))
            throw new InvalidOperationException("Release asset optimization requires the disposable build stage.");
        const string root = "Assets/Match3D/Resources/Match3D/";
        // Keep the editable source art intact; the WeChat main package only needs JPEG.
        EncodeCover(Match3DStartupBuilder.CoverPath,StartupCoverPath);
        EncodeCover(Match3DStartupBuilder.ShortCoverPath,StartupShortCoverPath);
        // Keep dynamically loaded sprites at their Resources paths when moving the
        // rest of each skin into the release atlases.
        var runtimeSprites = new[] {
            "ProfileSkinPS/image_BlueWhite_cube.png",
            // PotRegionPicker loads the card background and close button by path.
            "ProfileSkinPS/image_User_bg.png",
            "MailSkinPS/img_exit_x.png",
            "PotGlorySkin/pot-close.png",
            "SignInSkinPS/image_btn_red02.png",
        };
        const string releaseUI = "Assets/Match3D/PotReleaseUI";
        if (!AssetDatabase.IsValidFolder(releaseUI)) AssetDatabase.CreateFolder("Assets/Match3D", "PotReleaseUI");
        foreach (var skin in new[]{"MailSkinPS", "ProfileSkinPS", "PotGlorySkin", "SignInSkinPS", "InviteSkinPS"}) {
            string destination = releaseUI + "/" + skin;
            if (AssetDatabase.IsValidFolder(root + skin)) {
                string error = AssetDatabase.MoveAsset(root + skin, destination);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            }
            var retainedSprites = runtimeSprites.Where(path => Path.GetDirectoryName(path) == skin).ToArray();
            if (retainedSprites.Length > 0) AssetDatabase.CreateFolder(root.TrimEnd('/'), skin);
            foreach (var path in retainedSprites) {
                string error = AssetDatabase.MoveAsset(releaseUI + "/" + path, root + path);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            }
            Atlas("PotWechat" + skin, AssetDatabase.FindAssets("t:Texture2D", new[]{destination})
                .Select(AssetDatabase.GUIDToAssetPath).ToArray());
        }
        // Crunch retains sprite alpha and reduces the on-disk WebGL data package.
        foreach (var folder in new[]{"PotBenefits", "ReviveSkinPS", "PotCertificate"}) {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[]{root + folder})) {
                CrunchWebGlTexture(AssetDatabase.GUIDToAssetPath(guid));
            }
        }
        CrunchWebGlTexture(root + "PotMasterReplaySkin/pot-gallery-panel.png", 2048);
        CrunchWebGlTexture(root + "PotClubRewardsSkin/pot-panel.png");
        CrunchWebGlTexture(root + "PotClubRewardsSkin/pot-task-row.png");
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D",
                     new[]{"Assets/Match3D/IncomingModels/PotFoodPacks/Textures", "Assets/Match3D/Rendering/PotItemFinishes"})) {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith("_Normal.png", StringComparison.Ordinal) ||
                path.EndsWith("_MetallicSmoothness.png", StringComparison.Ordinal) ||
                Path.GetFileName(path).StartsWith("Pot_Toy", StringComparison.Ordinal))
                CrunchWebGlTexture(path, 256);
            else if (Path.GetFileName(path).Contains("_atlas"))
                CrunchWebGlTexture(path, 1024, TextureImporterFormat.DXT1Crunched);
        }
        // Exchange slices this 1024px sheet at authored pixel coordinates.
        CrunchWebGlTexture(root + "PotExchangeArt.png");
        // Home already synchronously replaces this sprite from the original JPEG
        // before its first frame. Keep only a tiny named placeholder in its atlas.
        if(!File.Exists(root+"HomeBackgroundOriginal.bytes"))throw new InvalidOperationException("Missing full-resolution home background");
        var homeImporter=(TextureImporter)AssetImporter.GetAtPath(root+"HomeSkinPS/img_Homepage_bg2.jpg");
        var homeSettings=homeImporter.GetPlatformTextureSettings("WebGL");
        homeSettings.overridden=true;homeSettings.maxTextureSize=32;homeSettings.format=TextureImporterFormat.DXT1;
        homeImporter.SetPlatformTextureSettings(homeSettings);homeImporter.SaveAndReimport();
        Atlas("WechatBackgrounds", new[]{root+"HomeSkinPS/img_Homepage_bg2.jpg"},TextureImporterFormat.DXT1,64);
        // Keep the named Resources sprites available without packing a second copy.
        var backgrounds = new[]{"playful-toys", "tasty-kitchen", "foodie-party", "pot-vegetable", "pot-meat", "pot-grocery", "pot-fruit", "pot-sweets"}
            .Select(id => root+"ThemeBackgrounds/"+id+".jpg").ToArray();
        foreach (var path in backgrounds)
            CrunchWebGlTexture(path, 1024, TextureImporterFormat.DXT1Crunched);

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        // The production flow supplies its own theme catalogs for both stages.
        // Keep the template demos in the source project, but do not bundle their
        // Resources-only levels or the unused eight-food demo configuration.
        var roots = scene.GetRootGameObjects();
        if (!roots.Any(x=>x.GetComponentInChildren<Match3DFlow>(true)))
            throw new InvalidOperationException("Legacy resource exclusion requires the Pot game flow");
        foreach (var legacy in roots.SelectMany(x=>x.GetComponentsInChildren<FoodPileShake>(true))) {
            if (legacy.button) legacy.button.gameObject.SetActive(false);
            if (legacy.remainingText) legacy.remainingText.gameObject.SetActive(false);
            UnityEngine.Object.DestroyImmediate(legacy);
        }
        foreach (var generator in roots.SelectMany(x=>x.GetComponentsInChildren<LevelGenerator>(true))) {
            generator.foodPile = null;
            EditorUtility.SetDirty(generator);
        }
        foreach (var folder in new[]{"CollectableObjects", "Levels"}) {
            string source = "Assets/Resources/" + folder;
            if (!AssetDatabase.IsValidFolder(source)) continue;
            string error = AssetDatabase.MoveAsset(source, releaseUI + "/Legacy" + folder);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        var renderers = scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Renderer>(true)).ToArray();
        if (!renderers.Any(x=>x.lightmapIndex>=0 && x.lightmapIndex<65534)) {
            Lightmapping.lightingDataAsset = null;
            LightmapSettings.lightmaps = new LightmapData[0];
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("WECHAT_SIZE: removed unused baked lighting from release scene");
        } else Debug.Log("WECHAT_SIZE: keeping baked lighting referenced by scene renderers");
        // Include-in-build atlases may contain sprites used by legacy UI. Keep
        // UIAtlas unless dependency analysis proves those sprites unreachable.
        AssetDatabase.SaveAssets();
        SpriteAtlasUtility.PackAllAtlases(BuildTarget.WebGL);
        foreach (var path in runtimeSprites) {
            if (!AssetDatabase.LoadAssetAtPath<Sprite>(root + path))
                throw new InvalidOperationException("Missing runtime sprite after WeChat asset optimization: " + root + path);
        }
    }

    static void CrunchWebGlTexture(string path, int maxSize=1024,
                                   TextureImporterFormat format=TextureImporterFormat.DXT5Crunched) {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var settings = importer.GetPlatformTextureSettings("WebGL");
        settings.overridden = true;
        settings.maxTextureSize = Math.Min(settings.maxTextureSize, maxSize);
        settings.format = format;
        settings.crunchedCompression = true;
        settings.compressionQuality = 75;
        importer.SetPlatformTextureSettings(settings);
        importer.SaveAndReimport();
    }

    static void EncodeCover(string source,string target){
        var cover=new Texture2D(2,2,TextureFormat.RGB24,false);
        try{
            if(!ImageConversion.LoadImage(cover,File.ReadAllBytes(source)))
                throw new InvalidOperationException("Cannot decode startup cover");
            File.WriteAllBytes(target,cover.EncodeToJPG(85));
        }finally{UnityEngine.Object.DestroyImmediate(cover);}
        AssetDatabase.ImportAsset(target);
    }

    static void Atlas(string name, string[] paths, TextureImporterFormat format=TextureImporterFormat.DXT5,int maxSize=2048) {
        var sprites = paths.Select(p=>AssetDatabase.LoadAssetAtPath<Sprite>(p)).ToArray();
        if (sprites.Length==0 || sprites.Any(x=>x==null))
            throw new InvalidOperationException("Missing release atlas sprites: "+name);
        string path="Assets/Match3D/"+name+".spriteatlas";
        var atlas=AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
        if (!atlas) { atlas=new SpriteAtlas(); AssetDatabase.CreateAsset(atlas,path); }
        atlas.Remove(atlas.GetPackables());
        atlas.SetPackingSettings(new SpriteAtlasPackingSettings{enableRotation=false,enableTightPacking=false,padding=4});
        atlas.SetTextureSettings(new SpriteAtlasTextureSettings{readable=false,generateMipMaps=false,sRGB=true,filterMode=FilterMode.Bilinear});
        var platform=atlas.GetPlatformSettings("WebGL");
        platform.overridden=true; platform.maxTextureSize=maxSize;
        platform.format=format; platform.textureCompression=TextureImporterCompression.CompressedHQ;
        platform.compressionQuality=100; atlas.SetPlatformSettings(platform);
        atlas.Add(sprites); atlas.SetIncludeInBuild(true); EditorUtility.SetDirty(atlas);
        Debug.Log("WECHAT_SIZE: packed "+sprites.Length+" sprites into "+name);
    }
}
