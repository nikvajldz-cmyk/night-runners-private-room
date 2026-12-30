using LocalRoom;
using System;
using System.IO;
using System.Linq;
using System.Threading;
class RoadLab{
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
 static void Main(){
 var dir=Path.Combine(Path.GetTempPath(),"yen-"+Guid.NewGuid().ToString("N"));
 string ledger=Path.Combine(dir,"bank.json");
 using var s=new Room(0,"KEY","127.0.0.61","127.0.0.62"){journey=new Room.Journey(dir+"/journey.json"),bank=new Room.YenBank(ledger)};
 using var a=new Client(s.Port,"KEY","127.0.0.61","127.0.0.61","Host");
 using var b=new Client(s.Port,"KEY","127.0.0.62","127.0.0.61","Guest");
 void Tick(){for(int i=0;i<15;i++){a.Tick(new Pose(1,2,3,4));Thread.Sleep(3);s.Pump();b.Tick(new Pose(5,6,7,8));Thread.Sleep(3);s.Pump();}}
 Tick();
 string id=Guid.NewGuid().ToString("N");
 void Act(Client c,int cmd,int sum=0){c.Ctl=new Control(Target:c==a?b.Id:a.Id,Ticket:id,Yen:sum);c.Command(cmd);Tick();}
 foreach(var c in new[]{a,b}){
 var other=c==a?b:a;id=Guid.NewGuid().ToString("N");
 Act(c,23,-5);Check(c.World.Payment==null,"negative refused");
 Act(c,23,300);Check(other.World.Payment?.Amount==300,"offer");
 Act(c,24);Check(c.World.Payment?.Stage==1,"sender cannot accept");
 Act(other,24);var debit=c.World.Payment;Check(debit is {Stage:2,Sender:true},"accepted");
 int x=200,y=500;
 bool Debit()=>YenReceipt.Apply(dir+"/sender",debit,()=>x,d=>x+=d);
 Check(!Debit()&&x==200,"insufficient funds");x=1000;
 Check(Debit()&&Debit()&&x==700,"single debit");
 Act(c,25);Act(c,25);s.bank=new Room.YenBank(ledger);Tick();
 Act(c,27);var credit=other.World.Payment;Check(credit is {Stage:3,Sender:false},"paid retained after reload and cancellation attempt");
 bool Credit()=>YenReceipt.Apply(dir+"/receiver",credit,()=>y,d=>y+=d);
 Check(Credit()&&Credit()&&y==800&&x+y==1500,"single credit");
 Act(other,26);Act(c,23,300);
 Check(a.World.Payment==null&&b.World.Payment==null&&a.Stats.Balance==1000&&b.Stats.Balance==1000,"closed token replay ignored, stakes unchanged");
 }
 }
}
