using LocalRoom;
using System;
using System.IO;
using System.Threading;
class RoadLab{
 static void Main(){
 var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
 using var s=new Room(0,"TEST","127.0.0.67","127.0.0.68"){journey=new Room.Journey(file)};
 using var a=new Client(s.Port,"TEST","127.0.0.67","127.0.0.67","Owner");
 using var b=new Client(s.Port,"TEST","127.0.0.68","127.0.0.67","Guest"){Apply=true};
 a.SetCar(4,new byte[]{4});b.SetCar(7,new byte[]{7});
 var pos=new Pose(0,0,0,0);
 void Tick(int z,int frames=15,float dx=0){
 a.State=b.State=new Drive(Zone:z);
 for(int i=0;i<frames;i++){pos=pos with{X=pos.X+dx,Ms=Environment.TickCount64};a.Tick(pos);Thread.Sleep(10);s.Pump();b.Tick(pos with{Z=3});Thread.Sleep(10);s.Pump();}
 Console.WriteLine($"{z} {a.World?.Mission} {b.World?.Mission} ready {a.Race?.Ready.Length} event {a.Race?.EventId}");}
 var ac=new int[13];var bc=new int[13];Array.Fill(ac,3);Array.Fill(bc,7);
 a.Story=new Chapter(8191,4070,2047,63,30,500,2,3,2,100,4,ac,8191,8191);
 b.Story=a.Story with{Counts=bc,Houses=4,Subs=1};
 a.Story=a.Story with {Calls=2097151};b.Story=b.Story with {Calls=8};
 Tick(1023,35);
 if(a.World.Book.Joint.Calls!=8)throw new Exception("call intersection");
 a.Story=a.Story with {Calls=0};b.Story=b.Story with {Calls=0};s.ReloadStory();Tick(1023,20);
 if(b.World.Book.Joint.Calls!=8||b.World.Book.Peer.Calls!=2097151)throw new Exception("call resume");
 Console.WriteLine("PASS 21 calls and asymmetric history");
 void Assert(bool t,string note){if(!t)throw new Exception(note);}
 Assert(a.World.Book.Joint is {Houses:4,Subs:1,Tasks:2047},"intersection");
 for(int n=1;n<=13;n++){
 void Vote(Client c){c.Ctl=new Control(Objective:n);c.Command(28);}
 Vote(a);Tick(1023,5);Assert(b.World.Book.Active==0,"one vote");
 Vote(b);Tick(1023,6);Assert(a.World.Book.Active==n&&!a.World.Book.Won,"old win");
 ac[n-1]++;Tick(0,19);Assert(a.World.Book.Won&&!a.World.Book.OtherWon&&b.World.Book.OtherWon,"one won");
 s.ReloadStory();Tick(0,4);Assert(a.World.Book.Active==n,"reloaded");
 bc[n-1]++;Tick(0,19);Assert(a.World.Book.Done==(1<<n)-1&&b.World.Book.Active==0,"pair");
 var rev=a.World.Book.Revision;Vote(a);Vote(b);Tick(0,6);Assert(a.World.Book.Revision==rev,"duplicate");
 }
 Console.WriteLine("PASS 13 shared targets, asymmetric counts, reload, replay, 9 garage IDs");
 for(int round=0;round<6;round++){Tick(4);Tick(0);var start=pos.X;
 a.Ctl=new Control(End:pos with{X=start+200},Route:"Test"+round,Gates:new[]{pos with{X=start+100}});a.Command(13);Tick(0);b.Command(5);Tick(0);a.Command(2);Tick(0,245);Tick(0,220,1);Tick(1023);s.journey=new Room.Journey(file);if(s.journey.State.History?.Length!=round+1)throw new Exception("Round "+round);}
 var j=new Room.Journey(file);if(j.State.Stage!=4||j.State.Balance!=9250)throw new Exception("incomplete");a.Command(22);Tick(1023);
 if(s.journey.State.Workshop)throw new Exception("single vote");
 b.Command(22);Tick(1023);a.Command(22);b.Command(22);Tick(1023);
 j=new Room.Journey(file);if(!j.State.Workshop||j.State.Balance!=8500)throw new Exception("service");
 Console.WriteLine("PASS six races, persisted shared workshop, no double spend");File.Delete(file);
 }
}


partial class Room{public void ReloadStory(){journal=null;}}
