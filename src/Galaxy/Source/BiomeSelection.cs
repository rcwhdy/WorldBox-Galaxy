using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace Galaxy
{
    internal static class BiomeSelection
    {
        internal static HashSet<string> Load(string path)
        {
            if(!File.Exists(path))return new HashSet<string>();
            var ids=JsonConvert.DeserializeObject<string[]>(File.ReadAllText(path));
            if(ids==null)throw new InvalidDataException("Missing biome list");
            var result=new HashSet<string>(ids);
            result.RemoveWhere(string.IsNullOrWhiteSpace);
            return result;
        }

        internal static void Save(string path,HashSet<string> ids)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var sorted=new List<string>(ids);
            sorted.Sort(StringComparer.Ordinal);
            string temp=path+".tmp";
            File.WriteAllText(temp,JsonConvert.SerializeObject(sorted,Formatting.Indented));
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }

        // Repeated entries are the generator's weights. Only the menu deduplicates them.
        internal static List<T> Filter<T>(List<T> source,HashSet<string> blocked,Func<T,string> key)
        {
            if(blocked.Count==0)return source;
            var allowed=new List<T>(source.Count);
            foreach(var item in source)
                if(!blocked.Contains(key(item)))allowed.Add(item);
            return allowed;
        }
    }
}
