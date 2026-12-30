using LocalRoom;
using System;
using System.Collections.Generic;
using System.Linq;
sealed partial class Sprint {
 public string sky="",routeName="";
 public int Rule=>rule;
 bool pvp; int rule; string notice="";
 readonly Dictionary<string,float> life=new();
 long lastBattle;
 public void Configure(bool mp,string type){pvp=mp;rule=mp&&int.TryParse(type,out var n)&&n is 1 or 2?n:0;}
 void ResetBattle(){life.Clear();lastBattle=0;notice="";}
 int HP(string id)=>(int)Math.Ceiling(life.GetValueOrDefault(id,100));
 static bool CheckRoute(Pose origin,Pose[] via,Pose end){
  var prev=origin;
  foreach(var v in via.Append(end)){
   if(D(prev,v)<5||D(prev,v)>2500)return false;
   prev=v;
  }
  return true;
 }
 bool AcceptGrid(Member[] cars,Pose here,int action){
  if(rule==0)return true;
  if(action==9||cars.Length!=2){notice="Select two ready drivers";return false;}
  var origin=gridPoint??here;
  if(cars.Any(c=>D(origin,c.Car)>15)){notice="Both cars within 15 m of start";return false;}
  if(rule==1){
   float length=D(origin,goal);
   if(gates.Length<2||length<101||length>1600){notice="Drag: select straight road 101-1600 m";return false;}
   float last=0;
   foreach(var g in gates){
    float t=((g.X-origin.X)*(goal.X-origin.X)+(g.Y-origin.Y)*(goal.Y-origin.Y)+(g.Z-origin.Z)*(goal.Z-origin.Z))/(length*length);
    var proj=new Pose(origin.X+t*(goal.X-origin.X),origin.Y+t*(goal.Y-origin.Y),origin.Z+t*(goal.Z-origin.Z),0);
    if(t<=last||t>=1||D(g,proj)>9){notice="Drag requires a straight road";return false;}
    last=t;
   }
  }
  return true;
 }
 float CourseDistance(string id,Pose p){
  var index=gate.GetValueOrDefault(id);
  var prev=gridPoint??grid.Values.First();float dist=0;
  for(int i=0;i<index;i++){dist+=D(prev,gates[i]);prev=gates[i];}
  var next=index==gates.Length?goal:gates[index];
  return dist+D(prev,next)-D(p,next);
 }
 void BattleTick(long now,Member[] all){
  if(rule==0||grid.Count!=2||times.Count==2||now<resumeUntil)return;
  if(times.Count==1){
   var done=times.First();
   var other=grid.Keys.First(id=>id!=done.Key);
   if(done.Value<0&&all.Any(m=>m.Id==other))times[other]=now>start?(int)(now-start):-1;
   else if(rule==2&&done.Value>=0)times[other]=-1;
   return;
  }
  if(rule!=2||now<=start||now-lastBattle<50)return;
  var dt=lastBattle==0?0:Math.Clamp(now-lastBattle,0,200)*.001f;lastBattle=now;
  var cars=all.Where(m=>grid.ContainsKey(m.Id)).ToArray();
  if(cars.Length!=2||cars.Any(m=>!samples.TryGetValue(m.Id,out var a)||now-a.at>500))return;
  float gap=CourseDistance(cars[0].Id,cars[0].Car)-CourseDistance(cars[1].Id,cars[1].Car);
  if(Math.Abs(gap)<=5)return;
  var loser=cars[gap<0?0:1].Id;
  float hp=Math.Max(0,life.GetValueOrDefault(loser,100)-dt*Math.Min(25,(Math.Abs(gap)-5)*.35f));
  life[loser]=hp;
  if(hp==0){times[loser]=-1;times[cars[gap<0?1:0].Id]=(int)(now-start);}
 }
}
