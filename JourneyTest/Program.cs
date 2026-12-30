using System;
using System.IO;
using LocalRoom;
class RoadLab{
 static void Main(){
 string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
 var j=new Room.Journey(path);
 Race race=new(null,0,true,Array.Empty<Result>(),Array.Empty<string>(),false,0,null,0,0);
 void Step(int z,int stage,int balance,string n="A"){
 var p=new Pose(0,0,0,0);var cars=new Member[]{new(n,p,n,new Drive(z),Model:4),new("B",p,"B",new Drive(z),Model:7)};
 Console.WriteLine(j.Advance(cars,race,m=>m.Nick));if(j.State.Stage!=stage||j.State.Balance!=balance)throw new Exception();
 }
 Step(1023,1,0);Step(4,1,0,"C");Step(4,2,0);
 race=race with{EventId="x",Results=new Result[]{new("A",35000),new("B",-1)}};Step(0,2,0);
 race=race with{Results=new Result[]{new("A",35000),new("B",36000)}};Step(0,3,500);
 j=new Room.Journey(path);Step(0,3,500);Step(1023,1,750);j=new Room.Journey(path);Step(1023,1,750);
 File.Delete(path);
 }
}
