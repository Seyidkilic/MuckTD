using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Turns the FBX files of Art/blender into prefabs and packs them into "mucktdbundle". Run by Art/build_assets.ps1 in
/// a temporary project with the editor version of the game (2019.4.19f1).
/// </summary>
public static class BuildBundle
{
    private const string Models = "Assets/Models", Prefabs = "Assets/Prefabs", BundleName = "mucktdbundle";
    private static readonly HashSet<string> looping = new HashSet<string> { "Idle", "Walk", "Active", "Travel" };

    public static void Run()
    {
        Directory.CreateDirectory(Prefabs);
        AssetDatabase.Refresh();
        KeepFog();
        ImportTextures();
        ImportSounds();
        Material material = CreateMaterial();
        var assets = new List<string> { "Assets/TDPalette.mat", "Assets/Shaders/Particle.shader", "Assets/Shaders/Chunk.shader" };
        var report = new StringBuilder();
        foreach (string file in Directory.GetFiles(Models, "*.fbx")) assets.Add(CreatePrefab(file.Replace('\\', '/'), material, report));
        foreach (string file in Directory.GetFiles(Models, "fx_*.png").Concat(Directory.GetFiles(Models, "snd_*.wav"))) assets.Add(file.Replace('\\', '/'));
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory("Out");
        var build = new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets.ToArray() };
        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles("Out", new[] { build }, BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
        report.Append("BUNDLE ").Append(manifest != null ? "ok" : "FAILED").Append('\n');
        Verify(report);
        File.WriteAllText("Out/report.txt", report.ToString());
        if (manifest == null) EditorApplication.Exit(1);
    }

    /// <summary>This project has no scene with fog, so Unity would leave the fog versions out of our shaders.</summary>
    private static void KeepFog()
    {
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        settings.FindProperty("m_FogStripping").intValue = 1;
        foreach (string mode in new[] { "m_FogKeepLinear", "m_FogKeepExp", "m_FogKeepExp2" }) settings.FindProperty(mode).boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    private static void ImportTextures()
    {
        foreach (string file in Directory.GetFiles(Models, "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
            bool effect = Path.GetFileName(file).StartsWith("fx_");
            importer.mipmapEnabled = effect;
            importer.alphaIsTransparency = effect;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = effect ? TextureImporterCompression.Compressed : TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }

    private static void ImportSounds()
    {
        foreach (string file in Directory.GetFiles(Models, "*.wav"))
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
            importer.forceToMono = true;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.6f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
    }

    private static Material CreateMaterial()
    {
        var material = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Creature.shader")) { name = "TDPalette" };
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Models + "/td_palette.png");
        material.SetTexture("_GlowTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Models + "/td_glow.png"));
        AssetDatabase.CreateAsset(material, "Assets/TDPalette.mat");
        return material;
    }

    private static string CreatePrefab(string file, Material material, StringBuilder report)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        var importer = (ModelImporter)AssetImporter.GetAtPath(file);
        importer.importMaterials = false;
        importer.isReadable = true;
        importer.importCameras = importer.importLights = false;
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.None;
        importer.animationType = importer.defaultClipAnimations.Length > 0 ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
        importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        importer.SaveAndReimport();
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
            clip.loopTime = looping.Contains(clip.name);
            clip.wrapMode = clip.loopTime ? WrapMode.Loop : WrapMode.ClampForever;
        }
        if (clips.Length > 0)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        var root = new GameObject(name);
        var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(file), root.transform);
        model.name = "Model";
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = material;
        foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) 
        {
            skin.updateWhenOffscreen = false;
            Bounds wide = skin.localBounds;
            wide.Expand(wide.size * 0.8f);
            skin.localBounds = wide;
            skin.quality = SkinQuality.Bone2;
        }
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter.name.EndsWith("_col") && !(filter.sharedMesh != null && filter.sharedMesh.name.EndsWith("_col"))) continue;
            filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            Object.DestroyImmediate(filter.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(filter);
        }
        var animation = root.GetComponentInChildren<Animation>();
        if (animation != null) animation.playAutomatically = false;

        Bounds bounds = new Bounds();
        bool any = false;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (any) bounds.Encapsulate(renderer.bounds);
            else bounds = renderer.bounds;
            any = true;
        }
        report.Append(name).Append(": min ").Append(bounds.min).Append(" max ").Append(bounds.max)
            .Append(" colliders ").Append(root.GetComponentsInChildren<MeshCollider>(true).Length).Append(" clips");
        if (animation != null) foreach (AnimationState state in animation) report.Append(' ').Append(state.name).Append('=').Append(state.length.ToString("0.00"));
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child != root.transform && child.childCount == 0 && child.GetComponents<Component>().Length == 1 && child.parent.name == "Model")
                report.Append(" [").Append(child.name).Append(' ').Append(child.position).Append(']');
        report.Append('\n');

        string path = Prefabs + "/" + name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return path;
    }

    /// <summary>Loads the finished file the way the mod does and lists what is really in it.</summary>
    private static void Verify(StringBuilder report)
    {
        AssetBundle bundle = AssetBundle.LoadFromMemory(File.ReadAllBytes("Out/" + BundleName));
        if (bundle == null)
        {
            report.Append("VERIFY failed: the bundle cannot be loaded\n");
            return;
        }
        GameObject[] prefabs = bundle.LoadAllAssets<GameObject>();
        int clips = 0, missing = 0;
        foreach (GameObject prefab in prefabs)
        {
            foreach (Animation animation in prefab.GetComponentsInChildren<Animation>(true)) clips += animation.GetClipCount();
            foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true)) if (renderer.sharedMaterial == null || renderer.sharedMaterial.mainTexture == null) missing++;
            foreach (MeshCollider collider in prefab.GetComponentsInChildren<MeshCollider>(true)) if (collider.sharedMesh == null || !collider.sharedMesh.isReadable) missing++;
        }
        report.Append("VERIFY prefabs ").Append(prefabs.Length).Append(" textures ").Append(bundle.LoadAllAssets<Texture2D>().Length).Append(" sounds ").Append(bundle.LoadAllAssets<AudioClip>().Length)
            .Append(" shaders ").Append(bundle.LoadAllAssets<Shader>().Count(x => x.isSupported))
            .Append(" clips ").Append(clips).Append(" missing references ").Append(missing).Append('\n');
        bundle.Unload(true);
    }
}
