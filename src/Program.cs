using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

[assembly: AssemblyTitle("SkillShelf 技能管理器")]
[assembly: AssemblyProduct("SkillShelf")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace SkillShelf
{
    static class Program
    {
        public static string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SkillShelf");
        public static byte[] Asset(string name)
        {
            using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var buffer=new MemoryStream()) {
                if (stream==null) return null;
                stream.CopyTo(buffer); return buffer.ToArray();
            }
        }
        public static string Text(string name) { return Encoding.UTF8.GetString(Asset(name)).TrimStart('\ufeff'); }
        [STAThread]
        static int Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += (s,e)=>{
                string dll = new AssemblyName(e.Name).Name + ".dll";
                byte[] bytes=Asset(dll);
                return bytes==null ? null : Assembly.Load(bytes);
            };
#if TEST
            if (args.Length==0) return Checks.Run();
            local=Path.GetFullPath(args[0]);
#endif
            try {
                bool created;
                using (var mutex=new Mutex(true,@"Local\SkillShelf-1-" + local.GetHashCode(),out created)) {
                    if (!created) {
                        foreach (var p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName)) {
                            if (p.MainWindowHandle==IntPtr.Zero) continue;
                            if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle,9);
                            SetForegroundWindow(p.MainWindowHandle); break;
                        }
                        return 0;
                    }
                    Launch();
                }
                return 0;
            } catch (Exception ex) { Failure(ex); return 1; }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Launch()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string folder=Path.Combine(local,"runtime","1.0.3650.58");
            Directory.CreateDirectory(folder);
            byte[] binary=Asset("WebView2Loader.dll");
            string loader=Path.Combine(folder,"WebView2Loader.dll");
            if (!File.Exists(loader) || !File.ReadAllBytes(loader).SequenceEqual(binary)) {
                string tmp=loader+"."+Guid.NewGuid().ToString("N");
                File.WriteAllBytes(tmp,binary);
                if (File.Exists(loader)) File.Replace(tmp,loader,null); else File.Move(tmp,loader);
            }
            CoreWebView2Environment.SetLoaderDllFolderPath(folder);
            Application.Run(new Shell());
        }
        public static void Failure(Exception ex)
        {
#if TEST
            File.WriteAllText(Path.Combine(local,"startup-error.log"),ex.ToString());
#else
            MessageBox.Show("无法启动技能管理器。请检查 Microsoft Edge WebView2 运行时和本地数据目录。\n"+ex.Message,
                "SkillShelf",MessageBoxButtons.OK,MessageBoxIcon.Error);
#endif
        }
    }

    public class Request { public int id; public string action, value; public bool confirm; }

    sealed class Shell : Form
    {
        readonly WebView2 view=new WebView2();
        readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        Library lib;
        public Shell()
        {
            Text="SkillShelf  ·  技能管理器";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition=FormStartPosition.CenterScreen;
            BackColor=Color.White;
            var area=Screen.PrimaryScreen.WorkingArea;
            float dpi;
            using (var g=Graphics.FromHwnd(IntPtr.Zero)) dpi=g.DpiX/96f;
            MinimumSize=new Size(Math.Min((int)(840*dpi),area.Width),Math.Min((int)(580*dpi),area.Height));
            ClientSize=new Size(Math.Min((int)(1330*dpi),(int)(area.Width*.95)),Math.Min((int)(842*dpi),(int)(area.Height*.87)));
            view.Dock=DockStyle.Fill;
            view.AllowExternalDrop=false;
            Controls.Add(view);
            Shown+=Start;
#if TEST
            StartPosition=FormStartPosition.Manual; Location=new Point(-7000,-2000);
            ShowInTaskbar=false;
#endif
        }
        async void Start(object sender,EventArgs args)
        {
            try {
                var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
#if TEST
                string sandbox=Path.Combine(Program.local,"test-home");
                lib=Directory.Exists(sandbox) ? new Library(sandbox,Program.local,false) : new Library(home,Program.local,true);
#else
                lib=new Library(home,Program.local,true);
#endif
                var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Program.local,"webview"));
                if (IsDisposed) return;
                await view.EnsureCoreWebView2Async(environment);
                var web=view.CoreWebView2;
                web.Settings.AreDevToolsEnabled=false;
                web.Settings.AreDefaultContextMenusEnabled=false;
                web.Settings.IsZoomControlEnabled=false;
                web.Settings.IsStatusBarEnabled=false;
                web.Settings.AreBrowserAcceleratorKeysEnabled=false;
                web.Settings.AreHostObjectsAllowed=false;
                web.NewWindowRequested+=(s,e)=>e.Handled=true;
                bool initial=true;
                web.NavigationStarting+=(s,e)=>{

                    if (initial && (e.Uri=="about:blank" || e.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase))) initial=false;
                    else e.Cancel=true;
                };
                web.WebMessageReceived+=Message;
                string html=Program.Text("index.html").Replace("/*CSS*/",Program.Text("style.css"))
                    .Replace("/*ICONS*/",Program.Text("icons.json"))
                    .Replace("/*SUMMARIES*/",Program.Text("summaries.json"))
                    .Replace("/*APP*/",Program.Text("app.js"));
                web.NavigateToString(html);
            } catch (Exception ex) { if (!IsDisposed) { Program.Failure(ex); Close(); } }
        }
        async void Message(object sender, CoreWebView2WebMessageReceivedEventArgs args)
        {

            if (args.Source!="about:blank") return;
            Request req;
            try { req=Disk.Json().Deserialize<Request>(args.WebMessageAsJson); } catch { return; }
            if (req==null) return;
            await gate.WaitAsync();
            try {
                if (IsDisposed) return;
                object result=await Run(req);
                if (!IsDisposed) view.CoreWebView2.PostWebMessageAsJson(Disk.Json().Serialize(new{req.id,result}));
            } catch (Exception ex) {
                if (!IsDisposed) view.CoreWebView2.PostWebMessageAsJson(Disk.Json().Serialize(new{req.id,error=ex.Message}));
            } finally { gate.Release(); }
        }
        async Task<object> Run(Request req)
        {
            string value=req.value;
            switch (req.action) {
                case "scan": return await Task.Run(()=>lib.Scan());
                case "favorite":
                    var skill=lib.Find(value);
                    if (!lib.prefs.stars.Remove(skill.path)) lib.prefs.stars.Add(skill.path);
                    lib.SavePrefs();
                    return lib.prefs.stars;
                case "view":
                    lib.prefs.view=value=="list" ? "list" : "grid";
                    lib.SavePrefs(); return lib.prefs.view;
                case "copy":
                case "path":
                    var s=lib.Find(value);
                    Clipboard.SetText(req.action=="copy" ? s.prompt : s.path);
                    return true;
                case "open":
                    string dir=lib.roots.Any(r=>r.path==value) ? value : lib.Find(value).path;
                    if (!Directory.Exists(dir)) throw new IOException("找不到目录，请重新扫描。");
                    Process.Start(new ProcessStartInfo { FileName="explorer.exe", Arguments="\""+dir+"\"", UseShellExecute=false });
                    return true;
                case "choose":
                    using (var picker=new FolderBrowserDialog()) {
                        picker.Description="选择技能目录、包含多个技能的文件夹或项目根目录";
                        picker.ShowNewFolderButton=false;
                        return picker.ShowDialog(this)==DialogResult.OK ? picker.SelectedPath : "";
                    }
                case "add":
                case "forget":
                    lib.ChangeFolder(value,req.action=="forget");
                    return await Task.Run(()=>lib.Scan());
                case "remove":
                    return await Task.Run(()=>{
                        var ticket=Recycle.Remove(lib,value,req.confirm);
                        return (object)new {ticket,library=lib.Scan()};
                    });
                case "restore":
                    return await Task.Run(()=>{Recycle.Restore(lib,value); return lib.Scan();});
                default: throw new InvalidOperationException("无法识别此操作。");
            }
        }
    }
}
