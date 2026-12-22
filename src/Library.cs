using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Web.Script.Serialization;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace SkillShelf
{
    static class Disk
    {
        public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }; }
        public static void Save(string file, object obj)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, Json().Serialize(obj), new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(temp, file, null);
            else File.Move(temp, file);
        }
        public static bool Equal(string a, string b) { return StringComparer.OrdinalIgnoreCase.Equals(a,b); }
        public static bool Reparse(string path) { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern SafeFileHandle CreateFile(string filename, uint access, FileShare share, IntPtr security, FileMode mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint size, uint flags);

        // Resolve junctions too, including links in the parent path.
        public static string Real(string path)
        {
            using (var file = CreateFile(path,0,FileShare.ReadWrite | FileShare.Delete,IntPtr.Zero,FileMode.Open,0x02000000,IntPtr.Zero))
            {
                var b = new StringBuilder(1024);
                uint len = file.IsInvalid ? 0 : GetFinalPathNameByHandle(file,b,(uint)b.Capacity,0);
                if (len == 0 || len >= b.Capacity) throw new IOException("无法核实目录位置 " + path);
                string s = b.ToString();
                if (s.StartsWith(@"\\?\UNC\")) return @"\\" + s.Substring(8);
                return s.StartsWith(@"\\?\") ? s.Substring(4) : s;
            }
        }
        public static string Clean(string value, int limit)
        {
            string s = Regex.Replace(value ?? "", @"[\s\p{Cc}\u202a-\u202e\u2066-\u2069]+", " ").Trim();
            return s.Length <= limit ? s : s.Substring(0,limit) + "…";
        }
    }

    public class Skill
    {
        public string name, description, path, source, kind, origin, prompt, mode, edited;
        public List<string> aliases = new List<string>();
        public List<string> sources = new List<string>();
        internal string real;
        internal long stamp;
        internal bool link;
        internal bool entryOnly;
        internal string FileName { get { return Path.Combine(path, "SKILL.md"); } }

        static string Field(string s, string key)
        {
            var m = Regex.Match(s, @"(?mi)^" + key + @":[ \t]*(.*(?:\n[ \t]+[^\r\n]*)*)");
            return m.Success ? m.Groups[1].Value.Trim().TrimStart('>','|').Trim().Trim('\'','"') : "";
        }
        // Read only scalar metadata, never instantiate YAML types or expand aliases.
        static Dictionary<string,string> Metadata(string header)
        {
            var fields = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            try {
                var parser = new Parser(new StringReader(header));
                int depth=0;
                string key=null;
                while (parser.MoveNext()) {
                    var ev = parser.Current;
                    if (ev is MappingStart || ev is SequenceStart) { if (depth++ == 1) key=null; }
                    else if (ev is MappingEnd || ev is SequenceEnd) depth--;
                    else if (depth == 1 && ev is Scalar) {
                        var v = ((Scalar)ev).Value;
                        if (key == null) key=v;
                        else { fields[key]=v; key=null; }
                    }
                    else if (ev is AnchorAlias) key=null;
                }
            } catch (YamlException) { fields.Clear(); }
            return fields;
        }
        public void Read()
        {
            string body;
            using (var f = new FileStream(FileName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(f,Encoding.UTF8,true))
            {
                char[] buf=new char[49152];
                body=new string(buf,0,reader.ReadBlock(buf,0,buf.Length)).Replace("\r","");
            }
            var front = Regex.Match(body, @"\A[ \t]*---[ \t]*\n(.*?)\n(?:---|\.\.\.)[ \t]*(?:\n|$)",RegexOptions.Singleline);
            if (front.Success) {
                string header=front.Groups[1].Value;
                var metadata=Metadata(header);
                if (!metadata.TryGetValue("name",out name)) name=Field(header,"name");
                if (!metadata.TryGetValue("description",out description)) description=Field(header,"description");
                body=body.Substring(front.Length);
            }
            name=Disk.Clean(name,180);
            if (name.Length == 0) name=Path.GetFileName(path);
            if (String.IsNullOrWhiteSpace(description)) {
                description=body.Split('\n').Select(p=>p.Trim()).FirstOrDefault(p=>p.Length>3 && !Regex.IsMatch(p,@"^(#|---|!|<|\x60\x60\x60|\|)"));
            }
            description=Disk.Clean(description,5000);
            if (description.Length==0) description="此技能没有提供说明，可打开目录查看 SKILL.md。";
            stamp=File.GetLastWriteTimeUtc(FileName).Ticks;
            edited=File.GetLastWriteTime(FileName).ToString("yyyy-MM-dd HH:mm:ss");
            prompt="请使用「" + name + "」Skill 完成我的任务。\r\n技能目录：" + path +
                "\r\n请先阅读 \"" + FileName + "\"，按其中的说明执行。引用相对路径时，请以该技能目录为基准。";
        }
    }

    public class Preferences
    {
        public List<string> folders = new List<string>();
        public List<string> stars = new List<string>();
        public string view = "grid";
    }
    public class ScanRoot
    {
        public string path, source, kind;
        public bool custom;
        public int count;
    }

    public class Library
    {
        internal readonly string data;
        readonly string home;
        readonly bool automatic;
        public Preferences prefs;
        public List<Skill> skills = new List<Skill>();
        public List<ScanRoot> roots = new List<ScanRoot>();
        public List<string> warnings = new List<string>();
        public List<Ticket> trash = new List<Ticket>();
        readonly Dictionary<string,Skill> seen = new Dictionary<string,Skill>(StringComparer.OrdinalIgnoreCase);
        string SettingsFile { get { return Path.Combine(data,"preferences.json"); } }
        string prefsError;

        public Library(string user, string local, bool detect)
        {
            data=local;
            home=user;
            automatic=detect;
            try {
                if (File.Exists(SettingsFile)) prefs=Disk.Json().Deserialize<Preferences>(File.ReadAllText(SettingsFile));
                if (prefs==null || prefs.folders==null || prefs.stars==null) prefs=new Preferences();
            } catch (Exception) {
                prefsError="偏好文件无法读取，已临时使用默认设置。";
                prefs=new Preferences();
            }
        }
        public void SavePrefs()
        {
            if (prefsError!=null && File.Exists(SettingsFile)) File.Copy(SettingsFile, SettingsFile+"."+DateTime.UtcNow.Ticks+".bak");
            Disk.Save(SettingsFile,prefs);
            prefsError=null;
        }

        static readonly string[][] sources = {
            new[]{".codex","Codex"}, new[]{".agents","Agents"}, new[]{".claude","Claude Code"},
            new[]{".cursor","Cursor"}, new[]{".copilot","Copilot"}, new[]{".github","GitHub"},
            new[]{".gemini","Gemini"}, new[]{@".gemini\antigravity","Antigravity"},
            new[]{@".config\opencode","OpenCode"}, new[]{".opencode","OpenCode"},
            new[]{".windsurf","Windsurf"}, new[]{@".codeium\windsurf","Windsurf"},
            new[]{".trae","Trae"}, new[]{".openclaw","OpenClaw"}, new[]{".roo","Roo Code"},
            new[]{".kiro","Kiro"}, new[]{".cline","Cline"}, new[]{".qwen","Qwen"},
            new[]{".codebuddy","CodeBuddy"}, new[]{".continue","Continue"}, new[]{".hermes","Hermes"},
            new[]{".augment","Augment"}, new[]{".vscode","VS Code"}, new[]{".kilo","Kilo Code"}
        };

        public object Scan()
        {
            skills.Clear(); roots.Clear(); seen.Clear(); warnings.Clear();
            if (prefsError!=null) warnings.Add(prefsError);
            foreach (var s in sources) {
                string root=Path.Combine(home,s[0]);
                ScanAgent(root,s[1]);
            }
            if (automatic) {
                foreach (var opt in new[]{"CODEX_HOME","CLAUDE_CONFIG_DIR"}) {
                    string root=Environment.GetEnvironmentVariable(opt);
                    if (!String.IsNullOrWhiteSpace(root) && Path.IsPathRooted(root))
                        ScanAgent(Path.GetFullPath(root),opt=="CODEX_HOME" ? "Codex" : "Claude Code");
                }
                DiscoverCollections();
            }
            foreach (string root in prefs.folders) Collection(root,true);
            foreach (var s in skills)
                s.mode = s.link ? "link" : s.entryOnly ? "file" : "folder";
            trash=Recycle.Load(data,warnings);
            return new { skills, roots, warnings, prefs, trash, time=DateTime.Now.ToString("HH:mm:ss") };
        }

        void ScanAgent(string root,string source)
        {
            var folder=Path.Combine(root,"skills");
            if (Directory.Exists(folder)) {
                var r=Register(folder,source,"user",false);
                if (r!=null) {
                    Flat(r,folder,"个人安装");
                    string builtin=Path.Combine(folder,".system");
                    if (Directory.Exists(builtin)) {
                        var b=Register(builtin,source,"system",false);
                        if (b!=null) Flat(b,builtin,"系统内置");
                    }
                }
            }
            if (source=="Codex" || source=="Claude Code") Plugins(Path.Combine(root,"plugins","cache"),source,3);
            if (source=="VS Code") Plugins(Path.Combine(root,"agent-plugins"),source,2);
            if (source=="Copilot") Plugins(Path.Combine(root,"installed-plugins"),source,3);
        }
        void Plugins(string path, string source,int depth)
        {
            if (!Directory.Exists(path)) return;
            var r=Register(path,source,"plugin",false);
            if (r==null) return;
            // Only inspect installed/cache layouts. Skip marketplace catalogs, examples and tests.
            foreach (var repo in Children(path)) {
                foreach (var plugin in Children(repo)) {
                    var versions=depth==2 ? new[]{plugin} : Children(plugin);
                    foreach (var version in versions) {
                        string folder=Path.Combine(version,"skills");
                        if (!Directory.Exists(folder)) continue;
                        string origin=depth==2 ? "同步插件" : Path.GetFileName(plugin)+" · "+Path.GetFileName(version);
                        if (origin.StartsWith("app-")) origin="插件 · "+Path.GetFileName(version);
                        Flat(r,folder,origin);
                    }
                }
            }
        }
        // Look only at skill collections on local fixed drives, never walk entire disks.
        void DiscoverCollections()
        {
            foreach (var drive in DriveInfo.GetDrives()) {
                try {
                    if (drive.DriveType!=DriveType.Fixed || !drive.IsReady) continue;
                    foreach (string dir in Directory.GetDirectories(drive.RootDirectory.FullName)) {
                        string name=Path.GetFileName(dir);
                        if (!Regex.IsMatch(name,@"(?i)(?:^skills?$|(?:codex|claude|agent|ai)[ _.-]*skills?$|[^\x00-\x7f]skills?$|^技能库$|^.+[ _.-]agent-skills$)")) continue;
                        if (!Disk.Reparse(dir)) Collection(dir,false);
                    }
                } catch (Exception e) { Warn(drive.Name,e); }
            }
        }
        public void Collection(string dir,bool custom)
        {
            if (!Directory.Exists(dir)) {
                if (custom) {
                    Register(dir,"自定义","project",true);
                    warnings.Add("目录不可用 "+dir);
                }
                return;
            }
            var r=Register(dir,custom ? "自定义" : "本地项目","project",custom);
            if (r==null) return;
            if (File.Exists(Path.Combine(dir,"SKILL.md"))) {
                Add(r,dir,Path.GetFileName(dir),true);
                return;
            }
            Flat(r,dir,Path.GetFileName(dir));
            var dirs=Children(dir);
            foreach (var item in dirs.Concat(new[]{dir})) {
                try {
                    if (!Disk.Equal(dir,item) && (Disk.Reparse(item) || File.Exists(Path.Combine(item,"SKILL.md")))) continue;
                    foreach (var s in sources.Take(8)) {
                        var nested=Path.Combine(item,s[0],"skills");
                        if (Directory.Exists(nested)) Flat(r,nested,Path.GetFileName(item)+" · "+s[1]);
                    }
                    var inner=Path.Combine(item,"skills");
                    if (Directory.Exists(inner)) Flat(r,inner,Path.GetFileName(item));
                } catch (Exception e) { Warn(item,e); }
            }
            if (!custom && r.count==0) roots.Remove(r);
        }
        public void ChangeFolder(string path,bool remove)
        {
            if (remove) {
                if (!prefs.folders.Remove(path)) throw new IOException("请选择已添加的目录。");
            }
            else {
                string input=(path??"").Trim().Trim('"');
                if (!Regex.IsMatch(input,@"^[a-zA-Z]:[\\/]")) throw new IOException("请指定本机的完整文件夹路径。");
                path=Path.GetFullPath(input).TrimEnd('\\');
                if (path.Length<3 || !Directory.Exists(path)) throw new IOException("请选择一个存在的文件夹，不能直接添加整个磁盘。");
                if (roots.Any(existingRoot=>Disk.Equal(existingRoot.path,path))) throw new IOException("这个目录已在扫描范围内。");
                if (path.IndexOf(".SkillShelf-Trash",StringComparison.OrdinalIgnoreCase)>=0 ||
                    (path+"\\").StartsWith(data+"\\",StringComparison.OrdinalIgnoreCase))
                    throw new IOException("不能添加应用数据目录。");
                prefs.folders.Add(path);
            }
            try { SavePrefs(); }
            catch { if (remove) prefs.folders.Add(path); else prefs.folders.Remove(path); throw; }
        }
        ScanRoot Register(string path,string source,string kind,bool custom)
        {
            if (roots.Any(existingRoot=>Disk.Equal(existingRoot.path,path))) return null;
            var r=new ScanRoot{path=path,source=source,kind=kind,custom=custom};
            roots.Add(r); return r;
        }
        void Warn(string dir,Exception e)
        {
            if (warnings.Count<40) warnings.Add(dir+"  ·  "+e.Message);
        }
        string[] Children(string dir)
        {
            try {
                return Directory.GetDirectories(dir).Where(p=>!Path.GetFileName(p).StartsWith(".") &&
                    !Regex.IsMatch(Path.GetFileName(p),@"^(node_modules|__pycache__|venv|target|dist|\.git)$",RegexOptions.IgnoreCase))
                    .OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
            } catch (Exception e) { Warn(dir,e); return new string[0]; }
        }
        void Flat(ScanRoot r,string dir,string origin)
        {
            foreach (string p in Children(dir))
                if (File.Exists(Path.Combine(p,"SKILL.md"))) Add(r,p,origin,false);
        }
        void Add(ScanRoot r,string path,string origin,bool self)
        {
            try {
                var canonical=Disk.Real(path);
                Skill existing;
                if (seen.TryGetValue(canonical,out existing)) {
                    if (!Disk.Equal(existing.path,path) && !existing.aliases.Contains(path,StringComparer.OrdinalIgnoreCase)) {
                        existing.aliases.Add(path);
                        if (!existing.sources.Contains(r.source)) existing.sources.Add(r.source);
                        if (existing.link && !Disk.Reparse(path)) {
                            existing.aliases.Remove(path);
                            existing.aliases.Add(existing.path);
                            existing.path=path; existing.source=r.source; existing.kind=r.kind; existing.origin=origin;
                            existing.link=false;
                            existing.entryOnly=EntryOnly(r,path,self);
                            existing.Read();
                        }
                    }
                    r.count++;
                    return;
                }
                var s=new Skill{path=path,real=canonical,kind=r.kind,origin=origin,source=r.source,link=Disk.Reparse(path)};
                s.entryOnly=EntryOnly(r,path,self);
                s.sources.Add(r.source);
                s.Read();
                seen.Add(canonical,s); skills.Add(s); r.count++;
            } catch (Exception e) { Warn(path,e); }
        }
        static bool EntryOnly(ScanRoot r,string dir,bool self)
        {
            return self || r.kind!="user" || Directory.Exists(Path.Combine(dir,".git")) ||
                File.Exists(Path.Combine(dir,".git")) || Disk.Reparse(Path.Combine(dir,"SKILL.md"));
        }
        public Skill Find(string path)
        {
            var skill=skills.Find(s=>s.path==path);
            if (skill==null || !File.Exists(skill.FileName) || !Disk.Equal(skill.real,Disk.Real(skill.path))
                || File.GetLastWriteTimeUtc(skill.FileName).Ticks!=skill.stamp || skill.link!=Disk.Reparse(skill.path))
                throw new IOException("技能已发生变化，请重新扫描后再试。");
            return skill;
        }
    }
}
