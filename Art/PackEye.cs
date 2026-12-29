using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class PackEye {
    public static void Package() {
        const string path="Assets/Eye.shader";
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
        if(!shader||shader.name!="LittleOwl/First person"||ShaderUtil.ShaderHasError(shader))
            throw new System.Exception("Failed to import the view model shader");
        var settings=GraphicsSettings.GetRenderPipelineSettings<URPShaderStrippingSetting>();
        bool strip=settings.stripUnusedVariants;
        Directory.CreateDirectory("Packed");
        var def=new AssetBundleBuild{assetBundleName="owleye.bundle",assetNames=new[]{path}};
        AssetBundleManifest manifest;
        try{
            settings.stripUnusedVariants=false;
            manifest=BuildPipeline.BuildAssetBundles("Packed",new[]{def},
                BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode|
                BuildAssetBundleOptions.ForceRebuildAssetBundle,BuildTarget.StandaloneWindows64);
        }finally{settings.stripUnusedVariants=strip;}
        if(!manifest||manifest.GetAllAssetBundles().Length!=1||ShaderUtil.ShaderHasError(shader))
            throw new System.Exception("View model shader bundle failed");
        Debug.Log("OWL_EYE_READY "+shader.name);
    }
}
