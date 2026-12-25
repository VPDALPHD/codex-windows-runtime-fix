using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyProduct("Codex Windows Runtime Fix")]
class Repair {
    const string Title = "Codex 一键修复";
    const string FileName = "Codex-Repair.exe";
    static readonly string Self = Assembly.GetExecutingAssembly().Location;
    static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexRuntimeFix");
    static readonly string Installed = Path.Combine(Home, FileName);
    static readonly string Link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Title + ".lnk");
    static readonly string TaskName = "Codex-Runtime-Fix-" + WindowsIdentity.GetCurrent().User.Value;
    static dynamic Com(string name) {return Activator.CreateInstance(Type.GetTypeFromProgID(name, true));}
    static bool Same(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    internal static void Shortcut(string link,string exe,bool auto) {
        dynamic shell = Com("WScript.Shell");
        dynamic s = shell.CreateShortcut(link);
        if (File.Exists(link) && !Same(s.TargetPath,exe))
            throw new IOException("桌面上已有其他同名快捷方式。请先将它改名，再重新安装。");
        s.TargetPath = exe;
        s.Arguments = auto ? "/repair-auto" : "/repair";
        s.WorkingDirectory = Path.GetDirectoryName(exe);
        s.Description = Title;
        s.IconLocation = Path.Combine(Environment.SystemDirectory,"imageres.dll") + ",109";
        s.Save();
    }
    internal static void EnsureTask(string name,string exe) {
        dynamic service = Com("Schedule.Service");
        service.Connect();
        dynamic folder = service.GetFolder(@"\");
        dynamic existing = null;
        try {existing = folder.GetTask(name);}
        catch(COMException e) { if ((uint)e.ErrorCode != 0x80070002) throw; }
        catch(FileNotFoundException) {}
        if(existing != null) {
            if (!Same(existing.Definition.Actions.Item(1).Path,exe) || existing.Definition.Actions.Item(1).Arguments != "/auto")
                throw new Exception("已存在其他同名计划任务，已保留原任务。");
            if(!existing.Enabled) throw new Exception("自动修复任务已停用，请在任务计划程序中检查。");
            return;
        }
        dynamic task = service.NewTask(0);
        task.RegistrationInfo.Description = "Codex 安装或更新后检查并修复当前用户的运行时缓存";
        string sid = WindowsIdentity.GetCurrent().User.Value;
        task.Principal.UserId = sid;
        task.Principal.LogonType = 3;
        task.Principal.RunLevel = 0;
        task.Settings.DisallowStartIfOnBatteries = false;
        task.Settings.StopIfGoingOnBatteries = false;
        task.Settings.StartWhenAvailable = true;
        task.Settings.ExecutionTimeLimit = "PT5M";
        task.Settings.MultipleInstances = 2;
        dynamic trigger = task.Triggers.Create(0);
        trigger.Subscription = "<QueryList><Query Id='0' Path='Microsoft-Windows-AppModel-Runtime/Admin'><Select Path='Microsoft-Windows-AppModel-Runtime/Admin'>*[System[(EventID=39 or EventID=42)] and EventData[Data[@Name='AppContainerName']='OpenAI.Codex_2p2nqsd0c76g0']]</Select></Query></QueryList>";
        trigger.Delay = "PT3S";
        dynamic action = task.Actions.Create(0);
        action.Path = exe;
        action.Arguments = "/auto";
        action.WorkingDirectory = Path.GetDirectoryName(exe);
        folder.RegisterTaskDefinition(name,task,2,sid,null,3);
    }
    internal static void Run(string home) {
        Directory.CreateDirectory(home);
        string script = Path.Combine(home,"Repair-CodexRuntime.ps1");
        string log = Path.Combine(home,"last-run.log");
        using(var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("runtime.ps1"))
        using(var output = File.Create(script)) input.CopyTo(output);
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoLogo -NoProfile -NonInteractive -File \"" + script + "\"");
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using(var p = Process.Start(start)) {
            var errors = p.StandardError.ReadToEndAsync();
            string text = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            File.WriteAllText(log, DateTime.Now.ToString("s") + Environment.NewLine + text + errors.Result);
            if(p.ExitCode != 0) throw new Exception("运行时修复失败，请检查日志。\n" + log + "\n" + errors.Result.Substring(0,Math.Min(350,errors.Result.Length)));
        }
    }
    [STAThread] static int Main(string[] args) {
        string mode = args.Length == 0 ? "" : args[0];
        bool silent = mode == "/auto";
        try {
            bool auto = mode == "/repair-auto";
            bool install = false;
            if(mode == "") {
                var choice = MessageBox.Show("是否安装到当前用户目录并创建桌面快捷方式？\n\n是　安装并立即修复\n否　仅修复一次，保留脚本和日志\n取消　退出",Title,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                if(choice == DialogResult.Cancel) return 0;
                install = choice == DialogResult.Yes;
                if(install) {
                    if(File.Exists(Link) && !Same(Com("WScript.Shell").CreateShortcut(Link).TargetPath,Installed))
                        throw new Exception("桌面上已有其他同名快捷方式，请先将它改名。");
                    auto = MessageBox.Show("开启更新后自动修复？\n\n在 Windows 任务计划程序中创建当前用户的任务，监听 Codex 安装和更新事件。选“否”保留手动修复，已有任务不会被删除。",Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2) == DialogResult.Yes;
                    Directory.CreateDirectory(Home);
                    if(!Same(Self,Installed)) File.Copy(Self,Installed,true);
                    Shortcut(Link,Installed,auto);
                }
            } else if(mode != "/repair" && !auto && !silent) return 2;
            for(int i=1;;i++) {
                try {Run(Home);break;}
                catch {if(!silent || i>=3) throw; System.Threading.Thread.Sleep(10000);}
            }
            if(auto) {
                try {EnsureTask(TaskName,Installed);}
                catch(Exception ex) {throw new Exception("运行时已修复，自动任务设置失败。\n"+ex.Message);}
            }
            if(!silent) MessageBox.Show((install ? "桌面快捷方式已创建。\n" : "")+"运行时文件校验通过。"+(auto ? "\n自动修复任务已就绪。" : ""),Title);
            return 0;
        } catch(Exception ex) {
            if(!silent) MessageBox.Show(ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
}
