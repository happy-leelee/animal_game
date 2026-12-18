using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class FinalBirdTexturesInstaller
{
    private const string CompletionKey = "WildlifeSlice.FinalBirdTextures.20261217.v1";
    static FinalBirdTexturesInstaller() => EditorApplication.delayCall += Install;

    private static void Install()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += Install; return; }
        if (EditorPrefs.GetInt(CompletionKey, 0) != 0) return;
        try
        {
            ConfigureTexture("Assets/Models/Donggo/nuthatch_basecolor.png", TextureImporterType.Default, true);
            ConfigureTexture("Assets/Models/Donggo/nuthatch_metallic.png", TextureImporterType.Default, false);
            ConfigureTexture("Assets/Models/Donggo/nuthatch_normal.png", TextureImporterType.NormalMap, false);
            ConfigureTexture("Assets/Models/Donggo/nuthatch_roughness.png", TextureImporterType.Default, false);
            ConfigureTexture("Assets/Models/VariedTit/Varied_Tit_BaseColor.png", TextureImporterType.Default, true);
            ConfigureTexture("Assets/Models/VariedTit/Varied_Tit_Metallic.png", TextureImporterType.Default, false);
            ConfigureTexture("Assets/Models/VariedTit/Varied_Tit_Normal.png", TextureImporterType.NormalMap, false);
            ConfigureTexture("Assets/Models/VariedTit/Varied_Tit_Roughness.png", TextureImporterType.Default, false);
            ConfigureTexture("Assets/Models/Woodpecker/Woodpecker_BaseColor.png", TextureImporterType.Default, true);
            ConfigureTexture("Assets/Models/Woodpecker/Woodpecker_Metallic.png", TextureImporterType.Default, false);
            ConfigureTexture("Assets/Models/Woodpecker/Woodpecker_Normal.png", TextureImporterType.NormalMap, false);
            ConfigureTexture("Assets/Models/Woodpecker/Woodpecker_Roughness.png", TextureImporterType.Default, false);
            ConfigureTexture("Assets/Models/Woodpecker/Woodpecker_MetallicSmoothness_Unity.png", TextureImporterType.Default, false);
            AssetDatabase.Refresh();
            Texture2D nuthatchPacked = Pack("Assets/Models/Donggo/nuthatch_metallic.png", "Assets/Models/Donggo/nuthatch_roughness.png", "Assets/Models/Donggo/nuthatch_MetallicSmoothness_Unity.png");
            Texture2D variedPacked = Pack("Assets/Models/VariedTit/Varied_Tit_Metallic.png", "Assets/Models/VariedTit/Varied_Tit_Roughness.png", "Assets/Models/VariedTit/Varied_Tit_MetallicSmoothness_Unity.png");
            AssetDatabase.Refresh();
            ConfigureTexture("Assets/Models/Donggo/nuthatch_MetallicSmoothness_Unity.png", TextureImporterType.Default, false);
            ConfigureTexture("Assets/Models/VariedTit/Varied_Tit_MetallicSmoothness_Unity.png", TextureImporterType.Default, false);
            AssetDatabase.Refresh();
            SetMaterial("Assets/Models/Donggo/M_Donggo_Nuthatch.mat", "Assets/Models/Donggo/nuthatch_basecolor.png", "Assets/Models/Donggo/nuthatch_normal.png", "Assets/Models/Donggo/nuthatch_MetallicSmoothness_Unity.png");
            SetMaterial("Assets/Resources/M_VariedTit_Body.mat", "Assets/Models/VariedTit/Varied_Tit_BaseColor.png", "Assets/Models/VariedTit/Varied_Tit_Normal.png", "Assets/Models/VariedTit/Varied_Tit_MetallicSmoothness_Unity.png");
            SetMaterial("Assets/Resources/M_Woodpecker_Body.mat", "Assets/Models/Woodpecker/Woodpecker_BaseColor.png", "Assets/Models/Woodpecker/Woodpecker_Normal.png", "Assets/Models/Woodpecker/Woodpecker_MetallicSmoothness_Unity.png");
            foreach (string guid in AssetDatabase.FindAssets("M_NuthatchTrunk t:Material", new[] { "Assets/Models/nuthatch/Materials" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                SetMaterial(path, "Assets/Models/Donggo/nuthatch_basecolor.png", "Assets/Models/Donggo/nuthatch_normal.png", "Assets/Models/Donggo/nuthatch_MetallicSmoothness_Unity.png");
            }
            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(CompletionKey, 1);
            Debug.Log("Installed final bird textures and packed roughness/smoothness maps.");
        }
        catch (Exception exception) { Debug.LogException(exception); }
    }

    private static void ConfigureTexture(string path, TextureImporterType type, bool srgb)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        bool changed = importer.textureType != type || importer.sRGBTexture != srgb || importer.isReadable;
        importer.textureType = type;
        importer.sRGBTexture = srgb;
        importer.isReadable = false;
        if (changed) importer.SaveAndReimport();
    }

    private static Color32[] ReadPixels(string path, out int width, out int height)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new FileNotFoundException("Texture not imported", path);
        if (!importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        width = texture.width; height = texture.height;
        return texture.GetPixels32();
    }

    private static Texture2D Pack(string metallicPath, string roughnessPath, string outputPath)
    {
        int width, height, roughWidth, roughHeight;
        Color32[] metal = ReadPixels(metallicPath, out width, out height);
        Color32[] rough = ReadPixels(roughnessPath, out roughWidth, out roughHeight);
        if (width != roughWidth || height != roughHeight) throw new InvalidOperationException("Metallic and roughness map sizes differ: " + outputPath);
        var packed = new Color32[metal.Length];
        for (int i = 0; i < packed.Length; i++) packed[i] = new Color32(metal[i].r, metal[i].r, metal[i].r, (byte)(255 - rough[i].r));
        var image = new Texture2D(width, height, TextureFormat.RGBA32, true, true);
        image.SetPixels32(packed); image.Apply(true, false);
        string absolute = Path.GetFullPath(Path.Combine(Application.dataPath, "..", outputPath));
        File.WriteAllBytes(absolute, image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);
        ConfigureTexture(metallicPath, TextureImporterType.Default, false);
        ConfigureTexture(roughnessPath, TextureImporterType.Default, false);
        AssetDatabase.ImportAsset(outputPath, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outputPath);
    }

    private static void SetMaterial(string materialPath, string basePath, string normalPath, string metallicPath)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null) return;
        Texture baseMap = AssetDatabase.LoadAssetAtPath<Texture>(basePath);
        Texture normal = AssetDatabase.LoadAssetAtPath<Texture>(normalPath);
        Texture metallic = AssetDatabase.LoadAssetAtPath<Texture>(metallicPath);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", baseMap);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", baseMap);
        if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
        if (material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", metallic);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 1f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 1f);
        material.EnableKeyword("_NORMALMAP"); material.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(material);
    }
}
