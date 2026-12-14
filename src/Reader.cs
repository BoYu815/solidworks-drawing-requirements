using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace DrawingDraft {
    internal sealed class Source {
        public string Name="", Config="", Description="", Material="", Finish="", Heat="";
        public int Kind, Views, Dimensions;
        public readonly HashSet<string> Facts=new HashSet<string>();
        public readonly HashSet<string> Features=new HashSet<string>();
        public readonly List<string> Notes=new List<string>();
        public override string ToString() {return Name+(Config.Length>0?"  /  "+Config:"")+"  ·  "+Views+" 个视图";}
    }
    internal sealed class SheetData {
        public string Title, Sheet;
        public int Pages;
        public ModelDoc2 Document;
        public bool IsCurrent(ISldWorks app) {
            var active=app.IActiveDoc2;
            return active!=null && active==Document && ((DrawingDoc)active).IGetCurrentSheet().GetName()==Sheet;
        }
        public bool Dirty;
        public readonly Source Common=new Source();
        public readonly List<Source> Models=new List<Source>();
        public readonly HashSet<string> Warnings=new HashSet<string>();
        public string Summary {get {return Title+"   ·   "+Sheet+"（共 "+Pages+" 张）";}}
    }
    internal class Reader {
        readonly SheetData data=new SheetData();
        readonly Dictionary<string,Source> byName=new Dictionary<string,Source>(StringComparer.OrdinalIgnoreCase);
        public static ISldWorks Connect(int expected) {
            ISldWorks app=null;
            try {app=(ISldWorks)Marshal.GetActiveObject("SldWorks.Application.33");}
            catch(COMException) {app=(ISldWorks)Marshal.GetActiveObject("SldWorks.Application");}
            if(expected!=0 && app.GetProcessID()!=expected) throw new InvalidOperationException("SOLIDWORKS 进程已变更，请重新确认工程图。");
            return app;
        }
        T Try<T>(Func<T> read,T fallback,string warning=null) {
            try{return read();}catch(COMException){if(warning!=null)data.Warnings.Add(warning);return fallback;}
        }
        public SheetData Read(ISldWorks app) {
            ModelDoc2 doc=app.IActiveDoc2;
            if(doc==null || doc.GetType()!=(int)swDocumentTypes_e.swDocDRAWING)
                throw new InvalidOperationException("请先在 SOLIDWORKS 中打开或切换到工程图，再点“读取当前图纸”。");
            DrawingDoc dr=(DrawingDoc)doc;
            data.Document=doc;data.Title=doc.GetTitle(); data.Dirty=doc.GetSaveFlag();
            data.Sheet=dr.IGetCurrentSheet().GetName(); data.Pages=dr.GetSheetCount();
            ReadProps(doc,"",data.Common);
            View first=dr.IGetFirstView();
            if(first!=null) InspectView(first,data.Common);
            int count=0;
            for(View v=first==null?null:first.IGetNextView();v!=null;v=v.IGetNextView()) {
                if(++count>500) {data.Warnings.Add("视图过多，仅分析前 500 个。");break;}
                ModelDoc2 model=Try(()=>v.ReferencedDocument,null);
                string name=Try(()=>v.GetReferencedModelName(),"")??"";
                string cfg=Try(()=>v.ReferencedConfiguration,"")??"";
                if(model!=null) {
                    string path=model.GetPathName();
                    name=String.IsNullOrEmpty(path)?model.GetTitle():path;
                }
                if(name.Length==0) {data.Warnings.Add("存在无模型引用的视图，相关注解未归入模型。");continue;}
                string key=name+"\n"+cfg;
                Source s;
                if(!byName.TryGetValue(key,out s)){
                    s=new Source{Name=Path.GetFileName(name),Config=cfg};
                    byName.Add(key,s); data.Models.Add(s);
                    if(model!=null) {
                        s.Kind=model.GetType();
                        ReadProps(model,"",s);
                        if(cfg!="") ReadProps(model,cfg,s);
                        if(s.Kind==1) InspectPart(model,s);
                    } else {
                        s.Kind=name.EndsWith(".sldprt",StringComparison.OrdinalIgnoreCase)?1:name.EndsWith(".sldasm",StringComparison.OrdinalIgnoreCase)?2:0;
                        data.Warnings.Add("部分引用未加载，仅使用可读的名称和图面标注。");
                    }
                }
                s.Views++; InspectView(v,s);
            }
            if(data.Models.Count==0) {data.Warnings.Add("没有可识别的引用模型，请手动指定类型。");data.Models.Add(new Source{Name="当前图纸"});}
            if(!data.IsCurrent(app)) throw new InvalidOperationException("当前图纸已切换，请重新读取。");
            return data;
        }
        void ReadProps(ModelDoc2 doc,string config,Source s){
            try {
                var props=doc.Extension.get_CustomPropertyManager(config);
                Array names=props.GetNames() as Array;
                if(names==null)return;
                foreach(string name in names) {
                    string key=name.Trim().ToLowerInvariant();
                    if(!new[]{"材料","材质","material","表面处理","finish","surface treatment","热处理","heat treatment","description","零件名称","名称","品名","技术要求"}.Contains(key))continue;
                    string raw,value;bool resolved,linked;
                    int status=props.Get6(name,true,out raw,out value,out resolved,out linked);
                    if(status==(int)swCustomInfoGetResult_e.swCustomInfoGetResult_NotPresent || String.IsNullOrWhiteSpace(value) || value.Contains("@") || value.Contains("$") || value.Length>1000)continue;
                    value=value.Trim();
                    if(value.Contains("未指定")||value.Contains("图样名称")||value.Contains("未设置")||value=="无"||value=="-"||value=="按图"||value=="N/A")continue;
                    switch(key) {
                        case "材料": case "材质":case "material":s.Material=value;break;
                        case "表面处理":case "finish":case "surface treatment":s.Finish=value;break;
                        case "热处理":case "heat treatment":s.Heat=value;break;
                        case "技术要求": s.Facts.Add("已有技术要求属性");break;
                        default:s.Description=value;break;
                    }
                }
            }catch(COMException){data.Warnings.Add("部分自定义属性不可读。");}
        }
        void InspectPart(ModelDoc2 model,Source s) {
            var part=(PartDoc)model;
            try {
                string active=model.ConfigurationManager.ActiveConfiguration.Name;
                if(!String.IsNullOrEmpty(s.Config) && !String.Equals(active,s.Config,StringComparison.OrdinalIgnoreCase)) {
                    data.Warnings.Add("视图配置与模型当前配置不同，已跳过该模型的特征分析。");return;
                }
                if(s.Material=="") {string db;s.Material=part.GetMaterialPropertyName2(active,out db)??"";
                    if(s.Material.Contains("未指定")||s.Material.Contains("not specified"))s.Material="";}
                if(part.IsWeldment()) s.Facts.Add("焊件模型");
                var bodies=part.GetBodies2((int)swBodyType_e.swSolidBody,false) as Array;
                if(bodies!=null)foreach(Body2 body in bodies) {
                    if(body.IsSheetMetal())s.Facts.Add("钣金实体");
                    if(bodies.Length<=4 && body.GetFaceCount()<=350) InspectFaces(body,s);
                }
                int n=0;
                for(Feature f=model.IFirstFeature();f!=null;f=f.IGetNextFeature()){
                    if(++n>600){data.Warnings.Add("仅检查前 600 个顶层特征。");break;}
                    string type=f.GetTypeName2()??"";
                    if(type=="ICE")type=f.GetTypeName()??type;
                    if(type.EndsWith("Folder") || type.StartsWith("Ref") || type.Contains("ProfileFeature"))continue;
                    if(Try(()=>f.IsSuppressed(),true))continue;
                    s.Features.Add(type);
                    switch(type) {
                        case "HoleWzd":case "Hole1":case "SimpleHole":s.Facts.Add("孔特征");break;
                        case "Thread":case "CosmeticThread":s.Facts.Add("螺纹特征");break;
                        case "Revolution":case "RevCut":s.Facts.Add("旋转特征");break;
                        case "CirPattern":s.Facts.Add("圆周阵列");break;
                        case "EdgeFlange":case "SM3dBend":case "SMMiteredFlange":case "OneBend":case "SketchedBend":s.Facts.Add("折弯特征");break;
                        case "WeldMemberFeat":case "StructuralMember":s.Facts.Add("结构构件");break;
                        case "CosmeticWeldBead":case "WeldBead":s.Facts.Add("焊缝特征");break;
                    }
                }
            }catch(COMException){data.Warnings.Add("部分零件特征或材料不可读。");}
        }
        // Count only circular inner loops bordering an inward-facing cylinder.
        // Do not infer hole sizes, threading or a machining process from the loops.
        void InspectFaces(Body2 body,Source s){
            Array faces=body.GetFaces() as Array;
            if(faces==null)return;
            foreach(Face2 face in faces){
                if(!face.IGetSurface().IsPlane()) continue;
                Array loops=face.GetLoops() as Array;
                if(loops==null)continue;
                var radii=new List<double>();
                foreach(Loop2 loop in loops) {
                    if(loop.IsOuter()||loop.GetEdgeCount()!=1)continue;
                    var edges=loop.GetEdges() as Array;
                    if(edges==null||edges.Length!=1)continue;
                    var e=(Edge)edges.GetValue(0);
                    var curve=e.IGetCurve();
                    if(curve==null||!curve.IsCircle())continue;
                    Array sides=e.GetTwoAdjacentFaces2() as Array;
                    if(sides==null||!sides.Cast<Face2>().Any(x=>x!=null && x.FaceInSurfaceSense() && x.IGetSurface().IsCylinder()))continue;
                    var circle=(double[])curve.CircleParams;
                    radii.Add(Math.Round(circle[6],8));
                    s.Facts.Add("圆柱孔口");
                }
                if(radii.GroupBy(r=>r).Any(g=>g.Count()>=2))s.Facts.Add("同面等径孔组");
            }
        }
        void InspectView(View v,Source s) {
            if(s!=data.Common && Try(()=>v.IsFlatPatternView(),false))s.Facts.Add("展开视图");
            s.Dimensions+=Math.Max(0,Try(()=>v.GetDisplayDimensionCount(),0));
            if(Try(()=>v.GetSFSymbolCount(),0)>0)s.Facts.Add("粗糙度符号");
            if(Try(()=>v.GetGTolCount(),0)>0)s.Facts.Add("几何公差");
            if(Try(()=>v.GetWeldSymbolCount(),0)>0)s.Facts.Add("焊接符号");
            try {
                Array tables=v.GetTableAnnotations() as Array;
                if(tables!=null)foreach(TableAnnotation table in tables) {
                    switch((swTableAnnotationType_e)table.Type){
                        case swTableAnnotationType_e.swTableAnnotation_BillOfMaterials:s.Facts.Add("明细表");break;
                        case swTableAnnotationType_e.swTableAnnotation_BendTable:s.Facts.Add("折弯表");break;
                        case swTableAnnotationType_e.swTableAnnotation_WeldTable:s.Facts.Add("焊接表");break;
                        case swTableAnnotationType_e.swTableAnnotation_HoleChart:s.Facts.Add("孔表");break;
                    }
                }
                var items=v.GetAnnotations() as Array;
                if(items==null)return;
                foreach(Annotation a in items) {
                    if(a.Visible==(int)swAnnotationVisibilityState_e.swAnnotationHidden)continue;
                    switch((swAnnotationType_e)a.GetType()){
                        case swAnnotationType_e.swGTol:s.Facts.Add("几何公差");break;
                        case swAnnotationType_e.swSFSymbol:s.Facts.Add("粗糙度符号");break;
                        case swAnnotationType_e.swWeldBeadSymbol:case swAnnotationType_e.swWeldSymbol:s.Facts.Add("焊接符号");break;
                        case swAnnotationType_e.swCThread:s.Facts.Add("装饰螺纹");break;
                        case swAnnotationType_e.swNote:
                            Note note=a.GetSpecificAnnotation() as Note;
                            if(note!=null&&!note.IsBomBalloon())s.Notes.Add(note.GetText()??"");
                            break;
                        case swAnnotationType_e.swDisplayDimension:
                            DisplayDimension d=a.GetSpecificAnnotation() as DisplayDimension;
                            if(d==null)break;
                            if(d.IsHoleCallout())s.Facts.Add("孔标注");
                            string prefix=d.GetText((int)swDimensionTextParts_e.swDimensionTextPrefix)??"";
                            if(System.Text.RegularExpressions.Regex.IsMatch(prefix,@"(?:^|[\s×xX\-])M\s*\d*\.?\d*\s*$"))s.Facts.Add("公制螺纹标注");
                            break;
                    }
                }
            }catch(COMException){data.Warnings.Add("部分图面标注不可读。");}
        }
    }
}
