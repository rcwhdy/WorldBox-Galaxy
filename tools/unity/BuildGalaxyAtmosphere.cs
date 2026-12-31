using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class BuildGalaxyAtmosphere
{
    // Continuous directional noise sampled at cubemap texel centres.
    static float Noise(Vector3 p)
    {
        return (Mathf.PerlinNoise(p.x+17,p.y+21)+Mathf.PerlinNoise(p.y+73,p.z+41)
            +Mathf.PerlinNoise(p.z+31,p.x+63)-1.5f)*2.4f;
    }

    static float Fbm(Vector3 p, int count)
    {
        float sum=0, weight=.67f;
        for(int i=0;i<count;i++)
        {
            sum+=Noise(p)*weight;
            p=new Vector3(p.z,p.x,p.y)*2.04f+new Vector3(7,1,3);
            weight*=.62f;
        }
        return sum;
    }

    static Color Nebula(Vector3 d)
    {
        float warp=Fbm(d*3.4f,8);
        float dust=Fbm(d*17,7);
        float fine=Fbm(d*74,5);
        float t=Vector3.Dot(d,new Vector3(.52f,.83f,.18f))+.066f*warp+.025f*dust;
        float lane=t+.026f*dust+.011f*fine;
        float band=Mathf.Exp(-t*t*18);
        float extinction=1-.94f*Mathf.Exp(-lane*lane*260);
        float a=band*extinction*Mathf.Exp(.78f*warp+.61f*dust+.24f*fine);
        float hot=Mathf.Clamp01(.34f+.52f*d.x-.19f*d.z+.23f*warp);
        Color hue=Color.Lerp(new Color(.046f,.151f,.224f),new Color(.29f,.104f,.067f),hot);
        Color c=new Color(.006f,.012f,.032f)+hue*(a*.83f)
            +new Color(.099f,.046f,.14f)*Mathf.Exp(-9*(t+.22f)*(t+.22f))*Mathf.Max(0,warp+.24f)
            +new Color(.046f,.064f,.071f)*Mathf.Min(4,a*a*.23f);
        return new Color(c.r/(1+c.r),c.g/(1+c.g),c.b/(1+c.b),1);
    }

    static void BakeSky()
    {
        const int n=1024;
        var cube=new Cubemap(n,TextureFormat.RGBA32,true);
        cube.name="GalaxyNebula";
        cube.wrapMode=TextureWrapMode.Clamp;
        cube.filterMode=FilterMode.Trilinear;
        for(int face=0;face<6;face++)
        {
            var pixels=new Color[n*n];
            System.Threading.Tasks.Parallel.For(0,n,y=>{
                float v=2*(y+.5f)/n-1;
                for(int x=0;x<n;x++)
                {
                    float u=2*(x+.5f)/n-1;
                    Vector3 dir;
                    switch(face)
                    {
                        case 0: dir=new Vector3(1,-v,-u); break;
                        case 1: dir=new Vector3(-1,-v,u); break;
                        case 2: dir=new Vector3(u,1,v); break;
                        case 3: dir=new Vector3(u,-1,-v); break;
                        case 4: dir=new Vector3(u,-v,1); break;
                        default: dir=new Vector3(-u,-v,-1); break;
                    }
                    pixels[y*n+x]=Nebula(dir.normalized);
                }
            });
            cube.SetPixels(pixels,(CubemapFace)face);
        }
        cube.Apply(true,true);
        AssetDatabase.CreateAsset(cube,"Assets/GalaxyNebula.asset");
        AssetDatabase.SaveAssets();
    }

    public static void Build()
    {
        string project = Directory.GetParent(Application.dataPath).FullName;
        string output = Path.Combine(project, "BuildOutput");
        Directory.CreateDirectory(output);
        AssetDatabase.Refresh();

        string[] shaderPaths =
        {
            "Assets/Shaders/GalaxyAtmosphere.shader",
            "Assets/Shaders/GalaxyAtmosphereLut.shader",
            "Assets/Shaders/GalaxyPlanetSurface.shader",
            "Assets/Shaders/GalaxyClouds.shader",
            "Assets/Shaders/GalaxySun.shader", "Assets/Shaders/GalaxySkybox.shader"
        };
        foreach (string shaderPath in shaderPaths)
        {
            AssetDatabase.ImportAsset(shaderPath, ImportAssetOptions.ForceUpdate);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shader == null)
            {
                throw new Exception(shaderPath + " failed to import");
            }
            if (ShaderUtil.ShaderHasError(shader))
            {
                string details = "";
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader))
                {
                    details += message.file + "(" + message.line + "): " +
                        message.message + "\n";
                }
                throw new Exception(shaderPath + " failed to compile:\n" + details);
            }
        }

        BakeSky();
        Array.Resize(ref shaderPaths,shaderPaths.Length+1);
        shaderPaths[shaderPaths.Length-1]="Assets/GalaxyNebula.asset";
        AssetBundleBuild build = new AssetBundleBuild
        {
            assetBundleName = "galaxy_atmosphere.bundle",
            assetNames = shaderPaths
        };
        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
            output,
            new[] { build },
            BuildAssetBundleOptions.None,
            BuildTarget.StandaloneWindows64);
        if (manifest == null)
        {
            throw new Exception("BuildAssetBundles returned no manifest");
        }
        Debug.Log("Galaxy atmosphere bundle built: " +
            Path.Combine(output, "galaxy_atmosphere.bundle"));
    }
}


