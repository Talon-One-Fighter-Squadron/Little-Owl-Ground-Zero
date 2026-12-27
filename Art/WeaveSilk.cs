using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Rendering;
using System.Collections.Generic;
public sealed class CheckSilk : IPreprocessShaders {
    public int callbackOrder=>int.MaxValue;
    internal static readonly HashSet<string> instanced=new HashSet<string>();
    public void OnProcessShader(Shader shader,ShaderSnippetData pass,IList<ShaderCompilerData> variants){
        bool rig=shader.name=="LittleOwl/Field equipment";
        if(!rig&&shader.name!="LittleOwl/Round canopy"||pass.shaderType!=ShaderType.Vertex)return;
        if(variants.Any(v=>v.shaderKeywordSet.GetShaderKeywords().Any(k=>k.name=="INSTANCING_ON"))){
            instanced.Add((rig?"rig/":"")+pass.passName);
            Debug.Log("OWL_INSTANCED "+pass.passName);
        }
    }
}
public static class WeaveSilk {
    public static void Package(){
        const string source="Assets/Silk.shader";
        AssetDatabase.ImportAsset(source,ImportAssetOptions.ForceSynchronousImport);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(source);
        if(!shader||ShaderUtil.ShaderHasError(shader))throw new System.Exception("Check silk shader");
        var m=new Material(shader){enableInstancing=true};
        const string path="Assets/Silk.mat";
        if(!AssetDatabase.LoadAssetAtPath<Material>(path)) AssetDatabase.CreateAsset(m,path);AssetDatabase.SaveAssets();
        const string shadow="Assets/Contact.shader";
        AssetDatabase.ImportAsset(shadow,ImportAssetOptions.ForceSynchronousImport);
        var foot=AssetDatabase.LoadAssetAtPath<Shader>(shadow);
        if(!foot||ShaderUtil.ShaderHasError(foot))throw new System.Exception("Check contacts");
        const string kit="Assets/Field.shader",kitMaterial="Assets/Field.mat";
        AssetDatabase.ImportAsset(kit,ImportAssetOptions.ForceSynchronousImport);
        var field=AssetDatabase.LoadAssetAtPath<Shader>(kit);
        if(!field||ShaderUtil.ShaderHasError(field))throw new System.Exception("Check field shader");
        if(!AssetDatabase.LoadAssetAtPath<Material>(kitMaterial))
            AssetDatabase.CreateAsset(new Material(field){enableInstancing=true},kitMaterial);
        AssetDatabase.SaveAssets();
        var def=new AssetBundleBuild{assetBundleName="owlsilk.bundle",assetNames=new[]{source,path,shadow,kit,kitMaterial}};
        Directory.CreateDirectory("Packed");
        // The local editor uses Forward+. Keep deferred variants for players using other URP renderers.
        var strip=UnityEngine.Rendering.GraphicsSettings.GetRenderPipelineSettings<UnityEngine.Rendering.Universal.URPShaderStrippingSetting>();
        bool before=strip.stripUnusedVariants;
        AssetBundleManifest manifest;
        try{
            strip.stripUnusedVariants=false;
            manifest=BuildPipeline.BuildAssetBundles("Packed",new[]{def},
            BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode|BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);
        }finally{strip.stripUnusedVariants=before;}
        if(!manifest||ShaderUtil.ShaderHasError(field)||ShaderUtil.ShaderHasError(foot)||ShaderUtil.ShaderHasError(shader)||manifest.GetAllAssetBundles().Length!=1)
            throw new System.Exception("Rendering asset failed");
        foreach(var pass in new[]{"Shell","ShadowCaster","DepthNormals","DepthOnly","rig/Forward","rig/GBuffer","rig/ShadowCaster","rig/DepthNormals","rig/DepthOnly"})
            if(!CheckSilk.instanced.Contains(pass))throw new System.Exception("Lost instancing variant in "+pass);
        Debug.Log("OWL_SILK_READY "+shader.name);
    }
}

