using UnityEngine;

namespace Galaxy
{
    internal static class GlobeMesh
    {
        // Equirectangular projection. Duplicate both sides of the date line
        // so interpolation never crosses the middle of the atlas at the seam.
        public static Mesh Create()
        {
            const int columns = 96, rows = 48, stride = columns + 1;
            var points = new Vector3[stride*(rows+1)];
            var normals = new Vector3[points.Length];
            var tangents = new Vector4[points.Length];
            var uv = new Vector2[points.Length];
            var indices = new int[6*columns*(rows-1)];
            int k = 0;
            for (int j=0; j<=rows; j++)
            {
                float v = j/(float)rows;
                float latitude = (v-0.5f)*Mathf.PI;
                float radius = j==0 || j==rows ? 0f : Mathf.Cos(latitude);
                for (int i=0; i<=columns; i++)
                {
                    float u = i/(float)columns;
                    float longitude = ((i==columns ? 0f : u)-0.5f)*2*Mathf.PI;
                    int a = j*stride+i;
                    Vector3 normal = new Vector3(radius*Mathf.Sin(longitude), Mathf.Sin(latitude),
                        -radius*Mathf.Cos(longitude));
                    normals[a] = normal;
                    points[a] = normal*0.5f;
                    uv[a] = new Vector2(u,v);
                    // Eastward tangent. The -1 sign makes
                    // cross(normal, tangent) * w point north (+v), matching
                    // the terrain normal maps generated from map rows.
                    tangents[a] = new Vector4(Mathf.Cos(longitude), 0f,
                        Mathf.Sin(longitude), -1f);
                    if (i==columns || j==rows) continue;
                    if (j>0)
                    {
                        indices[k++]=a; indices[k++]=a+stride; indices[k++]=a+1;
                    }
                    if (j<rows-1)
                    {
                        indices[k++]=a+1; indices[k++]=a+stride; indices[k++]=a+stride+1;
                    }
                }
            }
            Mesh mesh = new Mesh { name = "Galaxy longitude latitude" };
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void Wrap(Texture2D texture)
        {
            texture.wrapModeU = TextureWrapMode.Repeat;
            texture.wrapModeV = TextureWrapMode.Clamp;
        }

        // Depth writing prevents the back hemisphere bleeding through at rest.
        public static Material MaterialFor(Texture2D surface)
        {
            Shader shader = Shader.Find("Legacy Shaders/Diffuse");
            if (shader == null || !shader.isSupported) shader = Shader.Find("Sprites/Default");
            return new Material(shader) { mainTexture = surface, color = Color.white };
        }
    }
}
