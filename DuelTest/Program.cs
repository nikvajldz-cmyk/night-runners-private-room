using System;using System.Linq;
using LocalRoom;
using System.IO;
using System.Threading;
class RoadLab{
 static void Main(){
 string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
 using var s=new Room(0,"TEST","127.0.0.67","127.0.0.68"){journey=new Room.Journey(path)};
 using var a=new Client(s.Port,"TEST","127.0.0.67","127.0.0.67","Owner");
 using var b=new Client(s.Port,"TEST","127.0.0.68","127.0.0.67","Guest"){Apply=true};
 var ac=new int[13];var bc=new int[13];
 a.Story=new Chapter(0,4,1,1,0,0,0,0,0,0,0,ac);
 b.Story=a.Story with {Counts=bc};
 a.State=b.State=new Drive(Zone:1023);a.SetCar(4,new byte[]{4});b.SetCar(7,new byte[]{7});
 float x=0;
 void Tick(int n=38,float velocity=0){for(int i=0;i<n;i++){x+=velocity;var at=new Pose(x,0,5,0);a.Tick(at with{Z=0});Thread.Sleep(5);s.Pump();b.SendCrowd=new[]{new Actor(true,5,at with{X=x+20},Id:8642)};b.Tick(at);Thread.Sleep(5);s.Pump();}}
 void Vote(int n){a.Ctl=b.Ctl=new Control(Objective:n);a.Command(28);b.Command(28);Tick();}
 Tick();Vote(1);a.State=b.State=new Drive(Zone:0);
 b.Story=b.Story with{Battle=1,RivalId=8642};Tick(55);
 if(a.World.Book.Driver!=b.Id||a.World.TrafficOwner!=b.Id||a.Crowd?[0].Id!=8642)throw new Exception("authority");
 Console.WriteLine("PASS guest race authority + single opponent");
 Tick(350,.6f);bc[0]++;Tick(28);
 if(a.World.Book.Done!=0)throw new Exception("missing replica");
 Console.WriteLine("PASS no credit without replica");
 Vote(0);Vote(1);a.Story=a.Story with{SeenRival=8642};
 var r=new RunState(Guid.NewGuid().ToString("N"),Guid.NewGuid().ToString("N"),4,1,0,4,false,false);
 b.Story=b.Story with{Run=r};a.Story=a.Story with{Run=r with{Route=Guid.NewGuid().ToString("N")}};
 Tick(40);if(a.World.Book.Done!=0)throw new Exception("wrong track");
 a.Story=a.Story with{Run=r};Tick(45);var receipt=DuoFinish.Start(a.World.Book,r);if(receipt==null)throw new Exception("registration");
 for(int k=1;k<=4;k++){
 var q=r with{Passed=k,Finished=k==4,Phase=k==4?5:4};
 b.Story=b.Story with{Run=q};Tick(48,.4f);
 if(k==4){bc[0]++;Tick(30);if(a.World.Book.Done!=0)throw new Exception("solo finish");}
 a.Story=a.Story with{Run=q};Tick(48,.4f);
 }
 Tick(40);
 var finish=r with{Phase=5,Passed=4,Finished=true};
 if(!receipt.Completed(a.World.Book,finish)||receipt.Completed(a.World.Book,r)||receipt.Completed(a.World.Book,finish with{Key=Guid.NewGuid().ToString("N")}))throw new Exception("both finish");
 b.Story=b.Story with{Prize=new Earned(Guid.NewGuid().ToString("N"),1)};Tick(18);
 if(a.World.Book.PrizeBits?.Any(v=>v!=0)==true)throw new Exception("unrelated prize");
 b.Story=b.Story with{Prize=new Earned(r.Key,4)};Tick(24);
 b.Story=b.Story with{Prize=null};Tick(26);
 if(a.World.Book.PrizeBits?[0]!=4||b.World.Book.PrizeBits?.Any(v=>v!=0)==true)throw new Exception("missing prize");
 Console.WriteLine("PASS delayed earned prize, recipient only, wrong key ignored");
 var recovery=path+"-lost";
 var rejoin=a.World.Book with{Peer=a.World.Book.Peer with{Run=null},Mine=a.World.Book.Mine with{Run=null}};
 if(receipt.Witness(recovery,r)||!receipt.Witness(recovery,finish))throw new Exception("finish evidence");
 if(DuoFinish.Pending(recovery,rejoin with{FinishKeys=new string[13]})!=null||DuoFinish.Pending(recovery,b.World.Book)!=null)throw new Exception("wrong player");
 if(DuoFinish.Pending(recovery,rejoin)!=receipt)throw new Exception("lost final packet");
 Console.WriteLine("PASS guest recovery without live race, no credit for owner or mismatched run");
 int counter=0;string folder=path+"duo";receipt.Save(folder);
 var restored=DuoFinish.Pending(folder,a.World.Book);
 if(restored!=receipt||!restored.Apply(folder,a.World.Book,()=>counter,()=>counter++)||counter!=1)throw new Exception("result");
 counter=0;if(restored.Apply(folder,a.World.Book,()=>counter,()=>counter++))throw new Exception("result replay");
 Console.WriteLine("PASS joined finish, restored claim, replay rejected");
 foreach(var c in new[]{a,b}){
 var dir=path+"-"+c.Id;
 var book=c.World.Book;
 if(!CampaignMirror.Save(dir,book)||!CampaignMirror.Save(dir,book)||CampaignMirror.Save(dir,book with{Revision=book.Revision-1}))throw new Exception("mirror");
 Console.WriteLine("PASS mirror "+book.Completed+" "+book.JointWins);
 }
 if(a.World.Book.JointWins!=1||b.World.Book.Done!=1||ac[0]!=0)throw new Exception("cooperative completion");
 var rev=b.World.Book.Revision;Tick();
 if(a.World.Book.Revision!=rev||a.World.Book.Driver!="")throw new Exception("duplicate");
 Console.WriteLine("PASS one native counter, shared result, no duplicate");
 using var restart=new Room(0,"TEST","127.0.0.67","127.0.0.68"){journey=new Room.Journey(path)};
 using var first=new Client(restart.Port,"TEST","127.0.0.67","127.0.0.67","Owner");
 using var second=new Client(restart.Port,"TEST","127.0.0.68","127.0.0.67","Guest"){Apply=true};
 first.State=second.State=new Drive(Zone:1023);first.SetCar(4,new byte[]{4});second.SetCar(7,new byte[]{7});
 first.Story=a.Story with {Run=null,SeenRival=0};second.Story=b.Story with{Run=null,Battle=0,RivalId=0,Prize=null};
 for(int i=0;i<90;i++){first.Tick(new Pose(0,0,0,0));restart.Pump();second.Tick(new Pose(4,0,0,0));restart.Pump();Thread.Sleep(10);}
 var after=first.World?.Book;
 if(after?.Campaign!=receipt.Campaign||after.PrizeBits?[0]!=4||after.FinishKeys?[0]!=receipt.Key||DuoFinish.Pending(folder,after)!=null||DuoFinish.Pending(recovery,after)!=receipt)throw new Exception("server restart");
 Console.WriteLine("PASS new host instance + two fresh clients, pending and redeemed accounts distinguished");
 }
}
