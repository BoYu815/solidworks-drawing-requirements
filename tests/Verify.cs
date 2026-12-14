using System;
using System.Linq;
using System.Text;
using DrawingDraft;
class Verify {
    static int n;
    static void Check(bool good,string description){
        if(!good)throw new Exception(description);
        Console.WriteLine("PASS "+description);n++;
    }
    static Draft Example(string name,int kind,params string[] keys){
        var page=new SheetData();var s=new Source{Name=name,Kind=kind};
        page.Models.Add(s);s.Facts.UnionWith(keys);return Draft.Generate(page,s,0);
    }
    static void Test(){
        var plain=Example("A003",1,"旋转特征");
        Check(plain.Mode=="一般零件"&&!plain.Body.Contains("孔")&&!plain.Body.Contains("轴颈"),"旋转体不直接判轴");
        Check(Example("输出轴",1).Mode=="轴类零件","轴");
        Check(Example("齿轮轴",1).Mode=="齿轮","齿轮轴");
        Check(Example("盖板",1,"钣金实体","折弯特征","圆柱孔口").Body.Contains("折弯角度"),"钣金折弯");
        Check(!Example("盖板",1,"钣金实体").Body.Contains("折弯"),"平板不推断折弯");
        Check(Example("架",1,"焊接符号").Mode=="焊接件","焊接");
        Check(Example("铸件",1).Mode=="铸件","铸件");
        var asm=Example("齿轮箱",2,"明细表");
        Check(asm.Mode=="装配图"&&asm.Body.Contains("明细表")&&!asm.Body.Contains("齿形"),"装配优先");
        Check(Example("弹簧",1).Mode=="弹簧","弹簧");
        Check(Example("注塑件",1).Mode=="塑料成型件","成型件");
        Check(Example("X",0).Body=="","空图不猜测");
        Check(Example("X",1,"同面等径孔组","螺纹特征").Body.Contains("螺纹牙型"),"螺纹");
        var p=new SheetData();var one=new Source{Kind=1,Heat="测试热处理",Material="测试材料"};p.Models.Add(one);
        p.Common.Facts.Add("焊接符号");p.Models.Add(new Source{Kind=2});
        var multi=Draft.Generate(p,one,0);
        Check(!multi.Body.Contains("测试")&&multi.Mode=="一般零件"&&multi.Review.Contains("测试热处理"),"多对象隔离与待确认属性");
        for(int i=1;i<Draft.Modes.Length;i++){
            var draft=Draft.Generate(p,one,i);
            Check(draft.Body.StartsWith("1. ")&&!draft.Body.Contains("GB")&&!draft.Body.Contains("HRC")&&draft.Mode==Draft.Modes[i],"手动指定 "+Draft.Modes[i]);
        }
        var sample=Example("支架",1,"同面等径孔组","旋转特征","粗糙度符号");
        var shortText=Formatting.Render(sample,"","",true,false,true);
        Check(shortText.Count==4&&shortText.Longest<=20,"精简版孔组条款不超过20字");
        Check(Formatting.Render(sample,"B\r\n","B\nC",false,false,true).Text==sample.Body+"\r\n5. B\r\n6. C","模板追加、去重和换行");
        sample.Known=new ExistingNotes(new[]{"技术要求:\r\n"+sample.Body.Replace("2. ","2.").Replace("异物","异\r\n物")});
        Check(Formatting.Render(sample,"","",true,true,true).Count==0,"跨行与编号变体去重");
        Check(Formatting.Render(sample,"自定义不截断","",true,true,true).Text=="5. 自定义不截断","已有四条续号，保留自定义原文");
        Check(Formatting.Render(sample,"A","B",true,true,false).Text=="A\r\nB","关闭编号");
        sample.Known=new ExistingNotes(new[]{"技术要求：\n"+shortText.Text});
        Check(Formatting.Render(sample,"","",false,true,true).Count==0,"精简版与完整版双向去重");
        sample.Known=new ExistingNotes(new[]{"技术要求：\n1. 公差 +0.2。"});
        Check(Formatting.Render(sample,"公差 -0.2。\n公差 +0.02。","",true,true,true).Count==6,"正负号与小数不能误判");
        Check(Example("齿轮箱盖",1).Mode=="一般零件"&&Example("弹簧座",1).Mode=="一般零件"&&Example("主轴承座",1).Mode=="一般零件","避免名称误判");
        Check(Example("齿轮",0).Body=="","空白图不凭标题推测");
        var page=new SheetData();page.Models.Add(one);page.Common.Notes.AddRange(new[]{"技术要求：","1"});
        Check(!Draft.Generate(page,one,0).Review.Contains("已有要求"),"空标题不与相邻编号拼接");
        page.Common.Notes.Add("技术要求：\r\n1. 清理孔口。");
        Check(Draft.Generate(page,one,0).Review.Contains("已有要求"),"多行现有条款提醒");
        Console.WriteLine(n+" tests passed");
    }
    [STAThread] static int Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        try {
            if(args.Length==0){Test();return 0;}
            int pid=int.Parse(args[0]);var app=Reader.Connect(pid);
            var page=new Reader().Read(app);Console.WriteLine(page.Summary);
            if(args.Length>1 && args[1]=="load"){
                string path=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"DrawingDraft\DrawingDraft.V11.dll");
                int result=app.LoadAddIn(path);Console.WriteLine("LoadAddIn = "+result);
                Check(result==0||result==2,"SW 加载结果");
                dynamic addin=app.GetAddInObject("DrawingDraft.SwAddin");
                Check(addin!=null&&addin.DraftVersion()=="1.1","SW 已取得新版加载项实例");
            }
            foreach(var s in page.Models){
                var d=Draft.Generate(page,s,0);
                Console.WriteLine(s+"\n"+d.Mode+" "+d.Evidence+"\n"+d.Body+"\n"+d.Review);
                var compact=Formatting.Render(d,"","",true,false,true);
                var delta=Formatting.Render(d,"","",true,true,true);
                Console.WriteLine(compact.Text+"\n匹配条款="+delta.Existing+" 新增="+delta.Count);
            }
            Check(page.IsCurrent(app)&&app.GetProcessID()==pid&&app.IActiveDoc2.GetTitle()==page.Title&&app.IActiveDoc2.GetSaveFlag()==page.Dirty,"活动文档与修改标记保持一致");
            page.Sheet+=" - 模拟异页";
            Check(!page.IsCurrent(app),"模拟页名变化能阻止误复制");return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
