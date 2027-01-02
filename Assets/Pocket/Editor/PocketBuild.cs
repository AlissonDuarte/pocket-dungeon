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
            if (assetPath.StartsWith("Assets/Resources/Pocket/Models/forest/"))
            {
                model.animationType = ModelImporterAnimationType.None;
                model.importAnimation = false;
                model.importCameras = false;
                model.importLights = false;
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                return;
            }
            model.animationType=ModelImporterAnimationType.Legacy;
            // A espada embutida no guardião é recortada em tempo de execução (PocketWeapons).
            if (assetPath.EndsWith("/models/guardian.fbx") || assetPath.EndsWith("/models/guardiana.fbx")) model.isReadable=true;
            model.importCameras=false;
            model.importLights=false;
            model.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            model.materialLocation=ModelImporterMaterialLocation.InPrefab;
        }

        void OnPreprocessTexture()
        {
            bool isUi = assetPath.StartsWith("Assets/Resources/Pocket/UI/");
            bool isDecal = assetPath.StartsWith("Assets/Resources/Pocket/Decals/");
            bool isVfx = assetPath.StartsWith("Assets/Resources/Pocket/VfxPack/");
            var tex = (TextureImporter)assetImporter;
            if (assetPath.StartsWith("Assets/Resources/Pocket/Models/forest/"))
            {
                tex.maxTextureSize = 1024;
                tex.textureCompression = TextureImporterCompression.CompressedHQ;
                tex.filterMode = FilterMode.Trilinear;
                tex.mipmapEnabled = true;
                return;
            }
            // Flat KayKit swatches: block compression leaves visible squares on the characters.
            if (assetPath.StartsWith("Assets/Resources/Pocket/Palettes/") && !assetPath.Contains("/PT_"))
            {
                tex.textureCompression = TextureImporterCompression.CompressedHQ;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 8;
                tex.maxTextureSize = 2048;
                return;
            }
            if (!isUi && !isDecal && !isVfx) return;
            tex.textureType = TextureImporterType.Default;
            tex.sRGBTexture = true;
            tex.alphaSource = TextureImporterAlphaSource.FromInput;
            tex.alphaIsTransparency = true;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.mipmapEnabled = isDecal || isVfx;
            tex.npotScale = TextureImporterNPOTScale.None;
            tex.textureCompression = TextureImporterCompression.Uncompressed;
            tex.maxTextureSize = 1024;
        }

        void OnPreprocessAudio()
        {
            bool isMusic = assetPath.StartsWith("Assets/Resources/Pocket/Audio/Music/");
            bool isAmbLoop = assetPath.StartsWith("Assets/Resources/Pocket/Audio/amb_");
            if (!isMusic && !isAmbLoop) return;
            var audio = (AudioImporter)assetImporter;
            audio.forceToMono = false;
            audio.loadInBackground = false;
            var s = audio.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.preloadAudioData = true;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.85f;
            audio.defaultSampleSettings = s;
        }
    }

    internal static class SerializedPropExt
    {
        public static void Let(this SerializedProperty prop, Action<SerializedProperty> act) { if (prop != null) act(prop); }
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
            EnsureSsaoFeature(renderer);

            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Pocket/Pipeline.asset");
            if(!pipeline)
            {
                pipeline=UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline,"Assets/Pocket/Pipeline.asset");
            }
            pipeline.shadowDistance=45;pipeline.renderScale=1;
            pipeline.supportsHDR=true;
            pipeline.msaaSampleCount=4;
            var pso = new SerializedObject(pipeline);
            pso.FindProperty("m_AdditionalLightsRenderingMode")?.Let(p => p.intValue = (int)LightRenderingMode.PerPixel);
            pso.FindProperty("m_AdditionalLightsPerObjectLimit")?.Let(p => p.intValue = 8);
            pso.FindProperty("m_AdditionalLightShadowsSupported")?.Let(p => p.boolValue = true);
            pso.FindProperty("m_SoftShadowsSupported")?.Let(p => p.boolValue = true);
            pso.FindProperty("m_SoftShadowQuality")?.Let(p => p.intValue = 2);
            pso.FindProperty("m_MainLightShadowmapResolution")?.Let(p => p.intValue = 4096);
            pso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline=pipeline;
            QualitySettings.renderPipeline=pipeline;
            PlayerSettings.companyName="Game Lab";
            PlayerSettings.productName="Pocket Dungeon Unity";
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
            PlayerSettings.defaultScreenWidth=1600;
            PlayerSettings.defaultScreenHeight=900;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.resizableWindow=true;
            QualitySettings.anisotropicFiltering=AnisotropicFiltering.ForceEnable;
            QualitySettings.globalTextureMipmapLimit=0;
            var settings=AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if(settings.Length>0)
            {
                var config=new SerializedObject(settings[0]);
                var input=config.FindProperty("activeInputHandler");
                if(input!=null){input.intValue=1;config.ApplyModifiedPropertiesWithoutUndo();}
            }

            EnsureRuntimeShaderAssets();
            ReimportUiAndDecals();

            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Pocket Dungeon",typeof(PocketGame));
            EditorSceneManager.SaveScene(scene,SceneName);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(SceneName,true)};
            AssetDatabase.SaveAssets();
            PocketDungeon.Art.BookArtPresets.GenerateAllProfiles();
            PocketDungeon.Art.BookMaterialBuilder.BuildAllMaterials();
            CreatePackageAssets();
            CreateCosmeticCatalog();
            Debug.Log("POCKET BASE READY");
        }

        static void EnsureSsaoFeature(UniversalRendererData renderer)
        {
            if (!renderer) return;
            foreach (var f in renderer.rendererFeatures)
                if (f != null && f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion")) return;
            var ssao = ScriptableObject.CreateInstance("ScreenSpaceAmbientOcclusion") as ScriptableRendererFeature;
            if (!ssao) return;
            ssao.name = "SSAO";
            ssao.SetActive(true);
            AssetDatabase.AddObjectToAsset(ssao, renderer);
            var so = new SerializedObject(renderer);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            if (list != null)
            {
                int idx = list.arraySize;
                list.InsertArrayElementAtIndex(idx);
                list.GetArrayElementAtIndex(idx).objectReferenceValue = ssao;
                if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId))
                {
                    map.InsertArrayElementAtIndex(map.arraySize);
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(renderer);
        }

        static void EnsureRuntimeShaderAssets()
        {
            Shader sky = Shader.Find("PocketDungeon/SkyboxGradient");
            if (sky != null)
            {
                const string skyPath = "Assets/Resources/Pocket/SkyboxGradient.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                if (!mat) { mat = new Material(sky); AssetDatabase.CreateAsset(mat, skyPath); }
                else { mat.shader = sky; EditorUtility.SetDirty(mat); }
            }

            Shader bossVfx = Shader.Find("PocketDungeon/BossVfxProcedural");
            if (bossVfx != null)
            {
                const string bossVfxPath = "Assets/Resources/Pocket/BossVfxProcedural.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(bossVfxPath);
                if (!mat) { mat = new Material(bossVfx); AssetDatabase.CreateAsset(mat, bossVfxPath); }
                else { mat.shader = bossVfx; EditorUtility.SetDirty(mat); }
            }

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                const string decalPath = "Assets/Resources/Pocket/DecalAlpha.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(decalPath);
                if (!mat) { mat = new Material(unlit); AssetDatabase.CreateAsset(mat, decalPath); }
                mat.shader = unlit;
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(mat);
            }

            Shader partSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlit;
            if (partSh != null)
            {
                CreateParticleMat("Assets/Resources/Pocket/ParticleAlpha.mat", partSh, additive: false);
                CreateParticleMat("Assets/Resources/Pocket/ParticleAdditive.mat", partSh, additive: true);
            }
        }

        static void CreateParticleMat(string path, Shader sh, bool additive)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = sh;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
        }

        static void ReimportPalettes()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Pocket/Palettes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/PT_") || AssetImporter.GetAtPath(path) is not TextureImporter tex || tex.filterMode == FilterMode.Trilinear) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }
        static void ReimportUiAndDecals()
        {
            ReimportPalettes();
            ReimportMusic();
            foreach (string folder in new[] { "Assets/Resources/Pocket/UI", "Assets/Resources/Pocket/Decals" })
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder, "*.png"))
                {
                    string assetPath = file.Replace('\\', '/');
                    var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (imp != null && (imp.textureCompression != TextureImporterCompression.Uncompressed || imp.wrapMode != TextureWrapMode.Clamp || !imp.alphaIsTransparency))
                    {
                        imp.alphaSource = TextureImporterAlphaSource.FromInput;
                        imp.alphaIsTransparency = true;
                        imp.wrapMode = TextureWrapMode.Clamp;
                        imp.npotScale = TextureImporterNPOTScale.None;
                        imp.textureCompression = TextureImporterCompression.Uncompressed;
                        imp.SaveAndReimport();
                    }
                }
            }
        }

        static void ReimportMusic()
        {
            const string musicFolder = "Assets/Resources/Pocket/Audio/Music";
            if (!Directory.Exists(musicFolder)) return;
            foreach (string file in Directory.GetFiles(musicFolder, "*.mp3"))
            {
                string assetPath = file.Replace('\\', '/');
                if (AssetImporter.GetAtPath(assetPath) is not AudioImporter imp) continue;
                var s = imp.defaultSampleSettings;
                if (s.loadType != AudioClipLoadType.DecompressOnLoad || !s.preloadAudioData)
                {
                    imp.forceToMono = false;
                    imp.loadInBackground = false;
                    s.loadType = AudioClipLoadType.DecompressOnLoad;
                    s.preloadAudioData = true;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.85f;
                    imp.defaultSampleSettings = s;
                    imp.SaveAndReimport();
                }
            }
        }

        static void CreateCosmeticCatalog()
        {
            const string path = "Assets/Resources/Pocket/Cosmetics.asset";
            if (AssetDatabase.LoadAssetAtPath<PocketCosmetics>(path)) return;
            var catalog = ScriptableObject.CreateInstance<PocketCosmetics>();
            catalog.outfits = new[] {
                new OutfitEntry { id = "vigia", displayName = "Manto do Vigia", rarity = OutfitRarity.Rare, color = new Color(.18f,.45f,.43f) },
                new OutfitEntry { id = "brasa", displayName = "Capa de Brasa", rarity = OutfitRarity.Epic, color = new Color(.68f,.24f,.18f) },
                new OutfitEntry { id = "luar", displayName = "Manto do Luar", rarity = OutfitRarity.Legendary, color = new Color(.48f,.58f,.85f) },
                new OutfitEntry { id = "biblioteca", displayName = "Capa da Biblioteca", rarity = OutfitRarity.Epic,
                    source = OutfitSource.Store, entitlementId = "dlc.skin.capas_biblioteca", crystalPrice = 30, color = new Color(.48f,.30f,.70f) }
            };
            AssetDatabase.CreateAsset(catalog, path);
            AssetDatabase.SaveAssets();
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
                        if(board.Connected(at,next) && (!book.macro || board.Tiles[next].c != "o") &&
                           reached.Add(next))queue.Enqueue(next);
                    }
                }
                foreach(var area in System.Linq.Enumerable.Skip(book.areas,1))
                    if(!reached.Contains(area.entry.Key))throw new Exception(book.theme+": "+area.name+" desconectada");
                int passable = book.macro ? System.Linq.Enumerable.Count(book.cells, tile => tile.c != "o") : board.Tiles.Count;
                if (book.macro && reached.Count != passable)
                    throw new Exception(book.theme + ": ?rea transit?vel desconectada");
                Debug.Log($"POCKET ATLAS OK {book.theme}: {reached.Count}/{passable}");
            }
        }
    }
}
