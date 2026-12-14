using System;
using Environment=System.Environment;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;

namespace DrawingDraft {
    internal static class Templates {
        static string PathFor(string mode) {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DrawingDraft","Templates",mode+".txt");}
        public static string Read(string mode) {
            string path=PathFor(mode);
            return File.Exists(path)?File.ReadAllText(path,Encoding.UTF8):"";
        }
        public static void Write(string mode,string text) {
            string path=PathFor(mode);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path,text.Trim(),Encoding.UTF8);
        }
    }
    internal class Editor:Form {
        static readonly Color Ink=Color.FromArgb(27,47,68),Blue=Color.FromArgb(0,96,158),Muted=Color.FromArgb(68,93,114);
        readonly Label pageName=Caption("连接当前工程图…",true),proof=Caption("",false),review=Caption("",false),status=Caption("",false);
        readonly ComboBox source=Choices(),mode=Choices();
        readonly TextBox edit=Box();
        readonly CheckBox compact=Option("精简用语",true),onlyNew=Option("只看新增",false),numbering=Option("带编号",true);
        readonly Label tally=Caption("技术要求正文",true);
        readonly ToolTip tips=new ToolTip{AutoPopDelay=24000,InitialDelay=400,ReshowDelay=150};
        static CheckBox Option(string text,bool on){
            return new CheckBox{Text=text,Checked=on,Dock=DockStyle.Fill,ForeColor=Ink,Cursor=Cursors.Hand};
        }
        readonly Button copy=ActionButton("复制正文",true),custom=ActionButton("常用条款",false),refresh=ActionButton("读取当前图纸",false);
        readonly Func<ISldWorks> connect;
        SheetData page;
        bool updating=false,changed=false;
        int lastSource=-1,lastMode=0;
        string family;
        static Label Caption(string text,bool bold) {
            return new Label{Text=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=bold?Ink:Muted,AutoEllipsis=true,UseMnemonic=false,Font=new Font("Microsoft YaHei UI",bold?10f:9.5f,bold?FontStyle.Bold:FontStyle.Regular)};
        }
        static TextBox Box(){
            return new TextBox{Dock=DockStyle.Fill,Multiline=true,AcceptsReturn=true,BorderStyle=BorderStyle.FixedSingle,ScrollBars=ScrollBars.Vertical,Font=new Font("Microsoft YaHei UI",11f),ForeColor=Ink,BackColor=Color.White,MaxLength=100000};
        }
        static ComboBox Choices(){return new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,IntegralHeight=false,DropDownHeight=320,Margin=new Padding(3,6,3,3)};}
        static Button ActionButton(string title,bool primary){
            var b=new Button{Text=title,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,ForeColor=primary?Color.White:Blue,BackColor=primary?Blue:Color.White,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
            b.FlatAppearance.BorderColor=primary?Blue:Color.FromArgb(187,208,224);
            return b;
        }
        static TableLayoutPanel Row(params int[] widths){
            var p=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=widths.Length,RowCount=1,Margin=Padding.Empty};
            foreach(var w in widths)p.ColumnStyles.Add(w==0?new ColumnStyle(SizeType.Percent,100):new ColumnStyle(SizeType.Absolute,w));
            return p;
        }
        public Editor(Func<ISldWorks> getApp){
            connect=getApp;
            Text="技术要求助手  1.1    ·    SOLIDWORKS 工程图";
            Font=new Font("Microsoft YaHei UI",10f);
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            StartPosition=FormStartPosition.CenterScreen;ShowIcon=false;
            BackColor=Color.FromArgb(244,248,251);ClientSize=new Size(732,558);MinimumSize=new Size(660,486);
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(18,12,18,14)};
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int h in new[]{44,44,58,42,0,79,6,46})grid.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
            var head=Row(0,150);head.Controls.Add(pageName,0,0);head.Controls.Add(refresh,1,0);
            var pick=Row(48,0,50,164);pick.Controls.Add(Caption("对象",false),0,0);pick.Controls.Add(source,1,0);pick.Controls.Add(Caption(" 类型",false),2,0);pick.Controls.Add(mode,3,0);
            var tail=Row(0,116,140);tail.Controls.Add(status,0,0);tail.Controls.Add(custom,1,0);tail.Controls.Add(copy,2,0);
            grid.Controls.Add(head,0,0);grid.Controls.Add(pick,0,1);grid.Controls.Add(proof,0,2);
            var options=Row(0,113,115,92);
            options.Controls.Add(tally,0,0);options.Controls.Add(compact,1,0);options.Controls.Add(onlyNew,2,0);options.Controls.Add(numbering,3,0);
            grid.Controls.Add(options,0,3);
            tips.SetToolTip(compact,"缩短内置条款，方便粘贴到窄栏。自定义条款保留原文。");
            tips.SetToolTip(onlyNew,"与读取时的注释核对，跳过已匹配的条款。连续编号的技术要求自动续号。");
            tips.SetToolTip(numbering,"图纸模板自带编号时，可取消此项。");
            foreach(var option in new[]{compact,onlyNew,numbering}){
                option.Click+=(o,e)=>{
                    if(page==null||updating)return;
                    if(!ReplaceOK()){option.Checked=!option.Checked;return;}
                    Generate();
                };
            }
            grid.Controls.Add(edit,0,4);grid.Controls.Add(review,0,5);grid.Controls.Add(tail,0,7);
            Controls.Add(grid);
            review.ForeColor=Color.FromArgb(137,79,15);status.ForeColor=Blue;
            mode.Items.AddRange(Draft.Modes);mode.SelectedIndex=0;
            refresh.Click+=(o,e)=>Reload();
            source.SelectionChangeCommitted+=(o,e)=>Change(true);
            mode.SelectionChangeCommitted+=(o,e)=>Change(false);
            copy.Click+=(o,e)=>Copy();
            custom.Click+=(o,e)=>Manage();
            edit.TextChanged+=(o,e)=>{copy.Enabled=edit.Text.Trim().Length!=0;if(!updating){changed=true;status.Text="已编辑  ·  仅保留在本窗口";tally.Text="正文  ·  已编辑";}};
            edit.KeyDown+=(o,e)=>{
                if(e.Control&&e.KeyCode==Keys.A){edit.SelectAll();e.SuppressKeyPress=true;}
                if(e.Control&&e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Copy();}
            };
            FormClosed+=(o,e)=>{tips.Dispose();page=null;};
            Shown+=(o,e)=>Reload();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==(Keys.Control|Keys.Enter)){Copy();return true;}
            if(key==Keys.Escape){Close();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        bool ReplaceOK(){return !changed||MessageBox.Show(this,"重新生成会替换尚未复制的编辑内容。继续吗？","保留编辑",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
        public void Reload(){
            if(updating||!ReplaceOK())return;
            updating=true;UseWaitCursor=true;
            try{
                var next=new Reader().Read(connect());
                page=next;pageName.Text=page.Summary;tips.SetToolTip(pageName,page.Summary);source.Items.Clear();
                onlyNew.Checked=false;
                source.Items.AddRange(page.Models.ToArray());
                source.SelectedIndex=page.Models.Count==1?0:-1;mode.SelectedIndex=0;
                Generate();
            }catch(Exception ex){
                status.Text="本次读取失败  ·  可重新读取";
                review.Text=ex is COMException?"无法连接当前 SOLIDWORKS，请确认工程图已打开、软件空闲且两个程序权限一致。":ex.Message;
                if(page==null){pageName.Text="尚未读取工程图";copy.Enabled=custom.Enabled=source.Enabled=mode.Enabled=false;edit.ReadOnly=true;}
                else {pageName.Text="上次读取  ·  "+page.Summary;}
            }finally{updating=false;UseWaitCursor=false;}
        }
        void Change(bool reset){
            if(!ReplaceOK()){source.SelectedIndex=lastSource;mode.SelectedIndex=lastMode;return;}
            if(reset){mode.SelectedIndex=0;onlyNew.Checked=false;}
            Generate();
        }
        void Generate(){
            updating=true;
            try {
                source.Enabled=true;lastSource=source.SelectedIndex;lastMode=mode.SelectedIndex;
                var item=source.SelectedItem as Source;
                edit.ReadOnly=item==null;custom.Enabled=mode.Enabled=item!=null;
                edit.Clear();changed=false;copy.Enabled=false;tally.Text="技术要求正文";
                compact.Enabled=numbering.Enabled=onlyNew.Enabled=item!=null;
                if(item==null){proof.Text="当前页有多个模型或配置，请先在“对象”中选择。";review.Text="";status.Text="等待选择对象";return;}
                var d=Draft.Generate(page,item,lastMode);
                family=d.Mode;proof.Text=(lastMode==0?"识别为":"已指定")+family+"    |    "+d.Evidence;
                review.Text="请核对    "+d.Review;tips.SetToolTip(review,review.Text);tips.SetToolTip(proof,proof.Text);
                custom.Enabled=d.Lines.Count>0;
                string all="",specific="";
                if(custom.Enabled)try{all=Templates.Read("全部类型");specific=Templates.Read(family);}
                catch(Exception){review.Text="未能读取常用条款。 "+review.Text;}
                Result result=Formatting.Render(d,all,specific,compact.Checked,onlyNew.Checked,numbering.Checked);
                edit.Text=result.Text;
                tally.Text="正文 "+result.Count+" 条"+(result.Existing>0?"    ·    "+(onlyNew.Checked?"已略过 ":"图上已有 ")+result.Existing+" 条":"");
                status.Text=custom.Enabled?"可编辑  ·  Ctrl + Enter 复制正文":"请选择类型";
                if(onlyNew.Checked&&result.Count==0&&result.Existing>0){
                    status.Text="无新增条款，可取消“只看新增”查看全文";
                    review.Text="当前建议均已在图中找到。可直接在上方输入补充要求。";
                }
                tips.SetToolTip(tally,"最长条款 "+result.Longest+" 个字符（不含编号）。复制内容不含标题和提示。");
                edit.SelectionStart=0;edit.ScrollToCaret();
            }catch(Exception ex){status.Text="生成或读取常用条款失败";review.Text=ex.Message;}
            finally{updating=false;}
        }
        void Copy(){
            if(String.IsNullOrWhiteSpace(edit.Text))return;
            bool matches=false;
            try{matches=page!=null&&page.IsCurrent(connect());}catch(COMException){}catch(InvalidOperationException){}
            if(!matches&&MessageBox.Show(this,"当前工程图或图纸页已变化，或无法核对来源。\r\n\r\n仍要复制「"+pageName.Text+"」的草稿吗？\r\n选“否”将保留草稿，可再点“读取当前图纸”。","请确认复制来源",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try {
                Clipboard.SetDataObject(edit.Text.Trim(),true,5,80);
                changed=false;status.Text="已复制正文  ·  可粘贴到技术要求栏";
            }catch(Exception){status.Text="剪贴板忙，请选中正文后按 Ctrl + C";}
        }
        void Manage(){
            if(!ReplaceOK())return;
            try{
                using(var dialog=new Form{Text="常用条款  ·  保存到本机",Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(574,408),MinimizeBox=false,ShowIcon=false,MinimumSize=new Size(450,370),AutoScaleMode=AutoScaleMode.Dpi}){
                    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(14)};
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                    foreach(int h in new[]{34,32,0,32,0,46})layout.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,50):new RowStyle(SizeType.Absolute,h));
                    var all=Box();var special=Box();all.Text=Templates.Read("全部类型");special.Text=Templates.Read(family);
                    layout.Controls.Add(Caption("每行一条，无需编号。保存后自动追加到对应草稿，留空可取消。",false),0,0);
                    layout.Controls.Add(Caption("所有图纸通用",true),0,1);layout.Controls.Add(all,0,2);
                    layout.Controls.Add(Caption("仅用于「"+family+"」",true),0,3);layout.Controls.Add(special,0,4);
                    var buttons=Row(0,100,172);var cancel=ActionButton("取消",false);var save=ActionButton("保存并重新生成",true);
                    cancel.DialogResult=DialogResult.Cancel;save.DialogResult=DialogResult.OK;dialog.CancelButton=cancel;
                    buttons.Controls.Add(cancel,1,0);buttons.Controls.Add(save,2,0);layout.Controls.Add(buttons,0,5);
                    dialog.Controls.Add(layout);
                    if(dialog.ShowDialog(this)==DialogResult.OK){Templates.Write("全部类型",all.Text);Templates.Write(family,special.Text);Generate();}
                }
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"常用条款读写失败");}
        }
    }
}
