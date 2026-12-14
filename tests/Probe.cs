using System;
using System.Linq;
using System.Text;
using DrawingDraft;
class Probe {
    [STAThread] static void Main(string[] args) {
        Console.OutputEncoding=Encoding.UTF8;
        var app=Reader.Connect(int.Parse(args[0]));
        var page=new Reader().Read(app);
        Console.WriteLine(page.Summary+" dirty before="+page.Dirty+" after="+app.IActiveDoc2.GetSaveFlag());
        foreach(var s in new[]{page.Common}.Concat(page.Models)){
            Console.WriteLine(s+" kind="+s.Kind+" desc="+s.Description+" material="+s.Material+" finish="+s.Finish+" heat="+s.Heat+" dims="+s.Dimensions);
            Console.WriteLine(String.Join(",",s.Features));
            Console.WriteLine(String.Join(",",s.Facts)+" notes="+s.Notes.Count);
            foreach(string note in s.Notes.Where(x=>x.Contains("技术要求")||x.Contains("螺纹")||x.Contains("毛刺")||x.Contains("齿轮")||x.Contains("未注"))) Console.WriteLine(note.Substring(0,Math.Min(250,note.Length)));
        }
        Console.WriteLine(String.Join(",",page.Warnings));
    }
}
