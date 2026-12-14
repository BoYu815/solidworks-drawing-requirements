using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DrawingDraft {
    internal sealed class Draft {
        public static readonly string[] Modes={"自动识别","一般零件","轴类零件","齿轮","钣金件","焊接件","铸件","装配图","弹簧","塑料成型件"};
        public string Mode, Evidence, Review;
        public List<Clause> Lines;
        public ExistingNotes Known;
        public string Body {get{return Formatting.Render(this,"","",false,false,true).Text;}}
        public static Draft Generate(SheetData page,Source model,int choice) {
            bool single=page.Models.Count==1;
            var facts=new HashSet<string>(model.Facts);
            if(single)facts.UnionWith(page.Common.Facts);
            string title=model.Name+" "+model.Description+(single?" "+page.Common.Description+" "+page.Title:"");
            var individual=single?model.Notes.Concat(page.Common.Notes):model.Notes;
            string notes=String.Join("\n",individual);
            Func<string,bool> has=keys=>keys.Split('|').Any(facts.Contains);
            Func<string,bool> named=pattern=>Regex.IsMatch(title,pattern,RegexOptions.IgnoreCase);
            bool thread=has("装饰螺纹|公制螺纹标注|螺纹特征")||Regex.IsMatch(notes,@"(?:^|[\s×xX\-])M\d+(?:\.\d+)?(?:[×xX\-]|$|\s)",RegexOptions.Multiline);
            bool hole=has("圆柱孔口|孔特征|孔标注|孔表|同面等径孔组");
            bool weld=has("焊接符号|焊接表|焊缝特征");
            bool sheet=has("折弯表|展开视图|钣金实体|折弯特征");
            int mode=choice;
            if(mode==0){
                if(model.Kind==0&&model.Views==0)mode=0;
                else if(model.Kind==2)mode=7;
                else if(weld||named("焊接件|焊合件|焊接总成"))mode=5;
                else if(sheet||named("钣金|折弯件"))mode=4;
                else if(named("齿轮(?!箱|座|盖|罩|泵|架|轴承)|齿圈(?!座)|蜗轮(?!箱)|\\bgear\\b"))mode=3;
                else if(named("弹簧(?!座|垫|片|套|夹|销|支架)|\\bspring\\b"))mode=8;
                else if(named("铸件|铸造件|\\bcasting\\b"))mode=6;
                else if(named("注塑件|塑料成型件"))mode=9;
                else if(named(@"(?:主轴|芯轴|传动轴|输入轴|输出轴|转轴|心轴|阶梯轴|销轴|光轴)(?!箱|承|座|套|盖|支架)|(?:^|[\s_\-])轴(?:\.|\s|$)|\bshaft\b"))mode=2;
                else if(model.Kind==1)mode=1;
            }
            var review=new List<string>(page.Warnings);
            var lines=new List<Clause>();
            string mat=model.Material;
            if(single && mat=="")mat=page.Common.Material;
            if(!single)review.Add("仅分析所选模型，图纸级标注请单独核对。");
            if(mode==0)review.Add("类型不明确，请先选择零件或装配类型。");
            if(mode==1 && choice==0)review.Add("按一般零件拟稿，请确认毛坯和加工方式。");
            if(mat=="" && mode!=7 && mode!=0)review.Add("未读到有效材料，请核对材质。");
            if(model.Kind==2 && mode!=7)review.Add("引用为装配体，请确认所选工艺适用。");
            if(individual.Any(note=>Regex.IsMatch(note,@"技术要求\s*[:：]?\s*[^：:\s]|去[除掉]?毛刺|未注公差|去锐边"))||has("已有技术要求属性"))
                review.Add("检测到已有要求，请合并并避免重复。");
            if(has("焊件模型|结构构件")&&!weld&&mode!=5)review.Add("检测到焊件环境，请确认有无焊接工序。");
            if(thread)facts.Add("螺纹");
            if(mode==7){
                if(has("明细表"))lines.Add(new Clause("装配前按明细表核对零部件的规格及数量。","按明细表核对零部件规格和数量。"));
                lines.Add(new Clause("装配前清除各配合面上的毛刺和异物，装配时不得损伤配合面。","配合面去毛刺、清洁，装配时不得损伤。"));
                lines.Add(new Clause("各零部件应按图示方向装配到位，装配后检查连接部位，不得有松脱。","按图装配到位，连接处不得松脱。"));
                if(named("减速器|齿轮箱|传动机构|回转机构"))lines.Add(new Clause("装配后检查各转动部件，转动应灵活、无卡滞。","各转动部件应转动灵活、无卡滞。"));
                if(weld)lines.Add(new Clause("焊接部位按图示焊接符号施工，焊后清除焊渣和飞溅物。","按图施焊，清除焊渣及飞溅物。"));
                review.Add("核对装配间隙、紧固和试验要求。");
            } else if(mode!=0) {
                switch(mode){
                    case 2:
                        lines.Add(new Clause("轴颈及轴肩端面不得有碰伤、划痕和压痕。","轴颈、轴肩端面不得有碰伤、划痕及压痕。"));
                        if(named("键槽")||has("键槽"))lines.Add(new Clause("键槽两侧及槽口应去除毛刺，不得损伤工作面。","键槽去毛刺，不得损伤工作面。"));
                        review.Add("核对轴颈配合、跳动及热处理要求。");break;
                    case 3:
                        lines.Add(new Clause("清除齿端和齿槽内的毛刺，齿面不得有磕碰、划伤及裂纹。","齿端、齿槽去毛刺，齿面无磕碰、划伤及裂纹。"));
                        lines.Add(new Clause("齿形及齿向检验按图样规定执行，检验后保护齿面。","按图检验齿形和齿向，检后保护齿面。"));
                        review.Add("核对齿轮参数、精度等级和齿面硬度。");break;
                    case 4:
                        lines.Add(new Clause("下料后去除切边毛刺，板面不得有明显压痕或划伤。","切边去毛刺，板面不得有明显压痕或划伤。"));
                        if(has("折弯特征|折弯表")||named("折弯")) {
                            lines.Add(new Clause("折弯处不得有裂纹，成形后按图检验折弯角度及外形尺寸。","折弯处无裂纹，按图检验折弯角及外形尺寸。"));
                            if(hole)lines.Add(new Clause("成形后复检各孔相对折弯边的位置。"));
                        }
                        review.Add("核对板厚、折弯方向和表面处理。");break;
                    case 5:
                        lines.Add(new Clause("焊前清除焊接区域的油污、锈蚀及其他杂物。","焊前清除焊区油污、锈蚀及杂物。"));
                        lines.Add(new Clause("焊缝不得有裂纹，焊后清除焊渣及飞溅物。","焊缝不得有裂纹，清除焊渣及飞溅物。"));
                        lines.Add(new Clause("焊后检查构件变形及各连接部位的相对位置。","焊后检查变形及连接处相对位置。"));
                        review.Add("核对焊缝尺寸、焊接工艺和检验等级。");break;
                    case 6:
                        lines.Add(new Clause("清除浇冒口、飞边和残留型砂，铸件表面不得有裂纹。","清除浇冒口、飞边和型砂，铸件不得有裂纹。"));
                        lines.Add(new Clause("加工面不得有影响使用的缩孔、夹渣等缺陷。"));
                        review.Add("核对铸造方法、加工余量及缺陷验收条件。");break;
                    case 8:
                        lines.Add(new Clause("弹簧表面不得有裂纹、折叠和影响使用的划伤。","弹簧不得有裂纹、折叠及影响使用的划伤。"));
                        lines.Add(new Clause("弹簧端部去毛刺，成形后检查自由状态下的外形尺寸。","端部去毛刺，检查自由状态外形尺寸。"));
                        review.Add("核对载荷、变形量、端部形式及热处理。");break;
                    case 9:
                        lines.Add(new Clause("修整浇口和飞边，制件不得有裂纹、缺料及影响装配的变形。","修整浇口、飞边，不得有裂纹、缺料及影响装配的变形。"));
                        lines.Add(new Clause("脱模及修整时不得损伤制件表面。"));break;
                }
                if(mode==1||mode==2||mode==6)
                    lines.Add(new Clause(hole?"去除加工边缘及各孔口毛刺，不得损伤孔壁。":"去除加工毛刺，保留图示棱边形状。",hole?"加工边及孔口去毛刺，不得损伤孔壁。":"去除加工毛刺，保留图示棱边形状。"));
                if(has("同面等径孔组") && mode!=8)
                    lines.Add(new Clause("按图检验同组各孔的孔径及相对位置，孔内不得残留异物。","按图检查孔径和孔位，清除孔内异物。"));
                else if(hole && mode!=8)lines.Add(new Clause("清理各孔，孔内不得残留异物。"));
                if(thread)lines.Add(new Clause("螺纹牙型应完整，清除牙间毛刺及切屑，不得有碰伤。","螺纹牙型完整、无碰伤，去除毛刺及切屑。"));
                if(mode==1){
                    if(has("旋转特征"))lines.Add(new Clause("加工后的回转表面及端面不得有划伤或磕碰。","回转面及端面不得有划伤或磕碰。"));
                    else lines.Add(new Clause("加工表面不得有划伤、磕碰等缺陷。"));
                }
                if(has("粗糙度符号"))lines.Add(new Clause("表面粗糙度按图中标注执行。","表面粗糙度按图示要求执行。"));
                if(has("几何公差"))lines.Add(new Clause("按图示公差框格及相应基准检验几何公差。","按图示框格及相应基准检验几何公差。"));
            }
            var attributes=new List<string>();
            if(mat!="")attributes.Add("材料 "+mat);
            foreach(var s in single?new[]{model,page.Common}:new[]{model}){
                if(s.Heat!="")review.Add("核对热处理属性「"+s.Heat+"」。");
                if(s.Finish!="")review.Add("核对表面处理属性「"+s.Finish+"」。");
            }
            if(model.Description!="")attributes.Add(model.Description);
            attributes.Add((model.Dimensions+(single?page.Common.Dimensions:0))+" 个显示尺寸");
            attributes.AddRange(facts);
            if(mode!=0)review.Add("未注公差和工艺参数请按设计依据补充。");
            return new Draft{ Mode=mode==0?"待指定":Modes[mode],Evidence=String.Join("  ·  ",attributes),
                Review=String.Join(" ",review.Distinct()),Lines=lines,Known=new ExistingNotes(individual) };
        }
    }
}
