using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;

class Setup {
    const string guid="{2933A02B-7A6E-417D-9D8B-14685B104AEC}";
    const string addin=@"SOFTWARE\SolidWorks\AddIns\"+guid,startup=@"SOFTWARE\SolidWorks\AddInsStartup\"+guid;
    const string cls=@"SOFTWARE\Classes\CLSID\"+guid,prog=@"SOFTWARE\Classes\DrawingDraft.SwAddin";
    static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DrawingDraft");
    const string binary="DrawingDraft.V11.dll";
    static string dll=Path.Combine(folder,binary);
    static string src=AppDomain.CurrentDomain.BaseDirectory;
    static string[] files=new[]{binary,"SolidWorks.Interop.sldworks.dll","SolidWorks.Interop.swconst.dll","SolidWorks.Interop.swpublished.dll"}.Concat(new[]{20,32,40,64,96,128}.Select(n=>"Draft"+n+".png")).ToArray();
    static void Managed(RegistryKey k,string assembly) {
        k.SetValue("Class","DrawingDraft.Addin");k.SetValue("Assembly",assembly);
        // RegAsm-style path: COM and SW search for literal spaces in Program Files.
        k.SetValue("RuntimeVersion","v4.0.30319");k.SetValue("CodeBase",new Uri(dll).ToString());
    }
    static void Machine(bool remove){
        var hk=Registry.LocalMachine;
        if(remove){
            foreach(string key in new[]{addin,prog,cls})hk.DeleteSubKeyTree(key,false);
            foreach(string f in files.Concat(new[]{"DrawingDraft.dll"}))File.Delete(Path.Combine(folder,f));
            if(Directory.Exists(folder)&&!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
            return;
        }
        foreach(var file in files)if(!File.Exists(Path.Combine(src,file)))throw new FileNotFoundException("安装包缺少 "+file);
        Directory.CreateDirectory(folder);
        foreach(var file in files) {
            string from=Path.Combine(src,file),to=Path.Combine(folder,file);
            if(!File.Exists(to)||!File.ReadAllBytes(from).SequenceEqual(File.ReadAllBytes(to)))File.Copy(from,to,true);
        }
        var assembly=AssemblyName.GetAssemblyName(dll);
        using(var k=hk.CreateSubKey(cls))k.SetValue("","DrawingDraft.Addin");
        using(var k=hk.CreateSubKey(cls+@"\InprocServer32")){
            k.SetValue("","mscoree.dll");k.SetValue("ThreadingModel","Both");Managed(k,assembly.FullName);
            using(var ver=k.CreateSubKey(assembly.Version.ToString()))Managed(ver,assembly.FullName);
        }
        using(var k=hk.CreateSubKey(cls+@"\ProgId"))k.SetValue("","DrawingDraft.SwAddin");
        using(var k=hk.CreateSubKey(prog))k.SetValue("","DrawingDraft.Addin");
        using(var k=hk.CreateSubKey(prog+@"\CLSID"))k.SetValue("",guid);
        using(var k=hk.CreateSubKey(addin)){
            k.SetValue("",1,RegistryValueKind.DWord);k.SetValue("Title","工程图技术要求助手");
            k.SetValue("Description","读取当前工程图并生成可编辑、可复制的技术要求草稿。");
        }
    }
    [STAThread]static int Main(string[] args){
        bool remove=args.Contains("/uninstall"),machine=args.Contains("/machine"),quiet=args.Contains("/quiet");
        string action=remove?"卸载":"安装";
        try{
            bool admin=new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
            if(machine&&!admin)throw new InvalidOperationException("需要管理员权限注册 SOLIDWORKS 加载项。");
            if(!machine&&!quiet&&MessageBox.Show(action+"工程图技术要求助手？\r\n"+(remove?"请先正常退出 SOLIDWORKS。常用条款将保留。":"将注册 64 位 SOLIDWORKS 加载项，并为当前用户启用。")+"\r\n"+folder,"技术要求助手",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return 2;
            if(admin)Machine(remove);
            else {
                var info=new ProcessStartInfo(Application.ExecutablePath,"/machine "+(remove?"/uninstall":"")){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
                using(var child=Process.Start(info)) {child.WaitForExit(); if(child.ExitCode!=0)return child.ExitCode;}
            }
            if(machine)return 0;
            if(remove)Registry.CurrentUser.DeleteSubKeyTree(startup,false);
            else using(var k=Registry.CurrentUser.CreateSubKey(startup))k.SetValue("",1,RegistryValueKind.DWord);
            if(!remove) {
                var instance=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(guid),true));
                if(instance.GetType().Assembly.GetName().Version.Major!=1||instance.GetType().Assembly.GetName().Version.Minor!=1)
                    throw new InvalidOperationException("注册的加载项版本不匹配，请检查本机 COM 注册。");
            }
            if(!quiet)MessageBox.Show(action+"成功。"+(remove?"":"在 SOLIDWORKS 加载项中启用“工程图技术要求助手”，或下次启动后打开工程图。"),"技术要求助手");
            return 0;
        }catch(Exception e){
            if(!quiet)MessageBox.Show(action+"失败。\r\n"+e.Message,"技术要求助手",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return e.HResult==unchecked((int)0x80004005)?3:1;
        }
    }
}
