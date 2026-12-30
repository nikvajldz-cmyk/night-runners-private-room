using LocalRoom;
using System;
using System.Threading;
class RoadLab{
 static void Main(){
 using var s=new Room(0,"TEST","127.0.0.67","127.0.0.68");
 using var a=new Client(s.Port,"TEST","127.0.0.67","127.0.0.67","Owner");
 using var b=new Client(s.Port,"TEST","127.0.0.68","127.0.0.67","Guest"){Apply=true};
 var p=new Pose(3,4,5,6);
 void Tick(){for(int i=0;i<65;i++){a.Tick(p);Thread.Sleep(2);s.Pump();b.Tick(p);Thread.Sleep(2);s.Pump();}}
 string h=new string('A',64),d=new string('B',64);
 a.Options=b.Options=new Features(h,h,h,true,true,true,3,new Song(h,12,true));
 Tick();
 void Check(bool ok){Console.WriteLine(b.World?.Compatible);if(!ok)throw new Exception("mismatch");}
 Check(b.World?.Compatible is {Visual:true,Audio:true,Free:true,Preset:3,Track:{Seconds:12}});
 b.Options=new Features(d,d,d,true,true,true);Tick();Check(b.World?.Compatible is {Visual:false,Audio:false,Free:false,Track:null}&&a.World?.Compatible?.Free==false);
 var stamp=new string('A',80);
 a.Options=new Features(Mod:stamp,Count:1);
 b.Options=a.Options;Tick();Check(b.World?.Compatible?.Status==1);
 b.Options=new Features(Mod:stamp.Substring(0,16)+d,Count:1);Tick();Check(b.World?.Compatible?.Status==2);
 a.Options=new Features();Tick();Check(b.World?.Compatible?.Status==3);
 b.Options=new Features(h,h,h);Tick();Check(b.World?.Compatible is {Visual:false,Audio:false,Free:false,Track:null});
 }
}
