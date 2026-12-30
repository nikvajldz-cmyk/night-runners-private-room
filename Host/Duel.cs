using LocalRoom;
using System;
using System.Linq;
partial class Room{
 string driver="",partner="";
 int baseline,team;
 long lastDuel,lastNear,startDuel;
 string run="",bossRoute="";
 int rival,laps,total,step;long witnessed,finishTime,leaderAt;
 bool leadFinished,guestFinished,started;
 void ResetRace(){run=bossRoute="";laps=total=step=0;leadFinished=guestFinished=started=false;leaderAt=finishTime=witnessed=0;}
 Pose initial;
 void ClearDuel(){driver=partner="";baseline=team=0;lastDuel=lastNear=startDuel=0;ResetRace();initial=null;rival=0;}
 static float Dist(Pose a,Pose b)=>MathF.Sqrt(MathF.Pow(a.X-b.X,2)+MathF.Pow(a.Y-b.Y,2)+MathF.Pow(a.Z-b.Z,2));
 bool AdvanceDuel(Member[] cars,string mine,string other,Chapter a,Chapter b,int goal,long now){
  if(!a.CountsOK()||!b.CountsOK())return false;
  if(driver!=""&&(team!=goal||!cars.Any(x=>x.Id==driver)||!cars.Any(x=>x.Id==partner)||now-lastDuel>(leadFinished?15000:8000)))ClearDuel();
  bool onRoad=cars.All(m=>m.State.Zone==0&&now-peers[m.Id].time<850);
  float distance=Dist(cars[0].Car,cars[1].Car);
  if(driver==""){
   if(!onRoad||distance>120||a.Battle!=0&&b.Battle!=0)return false;
   var lead=a.Battle==goal?a:b;
   if(lead.Battle!=goal||lead.RivalId==0)return false;
   driver=lead==a?mine:other;partner=driver==mine?other:mine;team=goal;baseline=lead.Counts[goal-1];
   rival=lead.RivalId;startDuel=lastNear=lastDuel=now;initial=peers[partner].pose;
  }
  var src=driver==mine?a:b;
  if((driver==mine?b:a).Battle!=0||now-lastNear>(leadFinished?15000:8000)){ClearDuel();return false;}
  if(src.Battle==goal&&src.RivalId!=0)lastDuel=now;
  var peer=driver==mine?b:a;
  if(onRoad&&distance<350)lastNear=now;
  var main=src.Run;var second=peer.Run;
  if(src.RivalId!=0&&src.RivalId!=rival){rival=src.RivalId;ResetRace();}
  if(main!=null&&((src.Battle==goal&&src.RivalId==rival)||(leadFinished&&main.Key==run&&now-leaderAt<15000))){
   if(main.Key!=run){
    ResetRace();run=main.Key;bossRoute=main.Route;laps=main.Laps;total=main.Total;
    if(main.Phase<=4&&main.Passed==0&&!main.Finished&&onRoad&&distance<=120)started=true;
   }
   if(main.Route!=bossRoute||main.Laps!=laps||main.Total!=total)started=false;
   if(started&&main.Phase>=4&&main.Finished&&main.Passed==total&&!main.Missed&&!leadFinished){leadFinished=true;leaderAt=now;}
   if(started&&onRoad&&distance<350&&(peer.SeenRival==rival||leadFinished&&witnessed!=0)&&second!=null&&second.Key==run&&second.Route==bossRoute&&second.Laps==laps&&second.Total==total){
    if(second.Passed==0&&!second.Finished&&main.Passed==0&&witnessed==0)witnessed=now;
    if(witnessed!=0&&second.Passed>=step){
     if(second.Passed-step>Math.Max(2,total/3)||second.Missed||main.Phase<4&&second.Passed>0){started=false;return false;}step=second.Passed;
     if(main.Phase>=4&&second.Finished&&!second.Missed&&second.Passed==total)guestFinished=true;
    }
   }
  }
  if(leadFinished&&guestFinished&&finishTime==0)finishTime=now;
  return started&&finishTime!=0&&now-finishTime<8000&&src.Counts[goal-1]>baseline&&now-startDuel>3000;
 }
}

