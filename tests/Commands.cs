using System;
using System.Text;
using DrawingDraft;
using SolidWorks.Interop.sldworks;
class Commands {
    const string id="{2933A02B-7A6E-417D-9D8B-14685B104AEC}";
    [STAThread] static int Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        try{
            var sw=Reader.Connect(int.Parse(args[0]));
            Console.WriteLine("Doc "+sw.IActiveDoc2.GetTitle()+" modified="+sw.IActiveDoc2.GetSaveFlag());
            if(args.Length>1 && args[1]=="unload-v1") {
                var file=System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ProgramFiles),@"DrawingDraft\DrawingDraft.dll");
                if(sw.GetAddInObject("DrawingDraft.SwAddin")!=null)Console.WriteLine("Unload v1="+sw.UnloadAddIn(file));
                if(sw.GetAddInObject("DrawingDraft.SwAddin")!=null)return 2;
            }
            foreach(string key in new[]{id,"DrawingDraft.SwAddin"}){
                try{object obj=sw.GetAddInObject(key);Console.WriteLine(key+" = "+(obj==null?"NULL":obj.ToString()));}
                catch(Exception e){Console.WriteLine(e.Message);}
            }
            var cm=sw.GetCommandManager(0);
            if(cm==null){Console.WriteLine("no separate command manager");return 0;}
            var tabs=cm.CommandTabs(3) as Array;
            if(tabs==null)return 0;
            foreach(CommandTab t in tabs){
                Console.WriteLine(t.Name+" Visible="+t.Visible+" Active="+t.Active);
                if(t.Name=="技术要求"||t.Name=="技术要求助手"){
                    Console.WriteLine("Boxes "+t.GetCommandTabBoxCount());
                    if(args.Length>1&&args[1]=="show"){t.Visible=true;t.Active=true;}
                }
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
