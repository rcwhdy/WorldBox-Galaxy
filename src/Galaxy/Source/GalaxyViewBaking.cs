using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Galaxy
{
    internal static class PolarIce
    {
        // Sample the polar plane so the coastline joins across the date line.
        internal static Color Shade(Color color, int x, int y, int w, int h)
        {
            float d = (Math.Min(y,h-1-y)+.5f)/h;
            if (d >= .16f) return color;
            bool north = y >= h/2;
            float a = (x+.5f)*2*Mathf.PI/w;
            float u = d*Mathf.Cos(a), v = d*Mathf.Sin(a);
            float k = north ? 12f : 39f;
            float coast = Mathf.PerlinNoise(k+u*18,21+v*18)-.5f;
            float cracks = Mathf.PerlinNoise(9+u*83,k+v*83)-.5f;
            float edge = (north ? .087f : .121f) + coast*.066f + cracks*.024f;
            float cover = Mathf.SmoothStep(0,1,(edge-d+.012f)/.024f);
            Color snow = Color.Lerp(new Color(.54f,.81f,.94f), Color.white,
                Mathf.Clamp01(.28f+(edge-d)*10+cracks*.35f));
            return Color.Lerp(color,snow,cover);
        }
    }

    public partial class GalaxyView
    {
        // Workers only process copies of pixel and height data. Returned actions
        // upload textures on the main thread, at most one job per frame.
        private readonly LinkedList<Func<Action>> _pending = new LinkedList<Func<Action>>();
        private readonly List<Task<Action>> _running = new List<Task<Action>>();
        private CancellationTokenSource _cancel;
        private Texture2D _flatNormal;
        private bool _noiseReady;
        private readonly List<Renderer> _covered = new List<Renderer>();

        private void BeginBaking()
        {
            _cancel = new CancellationTokenSource();
            _noiseReady = false;
        }

        private void StopBaking()
        {
            if (_cancel != null) { _cancel.Cancel(); _cancel.Dispose(); _cancel = null; }
            _pending.Clear();
            _running.Clear();
            _covered.Clear();
            _flatNormal = null;
            _cloudNoiseTexture = null;
        }

        private void PumpBakes()
        {
            while (_running.Count < 3 && _pending.Count > 0)
            {
                var work = _pending.First.Value;
                _pending.RemoveFirst();
                _running.Add(Task.Run(work, _cancel.Token));
            }
            for (int i=0; i<_running.Count; i++)
            {
                var job = _running[i];
                if (!job.IsCompleted) continue;
                _running.RemoveAt(i);
                try { if (!job.IsCanceled) job.GetAwaiter().GetResult()(); }
                catch (Exception ex) { GalaxyLog.Warn("Planet detail: "+ex); }
                break;
            }
        }

        private Texture2D Upload(Color32[] pixels, int w, int h, bool linear=false)
        {
            var texture = Own(new Texture2D(w,h,TextureFormat.RGBA32,true,linear));
            GlobeMesh.Wrap(texture);
            texture.filterMode = FilterMode.Trilinear;
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        private void QueueSurface(PlanetData data, Texture2D surface, Material material,Color32[] source=null)
        {
            var p = data.RenderCopy();
            long seed = _save.seed;
            int sw = surface.width, sh = surface.height;
            int w = Math.Max(sw, Math.Min(1024, sw*2));
            int h = Mathf.RoundToInt(w*(float)sh/sw);
            bool exo=StarAtlas.SystemOf(p.id)>0 && !p.visited && source==null;
            Color32[] pixels = exo?null:source ?? surface.GetPixels32();
            if(exo){sw=p.Width;sh=p.Height;w=Math.Min(1024,sw*2);h=Mathf.RoundToInt(w*(float)sh/sw);}
            var height = PlanetRelief.CloudWorld(p) ? null : PlanetSnapshot.GetHeight(p);
            var token = _cancel.Token;
            Func<Action> work = () => {
                if(exo)pixels=ExoplanetColors.Make(p,seed);
                var atlas = PlanetNormalMap.Detail(p,pixels,sw,sh,w,h,seed,token);
                var normals = PlanetNormalMap.Normals(p,atlas,w,h,height,seed,token);
                return () => {
                    if (exo || w > sw) material.SetTexture("_MainTex",Upload(atlas,w,h));
                    material.SetTexture("_NormalMap",Upload(normals,w,h,true));
                };
            };
            if (p.id == GalaxyRuntime.LoadedPlanetId) _pending.AddFirst(work);
            else _pending.AddLast(work);
        }

        private void QueueClouds(PlanetData planet, PlanetCloudStyle style, Material mat, Renderer renderer, Material ground)
        {
            long seed = _save.seed;
            string id = planet.id;
            var token = _cancel.Token;
            if (_cloudNoiseTexture == null)
            {
                _cloudNoiseTexture = Own(new Texture3D(64,64,64,TextureFormat.RGBA32,false));
                _cloudNoiseTexture.wrapMode = TextureWrapMode.Repeat;
                _cloudNoiseTexture.filterMode = FilterMode.Trilinear;
                _pending.AddFirst(() => {
                    var pixels = PlanetClouds.CreateNoise(64,seed,token);
                    return () => {
                        _cloudNoiseTexture.SetPixels32(pixels);
                        _cloudNoiseTexture.Apply(false);
                        _noiseReady = true;
                        foreach (var item in _covered) item.enabled = true;
                    };
                });
            }
            mat.SetTexture("_CloudNoise",_cloudNoiseTexture);
            Func<Action> work = () => {
                var pixels = PlanetClouds.CreateCoverage(id,seed,512,256,style,token);
                return () => {
                    var weather = Upload(pixels,512,256);
                    mat.SetTexture("_CloudMap",weather);
                    if (id == "earth" && ground != null && ground.HasProperty("_WeatherShadow"))
                        ground.SetTexture("_WeatherShadow",weather);
                    _covered.Add(renderer);
                    renderer.enabled = _noiseReady;
                };
            };
            if (id == GalaxyRuntime.LoadedPlanetId) _pending.AddFirst(work);
            else _pending.AddLast(work);
        }
    }
}
