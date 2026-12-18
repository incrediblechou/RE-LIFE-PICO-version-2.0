using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using TheClick;
using ByteDance.PICO.SpatialAdapter;
using ByteDance.PICO.SpatialAdapter.Component;

public static class AuctionBuilder {
    const string Src="Assets/Relife/Source/";
    const string Art="Assets/Relife/Print/";
    const string Gen="Assets/Relife/Generated/";
    const string Scene="Assets/Scenes/SampleScene.unity";
    static Transform root;
    static string output=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../RE-LIFE-交付"));
    static string test=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../tmp/UnitySetup"));
    static Material Paint(string name,Texture2D image,Color color,bool lit=false){
        string path=Gen+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader=Shader.Find(lit?"Universal Render Pipeline/Lit":"Universal Render Pipeline/Unlit");
        if(!shader)throw new Exception("Missing URP");
        if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
        m.shader=shader;m.SetColor("_BaseColor",color);m.SetTexture("_BaseMap",image);
        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.23f);
        if(m.HasProperty("_Cull"))m.SetFloat("_Cull",0);
        EditorUtility.SetDirty(m);
        return m;
    }
    static Texture2D Image(string path,int max=2048){
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if(importer==null)throw new Exception("No texture "+path);
        if(importer.wrapMode!=TextureWrapMode.Clamp || importer.maxTextureSize!=max || importer.npotScale!=TextureImporterNPOTScale.None || importer.isReadable==false){
            importer.npotScale=TextureImporterNPOTScale.None;importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=max;importer.isReadable=true;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.mipmapEnabled=true;importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static GameObject Primitive(string key,PrimitiveType type,Vector3 pos,Vector3 size){
        GameObject obj=GameObject.CreatePrimitive(type);obj.name=key;
        UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        obj.transform.SetParent(root,false);obj.transform.localPosition=pos;obj.transform.localScale=size;
        return obj;
    }
    static void Target(GameObject go,Vector3 size){
        var box=go.AddComponent<BoxCollider>();box.size=size;
        go.AddComponent<SpatialAdapterHoverEffect>();
    }
    static void Card(string key,float x,float y,float z,float w,float h,bool input=false,float yaw=0){
        var g=Primitive(key,PrimitiveType.Quad,new Vector3(x,y,z),new Vector3(w,h,1));
        g.transform.localRotation=Quaternion.Euler(0,yaw,0);
        g.GetComponent<MeshRenderer>().sharedMaterial=Paint(key,Image(Art+key+".png"),Color.white);
        if(input)Target(g,new Vector3(1,1,.009f));
    }
    static void Model(int i){
        string key="item"+i;
        using var br=new BinaryReader(File.OpenRead(Src+"lot"+i+".bin"));
        int n=br.ReadInt32(),count=br.ReadInt32();
        Vector3[] p=new Vector3[n],normal=new Vector3[n];Vector2[] uv=new Vector2[n];int[] tri=new int[count];
        for(int j=0;j<n;j++){
            p[j]=new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
            normal[j]=new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle());
            uv[j]=new Vector2(br.ReadSingle(),br.ReadSingle());
        }
        for(int j=0;j<count;j++)tri[j]=br.ReadInt32();
        var box=new Bounds(p[0],Vector3.zero);
        foreach(var v in p)box.Encapsulate(v);
        float scale=.213f/Mathf.Max(box.size.x,box.size.y,box.size.z);
        for(int j=0;j<n;j++)p[j]=(p[j]-box.center)*scale;
        string path=Gen+key+".asset";
        Mesh mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
        mesh.Clear();mesh.name=key;mesh.indexFormat=n>=65535?IndexFormat.UInt32:IndexFormat.UInt16;
        mesh.vertices=p;mesh.normals=normal;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateBounds();mesh.RecalculateTangents();
        EditorUtility.SetDirty(mesh);
        var obj=new GameObject(key);obj.transform.SetParent(root,false);
        obj.transform.localPosition=new Vector3(0,.022f,-.04f);
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial=Paint(key,Image(Src+"lot"+i+(i==2?".png":".jpg"),1024),Color.white);
        Target(obj,Vector3.Max(mesh.bounds.size,new Vector3(.105f,.1f,.07f)));
    }
    static void Stand(string id,float w,float y,float h,Color c){
        var go=Primitive(id,PrimitiveType.Cylinder,new Vector3(0,y,-.04f),new Vector3(w,h/2,w));
        go.transform.localEulerAngles=new Vector3(-6,0,0);
        go.GetComponent<MeshRenderer>().sharedMaterial=Paint(id,null,c);
    }
    [MenuItem("RE-LIFE/1 Prepare spatial auction")]
    public static void Prepare(){
        Directory.CreateDirectory(output);Directory.CreateDirectory(test);
        if(!AssetDatabase.IsValidFolder(Gen.TrimEnd('/')))AssetDatabase.CreateFolder("Assets/Relife","Generated");
        var scene=EditorSceneManager.OpenScene(Scene);
        var prev=GameObject.Find("RE-LIFE");
        if(prev) UnityEngine.Object.DestroyImmediate(prev);
        var spatial=UnityEngine.Object.FindFirstObjectByType<SpatialCamera>();
        if(!spatial)throw new Exception("PICO camera missing");
        string cameraAsset=Gen+"AuctionVolume.asset";
        var volume=AssetDatabase.LoadAssetAtPath<SpatialCameraConfiguration>(cameraAsset);
        if(!volume){
            volume=UnityEngine.Object.Instantiate(spatial.OutputConfiguration);
            AssetDatabase.CreateAsset(volume,cameraAsset);
        }
        spatial.Dimensions=new Vector3(1,.65f,.52f);
        volume.outputDimensions=spatial.Dimensions*1.72f;
        spatial.OutputConfiguration=volume;
        EditorUtility.SetDirty(volume);
        EditorUtility.SetDirty(spatial);
        var config=new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/Settings/SpatialAdapterRuntimeSettings.asset"));
        config.FindProperty("m_defaultSpatialCameraConfiguration").objectReferenceValue=volume;
        config.ApplyModifiedPropertiesWithoutUndo();
        root=new GameObject("RE-LIFE").transform;
        var game=root.gameObject.AddComponent<Relife>();
        game.music=root.gameObject.AddComponent<AudioSource>();game.music.playOnAwake=false;game.music.loop=true;game.music.volume=.22f;game.music.spatialBlend=0;
        game.introLoop=AssetDatabase.LoadAssetAtPath<AudioClip>(Src+"explore-loop.ogg");
        game.auctionLoop=AssetDatabase.LoadAssetAtPath<AudioClip>(Src+"auction-loop.ogg");
        if(UnityEngine.Object.FindFirstObjectByType<AudioListener>()==null)root.gameObject.AddComponent<AudioListener>();
        Card("stage",0,0,.091f,.988f,.57f);Card("header",0,.236f,.086f,.96f,.075f);
        Card("start",0,.022f,.081f,.81f,.32f);
        Card("begin",-.123f,-.194f,.04f,.325f,.058f,true);
        Card("exit",.224f,-.194f,.04f,.178f,.058f,true);
        Card("heading",.319f,.147f,.041f,.29f,.043f,false,7);
        Card("stamp",.319f,.147f,.041f,.29f,.043f,false,7);
        Card("back",.319f,-.095f,.041f,.29f,.055f,true,7);
        Card("hint",0,-.162f,.009f,.304f,.035f);
        Stand("plinth",.227f,-.104f,.014f,new Color(.12f,.27f,.26f));
        Stand("rim",.232f,-.112f,.005f,new Color(.89f,.68f,.37f));
        for(int i=0;i<5;i++){
            Card("story"+i,-.319f,.022f,.041f,.29f,.29f,false,-7);
            Model(i);
            for(int j=0;j<2;j++){
                Card("bid"+i+j,.319f,j==0?.062f:-.067f,.041f,.29f,.115f,true,7);
                Card("deal"+i+j,.319f,.027f,.041f,.29f,.172f,true,7);
                Card("tab"+i+j,(i-2)*.186f,-.231f,.025f,.174f,.058f,true);
                Card("sold"+i+j,(i-2)*.186f,-.231f,.025f,.174f,.058f);
            }
        }
        Card("closed",0,.051f,.08f,.8f,.265f);Card("handoff",0,-.133f,.04f,.325f,.058f,true);
        for(int i=0;i<=5;i++)Card("end"+i,0,.047f,.08f,.815f,.303f);
        Card("again",-.124f,-.151f,.04f,.325f,.058f,true);
        // The leave button shares the lower region with intro and finale.
        var leave=root.Find("exit");leave.localPosition=new Vector3(.214f,-.155f,.04f);
        root.Find("begin").localPosition=new Vector3(-.122f,-.155f,.04f);
        root.Find("start").localScale=new Vector3(.739f,.292f,1);
        root.Find("start").localPosition=new Vector3(0,.036f,.06f);
        game.Initialize(false);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        PlayerSettings.companyName="The Click";PlayerSettings.productName="RE-LIFE";
        PlayerSettings.bundleVersion="2.0";PlayerSettings.Android.bundleVersionCode=2;
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel35;
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown,new[]{Image(Art+"icon.png",1024)});
        AssetDatabase.SaveAssets();
        Verify(game); Preview(game);
        Debug.Log("RELIFE_TEST prepared and verified");
    }
    static void Verify(Relife g){
        void Tap(string key){if(!g.Press(key))throw new Exception("Invalid target "+key);}
        for(int bits=0;bits<32;bits++){
            g.Initialize(false);Tap("begin");Tap("tab30");Tap("bid31");Tap("back");
            int n=0;
            for(int j=0;j<5;j++){
                int i=g.Lot,b=(bits>>i)&1;n+=b;
                Tap("item"+i);Tap("bid"+i+b);Tap("deal"+i+b);
                if(g.Press("deal"+i+b))throw new Exception("Duplicate sale");
            }
            Tap("handoff");if(g.Returned!=n||g.Sold!=5||!g.transform.Find("end"+n).gameObject.activeSelf)throw new Exception("No ending");
            Tap("again");
        }
        Debug.Log("RELIFE_TEST all 32 branches passed");
    }
    public static void PreviewOnly(){EditorSceneManager.OpenScene(Scene);var g=UnityEngine.Object.FindFirstObjectByType<Relife>();g.Initialize(false);Verify(g);Preview(g);}
    static void Preview(Relife game){
        var go=new GameObject("Temporary preview");var c=go.AddComponent<Camera>();
        c.transform.position=new Vector3(0,0,-1.6f); c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.035f,.078f,.09f);
        c.orthographic=true;c.orthographicSize=.286f;c.nearClipPlane=.01f;c.farClipPlane=5;
        var rt=RenderTexture.GetTemporary(2560,1440,24,RenderTextureFormat.ARGB32); c.targetTexture=rt;
        void Shot(string file){
            c.Render(); RenderTexture.active=rt;
            var t=new Texture2D(2560,1440,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,2560,1440),0,0);t.Apply();
            File.WriteAllBytes(Path.Combine(test,file+".jpg"),t.EncodeToJPG(94));
            RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(t);
        }
        game.Initialize(false);Shot("intro");game.Press("begin");
        for(int i=0;i<5;i++){Shot("lot"+i);game.Press("bid"+i+(i%2));if(i==2)Shot("confirm");game.Press("deal"+i+(i%2));}
        Shot("handoff");game.Press("handoff");Shot("ending");game.Initialize(false);
        c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(go);
    }
    [MenuItem("RE-LIFE/2 Build Android APK")]
    public static void Build(){
        Directory.CreateDirectory(output);
        EditorUserBuildSettings.buildAppBundle=false;
        var opt=new BuildPlayerOptions { scenes=new[]{Scene}, target=BuildTarget.Android,
            locationPathName=Path.Combine(output,"RE-LIFE-PICO-2.0.apk"), options=BuildOptions.None };
        var report=BuildPipeline.BuildPlayer(opt);
        Debug.Log("RELIFE_TEST "+report.summary.result+" errors="+report.summary.totalErrors+" bytes="+report.summary.totalSize);
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("APK build failed");
    }
    public static void Make(){Prepare();Build();}
}
