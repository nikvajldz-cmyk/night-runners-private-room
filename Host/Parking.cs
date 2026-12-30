using System;
using System.Linq;
using LocalRoom;
partial class Room{
 void AssignBays(Member[] all){
  for(int i=0;i<all.Length;i++)all[i]=all[i] with {Damage=contacts.Damage(all[i].Id)};
  foreach(int i in Enumerable.Range(0,all.Length).Where(i=>all[i].State.Zone!=0).OrderBy(i=>all[i].Id,StringComparer.Ordinal)){
   var a=all[i];var p=a.Car;var r=p.Yaw*MathF.PI/180;
   for(int k=0;k<=32;k++){
    float x=2.85f*((k+1)/2)*(k%2==0?-1:1);
    var candidate=p with {X=p.X+x*MathF.Cos(r),Z=p.Z-x*MathF.Sin(r)};
    if(!candidate.Valid()||all.Any(m=>m.State.Zone==a.State.Zone&&m.Bay!=null&&Math.Abs(candidate.Y-m.Bay.Y)<2&&MathF.Pow(candidate.X-m.Bay.X,2)+MathF.Pow(candidate.Z-m.Bay.Z,2)<6.76f))continue;
    all[i]=a with {Bay=candidate};break;
   }
  }
 }
 static void BayTest(){
  using var room=new Room(0,"TEST");
  var cars=Enumerable.Range(0,8).Select(i=>new Member(i.ToString(),new Pose(5,0,1,90),"Car"+i,new Drive(Zone:4))).ToArray();
  room.AssignBays(cars);
  var reverse=cars.Reverse().Select(m=>m with {Bay=null}).ToArray();room.AssignBays(reverse);
  if(cars.Select(m=>m.Bay).Distinct().Count()!=8||!cars.Select(m=>m.Bay).SequenceEqual(reverse.Reverse().Select(m=>m.Bay)))throw new Exception("bays");
  Console.WriteLine("PASS 8 unique parking positions independent of arrival order");
 }
}
