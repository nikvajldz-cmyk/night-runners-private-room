using System;
using System.Linq;
using LocalRoom;
sealed partial class Sprint{
 public static void BattleTest(){
  void Assert(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
  Pose P(float x,float z=0)=>new Pose(x,0,z,0);
  var s=new Sprint();s.Configure(false,"2");
  long t=100;long serial=0;
  var x=P(0);var y=P(0,3);
  void Send(bool owner,int action=0,Control ctl=null){
   string id=owner?"a":"b";
   s.league.Join(id,id,action,++serial);
   s.Update(new Request(13,"",id,serial,owner?x:y,Action:action,Serial:serial,Ctl:ctl),owner,t,new[]{new Member("a",x,"A"),new Member("b",y,"B")});
  }
  void Move(int ms,float a,float b){t+=ms;x=P(a);y=P(b,3);Send(true);Send(false);}
  Send(true,31);Assert(s.rule==0,"campaign locked");
  s.Configure(true,"1");Send(false,31);Assert(s.rule==1,"guest cannot edit rules");
  Send(true,13,new Control(End:P(300),Gates:new[]{P(float.NaN)}));Assert(s.goal==null,"bad point");
  Send(true,13,new Control(End:P(300),Gates:new[]{P(80,50),P(190)}));Send(false,5);Send(true,2);
  Assert(!s.Running,"curved drag rejected");
  var course=new Control(End:P(300),Gates:new[]{P(100),P(200)});
  Send(true,13,course);Send(true,2);Assert(!s.Running,"consent required");
  Send(false,5);Send(true,2);Assert(s.State(t,false,"b").Countdown==5000,"shared countdown");
  Move(5000,0,0);
  for(int k=1;k<=32;k++)Move(200,10*k,9*k);
  Assert(s.times["a"]<s.times["b"]&&s.times["a"]>0,"drag times");
  Move(1,0,0);Send(true,31);Send(true,13,course);Send(false,5);Send(true,2);Move(5000,0,0);
  for(int k=1;k<=18;k++)Move(200,6*k,k);
  int hp=s.HP("b");Assert(hp is >0 and <100&&s.HP("a")==100,"trailing driver loses HP");
  var checkpoint=s.Save(t);s=new Sprint();s.Configure(true,"0");s.Resume(checkpoint,t,0);
  Assert(s.rule==2&&s.HP("b")==hp,"recovery");
  for(int k=0;k<70;k++)Move(200,118,18);
  Assert(s.HP("b")==0&&s.times["a"]>0&&s.times["b"]==-1,"survival win");
  Send(true,3);Assert(!s.Running&&s.goal==null&&s.HP("b")==100,"reset");
 }
}
partial class Room{
 internal static void BattleUdp(){
  using var room=new Room(0,"TEST","127.0.0.67","127.0.0.68");
  using var a=new Client(room.Port,"TEST","127.0.0.67","127.0.0.67","Owner");
  using var b=new Client(room.Port,"TEST","127.0.0.68","127.0.0.67","Guest"){Apply=true};
  room.sprint.Configure(true,"2");room.sprint.sky="Cloudy";
  Pose P(float x,float z=0)=>new Pose(x,0,z,0);
  void Loop(int ms,float x=0,float y=0){
   long end=Environment.TickCount64+ms;
   while(Environment.TickCount64<end){a.Tick(P(x));room.Pump();b.Tick(P(y,3));room.Pump();System.Threading.Thread.Sleep(8);}
  }
  Loop(500);
  a.Ctl=new Control(End:P(400),Gates:new[]{P(120),P(250)},Route:"Lab"){Origin=P(0)};
  a.Command(13);Loop(500);b.Command(5);Loop(500);a.Command(2);Loop(550);
  if(b.World.Sky!="Cloudy"||b.Race.Rule!=2||a.Race.Countdown<=0||b.Race.Countdown<=0)throw new Exception("countdown/sky");
  Loop(4700);
  for(int j=1;j<=25;j++)Loop(100,5*j,0);
  Loop(4000,125,0);
  if(a.Race.Health!=100||b.Race.Health!=0||b.Race.EventId!=a.Race.EventId||b.Race.Results.Length!=2||a.Race.Results.Single(v=>v.Id==a.Id).Ms<=0)throw new Exception("survival UDP "+b.Race.Health);
  a.Command(3);Loop(400);a.Command(31);Loop(400);a.Command(31);Loop(400);
  if(a.Race.Rule!=1||b.Race.Rule!=1||a.Race.Goal!=null)throw new Exception("reset");
  Console.WriteLine("PASS UDP two peers / native sky id / both countdowns / HP / winner / change rule");
 }
}
