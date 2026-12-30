using System;
using System.Linq;
using LocalRoom;
using System.Text.Json;
class RoadLab{
 static void Main(){
  var p=new Pose(0,0,0,0);var goal=p with{X=800};var flags=Enumerable.Range(1,6).Select(i=>p with {X=i*100}).ToArray();
  var list=new[]{new Member("A",p,"A"),new Member("B",p,"B")};var s=new Sprint();
  foreach(var v in list)s.league.Join(v.Id,v.Id,4,1);
  s.Update(new(12,"","A",1,p,Action:13,Serial:1,Ctl:new Control(End:goal,Gates:flags,Route:"test")),true,1000,list);
  s.Update(new(12,"","B",1,p,Action:5,Serial:1),false,1200,list);
  s.Update(new(12,"","A",2,p,Action:2,Serial:2),true,1500,list);
  for(int i=0;i<3;i++)s.Update(new(12,"","B",i+2,flags[i]),false,8000+i*1500,list);
  var packet=JsonSerializer.SerializeToUtf8Bytes(s.Save(11500));var stored=JsonSerializer.Deserialize<Sprint.Progress>(Packing.Unpack(Packing.Pack(packet)));
  var other=new Sprint();other.Resume(stored,50000,7450);
  var r=other.State(50000,true,"B");if(r.Next!=flags[3]||r.Index!=3||r.EventId!=s.State(11500,true).EventId)throw new Exception("recovery");
  other.Update(new(12,"","B",10,goal),true,51000,list);
  if(other.State(51000,true,"B").Results.Single(q=>q.Id=="B").Ms!=-2)throw new Exception("skipped");
  for(int i=3;i<6;i++)other.Update(new(12,"","B",i+12,flags[i]),true,53000+i*1500,list);
  other.Update(new(12,"","B",30,goal),true,65000,list);
  var result=other.State(65000,true,"B").Results.Single(q=>q.Id=="B");
  if(result.Ms!=27450)throw new Exception("clock "+result.Ms);
  Console.WriteLine("PASS 6 gates, restored at 3, premature finish rejected, clock 27450 ms");
 }
}
