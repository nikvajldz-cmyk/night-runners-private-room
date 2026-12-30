using System;
using System.IO;
using System.Text.Json;
namespace LocalRoom;
public record DuoFinish(string Campaign,string Key,int Team,int Personal,int Leader){
 public static DuoFinish Start(StoryBook b,RunState own){
  var rival=b?.Peer?.Run;
  if(b?.Active is not (>=1 and <=13)||own==null||own.Finished||own.Passed!=0||!own.Valid()||rival?.Key!=own.Key||rival.Route!=own.Route||rival.Total!=own.Total||rival.Passed!=0||b.Peer.Battle!=b.Active||!b.Peer.CountsOK()||b.Mine?.CountsOK()!=true||!Guid.TryParseExact(b.Campaign,"N",out _)||(b.JointWins&(1<<(b.Active-1)))!=0)return null;
  return new(b.Campaign,own.Key,b.Active,b.Mine.Counts[b.Active-1],b.Peer.Counts[b.Active-1]);
 }
 public bool Completed(StoryBook b,RunState own){
  var other=b?.Peer?.Run;
  return b?.Campaign==Campaign&&own?.Key==Key&&other?.Key==Key&&own.Finished&&other.Finished&&own.Valid()&&other.Valid()&&own.Route==other.Route&&own.Total==other.Total&&own.Passed==own.Total&&other.Passed==other.Total&&(b.JointWins&(1<<(Team-1)))!=0&&b.Peer.CountsOK()&&b.Peer.Counts[Team-1]>Leader;
 }
 public static string ProofPath(string root,string campaign,int team){
  if(!Guid.TryParseExact(campaign,"N",out _)||team<1||team>13)throw new InvalidDataException();
  return Path.Combine(root,campaign+"-crew-"+team+".json");
 }
 public bool Witness(string root,RunState own){
  if(own==null||!own.Valid()||own.Key!=Key||!own.Finished||own.Missed||own.Passed!=own.Total||!Guid.TryParseExact(Key,"N",out _))return false;
  Directory.CreateDirectory(root);
  var path=ProofPath(root,Campaign,Team)+".finish";
  using(var f=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(f,this);f.Flush(true);}
  File.Move(path+".tmp",path,true);return true;
 }
 public void Save(string root){
  string p=ProofPath(root,Campaign,Team);
  Directory.CreateDirectory(root);
  if(File.Exists(p))return;
  File.WriteAllBytes(p+".tmp",JsonSerializer.SerializeToUtf8Bytes(this));File.Move(p+".tmp",p);
 }
 public static DuoFinish Pending(string root,StoryBook book){
  if(book?.Mine?.CountsOK()!=true||book.JointWins==0)return null;
  for(int i=1;i<=13;i++){
   if((book.JointWins&(1<<(i-1)))==0)continue;
   var f=ProofPath(root,book.Campaign,i);
   if(File.Exists(f+".used"))continue;
   if(!File.Exists(f)&&book.FinishKeys?.Length==13&&Guid.TryParseExact(book.FinishKeys[i-1],"N",out _)&&File.Exists(f+".finish")){
    var local=JsonSerializer.Deserialize<DuoFinish>(File.ReadAllBytes(f+".finish"));
    if(local?.Team==i&&local.Campaign==book.Campaign&&local.Key==book.FinishKeys[i-1]&&local.Personal==book.Mine.Counts[i-1]&&book.Peer?.CountsOK()==true&&book.Peer.Counts[i-1]>local.Leader)local.Save(root);
   }
   if(!File.Exists(f))continue;
   var v=JsonSerializer.Deserialize<DuoFinish>(File.ReadAllBytes(f));
   if(v!=null&&v.Team==i&&v.Campaign==book.Campaign&&Guid.TryParseExact(v.Key,"N",out _)&&v.Personal==book.Mine.Counts[i-1])return v;
  }
  return null;
 }
 public bool Apply(string root,StoryBook b,Func<int> read,Action add){
  if(Pending(root,b)!=this||read()!=Personal)return false;
  using(var fs=new FileStream(ProofPath(root,Campaign,Team)+".used",FileMode.CreateNew,FileAccess.Write,FileShare.None)){fs.WriteByte(1);fs.Flush(true);}
  add();return read()==Personal+1;
 }
}
