using System.IO;
using NeoModLoader.api;
using NeoModLoader.utils;
using UnityEngine;

namespace Galaxy
{
    public partial class GalaxyView
    {
        private Transform _vault;

        private Texture2D LoadArt(string file)
        {
            Texture2D texture = null;
            try
            {
                var declaration = GalaxyMod.Instance.GetDeclaration();
                var path = Path.Combine(declaration.FolderPath, "SpaceArt", file);
                var data = File.ReadAllBytes(path);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!texture.LoadImage(data, true)) throw new IOException("Invalid image");
                texture.name = file;
                texture.wrapModeV = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                return texture;
            }
            catch (System.Exception ex)
            {
                if (texture != null) Destroy(texture);
                GalaxyLog.Error(file + " using fallback: " + ex.Message);
                return null;
            }
        }

        private void LateUpdate()
        {
            if (!Active || _camera == null) return;
            SuppressMapNames();
            if (_vault != null) _vault.position = _camera.transform.position;
            foreach(var sun in _suns)if(sun!=null)
                sun.transform.localRotation = Quaternion.Euler(0, Time.unscaledTime * 1.6f, 0);
            float distance = Vector3.Distance(_camera.transform.localPosition,
                InFlight && _home != null ? _home.go.transform.localPosition : _target);
            float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(8, 62, distance));
            float width = Mathf.Clamp(distance * .95f / Mathf.Max(1, _camera.pixelHeight), .009f, .35f);
            for (int i = 0; i < _orbits.Count; i++)
            {
                var line = _orbits[i];
                bool focus = _planets[i] == _selected;
                line.widthMultiplier = width * (focus ? 1.5f : 1f);
                line.startColor = line.endColor = focus
                    ? new Color(.35f,.88f,1f,.52f*fade)
                    : new Color(.52f,.73f,1f,.23f*fade);
            }
        }

        // A flat annulus seen edge-on collapses naturally to a thin line.
        private void BuildRings(Transform planet)
        {
            const int steps = 192, samples = 512;
            var points = new Vector3[2*(steps+1)];
            var uv = new Vector2[points.Length];
            var indices = new int[steps*6];
            for (int i=0; i<=steps; i++)
            {
                float a = i * (2*Mathf.PI/steps);
                var dir = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                int k = 2*i;
                points[k] = dir*.61f;
                points[k+1] = dir*1.13f;
                uv[k] = Vector2.zero;
                uv[k+1] = Vector2.right;
                if (i == steps) break;
                int j = 6*i;
                indices[j]=k; indices[j+1]=k+1; indices[j+2]=k+2;
                indices[j+3]=k+2; indices[j+4]=k+1; indices[j+5]=k+3;
            }
            var mesh = Own(new Mesh { name="Ice rings" });
            mesh.vertices=points;
            mesh.uv=uv;
            mesh.triangles=indices;
            var strip = Own(new Texture2D(samples,1,TextureFormat.RGBA32,true));
            strip.wrapMode=TextureWrapMode.Clamp;
            var rng = new System.Random(79);
            for (int i=0; i<samples; i++)
            {
                float t=i/(float)samples;
                float density = t<.26f ? .26f : t<.67f ? .94f : t<.716f ? .035f : t<.94f ? .66f : .1f;
                if (t>.87f && t<.882f) density=.04f;
                float grain = .62f+.25f*Mathf.Sin(97*t)+.25f*(float)rng.NextDouble();
                var c = Color.Lerp(new Color(.55f,.48f,.43f),new Color(1,.93f,.79f),grain);
                c.a = density * Mathf.Clamp01(grain+.12f) * Mathf.Clamp01(t*12);
                strip.SetPixel(i,0,c);
            }
            strip.Apply(true,true);
            var ring = new GameObject("Ice rings");
            ring.transform.SetParent(planet,false);
            ring.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mat = Own(new Material(Shader.Find("Sprites/Default")));
            mat.mainTexture=strip;
            mat.renderQueue=2990;
            ring.AddComponent<MeshRenderer>().sharedMaterial=mat;
            SetLayer(ring);
        }
    }
}
