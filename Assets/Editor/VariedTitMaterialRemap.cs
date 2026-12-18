using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class VariedTitMaterialRemap
{
    private const string ModelPath = "Assets/Models/VariedTit/Varied Tit-v4.fbx";
    private const string MaterialPath = "Assets/Resources/M_VariedTit_Body.mat";

    static VariedTitMaterialRemap()
    {
        EditorApplication.delayCall += ApplyIfNeeded;
    }

    [MenuItem("Resolution/Apply Varied Tit Texture")]
    private static void ApplyIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        Material target = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (importer == null || target == null) return;

        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
        List<string> sourceMaterialNames = assets.OfType<Material>().Select(material => material.name).Distinct().ToList();
        if (sourceMaterialNames.Count == 0)
            sourceMaterialNames.AddRange(new[] { "Material", "Varied Tit-v4", "Varied_Tit" });

        Dictionary<AssetImporter.SourceAssetIdentifier, Object> existing = importer.GetExternalObjectMap();
        bool changed = false;
        foreach (string sourceName in sourceMaterialNames)
        {
            var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceName);
            if (existing.TryGetValue(key, out Object current) && current == target) continue;
            importer.AddRemap(key, target);
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
            Debug.Log("Varied Tit FBX now uses M_VariedTit_Body.");
        }
    }

}
