using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using UnityEngine.SceneManagement;
using System.IO;
using System.Linq;

public static class BuildPlatformLevel
{
    const string Root = "Assets/Projet";
    const string Spr = Root + "/Sprites/PixelAdventure/Free/";
    const string Anim = Root + "/Animations/";
    const string Pref = Root + "/Prefabs/";
    const string Mats = Root + "/Materials/";
    const string Scenes = Root + "/Scenes/";

    [MenuItem("Projet Plateforme/1 - Construire le niveau Niveau")]
    public static void Build()
    {
        EnsureFolders();
        ConfigureSortingLayers();
        ConfigureSprites();
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        scene.name = "Niveau";
        var bgRoot = new GameObject("_Background");
        var envRoot = new GameObject("_Environment");
        var interactive = new GameObject("_Interactive");
        var traps = new GameObject("_Traps");
        var deco = new GameObject("_Foreground");

        // Three distinct parallax-style background bands.
        string[] backgrounds = {"Background/Green.png", "Background/Blue.png", "Background/Yellow.png"};
        for (int i = 0; i < backgrounds.Length; i++)
        {
            Sprite s = LoadSprite(backgrounds[i]);
            if (s) { var o = SpriteObject("Background_" + i, s, new Vector3(8 + i * 16, 5, 10 + i), new Vector3(16, 10, 1), "Background", i); o.transform.SetParent(bgRoot.transform); }
        }
        // Ground across three screens.
        for (int i = 0; i < 48; i++)
        {
            var tile = Block("Ground_" + i, new Vector3(i + .5f, -.1f, 0), new Vector2(1, .8f), new Color(.38f,.24f,.13f), "Environment");
            tile.transform.SetParent(envRoot.transform); tile.AddComponent<BoxCollider2D>();
        }
        // A shared platform prefab and a variant.
        var platform = Block("Platform", Vector3.zero, new Vector2(3, .45f), new Color(.30f,.68f,.30f), "Environment");
        platform.AddComponent<BoxCollider2D>();
        string platformPath = Pref + "Platform.prefab";
        PrefabUtility.SaveAsPrefabAsset(platform, platformPath); Object.DestroyImmediate(platform);
        var platformPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(platformPath);
        var variantRoot = (GameObject)PrefabUtility.InstantiatePrefab(platformPrefab);
        variantRoot.name = "Platform_Variant_Source";
        variantRoot.GetComponent<SpriteRenderer>().color = new Color(.65f,.42f,.20f);
        PrefabUtility.SaveAsPrefabAsset(variantRoot, Pref + "Platform_Variant.prefab"); Object.DestroyImmediate(variantRoot);
        GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(Pref + "Platform_Variant.prefab");
        Vector2[] positions = {new Vector2(4,1.6f),new Vector2(8,2.8f),new Vector2(12,1.8f),new Vector2(17,3.4f),new Vector2(22,2.0f),new Vector2(28,3.2f),new Vector2(34,2.0f),new Vector2(40,3.3f)};
        for (int i=0;i<positions.Length;i++) { var p=(GameObject)PrefabUtility.InstantiatePrefab(i==7?variant:platformPrefab); p.name="Platform_"+(i+1); p.transform.position=positions[i]; p.transform.SetParent(envRoot.transform); }

        // Moving platforms: parent animated on one axis, child carries the collider.
        MakeMovingPlatform("PlatformParent_Horizontal", new Vector3(19,4.4f,0), new Vector3(25,4.4f,0), false, envRoot.transform);
        MakeMovingPlatform("PlatformParent_Vertical", new Vector3(32,1.2f,0), new Vector3(32,5.0f,0), true, envRoot.transform);

        // Player with required parent + two children and Animator.
        var player = new GameObject("Player"); player.transform.position = new Vector3(1.5f,.8f,0); player.transform.SetParent(interactive.transform);
        var visual = new GameObject("Visual"); visual.transform.SetParent(player.transform,false);
        var playerRenderer = visual.AddComponent<SpriteRenderer>(); playerRenderer.sortingLayerName="Gameplay"; playerRenderer.sprite=FirstFrame("Main Characters/Mask Dude/Idle (32x32).png");
        var rb = player.AddComponent<Rigidbody2D>(); rb.bodyType=RigidbodyType2D.Kinematic; rb.gravityScale=0;
        player.AddComponent<BoxCollider2D>();
        var groundCheck = new GameObject("GroundCheck"); groundCheck.transform.SetParent(player.transform,false); groundCheck.transform.localPosition=new Vector3(0,-.5f,0);
        var playerController = CreateSpriteController("Player.controller", "Idle", "Main Characters/Mask Dude/Idle (32x32).png", "Run", "Main Characters/Mask Dude/Run (32x32).png", true);
        visual.AddComponent<Animator>().runtimeAnimatorController=playerController;

        // Fruits: 10 sprites, 3 types; FruitGroup prefab nested in repeated group instances.
        var group = new GameObject("FruitGroup");
        string[] fruitFiles={"Items/Fruits/Apple.png","Items/Fruits/Bananas.png","Items/Fruits/Cherries.png"};
        for(int i=0;i<3;i++){var fs=LoadSprite(fruitFiles[i]); if(fs){var f=SpriteObject("Fruit_"+i,fs,new Vector3(i*.65f,0,0),Vector3.one,"Gameplay",1); f.transform.SetParent(group.transform);}}
        PrefabUtility.SaveAsPrefabAsset(group,Pref+"FruitGroup.prefab"); Object.DestroyImmediate(group);
        var groupPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Pref+"FruitGroup.prefab");
        for(int i=0;i<4;i++){var g=(GameObject)PrefabUtility.InstantiatePrefab(groupPrefab);g.name="FruitGroup_"+(i+1);g.transform.position=new Vector3(3+i*10,2.2f+(i%2)*1.1f,-.2f);g.transform.SetParent(interactive.transform);}
        var extra1=SpriteObject("Fruit_Apple_Extra",LoadSprite(fruitFiles[0]),new Vector3(44,2.2f,-.2f),Vector3.one,"Gameplay",1); extra1.transform.SetParent(interactive.transform);

        // Checkpoint with No Flag -> Flag Out -> Flag Idle transitions.
        var cp=new GameObject("Checkpoint"); cp.transform.position=new Vector3(45,1.0f,0); cp.transform.SetParent(interactive.transform);
        var cps=cp.AddComponent<SpriteRenderer>(); cps.sortingLayerName="Gameplay"; cps.sprite=LoadSprite("Items/Checkpoints/Checkpoint/Checkpoint (No Flag).png");
        var cpCtl=CreateThreeStateController(); cp.AddComponent<Animator>().runtimeAnimatorController=cpCtl;

        // Animated traps: fan, saw and fire; saw also moves via keyframes.
        MakeObstacle("Fan", "Traps/Fan/On (24x8).png", new Vector3(14,1.1f,0), traps.transform, false);
        MakeObstacle("Saw", "Traps/Saw/On (38x38).png", new Vector3(26,1.1f,0), traps.transform, true);
        MakeObstacle("Fire", "Traps/Fire/On (16x32).png", new Vector3(37,1.0f,0), traps.transform, false);

        // Physics props.
        for(int i=0;i<2;i++){var c=Block("Crate_"+(i+1),new Vector3(9+i*1.2f,2.5f,0),Vector2.one,new Color(.55f,.31f,.14f),"Gameplay");c.transform.SetParent(interactive.transform);c.AddComponent<Rigidbody2D>();c.AddComponent<BoxCollider2D>();}
        var bounce=new PhysicsMaterial2D("Trampoline_Bouncy"){friction=.4f,bounciness=.8f}; AssetDatabase.CreateAsset(bounce,Mats+"Trampoline_Bouncy.physicsMaterial2D");
        var tramp=Block("Trampoline",new Vector3(40,1.0f,0),new Vector2(2,.35f),new Color(.2f,.7f,.85f),"Environment");tramp.transform.SetParent(envRoot.transform);var tc=tramp.AddComponent<BoxCollider2D>();tc.sharedMaterial=bounce;
        var slip=new PhysicsMaterial2D("Ice_Friction_Zero"){friction=0,bounciness=0}; AssetDatabase.CreateAsset(slip,Mats+"Ice_Friction_Zero.physicsMaterial2D");
        var ice=Block("IcePlatform",new Vector3(43,1.0f,0),new Vector2(2,.35f),new Color(.55f,.85f,1),"Environment");ice.transform.SetParent(envRoot.transform);var ic=ice.AddComponent<BoxCollider2D>();ic.sharedMaterial=slip;
        // Foreground decoration.
        var foreground=Block("Foreground_Bush",new Vector3(7,-.2f,-1),new Vector2(2,.7f),new Color(.12f,.40f,.18f),"Foreground");foreground.transform.SetParent(deco.transform);

        var cam=Camera.main; cam.orthographic=true; cam.orthographicSize=6; cam.transform.position=new Vector3(24,4,-10); cam.backgroundColor=new Color(.42f,.68f,.84f);
        EditorSceneManager.SaveScene(scene,Scenes+"Niveau.unity");
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Projet Plateforme", "La scène Niveau et les Prefabs ont été créés. Vérifiez le rendu dans Scene/Game avant la remise.", "OK");
    }

    static void EnsureFolders(){string[] dirs={Root,Root+"/Sprites",Root+"/Prefabs",Root+"/Animations",Root+"/Materials",Root+"/Scenes", "Assets/Editor"};foreach(var d in dirs)if(!AssetDatabase.IsValidFolder(d)){string parent=Path.GetDirectoryName(d).Replace('\\','/');string name=Path.GetFileName(d);AssetDatabase.CreateFolder(parent,name);}}
    static void ConfigureSortingLayers(){var assets=AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");if(assets.Length==0)return;var so=new SerializedObject(assets[0]);var arr=so.FindProperty("m_SortingLayers");string[] names={"Background","Environment","Gameplay","Foreground"};foreach(string n in names){bool found=false;for(int i=0;i<arr.arraySize;i++)if(arr.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue==n)found=true;if(!found){int i=arr.arraySize;arr.InsertArrayElementAtIndex(i);var e=arr.GetArrayElementAtIndex(i);e.FindPropertyRelative("name").stringValue=n;e.FindPropertyRelative("uniqueID").intValue=Random.Range(10000,2000000000);e.FindPropertyRelative("locked").boolValue=false;}}so.ApplyModifiedProperties();}
    static void ConfigureSprites(){string[] sliced={"Main Characters/Mask Dude/Idle (32x32).png","Main Characters/Mask Dude/Run (32x32).png","Items/Checkpoints/Checkpoint/Checkpoint (Flag Idle)(64x64).png","Items/Checkpoints/Checkpoint/Checkpoint (Flag Out) (64x64).png","Traps/Saw/On (38x38).png","Traps/Fan/On (24x8).png","Traps/Fire/On (16x32).png"};int[] widths={32,32,64,64,38,24,16};int[] heights={32,32,64,64,38,8,32};foreach(string r in sliced)Slice(r,widths[System.Array.IndexOf(sliced,r)],heights[System.Array.IndexOf(sliced,r)]);string[] singles={"Background/Green.png","Background/Blue.png","Background/Yellow.png","Items/Fruits/Apple.png","Items/Fruits/Bananas.png","Items/Fruits/Cherries.png","Items/Checkpoints/Checkpoint/Checkpoint (No Flag).png","GeneratedSquare.png"};foreach(string r in singles){var ti=AssetImporter.GetAtPath(Spr+r) as TextureImporter;if(ti!=null){ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Single;ti.filterMode=FilterMode.Point;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();}}}
    static void Slice(string rel,int w,int h){string path=Spr+rel;if(!File.Exists(path))return;var ti=AssetImporter.GetAtPath(path) as TextureImporter;if(ti==null)return;var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(!tex)return;ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Multiple;ti.spritePixelsPerUnit=32;ti.filterMode=FilterMode.Point;ti.textureCompression=TextureImporterCompression.Uncompressed;int cols=tex.width/w,rows=tex.height/h;var data=new SpriteMetaData[cols*rows];int k=0;for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){data[k]=new SpriteMetaData{name="frame_"+k.ToString("D3"),rect=new Rect(x*w,tex.height-(y+1)*h,w,h),alignment=(int)SpriteAlignment.Center,pivot=new Vector2(.5f,.5f)};k++;}ti.spritesheet=data;ti.SaveAndReimport();}
    static Sprite[] Frames(string rel){return AssetDatabase.LoadAllAssetsAtPath(Spr+rel).OfType<Sprite>().OrderBy(s=>s.name).ToArray();}
    static Sprite FirstFrame(string rel){var a=Frames(rel);return a.Length>0?a[0]:null;}
    static Sprite LoadSprite(string rel){return AssetDatabase.LoadAssetAtPath<Sprite>(Spr+rel);}
    static SpriteRenderer SpriteObject(string name,Sprite sprite,Vector3 pos,Vector3 scale,string layer,int order){var g=new GameObject(name);g.transform.position=pos;g.transform.localScale=scale;var r=g.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingLayerName=layer;r.sortingOrder=order;return r;}
    static GameObject Block(string name,Vector3 pos,Vector2 size,Color color,string layer){var g=new GameObject(name);g.transform.position=pos;g.transform.localScale=new Vector3(size.x,size.y,1);var sr=g.AddComponent<SpriteRenderer>();sr.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Sprites/PixelAdventure/GeneratedSquare.png");sr.color=color;sr.sortingLayerName=layer;return g;}
   
    static AnimationClip SpriteClip(string name,string rel){var clip=new AnimationClip();clip.frameRate=20;var frames=Frames(rel);if(frames.Length>0){var keys=new ObjectReferenceKeyframe[frames.Length];for(int i=0;i<frames.Length;i++)keys[i]=new ObjectReferenceKeyframe{time=i/20f,value=frames[i]};AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve("",typeof(SpriteRenderer),"m_Sprite"),keys);}clip.wrapMode=WrapMode.Loop;AssetDatabase.CreateAsset(clip,Anim+name+".anim");return clip;}

    static AnimatorController CreateSpriteController(string file,string stateA,string relA,string stateB,string relB,bool parameter){var c=AnimatorController.CreateAnimatorControllerAtPath(Anim+file);var sm=c.layers[0].stateMachine;var a=sm.AddState(stateA);a.motion=SpriteClip(file+"_"+stateA,relA);var b=sm.AddState(stateB);b.motion=SpriteClip(file+"_"+stateB,relB);sm.defaultState=a;if(parameter){c.AddParameter("IsRunning",AnimatorControllerParameterType.Bool);var t=a.AddTransition(b);t.hasExitTime=false;t.AddCondition(AnimatorConditionMode.If,0f,"IsRunning");t=b.AddTransition(a);t.hasExitTime=false;t.AddCondition(AnimatorConditionMode.IfNot,0f,"IsRunning");}return c;}

    static AnimatorController CreateThreeStateController(){var c=AnimatorController.CreateAnimatorControllerAtPath(Anim+"Checkpoint.controller");var sm=c.layers[0].stateMachine;var a=sm.AddState("No Flag");a.motion=SpriteClip("Checkpoint_NoFlag","Items/Checkpoints/Checkpoint/Checkpoint (No Flag).png");var b=sm.AddState("Flag Out");b.motion=SpriteClip("Checkpoint_FlagOut","Items/Checkpoints/Checkpoint/Checkpoint (Flag Out) (64x64).png");var d=sm.AddState("Flag Idle");d.motion=SpriteClip("Checkpoint_FlagIdle","Items/Checkpoints/Checkpoint/Checkpoint (Flag Idle)(64x64).png");sm.defaultState=a;var t=a.AddTransition(b);t.hasExitTime=false;t.duration=0;t=b.AddTransition(d);t.hasExitTime=true;t.exitTime=1;t.duration=0;return c;}

    static void MakeMovingPlatform(string name,Vector3 start,Vector3 end,bool vertical,Transform parent){var p=new GameObject(name);p.transform.position=start;p.transform.SetParent(parent);var child=Block("Platform",Vector3.zero,new Vector2(3,.45f),new Color(.75f,.48f,.22f),"Environment");child.transform.SetParent(p.transform,false);child.AddComponent<BoxCollider2D>();var clip=new AnimationClip{frameRate=20,wrapMode=WrapMode.Loop};string axis=vertical?"y":"x";var curve=new AnimationCurve(new Keyframe(0,vertical?0:0),new Keyframe(2,vertical?end.y-start.y:end.x-start.x),new Keyframe(4,0));clip.SetCurve("",typeof(Transform),"m_LocalPosition."+axis,curve);AssetDatabase.CreateAsset(clip,Anim+name+".anim");var ctl=AnimatorController.CreateAnimatorControllerAtPath(Anim+name+".controller");ctl.layers[0].stateMachine.defaultState.motion=clip;p.AddComponent<Animator>().runtimeAnimatorController=ctl;}

    static void MakeObstacle(string name,string rel,Vector3 pos,Transform parent,bool moves){var g=new GameObject(name);g.transform.position=pos;g.transform.SetParent(parent);var sr=g.AddComponent<SpriteRenderer>();var frames=Frames(rel);if(frames.Length>0)sr.sprite=frames[0];sr.sortingLayerName="Gameplay";if(frames.Length>1){var clip=new AnimationClip{frameRate=20,wrapMode=WrapMode.Loop};var keys=new ObjectReferenceKeyframe[frames.Length];for(int i=0;i<frames.Length;i++)keys[i]=new ObjectReferenceKeyframe{time=i/20f,value=frames[i]};AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve("",typeof(SpriteRenderer),"m_Sprite"),keys);AssetDatabase.CreateAsset(clip,Anim+name+"_Frames.anim");var ctl=AnimatorController.CreateAnimatorControllerAtPath(Anim+name+".controller");ctl.layers[0].stateMachine.defaultState.motion=clip;g.AddComponent<Animator>().runtimeAnimatorController=ctl;}if(moves){var mover=new GameObject(name+"_Mover");mover.transform.SetParent(g.transform,false);var move=new AnimationClip{frameRate=20,wrapMode=WrapMode.Loop};move.SetCurve("",typeof(Transform),"m_LocalPosition.y",new AnimationCurve(new Keyframe(0,0),new Keyframe(1,1.2f),new Keyframe(2,0)));AssetDatabase.CreateAsset(move,Anim+name+"_Move.anim");var ctl=AnimatorController.CreateAnimatorControllerAtPath(Anim+name+"_Move.controller");ctl.layers[0].stateMachine.defaultState.motion=move;mover.AddComponent<Animator>().runtimeAnimatorController=ctl;}}







}
