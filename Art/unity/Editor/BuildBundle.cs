using System.Collections.Generic;
using System.IO;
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
        ImportTextures();
        Material material = CreateMaterial();
        var assets = new List<string>();
        var report = new StringBuilder();
        foreach (string file in Directory.GetFiles(Models, "*.fbx")) assets.Add(CreatePrefab(file.Replace('\\', '/'), material, report));
        foreach (string file in Directory.GetFiles(Models, "*_icon.png")) assets.Add(file.Replace('\\', '/'));
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory("Out");
        var build = new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets.ToArray() };
        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles("Out", new[] { build }, BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
        report.Append("BUNDLE ").Append(manifest != null ? "ok" : "FAILED").Append('\n');
        Verify(report);
        File.WriteAllText("Out/report.txt", report.ToString());
        if (manifest == null) EditorApplication.Exit(1);
    }

    private static void ImportTextures()
    {
        foreach (string file in Directory.GetFiles(Models, "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
            bool icon = file.EndsWith("_icon.png");
            importer.textureType = icon ? TextureImporterType.Sprite : TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.isReadable = icon;
            importer.alphaIsTransparency = icon;
            importer.filterMode = icon ? FilterMode.Bilinear : FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }

    private static Material CreateMaterial()
    {
        var material = new Material(Shader.Find("Standard")) { name = "TDPalette", enableInstancing = true };
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Models + "/td_palette.png");
        material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Models + "/td_glow.png"));
        material.SetColor("_EmissionColor", Color.white * 1.2f);
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        material.SetFloat("_Glossiness", 0.15f);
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
        foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen = true;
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
        report.Append("VERIFY prefabs ").Append(prefabs.Length).Append(" sprites ").Append(bundle.LoadAllAssets<Sprite>().Length)
            .Append(" clips ").Append(clips).Append(" missing references ").Append(missing).Append('\n');
        bundle.Unload(true);
    }
}
