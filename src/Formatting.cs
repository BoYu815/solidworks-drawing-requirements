using System;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace DrawingDraft {
    // Both versions are authored together. Never abbreviate user text or cut off a clause.
    internal class Clause {
        public readonly string Full, Short;
        public Clause(string full,string brief=null){Full=full;Short=brief??full;}
    }
    internal sealed class Result {
        public string Text;
        public int Existing, Count, Longest;
    }
    internal sealed class ExistingNotes {
        readonly HashSet<string> known=new HashSet<string>();
        public int Next=1;
        static readonly Regex number=new Regex(@"^\s*(?:[（(](\d{1,3})[）)]|(\d{1,3})(?:[、)）]|[.．](?!\d)))\s*");
        static string Key(string value){
            // Retain signs, decimal points, units, limits and internal punctuation.
            return Regex.Replace(value,@"\s+","").TrimEnd('。','；',';').Replace('，',',');
        }
        public bool IsKnown(Clause line){return known.Contains(Key(line.Full))||known.Contains(Key(line.Short));}
        public ExistingNotes(IEnumerable<string> notes) {
            var ends=new List<int>();
            foreach(var note in notes){
                string text=Regex.Replace(note??"",@"\r\n?","\n");
                Match heading=Regex.Match(text,@"(?:^|\n)\s*技术要求\s*[:：]?\s*");
                if(heading.Success)text=text.Substring(heading.Index+heading.Length);
                int last=0; bool sequential=true;
                var paragraph=new StringBuilder();
                foreach(string row in text.Split('\n')){
                    string line=row.Trim();
                    if(line.Length==0)continue;
                    Match m=number.Match(line);
                    if(m.Success){
                        int n=Int32.Parse(m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Value);
                        sequential&=n==last+1;last=n;
                        if(paragraph.Length>0)known.Add(Key(paragraph.ToString()));
                        paragraph.Clear();line=line.Substring(m.Length);
                    }
                    if(!m.Success&&paragraph.Length>0&&Regex.IsMatch(paragraph.ToString(),@"[。;；]$")){
                        known.Add(Key(paragraph.ToString()));paragraph.Clear();
                    }
                    paragraph.Append(line);
                }
                if(paragraph.Length>0)known.Add(Key(paragraph.ToString()));
                if(heading.Success&&last>0)ends.Add(sequential?last:0);
            }
            if(ends.Count==1)Next=ends[0]+1;
        }
    }
    internal static class Formatting {
        public static Result Render(Draft d,string common,string special,bool brief,bool onlyNew,bool numbers) {
            var seen=new HashSet<string>();
            var result=new Result();var lines=new List<string>();
            int start=onlyNew?d.Known.Next:1;
            var extra=(common+"\n"+special).Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0).Select(x=>new Clause(x));
            foreach(var line in d.Lines.Concat(extra)){
                if(seen.Contains(line.Full)||seen.Contains(line.Short))continue;
                seen.Add(line.Full);seen.Add(line.Short);
                if(d.Known.IsKnown(line)){
                    result.Existing++;
                    if(onlyNew)continue;
                }
                string content=brief?line.Short:line.Full;
                lines.Add((numbers?(start+lines.Count)+". ":"")+content);
                result.Longest=Math.Max(result.Longest,content.Length);
            }
            result.Count=lines.Count;result.Text=String.Join("\r\n",lines);
            return result;
        }
    }
}
