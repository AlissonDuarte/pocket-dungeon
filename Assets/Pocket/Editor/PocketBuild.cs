using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using System;
using System.IO;

namespace PocketDungeon.Editor
{
    internal sealed class PocketModelImporter : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Resources/Pocket/Models/")) return;
            var model=(ModelImporter)assetImporter;
            model.animationType=ModelImporterAnimationType.Legacy;
            model.importCameras=false;
            model.importLights=false;
            model.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            model.materialLocation=ModelImporterMaterialLocation.InPrefab;
        }
    }

    public static class PocketBuild
    {
        const string SceneName = "Assets/Pocket/Library.unity";
        public static void Prepare()
        {
            var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Pocket/Forward.asset");
            if(!renderer)
            {
                renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer,"Assets/Pocket/Forward.asset");
            }
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Pocket/Pipeline.asset");
            if(!pipeline)
            {
                pipeline=UniversalRenderPipelineAsset.Create(renderer);
                pipeline.shadowDistance=65;
                pipeline.supportsHDR=true;
                pipeline.msaaSampleCount=2;
                AssetDatabase.CreateAsset(pipeline,"Assets/Pocket/Pipeline.asset");
            }
            GraphicsSettings.defaultRenderPipeline=pipeline;
            QualitySettings.renderPipeline=pipeline;
            PlayerSettings.companyName="Game Lab";
            PlayerSettings.productName="Pocket Dungeon Unity";
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
            PlayerSettings.defaultScreenWidth=1600;
            PlayerSettings.defaultScreenHeight=900;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            var settings=AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if(settings.Length>0)
            {
                var config=new SerializedObject(settings[0]);
                var input=config.FindProperty("activeInputHandler");
                if(input!=null){input.intValue=1;config.ApplyModifiedPropertiesWithoutUndo();}
            }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Pocket Dungeon",typeof(PocketGame));
            EditorSceneManager.SaveScene(scene,SceneName);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(SceneName,true)};
            AssetDatabase.SaveAssets();
            PocketDungeon.Art.BookArtPresets.GenerateAllProfiles();
            PocketDungeon.Art.BookMaterialBuilder.BuildAllMaterials();
            CreatePackageAssets();
            Debug.Log("POCKET BASE READY");
        }
        static void CreatePackageAssets()
        {
            const string folder="Assets/Resources/Pocket/Packages";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Resources/Pocket","Packages");
            var manifest=Resources.Load<TextAsset>("Pocket/dlc_manifest");
            foreach(var row in JsonUtility.FromJson<PocketManifest>(manifest.text).packages)
            {
                string path=$"{folder}/{row.dlcId}.asset";
                var asset=AssetDatabase.LoadAssetAtPath<PocketPackage>(path);
                bool created=!asset;
                if(created)asset=ScriptableObject.CreateInstance<PocketPackage>();
                asset.dlcId=row.dlcId;asset.storeProductId=row.storeProductId;asset.displayName=row.displayName;
                asset.shortDesc=row.shortDesc;asset.type=row.type=="skin"?PackageKind.Skin:PackageKind.Book;
                asset.minAppVersion=row.minAppVersion;asset.previewImageKey=row.previewImageKey;
                asset.requiredDlcIds=row.requiredDlcIds;asset.entries=row.entries;
                if(created)AssetDatabase.CreateAsset(asset,path);
                else EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
        }

        public static void Windows()
        {
            Prepare();
            Validate();
            string dest=Path.GetFullPath("Build/Pocket Dungeon.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            var build=BuildPipeline.BuildPlayer(new[]{SceneName},dest,BuildTarget.StandaloneWindows64,BuildOptions.None);
            if(build.summary.result!=BuildResult.Succeeded)throw new Exception("Windows: "+build.summary.result);
            Debug.Log("POCKET WINDOWS OK "+dest);
        }
        public static void Validate()
        {
            var data=JsonUtility.FromJson<AtlasData>(Resources.Load<TextAsset>("Pocket/Atlas").text);
            if(data.books.Length!=8||data.bosses.Length!=8)throw new Exception("Atlas incompleto");
            foreach(var book in data.books)
            {
                var board=new Board(book);
                var spawn=Array.Find(book.cells,t=>t.area==0&&t.c=="P")??Array.Find(book.cells,t=>t.area==0);
                var reached=new System.Collections.Generic.HashSet<Vector2Int>{spawn.Key};
                var queue=new System.Collections.Generic.Queue<Vector2Int>(reached);
                while(queue.Count>0)
                {
                    var at=queue.Dequeue();
                    foreach(var direction in Board.Directions)
                    {
                        var next=at+direction;
                        if(board.Connected(at,next)&&reached.Add(next))queue.Enqueue(next);
                    }
                }
                foreach(var area in System.Linq.Enumerable.Skip(book.areas,1))
                    if(!reached.Contains(area.entry.Key))throw new Exception(book.theme+": "+area.name+" desconectada");
                Debug.Log($"POCKET ATLAS OK {book.theme}: {reached.Count}/{board.Tiles.Count}");
            }
        }
    }
}
