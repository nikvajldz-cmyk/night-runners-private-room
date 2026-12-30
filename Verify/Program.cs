using LocalRoom;
using System;
using System.Linq;
using System.Threading;
class RoadLab{
 static void Main(){
 void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 var p=new Pose(-803,35,620,135,Ms:5000);
 using var s=new Room(0,"TEST","127.0.0.67","127.0.0.68");
 using var a=new Client(s.Port,"TEST","127.0.0.67","127.0.0.67","Owner");
 using var b=new Client(s.Port,"TEST","127.0.0.68","127.0.0.67","Guest"){Apply=true,State=new Drive(Zone:4)};
 b.Tick(p);Thread.Sleep(20);s.Pump();a.Tick(p);Thread.Sleep(20);s.Pump();Thread.Sleep(20);a.Tick(p);
 Check(a.Players.Any(m=>m.Id==b.Id&&m.Car==p&&m.State.Zone==4),"first guest packet retains nonzero position and area");
 var gate=new PositionGate();
 for(int i=0;i<2000;i++){
 float x=i*2;float offset=512*(i/256);float raw=x-offset;
 if(i>0&&i%256==0)raw+=512;
 var actual=gate.Check(p with {X=raw+offset,Ms=1000+i*33},0);
 if(Math.Abs(actual.X-x)>2.001)throw new Exception("origin");}
 Check(true,"7 simulated floating-origin changes, one torn sample each, 2000 samples at 60 m/s");
 for(int i=0;i<65536;i++){var w=Wear.From(i);if(w.Derate(104,3,100) is <0 or >.35f||Math.Abs(w.Camber(0))>8f)throw new Exception("fault");}
 Check(Wear.From(15).Engine==3&&Wear.From(240).Gearbox==3&&Wear.From(3840).Right==3&&Wear.From(61440).Left==3,"65536 damage combinations and component mapping");
 var rawImage=Enumerable.Range(0,262144).Select(i=>(byte)(i/9)).ToArray();
 var tex=RoomImage.Encode(rawImage);Check(RoomImage.Decode(tex).SequenceEqual(rawImage)&&RoomImage.Decode(rawImage.AsSpan(0,65536)).SequenceEqual(rawImage.Take(65536)),"RGBA liveries 128 and 256");
 var bytes=new byte[96948];new Random(19).NextBytes(bytes);
 for(int model=1;model<=84;model++){
 var skin=new Skin();int n=(bytes.Length+767)/768;for(int i=n-1;i>=0;i--)skin.Receive(new Piece(model,1,i,n,bytes[(768*i)..Math.Min(bytes.Length,768*i+768)]));
 if(skin.Model!=model||!skin.Data.SequenceEqual(bytes))throw new Exception("parts");}
 Check(true,"84 model IDs max build transport reverse fragments");
 }}
