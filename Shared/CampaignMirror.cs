using System;
using System.IO;
using System.Text.Json;
namespace LocalRoom;
public static class CampaignMirror{
 public record Copy(string Campaign,int Revision,int Completed,int Duos,int Visited,Chapter Milestones,int Funded=0,int PaidWins=0);
 public static bool Save(string dir,StoryBook book){
  if(book?.Joint==null||!Guid.TryParseExact(book.Campaign,"N",out _)||book.Revision<=0||book.Completed is <0 or >8191||(book.JointWins&~book.Completed)!=0||(book.Visited&~4070)!=0||(book.Funded&~4070)!=0||(book.PaidWins&~book.JointWins)!=0||!book.Joint.Valid())return false;
  Directory.CreateDirectory(dir);
  var path=Path.Combine(dir,book.Campaign+".json");
  if(File.Exists(path)){
   var old=JsonSerializer.Deserialize<Copy>(File.ReadAllBytes(path));
   if(old==null||old.Campaign!=book.Campaign||(old.Funded&~book.Funded)!=0||(old.PaidWins&~book.PaidWins)!=0||old.Revision>book.Revision||(old.Completed&~book.Completed)!=0||(old.Duos&~book.JointWins)!=0||(old.Visited&~book.Visited)!=0)return false;
   if(old.Revision==book.Revision)return true;
  }
  var next=new Copy(book.Campaign,book.Revision,book.Completed,book.JointWins,book.Visited,book.Joint with{Prize=null,Pair=null,Line="",Phone=0,Run=null,Counts=null},book.Funded,book.PaidWins);
  using(var f=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(f,next);f.Flush(true);}
  File.Move(path+".tmp",path,true);return true;
 }
}
