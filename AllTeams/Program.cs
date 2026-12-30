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
 void Tick(int n=19,float velocity=0){for(int i=0;i<n;i++){x+=velocity;var at=new Pose(x,0,5,0);a.Tick(at with{Z=0});Thread.Sleep(2);s.Pump();b.SendCrowd=new[]{new Actor(true,5,at with{X=x+20},Id:8642)};b.Tick(at);Thread.Sleep(2);s.Pump();}}
 void Vote(int n){a.Ctl=b.Ctl=new Control(Objective:n);a.Command(28);b.Command(28);Tick();}

 Tick(38);a.State=b.State=new Drive(Zone:0);Tick();
 for(int i=1;i<=13;i++){
  bool swap=i%2==0;
  var owner=swap?a:b;var guest=swap?b:a;
  var src=swap?ac:bc;var dst=swap?bc:ac;
  Vote(i);
  if(guest.World.Book.Active!=i)throw new Exception("vote "+i);
  var r=new RunState(Guid.NewGuid().ToString("N"),Guid.NewGuid().ToString("N"),4,1,0,5,false,false);
  owner.Story=owner.Story with{Run=r,Battle=i,RivalId=8642};guest.Story=guest.Story with{SeenRival=8642,Run=r};
  Tick(24);long start=Environment.TickCount64;
  var receipt=DuoFinish.Start(guest.World.Book,r);
  if(receipt==null)throw new Exception("guest start "+i);
  for(int j=1;j<=5;j++){
   var gate=r with{Passed=j,Finished=j==5,Phase=j==5?5:4};
   owner.Story=owner.Story with{Run=gate};guest.Story=guest.Story with{Run=gate};Tick(9,.3f);
  }
  while(Environment.TickCount64-start<3150)Tick(5);
  if(guest.World.Book.Active!=i)throw new Exception("no credit before victory");
  src[i-1]++;owner.Story=owner.Story with{Prize=new Earned(r.Key,1<<(i%3))};Tick(21);
  var book=guest.World.Book;
  if(book.JointWins!=(1<<i)-1||book.FinishKeys[i-1]!=r.Key||book.PrizeBits[i-1]!=(1<<(i%3))||owner.World.Book.FinishKeys[i-1]!=null)throw new Exception("receipt "+i);
  var root=path+".receipts";
  if(!receipt.Witness(root,guest.Story.Run)||DuoFinish.Pending(root,book)!=receipt||!receipt.Apply(root,book,()=>dst[i-1],()=>dst[i-1]++)||receipt.Apply(root,book,()=>dst[i-1],()=>dst[i-1]++))throw new Exception("claim "+i);
  a.Story=a.Story with{Battle=0,RivalId=0,Run=null,SeenRival=0,Prize=null};
  b.Story=b.Story with{Battle=0,RivalId=0,Run=null,SeenRival=0,Prize=null};Tick(20);
  Console.WriteLine("PASS crew "+i+" joint="+book.JointWins+" guest="+guest.Id.Substring(0,3));
 }
 if(ac.Any(x=>x!=1)||bc.Any(x=>x!=1))throw new Exception("totals");
 Console.WriteLine("PASS all 13 teams, alternating leader, 26 single credits");
 }
}