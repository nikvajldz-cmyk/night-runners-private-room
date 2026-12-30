using System;
using System.Collections.Generic;
using System.Linq;
using LocalRoom;
sealed partial class Sprint {
 public League league=new();
 readonly HashSet<string> ready=new();
 readonly HashSet<string> votes=new();
 bool contact;
 string rival="",previous="";
 long round;string eventId="";
 public bool Running=>grid.Count>times.Count;
 public bool Eligible(string id)=>rival==""||id==previous||id==rival;
 Pose goal,gridPoint;
 Pose[] gates=Array.Empty<Pose>();
 readonly Dictionary<string,int> gate=new();
 long start;
 readonly Dictionary<string,Pose> grid=new();
 readonly Dictionary<string,(Pose pos,long at)> samples=new();
 static bool Crossed(Pose target,float radius,Pose from,Pose to,long elapsed){
  if(D(target,to)<radius)return true;
  if(from==null||elapsed<1||elapsed>450||D(from,to)>elapsed*.135f+1.5f)return false;
  var x=to.X-from.X;var y=to.Y-from.Y;var z=to.Z-from.Z;
  float d=x*x+y*y+z*z;if(d<.01f)return false;
  float t=((target.X-from.X)*x+(target.Y-from.Y)*y+(target.Z-from.Z)*z)/d;
  return t>0&&t<1&&D(target,new Pose(from.X+t*x,from.Y+t*y,from.Z+t*z,0))<radius;
 }
 readonly Dictionary<string,int> times=new();
 readonly Dictionary<string,long> commands=new();
 static float D(Pose a,Pose b)=>MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y)+(a.Z-b.Z)*(a.Z-b.Z));
 public void Update(Request r,bool owner,long now,Member[] all){
  if(owner&&previous!=r.Id){
   previous=r.Id;
   if(now>=resumeUntil&&!Running&&goal!=null){ready.Clear();ready.Add(previous);rival="";round++;league.ResetOffers();}
  }
  if(now>=resumeUntil&&!Running&&rival!=""&&!all.Any(m=>m.Id==rival)){goal=null;routeName="";rival="";ready.Clear();league.ResetOffers();}
  votes.RemoveWhere(id=>!all.Any(m=>m.Id==id));if(now>=resumeUntil)ready.RemoveWhere(id=>!all.Any(m=>m.Id==id));
  foreach(var id in commands.Keys.Where(id=>!all.Any(m=>m.Id==id)).ToArray())commands.Remove(id);
  if(r.Serial>commands.GetValueOrDefault(r.Id)){
   commands[r.Id]=r.Serial;
   if(owner&&r.Action==31&&!Running&&pvp){
    rule=(rule+1)%3;ResetBattle();ready.Clear();if(goal!=null)ready.Add(r.Id);
    grid.Clear();times.Clear();gate.Clear();league.ResetOffers();start=0;round++;
   }
   if(r.Action==8 && !votes.Remove(r.Id))votes.Add(r.Id);
   if(owner&&r.Action==7||r.Action==8&&votes.Count>all.Length/2){contact=!contact;votes.Clear();}
   if(owner&&r.Action==21&&gates.Length>0)notice="Use route start selector";
   if(owner&&r.Action==21&&gates.Length==0&&!Running&&goal!=null&&(r.State?.Zone??0)==0&&D(goal,r.Car)>100)gridPoint=r.Car;
   if(r.Action==5&&goal!=null&&Eligible(r.Id)&&!Running)ready.Add(r.Id);
   if(r.Action==6){ready.Remove(r.Id);if(grid.ContainsKey(r.Id))times.TryAdd(r.Id,-1);}
   if(owner&&!Running&&r.Action==15&&goal!=null){var id=r.Ctl?.Target??"";if(id==""||all.Any(m=>m.Id==id&&id!=r.Id)){rival=id;round++;ready.Clear();ready.Add(r.Id);league.ResetOffers();grid.Clear();times.Clear();start=0;}}
   if(owner&&r.Action==14)league.Cycle();
   bool course=r.Action==13&&r.Ctl?.End?.Valid()==true&&r.Ctl.Gates is {Length:>0 and <=32}&&r.Ctl.Gates.All(g=>g?.Valid()==true);
   var origin=r.Ctl?.Origin??r.Car;
   if(owner&&r.Action==13&&!Running&&(!course||!origin.Valid()||D(origin,r.Car)>45||!CheckRoute(origin,r.Ctl.Gates,r.Ctl.End)||(r.State?.Zone??0)!=0)){notice="Invalid road points";course=false;}
   if(owner&&(r.Action==3||!Running&&(r.Action==1&&(r.State?.Zone??0)==0||course))){ResetBattle();rival="";round++;routeName=course?new string((r.Ctl.Route??"").Where(c=>!char.IsControl(c)&&c!=60&&c!=62).Take(48).ToArray()):"";gridPoint=course?origin:null;gate.Clear();league.ResetOffers();gates=course?r.Ctl.Gates:Array.Empty<Pose>();league.Cancel();ready.Clear();ready.Add(r.Id);goal=course?r.Ctl.End:r.Action==1?r.Car:null;start=0;times.Clear();grid.Clear();}
   if(owner&&(r.State?.Zone??0)==0&&(r.Action==2||r.Action==9) && goal!=null && (D(goal,r.Car)>100||gates.Any(g=>D(g,r.Car)>100)) && (gridPoint==null||D(gridPoint,r.Car)<45) && (start==0||now-start>600000||times.Count==grid.Count)){
    var near=r.Action==9?all.Where(m=>m.Id==r.Id).ToArray():all.Where(m=>(m.State?.Zone??0)==0&&Eligible(m.Id)&&ready.Contains(m.Id)&&D(m.Car,gridPoint??r.Car)<45).ToArray();
    if(near.Length>=(r.Action==9?1:2)&&near.Any(m=>m.Id==r.Id)&&AcceptGrid(near,r.Car,r.Action)){ResetBattle();if(r.Action==2)league.Begin(near.Select(m=>m.Id));samples.Clear();eventId=Guid.NewGuid().ToString("N");gate.Clear();start=now+5000;times.Clear();grid.Clear();foreach(var m in near)grid[m.Id]=m.Car;}
   }
  }
  if(start==0)return;
  foreach(var id in grid.Keys)if(now>=resumeUntil&&!all.Any(m=>m.Id==id)||now-start>600000)times.TryAdd(id,-1);
  BattleTick(now,all);
  league.Finish(times);
  if(!grid.TryGetValue(r.Id,out var from)||times.ContainsKey(r.Id))return;
  if(now<start && D(from,r.Car)>4)times[r.Id]=-1;
  if((r.State?.Zone??0)!=0)times[r.Id]=-1;
  samples.TryGetValue(r.Id,out var prev);samples[r.Id]=(r.Car,now);
  if(now>=start && !times.ContainsKey(r.Id)&&gate.GetValueOrDefault(r.Id)<gates.Length){
   int idx=gate.GetValueOrDefault(r.Id);
   if(Crossed(gates[idx],25,prev.pos,r.Car,now-prev.at))gate[r.Id]=idx+1;
  }

  if(now>=start && !times.ContainsKey(r.Id)&&gate.GetValueOrDefault(r.Id)==gates.Length&&Crossed(goal,15,prev.pos,r.Car,now-prev.at))times[r.Id]=(int)(now-start);
  BattleTick(now,all);
  league.Finish(times);
 }
 public void RestoreContacts(bool value)=>contact=value;
 public bool Contacts=>contact;
 public Race State(long now,bool owner,string id=""){
 int k=gate.GetValueOrDefault(id);
 return new(goal,start==0?0:(int)Math.Clamp(start-now,0,5000),owner,grid.Keys.Select(id=>new Result(id,times.GetValueOrDefault(id,-2))).ToArray(),ready.ToArray(),contact,votes.Count,k<gates.Length&&grid.ContainsKey(id)&&!times.ContainsKey(id)?gates[k]:null,k,gates.Length,rival,round,eventId,gridPoint,rule,HP(id),HP(grid.Keys.FirstOrDefault(x=>x!=id)??""),notice);}
 public static void Test(){
  var race=new Sprint();var a=new Pose(0,0,0,0);var b=new Pose(300,0,0,0);
  var all=Enumerable.Range(0,8).Select(i=>new Member(i.ToString(),a,"P"+i)).ToArray();
  if(!Crossed(b,15,new Pose(282,0,0,0),new Pose(318,0,0,0),360)||Crossed(b,15,a,new Pose(400,0,0,0),100)||Crossed(b,15,new Pose(282,18,0,0),new Pose(318,18,0,0),360))throw new Exception("gate crossing");
  Console.WriteLine("PASS skipped finish sample, reject teleport and bridge");
  var probe=new Sprint();
  probe.Update(new(8,"","0",1,b,Action:1,Serial:1),true,10,all);
  probe.Update(new(8,"","0",2,a,Action:21,Serial:2),true,20,all);
  probe.Update(new(8,"","1",1,a,Action:5,Serial:1),false,30,all);
  probe.Update(new(8,"","0",3,a,Action:2,Serial:3),true,40,all);
  if(probe.State(40,false,"1").GridPoint!=a||probe.grid.Count!=2||probe.start!=5040)throw new Exception("custom grid");
  Console.WriteLine("PASS custom grid guest ready and countdown");
  void Step(int i,Pose p,int action,long time)=>race.Update(new(3,"",i.ToString(),1,p,false,"",action,action),i==0,time,all);
  Step(1,b,1,1);if(race.goal!=null)throw new Exception();
  Step(0,b,1,2);for(int i=1;i<8;i++)Step(i,a,5,10);Step(0,a,2,100);Step(7,b,0,200);
  for(int i=0;i<8;i++)Step(i,b,0,10100+i);
  if(race.times.Count!=8||race.times["7"]!=-1||race.times["0"]!=5000||race.times["6"]!=5006)throw new Exception();
  Step(0,a,3,12000);if(race.goal!=null||race.grid.Count!=0)throw new Exception();
  for(int i=0;i<5;i++)Step(i,a,8,12100);
  if(!race.contact)throw new Exception("vote");
  race.Update(new(4,"","0",1,b,false,"",1,10),true,13000,all);
  race.Update(new(4,"","0",1,a,false,"",9,11),true,14000,all);
  Step(0,b,0,20100);if(race.times["0"]!=1100)throw new Exception("trial");
  var course=new Control(End:b,Route:"Test",Gates:new[]{new Pose(150,0,0,0)});
  race.Update(new(5,"","0",1,a,false,"",13,12,null,null,null,course),true,21000,all);
  race.Update(new(5,"","0",1,a,false,"",9,13),true,21500,all);
  Step(0,b,0,28000);
  if(race.times.Count!=0||race.State(28000,true,"0").Next==null)throw new Exception("missed gate");
  Step(0,course.Gates[0],0,29000);Step(0,b,0,30000);
  if(race.times["0"]!=3500)throw new Exception("finish");
  var duel=new Sprint();
  void Do(int i,int cmd,long tick,bool owner,Control ctl=null)=>duel.Update(new(5,"",i.ToString(),tick,cmd==1?b:a,false,"",cmd,tick,Ctl:ctl),owner,tick,all);
  Do(0,1,1,true);Do(0,15,2,true,new(Target:"1"));Do(2,5,3,false);Do(1,5,4,false);Do(0,2,5,true);
  if(duel.grid.Count!=2||duel.grid.ContainsKey("2"))throw new Exception("spectator");
  Do(0,1,6,true);if(!duel.Running)throw new Exception("active reset");
  Do(0,3,7,true);Do(0,13,8,true,new(End:a,Gates:new[]{b}));Do(2,2,9,true);if(duel.Running)throw new Exception("outdated acceptance");Do(0,5,10,false);Do(2,2,11,true);
  if(!duel.grid.ContainsKey("2"))throw new Exception("new owner circuit");
  Console.WriteLine("PASS private invite, spectators, active race guard, leader change, loop route");
  Console.WriteLine("PASS ordered checkpoints, early finish blocked");
  Console.WriteLine("PASS majority vote and solo trial");
  Console.WriteLine("PASS host control, 8 starters, false start, finish times, reset");
 }
}


