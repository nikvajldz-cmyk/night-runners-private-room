using System;
using System.Collections.Generic;
using System.Linq;
using LocalRoom;

sealed partial class League{
 public record Bets(Dictionary<string,string> Members,string[] Paid,string[] Offers);
 public Bets Capture()=>new(new(roster),pot.ToArray(),offer.ToArray());
 public void Resume(Bets b){
  Cancel();offer.Clear();
  foreach(var pair in b.Members)roster[pair.Key]=pair.Value;
  foreach(var id in b.Paid)if(roster.ContainsKey(id))pot.Add(id);
  foreach(var id in b.Offers)offer.Add(id);
 }
}
sealed partial class Sprint{
 public record Progress(Pose Goal,Pose Origin,Pose[] Gates,string Event,long Round,string Rival,string Previous,string[] Ready,
  Dictionary<string,Pose> Grid,Dictionary<string,int> Index,Dictionary<string,int> Times,long? Elapsed,League.Bets Bets,int Rule=0,Dictionary<string,float> Life=null,string Sky="",string Label=""){
  public bool Valid(string[] ip)=>Rule is >=0 and <=2&&(Life==null||Life.Count<=2&&Life.All(x=>Grid.ContainsKey(x.Key)&&x.Value>=0&&x.Value<=100))&&Gates is {Length:<=32}&&Gates.All(p=>p?.Valid()==true)&&Grid is {Count:<=32}&&Grid.Values.All(p=>p?.Valid()==true)&&
   Index is {Count:<=32}&&Index.Values.All(i=>i>=0&&i<=Gates.Length)&&Times is {Count:<=32}&&Times.Keys.All(Grid.ContainsKey)&&Ready is {Length:<=32}&&
   (Elapsed==null||Goal?.Valid()==true&&Elapsed>=-5000&&Elapsed<=610000)&&Bets?.Members is {Count:<=32}&&Bets.Paid is {Length:<=32}&&Bets.Offers is {Length:<=32}&&
   Bets.Members.All(x=>Grid.ContainsKey(x.Key)&&ip.Contains(x.Value))&&Bets.Members.Values.Distinct().Count()==Bets.Members.Count;
 }
 long resumeUntil;
 public Progress Save(long now)=>new(goal,gridPoint,gates,eventId,round,rival,previous,ready.ToArray(),new(grid),new(gate),new(times),start==0?null:Math.Min(610000,now-start),league.Capture(),rule,new(life),sky,routeName);
 public void Resume(Progress p,long now,long age){
  goal=p.Goal;gridPoint=p.Origin;gates=p.Gates;eventId=p.Event;round=p.Round;rival=p.Rival;previous=p.Previous;
  if(p.Elapsed is long elapsed)start=now-elapsed-age;
  foreach(var id in p.Ready)ready.Add(id);
  foreach(var x in p.Grid)grid[x.Key]=x.Value;
  foreach(var x in p.Index)gate[x.Key]=x.Value;
  foreach(var x in p.Times)times[x.Key]=x.Value;
  routeName=p.Label??"";sky=p.Sky??"";rule=pvp?p.Rule:0;life.Clear();if(p.Life!=null)foreach(var kv in p.Life)life[kv.Key]=kv.Value;lastBattle=0;league.Resume(p.Bets);resumeUntil=now+4200;
 }
}
sealed partial class ContactSolver{
 public Dictionary<string,int> Export()=>new(damage);
 public void Resume(string id,int value){if(value is >0 and <=65535)damage[id]=value;}
}
