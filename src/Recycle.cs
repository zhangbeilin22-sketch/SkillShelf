using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace SkillShelf
{
    public class Part
    {
        public string original, stored, parent;
        public bool directory, link;
    }

    public class Ticket
    {
        public string id, name, description, path, source, kind, origin, mode, date;
        public List<Part> parts = new List<Part>();
    }

    // All changes are same-volume renames. A journal is durable before the first move.
    // Neither a deletion nor a restore recursively deletes anything.
    static class Recycle
    {
        static string Record(string data,string id) { return Path.Combine(data,"records",id+".json"); }
        static string Store(string data, string original, string id, int index)
        {
            string drive=Path.GetPathRoot(original);
            string bin=Disk.Equal(Path.GetPathRoot(data),drive) ? Path.Combine(data,"trash") : Path.Combine(drive,".SkillShelf-Trash");
            return Path.Combine(bin,id,index.ToString());
        }
        static bool Exists(string path)
        {
            try { File.GetAttributes(path); return true; }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }
        static void Verify(Part p)
        {
            if (!Disk.Equal(p.parent,Disk.Real(Path.GetDirectoryName(p.original))))
                throw new IOException("上级目录已改变，已停止操作。");
        }
        static void Move(Part p,bool restore)
        {
            Verify(p);
            string from=restore ? p.stored : p.original;
            string to=restore ? p.original : p.stored;
            if (Exists(to)) throw new IOException("目标位置已存在文件或目录，未覆盖 "+to);
            if (p.link!=Disk.Reparse(from)) throw new IOException("链接状态有变化，已停止操作。");
            if (p.directory) Directory.Move(from,to);
            else File.Move(from,to);
        }
        static void Transfer(string data,Ticket ticket,bool restore)
        {
            var moved=new List<Part>();
            try {
                foreach (var p in restore ? ticket.parts.AsEnumerable().Reverse() : ticket.parts) {
                    if (restore && !Exists(p.stored) && Exists(p.original)) continue;
                    Move(p,restore); moved.Add(p);
                }
            } catch (Exception problem) {
                try {
                    moved.Reverse();
                    foreach (var p in moved) Move(p,!restore);
                } catch {
                    throw new IOException("操作未全部完成，请重新扫描后从回收站恢复。记录位置 "+Record(data,ticket.id));
                }
                throw new IOException(problem.Message);
            }
        }
        static void Add(string data,Ticket t,string from,bool directory)
        {
            var stored=Store(data,from,t.id,t.parts.Count);
            string bin=Path.GetDirectoryName(stored);
            Directory.CreateDirectory(bin);
            if (!Disk.Equal(Disk.Real(bin),bin)) throw new IOException("回收站路径包含重定向，无法安全移动。");
            t.parts.Add(new Part { original=from, stored=stored, directory=directory,
                link=Disk.Reparse(from), parent=Disk.Real(Path.GetDirectoryName(from)) });
        }
        public static string Remove(Library library, string path, bool acknowledged)
        {
            var s=library.Find(path);
            if ((s.mode!="folder" || s.aliases.Count>0) && !acknowledged) throw new IOException("请先确认删除范围。");
            var t=new Ticket { id=Guid.NewGuid().ToString("N"),date=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                name=s.name,description=s.description,path=s.path,source=s.source,kind=s.kind,origin=s.origin,mode=s.mode };
            if (s.mode=="file") Add(library.data,t,s.FileName,false);
            else {
                // Move directory junctions before the target, so restoring in reverse never creates a dangling link.
                foreach (var alias in s.aliases) {
                    if (!Disk.Equal(Disk.Real(alias),s.real)) throw new IOException("共享入口已改变，请重新扫描。");
                    if (Disk.Reparse(alias)) Add(library.data,t,alias,true);
                }
                if (!s.link && (Disk.Reparse(s.FileName) || Directory.Exists(Path.Combine(path,".git")) ||
                    File.Exists(Path.Combine(path,".git")) ||
                    library.skills.Any(x=>x.real.StartsWith(s.real+"\\",StringComparison.OrdinalIgnoreCase))))
                    throw new IOException("该目录内包含其他项目或技能，已取消移动。");
                Add(library.data,t,path,true);
            }
            Disk.Save(Record(library.data,t.id),t);
            Transfer(library.data,t,false);
            return t.id;
        }
        public static void Restore(Library library,string id)
        {
            Ticket t=library.trash.Find(x=>x.id==id);
            if (t==null) throw new IOException("未找到回收记录，请重新扫描。");
            foreach (var p in t.parts) {
                Verify(p);
                if (!Exists(p.stored)) {
                    if (!Exists(p.original)) throw new IOException("找不到备份，请检查磁盘连接和回收站目录。");
                    continue;
                }
                if (!Disk.Equal(Disk.Real(Path.GetDirectoryName(p.stored)),Path.GetDirectoryName(p.stored)))
                    throw new IOException("备份目录已改变，请检查回收站。");
                if (Exists(p.original)) throw new IOException("原位置已有内容，为避免覆盖，已保留回收站中的备份。\n"+p.original);
            }
            Transfer(library.data,t,true);
            File.Delete(Record(library.data,id));
            foreach (var p in t.parts) {
                try { Directory.Delete(Path.GetDirectoryName(p.stored),false); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
        public static List<Ticket> Load(string data,List<string> warnings)
        {
            var list=new List<Ticket>();
            var dir=Path.Combine(data,"records");
            if (!Directory.Exists(dir)) return list;
            foreach (var f in Directory.GetFiles(dir,"*.json")) {
                try {
                    Ticket t=Disk.Json().Deserialize<Ticket>(File.ReadAllText(f));
                    if (t==null || Guid.ParseExact(t.id,"N").ToString("N")!=t.id || !Disk.Equal(Record(data,t.id),f)
                        || t.parts==null || t.parts.Count==0) throw new IOException("记录无效。");
                    for (int i=0;i<t.parts.Count;i++) {
                        Part p=t.parts[i];
                        if (!Disk.Equal(p.stored,Store(data,p.original,t.id,i)) || !Disk.Equal(p.original,Path.GetFullPath(p.original)) ||
                            (!p.directory && !Disk.Equal(Path.GetFileName(p.original),"SKILL.md"))) throw new IOException("记录的路径无效。");
                    }
                    if (t.parts.All(p=>!Exists(p.stored) && Exists(p.original))) continue;
                    list.Add(t);
                } catch (Exception e) { warnings.Add("回收记录暂不可用 "+f+"  "+e.Message); }
            }
            return list.OrderByDescending(t=>t.date).ToList();
        }
    }
}
