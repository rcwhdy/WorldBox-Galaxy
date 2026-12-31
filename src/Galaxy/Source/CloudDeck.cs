using System;
using UnityEngine;

namespace Galaxy
{
    // A single deforming sheet behind the actors. No per-tile GameObjects.
    internal sealed class CloudDeck : IDisposable
    {
        private const int Grid = 64;
        private readonly Vector2[] uv = new Vector2[(Grid+1)*(Grid+1)];
        private GameObject root;
        private Material material;
        private Texture2D texture;
        private Mesh mesh;
        private readonly bool tilted;
        private double last = -1;
        public Color32[] Pixels { get; private set; }

        internal CloudDeck(PlanetData planet, long seed)
        {
            try
            {
                int width = planet.Width, height = planet.Height;
                tilted = planet.id == "uranus";
                Pixels = Paint(planet, seed);
                texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                texture.SetPixels32(Pixels);
                texture.Apply(true, true);
                root = new GameObject("Galaxy atmosphere");
                var layer = MapBox.instance.world_layer.sprRnd;
                root.layer = layer.gameObject.layer;
                root.transform.position = new Vector3(0, 0, layer.transform.position.z);
                mesh = new Mesh();
                Vector3[] vertices = new Vector3[uv.Length];
                Color32[] opacity = new Color32[uv.Length];
                int[] triangles = new int[Grid*Grid*6];
                int k = 0;
                for (int j=0; j<=Grid; j++)
                for (int i=0; i<=Grid; i++)
                {
                    int a = j*(Grid+1)+i;
                    vertices[a] = new Vector3(width*i/(float)Grid, height*j/(float)Grid, 0);
                    int border = Math.Min(Math.Min(i,j), Math.Min(Grid-i,Grid-j));
                    opacity[a] = new Color32(255,255,255,(byte)(255*Mathf.SmoothStep(0,1,border/3f)));
                    if (i==Grid || j==Grid) continue;
                    int b=a+Grid+1;
                    triangles[k++]=a; triangles[k++]=b; triangles[k++]=a+1;
                    triangles[k++]=a+1; triangles[k++]=b; triangles[k++]=b+1;
                }
                mesh.MarkDynamic();
                mesh.vertices = vertices;
                mesh.colors32 = opacity;
                mesh.triangles = triangles;
                mesh.RecalculateBounds();
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sortingLayerID = layer.sortingLayerID;
                renderer.sortingOrder = layer.sortingOrder-1;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                material = new Material(Shader.Find("Sprites/Default"));
                material.mainTexture = texture;
                renderer.sharedMaterial = material;
                Animate(0, 0);
            }
            catch { Dispose(); throw; }
        }

        public void Animate(double clock, float night)
        {
            material.color = Color.Lerp(Color.white, new Color(0.22f,0.20f,0.32f), night);
            if (Math.Abs(clock-last)<0.03) return;
            last = clock;
            float t = (float)(clock % (Math.PI*2000));
            for (int j=0; j<=Grid; j++)
            for (int i=0; i<=Grid; i++)
            {
                float x=i/(float)Grid, y=j/(float)Grid;
                float u=tilted ? y : x, v=tilted ? x : y;
                float drift=0.018f*Mathf.Sin(t*0.37f+v*29f)+0.008f*Mathf.Sin(v*55f-t*0.69f);
                float wave=0.0035f*Mathf.Sin(u*29f+t*0.55f+v*15f);
                u+=drift*4*u*(1-u);
                v+=wave*4*v*(1-v);
                uv[j*(Grid+1)+i]=tilted ? new Vector2(v,u) : new Vector2(u,v);
            }
            mesh.uv=uv;
        }

        private static Color Tint(Ground zone, string id)
        {
            switch(zone)
            {
                case Ground.Cinder: return new Color32(159,53,33,255);
                case Ground.Rust: return new Color32(217,106,61,255);
                case Ground.Sand: return new Color32(255,233,194,255);
                case Ground.Dust: return new Color32(231,195,143,255);
                case Ground.Dune: return id=="saturn" ? new Color32(207,162,91,255) : new Color32(181,117,79,255);
                case Ground.Rock: return new Color32(173,143,123,255);
                case Ground.Basalt: return new Color32(96,96,86,255);
                case Ground.Snow: return new Color32(219,240,252,255);
                case Ground.Crystal: return new Color32(148,223,218,255);
                case Ground.Cyan: return new Color32(112,201,208,255);
                case Ground.Sea: return new Color32(23,42,102,255);
                case Ground.Shelf: return id=="uranus" ? new Color32(60,151,171,255) : new Color32(38,83,175,255);
                case Ground.Lagoon: return id=="uranus" ? new Color32(103,190,204,255) : new Color32(64,125,214,255);
                case Ground.Frost: return id=="uranus" ? new Color32(168,227,232,255) : new Color32(126,175,239,255);
                default: return new Color32(189,219,255,255);
            }
        }

        internal static Color32[] Paint(PlanetData planet, long seed)
        {
            int width = planet.Width, height = planet.Height;
            Ground[] zones = PlanetRelief.Generate(seed,planet);
            Color[] field = new Color[zones.Length], temp = new Color[zones.Length];
            for(int i=0;i<field.Length;i++) field[i]=Tint(zones[i],planet.id);
            // Feather the atmospheric fronts without blurring away small vortices.
            for(int pass=0;pass<3;pass++)
            {
                for(int y=0;y<height;y++)
                for(int x=0;x<width;x++)
                {
                    int a=y*width+x;
                    temp[a]=(field[a]*2+field[y*width+(x+width-2)%width]+field[y*width+(x+2)%width])*0.25f;
                }
                for(int y=0;y<height;y++)
                for(int x=0;x<width;x++)
                {
                    int a=y*width+x;
                    field[a]=(temp[a]*2+temp[a-width*Math.Min(y,2)]+temp[a+width*Math.Min(height-1-y,2)])*0.25f;
                }
            }
            Color32[] pixels=new Color32[field.Length];
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                float u=x/(float)width, v=y/(float)height;
                float noise=Mathf.PerlinNoise(u*23+9,v*23+4)-0.5f;
                float fine=Mathf.PerlinNoise(u*85f,v*85f)-0.5f;
                float haze=noise+0.45f*fine;
                int sx=(x+(int)(haze*9)+width)%width;
                int sy=Mathf.Clamp(y+(int)(haze*6),0,height-1);
                Color c=field[sy*width+sx]*(1+0.22f*haze);
                c.a=1;
                pixels[y*width+x]=c;
            }
            return pixels;
        }

        public void Dispose()
        {
            if (root != null) { root.SetActive(false); UnityEngine.Object.Destroy(root); }
            if (material != null) UnityEngine.Object.Destroy(material);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (texture != null) UnityEngine.Object.Destroy(texture);
        }
    }
}
