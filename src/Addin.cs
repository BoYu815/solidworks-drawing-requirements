using System;
using Environment=System.Environment;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swpublished;
using SolidWorks.Interop.swconst;

[assembly:ComVisible(false)]
[assembly:AssemblyVersion("1.1.0.0")]
[assembly:AssemblyTitle("工程图技术要求助手")]
namespace DrawingDraft {
    [ComVisible(true),Guid("2933A02B-7A6E-417D-9D8B-14685B104AEC"),ProgId("DrawingDraft.SwAddin"),ClassInterface(ClassInterfaceType.AutoDispatch)]
    public sealed class Addin:ISwAddin {
        const int Group=26341,Drawing=(int)swDocumentTypes_e.swDocDRAWING;
        const string Title="技术要求助手",TabName="技术要求";
        ISldWorks app;
        CommandManager manager;
        CommandTab tab;
        Editor window;
        class Owner:IWin32Window{public IntPtr Handle{get;set;}}
        public bool ConnectToSW(object ThisSW,int Cookie){
            try{
                app=(ISldWorks)ThisSW;
                if(!app.SetAddinCallbackInfo2(0,this,Cookie))throw new Exception("无法设置命令回调");
                manager=app.GetCommandManager(Cookie);
                int error=0;
                CommandGroup group=manager.CreateCommandGroup2(Group,Title,"根据当前工程图生成可复制的技术要求",Title,-1,true,ref error);
                if(group==null)throw new Exception("创建命令组失败 "+error);
                string dir=Path.GetDirectoryName(typeof(Addin).Assembly.Location);
                string[] icons=new[]{20,32,40,64,96,128}.Select(x=>Path.Combine(dir,"Draft"+x+".png")).ToArray();
                if(icons.All(File.Exists)){group.IconList=icons;group.MainIconList=icons;}
                int index=group.AddCommandItem2("生成技术要求",-1,"读取当前图纸，生成可编辑的技术要求正文","生成技术要求",0,"OpenDraft","CanOpen",1,(int)(swCommandItemType_e.swMenuItem|swCommandItemType_e.swToolbarItem));
                group.HasMenu=true;group.HasToolbar=true;
                if(index<0||!group.Activate())throw new Exception("激活命令失败");
                int id=group.get_CommandID(index);
                var old=manager.GetCommandTab(Drawing,TabName);
                if(old!=null){
                    var boxes=old.CommandTabBoxes() as Array;
                    if(boxes!=null)foreach(CommandTabBox b in boxes) {
                        object ids,texts;
                        b.GetCommands(out ids,out texts);
                        if(ids is int[]&&((int[])ids).Contains(id)){tab=old;break;}
                    }
                }
                if(old==null||tab==null) {
                    tab=manager.AddCommandTab(Drawing,old==null?TabName:Title);
                    if(tab!=null&&!tab.AddCommandTabBox().AddCommands(new[]{id},new[]{(int)swCommandTabButtonTextDisplay_e.swCommandTabButton_TextBelow}))
                        throw new Exception("无法添加工程图按钮");
                }
                if(tab==null)throw new Exception("SOLIDWORKS 未能创建技术要求选项卡");
                tab.Visible=true;
                return true;
            }catch(Exception ex){Log(ex);DisconnectFromSW();return false;}
        }
        public string DraftVersion(){return "1.1";}
        public int CanOpen(){
            try{var d=app.IActiveDoc2;return d!=null && d.GetType()==Drawing?1:0;}
            catch{return 0;}
        }
        public void OpenDraft(){
            try{
                if(window!=null&&!window.IsDisposed){window.WindowState=FormWindowState.Normal;window.Activate();window.Reload();return;}
                window=new Editor(()=>app);
                window.Show(new Owner{Handle=new IntPtr(app.IFrameObject().GetHWndx64())});
            } catch(Exception ex){Log(ex);MessageBox.Show(ex.Message,Title);}
        }
        public bool DisconnectFromSW(){
            try{if(window!=null&&!window.IsDisposed)window.Close();}catch(Exception ex){Log(ex);}
            try{if(manager!=null && tab!=null)manager.RemoveCommandTab(tab);}catch(Exception ex){Log(ex);}
            try{if(manager!=null)manager.RemoveCommandGroup2(Group,true);}catch(Exception ex){Log(ex);}
            tab=null;manager=null;app=null;window=null;return true;
        }
        static void Log(Exception ex){
            try{
                string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DrawingDraft");
                Directory.CreateDirectory(dir);File.AppendAllText(Path.Combine(dir,"addin.log"),DateTime.Now+" "+ex+"\r\n");
            }catch{}
        }
    }
}
