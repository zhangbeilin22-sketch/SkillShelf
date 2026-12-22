using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
namespace SkillShelf
{
    static class Checks
    {
        static int n;
        static void Check(bool condition,string label)
        {
            if (!condition) throw new Exception(label);
            Console.WriteLine("  ok  "+label);
            n++;
        }
        static void Refused(Action action,string label)
        {
            try { action(); } catch (IOException) { Check(true,label); return; }
            throw new Exception(label);
        }
        static string Make(string root,string relative,string text)
        {
            string path=Path.Combine(root,relative);
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path,"SKILL.md"),text,Encoding.UTF8);
            return path;
        }
        static void Junction(string link,string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(link));
            var start=new ProcessStartInfo("powershell.exe","-NoProfile -NonInteractive -Command \"New-Item -ItemType Junction -Path '"+link.Replace("'","''")+"' -Target '"+target.Replace("'","''")+"' | Out-Null\"");
            start.CreateNoWindow=true; start.UseShellExecute=false;
            using (var p=Process.Start(start)) p.WaitForExit();
        }
        public static int Run()
        {
            try {
                string workspace=Path.GetFullPath(".build");
                string root=Path.Combine(workspace,"fixture-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                string local=Path.Combine(root,"app"); string home=Path.Combine(local,"test-home");
                var first=Make(home,@".codex\skills\一 号","---\r\nname: 'hello-skill'\r\ndescription: >\r\n  第一行\r\n  第二行\r\n---\n# Title");
                File.WriteAllText(Path.Combine(first,"resource.txt"),"hello");
                Make(first,@"references","This should not count");
                var project=Make(root,@"测试项目\.agents\skills\agent-tool","---\nname: try-me\ndescription: Handle data: one, two\n---");
                var evil=Make(home,@".codex\skills\.system\internal","---\nname: 'internal'\ndescription: '<img src=x onerror=alert(1)>'\n---");
                var shared=Make(home,@".agents\skills\shared","# Title\n\n共享工具描述");
                var alias=Path.Combine(home,@".claude\skills\shared");
                Junction(alias,shared);
                var plugin=Make(home,@".codex\plugins\cache\vendor\tools\1.23\skills\hello","---\nname: hello-skill\ndescription: Hello world\n---");
                Make(home,@".claude\plugins\marketplaces\other\skills\example","Not an install");
                var lib=new Library(home,local,false);
                lib.ChangeFolder(Path.Combine(root,"测试项目"),false);
                lib.Scan();
                Check(lib.skills.Count==5 && lib.warnings.Count==0,"counts, market exclusion, junction deduplication");
                Check(lib.Find(first).description=="第一行 第二行" && lib.Find(first).name=="hello-skill","UTF-8 YAML, folded multiline");
                Check(lib.Find(first).prompt.Contains(first+"\\SKILL.md") && lib.Find(first).prompt.Contains("hello-skill"),"prompt name and exact path");
                Check(lib.Find(project).description=="Handle data: one, two","fallback for malformed YAML");
                Check(lib.Find(shared).aliases.Single()==alias && lib.Find(shared).description=="共享工具描述","alias and Markdown fallback");
                Check(lib.Find(evil).mode=="file" && lib.Find(plugin).mode=="file","built-in and plugin protection");
                Refused(()=>Recycle.Remove(lib,root,true),"reject non-skill path");
                Refused(()=>Recycle.Remove(lib,shared,false),"reject unconfirmed shared deletion");
                var t=Recycle.Remove(lib,shared,true);
                lib.Scan();
                Check(!Directory.Exists(shared) && !Directory.Exists(alias) && lib.trash.Count==1,"remove shared skill and junction");
                Recycle.Restore(lib,t);
                lib.Scan();
                Check(Directory.Exists(shared) && Disk.Reparse(alias) && lib.Find(shared).aliases.Count==1,"restore shared skill and junction");
                t=Recycle.Remove(lib,first,false);
                lib=new Library(home,local,false);
                lib.Scan();
                Check(!Directory.Exists(first) && lib.trash.Single().id==t && lib.skills.Count==4,"recoverable after restart");
                Directory.CreateDirectory(first);
                Refused(()=>Recycle.Restore(lib,t),"refuse to overwrite new folder");
                Directory.Delete(first,false);
                Recycle.Restore(lib,t); lib.Scan();
                Check(File.ReadAllText(Path.Combine(first,"resource.txt"))=="hello","folder resources preserved");
                t=Recycle.Remove(lib,project,true); lib.Scan();
                Check(Directory.Exists(project) && !File.Exists(Path.Combine(project,"SKILL.md")),"keep project and move only manifest");
                Recycle.Restore(lib,t); lib.Scan();
                Check(lib.Find(project).name=="try-me","manifest restore");
                File.AppendAllText(Path.Combine(first,"SKILL.md"),"\nMore");
                Refused(()=>Recycle.Remove(lib,first,true),"reject changed skill");
                lib.Scan();
                Console.WriteLine(n+" checks passed. Temporary fixture at "+root);
                return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
