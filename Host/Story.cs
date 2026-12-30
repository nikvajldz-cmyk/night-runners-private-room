using System;
using System.IO;
using System.Text.Json;
using System.Linq;
using System.Collections.Generic;
using LocalRoom;
partial class Room{
 record TeamJournal(string[] Keys,Chapter Shared,int Revision,int Active=0,int Done=0,int Left=0,int Right=0,int CallsLeft=0,int CallsRight=0,int JointWins=0,int Visited=0,string Campaign="",int Funded=0,int PaidWins=0,int AwaitingA=0,int AwaitingB=0,string[] Finishes=null,int[] Awards=null);
 readonly Dictionary<string,(long Serial,int Vote,long When)> storyVotes=new();
 TeamJournal journal;
 Dictionary<string,(Chapter State,long Time)> story=new();
 long retryStory;
 void ReadStory(Request r,long now){
  if(journey==null)return;
  foreach(var id in story.Keys.Where(k=>!peers.ContainsKey(k)).ToArray())story.Remove(id);
  foreach(var id in storyVotes.Keys.Where(k=>!peers.ContainsKey(k)).ToArray())storyVotes.Remove(id);
  if(r.Action==28&&r.Ctl!=null&&r.Ctl.Objective is >=0 and <=13&&r.Serial>storyVotes.GetValueOrDefault(r.Id).Serial)
   storyVotes[r.Id]=(r.Serial,r.Ctl.Objective==0?-1:r.Ctl.Objective,now);
  if(r.Story!=null&&r.Story.Valid()){
   var snap=r.Story;
   if(snap.Phone==0)snap=snap with{Line=""};if(!snap.Captions||journey.State.Team.Length!=2||!journey.State.Team.Contains(TeamIdFor(r.Id))||!story.Any(e=>e.Key!=r.Id&&now-e.Value.Time<2500&&e.Value.State.Captions&&journey.State.Team.Contains(TeamIdFor(e.Key))))snap=snap with {Line="",Pair=snap.Pair?.Kind==1?null:snap.Pair};
   story[r.Id]=(snap,now);
  }
  string TeamIdFor(string k)=>peers[k].port.Address.ToString()+"-"+peers[k].nick;
 }
 StoryBook StoryFor(Member[] cars,string id,long now){
  if(journey==null)return null;
  Chapter Latest(string key)=>story.TryGetValue(key,out var e)&&now-e.Time<5000?e.State:null;
  var a=Latest(id);
  StoryBook Wait(string reason)=>new(a,null,null,0,reason);
  if(cars.Length!=2){ClearDuel();return Wait("Ожидаем второго игрока");}
  var keys=cars.Select(TeamId).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
  var otherId=cars.First(x=>x.Id!=id).Id;
  var b=Latest(otherId);
  if(b!=null&&(a?.Captions!=true||now-story[otherId].Time>2300))b=b with {Line="",Pair=b.Pair?.Kind==1?null:b.Pair};
  if(journey.State.Team.Length!=2)return new(a,null,null,0,"Вместе войдите в гараж для регистрации");
  if(!journey.State.Team.SequenceEqual(keys))return Wait("Другая пара игроков");
  if(now<retryStory)return Wait("Проверьте журнал кампании");
  var path=journey.path+".story";
  try{
   if(journal==null&&File.Exists(path)){
    var j=JsonSerializer.Deserialize<TeamJournal>(File.ReadAllBytes(path));
    if(j?.Keys==null||!j.Keys.SequenceEqual(keys)||j.Shared?.Valid()!=true||j.Active is <0 or >13||j.Revision<1)throw new InvalidDataException();
    journal=j;
   }
   if(a==null||b==null||cars.Any(x=>x.State.Zone==1024))return new(a,b,journal?.Shared,journal?.Revision??0,"Ожидаем загрузки профилей");
   var p=journal?.Shared??new Chapter(0,0,0,0,0,0,0,0,0,0,0);
   int Both(int old,int x,int y)=>Math.Max(old,Math.Min(x,y));
   var next=new Chapter(p.Teams|(a.Teams&b.Teams),a.Houses&b.Houses,p.Tasks|(a.Tasks&b.Tasks),p.Flags|(a.Flags&b.Flags),Both(p.Wins,a.Wins,b.Wins),Both(p.Rep,a.Rep,b.Rep),a.Crew==b.Crew?a.Crew:0,Both(p.Rank,a.Rank,b.Rank),0,Math.Min(a.Parts,b.Parts),Math.Min(a.Vehicles,b.Vehicles),null,p.Bosses|(a.Bosses&b.Bosses),p.Subs|(a.Subs&b.Subs));
   var ordered=cars.OrderBy(TeamId,StringComparer.Ordinal).ToArray();
   int Vote(string who){var v=storyVotes.GetValueOrDefault(who);return now-v.When<60000?v.Vote:0;}
   var other=cars.First(x=>x.Id!=id).Id;
   int x=Vote(id),y=Vote(other),active=journal?.Active??0,done=journal?.Done??0,left=journal?.Left??0,right=journal?.Right??0;
   bool first=ordered[0].Id==id,win=false,peerWin=false,clear=false;
   if(x<0||y<0){active=0;clear=true;}
   else if(a.CountsOK()&&b.CountsOK()){
    if(active==0&&x>0&&x==y&&(done&(1<<(x-1)))==0){
     active=x;left=(first?a:b).Counts[x-1];right=(first?b:a).Counts[x-1];clear=true;
    }
    if(active>0){
     win=a.Counts[active-1]>(first?left:right);peerWin=b.Counts[active-1]>(first?right:left);
     if(win&&peerWin){done|=1<<(active-1);active=0;clear=true;}
    }
   }
   int joint=journal?.JointWins??0;
   var finishes=journal?.Finishes??new string[26];
   if(finishes.Length!=26)throw new InvalidDataException();
   if(active==0)ClearDuel();
   else if(AdvanceDuel(cars,id,other,a,b,active,now)){
    finishes=(string[])finishes.Clone();
    finishes[(ordered[0].Id==partner?0:13)+active-1]=run;
    joint|=1<<(active-1);done|=joint;active=0;clear=true;
   }
   int l=(journal?.CallsLeft??0)|(first?a:b).Calls,r=(journal?.CallsRight??0)|(first?b:a).Calls;
   next=next with{Calls=l&r};
   a=a with{Calls=first?l:r};b=b with{Calls=first?r:l};
   int visits=journal?.Visited??0;
   if(cars.All(m=>m.State.Zone==1023)&&a.House==b.House&&a.House!=0)visits|=next.Houses&(1<<a.House);
   int funded=journal?.Funded??0,paid=journal?.PaidWins??0,wa=journal?.AwaitingA??0,wb=journal?.AwaitingB??0;
   if(a.Pair?.Agreed(b.Pair)==true){
    var deal=a.Pair;
    var owner=deal.Reply?other:id;var guest=owner==id?other:id;
    if(deal.Kind==2&&bank.Settled(deal.Key,Wallet(guest),Wallet(owner),deal.Value/2)){
     int bit=1<<deal.Item;
     if((funded&bit)==0){if((owner==id)==first)wa|=bit;else wb|=bit;}
    }
    if(deal.Kind==3&&bank.Settled(deal.Key,Wallet(owner),Wallet(guest),deal.Value/2))
     paid|=joint&(1<<(deal.Item-1));
   }
   funded|=(wa&(first?a:b).Houses)|(wb&(first?b:a).Houses);
   wa&=~funded;wb&=~funded;
   var awards=journal?.Awards??new int[26];
   if(awards.Length!=26)throw new InvalidDataException();
   bool awardChanged=false;
   void RecordAward(Earned value,int recipient){
    if(value?.Valid()!=true)return;
    for(int n=recipient;n<recipient+13;n++){
     if(awards[n]!=0||finishes[n]!=value.Key||(joint&(1<<(n%13)))==0)continue;
     awards=(int[])awards.Clone();awards[n]=value.Mask;awardChanged=true;break;
    }
   }
   RecordAward(a.Prize,first?13:0);RecordAward(b.Prize,first?0:13);
   if(awardChanged||journal==null||journal.Funded!=funded||journal.PaidWins!=paid||journal.AwaitingA!=wa||journal.AwaitingB!=wb||string.IsNullOrEmpty(journal.Campaign)||journal.Visited!=visits||journal.CallsLeft!=l||journal.CallsRight!=r||p!=next||active!=journal.Active||done!=journal.Done){
    var save=new TeamJournal(keys,next,(journal?.Revision??0)+1,active,done,left,right,l,r,joint,visits,string.IsNullOrEmpty(journal?.Campaign)?Guid.NewGuid().ToString("N"):journal.Campaign,funded,paid,wa,wb,finishes,awards);
    using(var f=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(f,save);f.Flush(true);}
    File.Move(path+".tmp",path,true);journal=save;
   }
   if(clear){foreach(var m in cars)storyVotes[m.Id]=(storyVotes.GetValueOrDefault(m.Id).Serial,0,now);x=y=0;}
   return new(a,b,next,journal.Revision,"",active,done,x,y,win,peerWin,driver,joint,visits,journal.Campaign,journal.Done,funded,paid,joint==0?null:finishes.Skip(first?0:13).Take(13).ToArray(),joint==0?null:awards.Skip(first?0:13).Take(13).ToArray());
  }catch(Exception e)when(e is JsonException or IOException or UnauthorizedAccessException or InvalidDataException){retryStory=now+5000;return Wait("Не удалось открыть журнал");}
 }
}

