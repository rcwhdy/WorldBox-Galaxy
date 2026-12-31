using UnityEngine;
using System.Collections.Generic;
using System.IO;
namespace Galaxy
{
    public partial class GalaxyView
    {
        sealed class Hull
        {
            public Mesh mesh;
            public Vector3[] ports;
            public List<Material> paints=new List<Material>();
        }
        readonly Dictionary<string,Hull> hulls=new Dictionary<string,Hull>();
        bool FitHull(GameObject root,string kind,Material stripe)
        {
            if(kind!="Satellite" && kind!="Station" && kind!="Collector" && kind!="Crewed" && kind!="Probe" && kind!="Launch" && !SpacecraftKind.Weapon(kind) && kind!="FlightShell" && kind!="FlightMissile" && !SpacecraftKind.Warship(kind) && !SpacecraftKind.Transport(kind))return false;
            try{
                Hull h;
                if(!hulls.TryGetValue(kind,out h) || h.mesh==null){
                    h=new Hull();
                    var path=Path.Combine(GalaxyMod.Instance.GetDeclaration().FolderPath,"Orbit",kind+".meshbin");
                    var bytes=File.ReadAllBytes(path);
                    if(bytes.Length==0 || bytes.Length%39!=0 || bytes.Length>39*21000)return false;
                    var groups=new Dictionary<Color32,List<int>>();
                    var points=new List<Vector3>();
                    using(var reader=new BinaryReader(new MemoryStream(bytes))){
                        while(reader.BaseStream.Position<bytes.Length){
                            var color=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),255);
                            List<int> ids;
                            if(!groups.TryGetValue(color,out ids))groups[color]=ids=new List<int>();
                            for(int i=0;i<3;i++){
                                ids.Add(points.Count);
                                points.Add(new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()));
                            }
                        }
                    }
                    var mesh=h.mesh=Own(new Mesh());
                    mesh.name="Orbit_"+kind;
                    mesh.SetVertices(points);
                    mesh.subMeshCount=groups.Count;
                    foreach(var group in groups){
                        mesh.SetTriangles(group.Value,h.paints.Count);
                        var c=group.Key;
                        if(c.r==98 && c.g==112){h.paints.Add(null);continue;}
                        var paint=CraftMaterial(c);
                        paint.EnableKeyword("_EMISSION");
                        paint.SetColor("_EmissionColor",(Color)c*(c.b==255 || c.r==255?1.25f:.38f));
                        h.paints.Add(paint);
                    }
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    if(SpacecraftKind.Weapon(kind)){
                        using(var reader=new BinaryReader(File.OpenRead(Path.ChangeExtension(path,".ports")))){
                            h.ports=new Vector3[kind==SpacecraftKind.Cannon?1:4];
                            for(int i=0;i<h.ports.Length;i++)
                                h.ports[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle())*.155f;
                        }
                    }
                    hulls[kind]=h;
                }
                var go=new GameObject(kind);
                go.transform.SetParent(root.transform,false);
                go.transform.localRotation=SpacecraftKind.Weapon(kind) || SpacecraftKind.Warship(kind) || SpacecraftKind.Transport(kind) || kind.StartsWith("Flight")?Quaternion.identity:kind=="Launch"?Quaternion.Euler(-90,0,0):Quaternion.Euler(-30,22,0);
                go.transform.localScale=Vector3.one*(kind=="Launch"?.12f:.155f);
                go.AddComponent<MeshFilter>().sharedMesh=h.mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                var mats=h.paints.ToArray();
                for(int j=0;j<mats.Length;j++)if(mats[j]==null)mats[j]=stripe;
                renderer.sharedMaterials=mats;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                return true;
            }catch(System.Exception ex){GalaxyLog.Warn("Hull "+kind+": "+ex.Message);return false;}
        }
    }
}
