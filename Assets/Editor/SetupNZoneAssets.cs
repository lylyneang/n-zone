// N Zone — SetupNZoneAssets.cs (editor only)
// Creates the Resources material that carries the tiny NZone/Diffuse
// shader into every build. Runtime code clones it per colour (see
// NZoneMaterials). Run once after adding the shader, and commit the
// generated Assets/Resources/NZoneDiffuse.mat:
//   Unity -batchmode -nographics -quit -projectPath <project>
//         -executeMethod SetupNZoneAssets.CreateAssets -logFile <log>
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SetupNZoneAssets
{
    public static void CreateAssets()
    {
        var shader = Shader.Find("NZone/Diffuse");
        if (shader == null)
        {
            Debug.LogError("SetupNZoneAssets: shader NZone/Diffuse not found");
            EditorApplication.Exit(1);
            return;
        }
        Directory.CreateDirectory("Assets/Resources");
        const string path = "Assets/Resources/NZoneDiffuse.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { color = Color.white };
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("SetupNZoneAssets: " + path + " ready (shader " + shader.name + ")");
    }
}
