using JapaneseAI.BLL.DTOs.Dokkai;
namespace JapaneseAI.BLL.Services;
public static class DokkaiPolicy {
 public static readonly string[] Topics=["Daily life","Travel","Work","School","Culture","Environment"];
 public static string RandomTopic()=>Topics[Random.Shared.Next(Topics.Length)];
 public static string TopicGroup(string topic){
 var t=topic.ToLowerInvariant();
 foreach(var group in new[]{new[]{"Travel","travel","du lịch","旅行","観光"},new[]{"Work","work","công việc","仕事"},new[]{"School","school","trường học","学校"},new[]{"Culture","culture","văn hóa","文化"},new[]{"Environment","environment","môi trường","環境"},new[]{"Daily life","daily","đời sống","生活"}}){if(group.Skip(1).Any(t.Contains))return group[0];}return "Other";
 }
 public static int Count(int level,string kind)=> (level,kind) switch {
 (>=1 and <=5,"short")=>1,(4 or 5,"medium")=>2,(>=1 and <=3,"medium")=>3,
 (1 or 3,"long")=>4,(2,"thematic")=>3,(1,"thematic")=>4,(2,"integrated")=>2,(1,"integrated")=>3,_=>throw new ArgumentException("Unsupported level or reading type.")};
 public static int Length(int level,string kind)=>kind switch {"short"=>level switch{5=>80,4=>150,3=>180,_=>200},"medium"=>level switch{5=>250,4=>450,3=>350,2=>500,_=>500},"long"=>level==3?550:1000,"thematic"=>level==2?900:1000,"integrated"=>level==2?600:700,_=>200};
 public static DateOnly Day(DateTimeOffset now)=>DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime);
 public static DokkaiContent Validate(DokkaiContent c,int level,string kind){
 var count=Count(level,kind);var length=Length(level,kind);
 if(c.Passages is null||c.Passages.Length==0||c.Passages.Any(string.IsNullOrWhiteSpace))throw new ArgumentException("Passage text is missing.");
 // Some models return each paragraph as an array item. A non-integrated task is still one document.
 if(kind!="integrated"&&c.Passages.Length>1)c=c with{Passages=[string.Join("\n\n",c.Passages)]};
 if(c.Passages.Length!=(kind=="integrated"?2:1))throw new ArgumentException($"Expected {(kind=="integrated"?2:1)} document(s); received {c.Passages.Length}.");
 var actual=c.Passages.Sum(x=>x.Count(ch=>!char.IsWhiteSpace(ch)));
 if(actual<length*0.5||actual>length*2)throw new ArgumentException($"Passage length {actual} characters; expected {length/2}–{length*2} for N{level}/{kind}.");
 if(c.Questions is null||c.Questions.Length!=count)throw new ArgumentException("Incorrect question count.");
 foreach(var q in c.Questions){if(q is null||string.IsNullOrWhiteSpace(q.Prompt)||q.Options is null||q.Options.Length!=4||q.Options.Any(string.IsNullOrWhiteSpace)||q.Options.Select(x=>x.Trim()).Distinct().Count()!=4||q.Correct<0||q.Correct>3||(string.IsNullOrWhiteSpace(q.ExplanationVi)&&string.IsNullOrWhiteSpace(q.ExplanationEn))||string.IsNullOrWhiteSpace(q.Evidence)||!c.Passages.Any(x=>x.Contains(q.Evidence)))throw new ArgumentException("Incomplete question, answer or evidence.");}
 return c with{Title=string.IsNullOrWhiteSpace(c.Title)?$"N{level} · {kind}":c.Title};
 }
}
