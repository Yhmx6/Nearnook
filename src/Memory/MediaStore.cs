using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal static class MediaStore
    {
        const string Prefix = "media:";
        static readonly Regex Name = new Regex(@"\Amedia:([a-f0-9]{64}\.jpg)\z", RegexOptions.CultureInvariant);
        internal static string FileName(string value)
        {
            if (value == null || !value.StartsWith(Prefix,StringComparison.Ordinal)) return null;
            var match = Name.Match(value);
            if (!match.Success) throw new InvalidDataException("图片引用格式无效。");
            return match.Groups[1].Value;
        }
        internal static byte[] Bytes(string value, string storePath)
        {
            var name=FileName(value);
            return name == null ? Convert.FromBase64String(value)
                : File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(storePath),"media",name));
        }
        internal static string ToBase64(string value, string storePath) =>
            FileName(value)==null ? value : Convert.ToBase64String(Bytes(value,storePath));

        static string Put(string directory, byte[] bytes)
        {
            string name;
            using(var hash=SHA256.Create()) name=BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()+".jpg";
            string path=Path.Combine(directory,name);
            if (!File.Exists(path)) {
                Directory.CreateDirectory(directory);
                string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try {
                    using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                        file.Write(bytes,0,bytes.Length);
                        file.Flush(true);
                    }
                    try { File.Move(temp,path); } catch(IOException) { if (!File.Exists(path)) throw; }
                } finally { if(File.Exists(temp)) File.Delete(temp); }
            }
            return Prefix+name;
        }

        // Keep photo IDs used by old journal pages, disambiguation and permission receipts.
        internal static void Store(Message row, string destination, Message previous)
        {
            var photos=row.PhotoPreviews;
            if(photos==null) return;
            var directory=Path.Combine(Path.GetDirectoryName(destination),"media");
            string[] stored=null, ids=null;
            for(int i=0;i<photos.Length;i++) {
                string value=photos[i];
                if(string.IsNullOrEmpty(value)) continue;
                var name=FileName(value);
                bool unchanged=name!=null && previous!=null && previous.PhotoPreviews!=null &&
                    i<previous.PhotoPreviews.Length && previous.PhotoPreviews[i]==value &&
                    previous.PhotoIds!=null && i<previous.PhotoIds.Length && row.PhotoIds!=null &&
                    i<row.PhotoIds.Length && previous.PhotoIds[i]==row.PhotoIds[i];
                if(unchanged) continue;
                byte[] bytes;
                string sourcePath=row.ReadPath ?? destination;
                try { bytes=Bytes(value,sourcePath); }
                catch(FormatException) { continue; } // Old archives can contain unavailable thumbnails.
                string reference=Put(directory,bytes);
                if(name!=null && value!=reference) throw new InvalidDataException("来源照片内容已变化。");
                if(stored==null){
                    stored=(string[])photos.Clone();
                    ids=new string[photos.Length];
                    if(row.PhotoIds!=null) Array.Copy(row.PhotoIds,ids,Math.Min(ids.Length,row.PhotoIds.Length));
                }
                ids[i]=PhotoJournal.PhotoId(name==null?value:Convert.ToBase64String(bytes));
                stored[i]=reference;
            }
            if(stored!=null){row.PhotoPreviews=stored;row.PhotoIds=ids;}
        }
    }
}
