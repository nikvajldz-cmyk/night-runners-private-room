using System;
using LocalRoom;
using System.Diagnostics;
using System.Threading;
using System.Linq;
class RoadLab{
 static Process Start(string args)=>Process.Start(new ProcessStartInfo("Host/bin/Release/net8.0/PrivateHost.exe",args){CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,UseShellExecute=false});
 static void Main(){
 const string a="127.0.0.21",b="127.0.0.22";
 using var main=Start("game "+a);Process spare=null,third=null;
 try{
 var k=main.StandardOutput.ReadLine().Split(' ')[^1];
 using var x=new Client(36747,k,a,a,"First"){AutoStandby=true};
 using var y=new Client(36747,k,b,a,"Second"){AutoStandby=true,Apply=true};
 var group=Enumerable.Range(31,6).Select(i=>new Client(36747,k,"127.0.0."+i,a,"guest"+i){AutoStandby=true,Apply=true}).ToArray();var p=new Pose(1,0,0,0);
 var gate=new PositionGate();gate.Check(p with {Ms=1000},0);
 if(gate.Check(p with {X=560,Ms=1033},0).X!=1||gate.Check(p with {X=2,Ms=1066},0).X!=2||gate.Check(p with {X=550,Ms=1100},0).X!=2||gate.Check(p with {X=552,Ms=1133},0).X!=552)throw new Exception("jump");
 Console.WriteLine("PASS spike, recovery and confirmed teleport");
 x.State=new Drive(Water:97,Oil:102,Tyre:39,Health:9700);x.SendCrowd=new[]{new Actor(true,12,p),new Actor(false,45,p,12,.3f)};
 
 void Approve(Client c){if(c.Access?.Pending.FirstOrDefault() is Applicant t){c.Ctl=new Control(Target:t.Token);c.Command(16);}}
 for(int i=0;i<245;i++){
 x.Tick(p);y.Tick(p);if(i>30)foreach(var g in group)g.Tick(p);if(i%10==0)Approve(x);
 if(y.World?.Prepare==true&&spare==null){spare=Start("reserve "+b+" "+a);spare.StandardInput.WriteLine(k);Console.WriteLine("prepare");}
 Thread.Sleep(30);}
 if(group.Any(c=>c.World?.Standby!=b)||y.Players.Length!=8||y.World?.Standby!=b)throw new Exception("not armed "+y.World?.Leader+" "+x.Players.Length+" "+spare?.HasExited);
 if(y.Crowd?.Length!=2||y.Players.First(m=>m.Id==x.Id).State!=x.State)throw new Exception("crowd or mechanics");
 var finish=p with {X=300};var two=group[0];
 void Loop(int n,Pose lead,Pose guest,Pose other){for(int i=0;i<n;i++){x.Tick(lead);y.Tick(guest);foreach(var c in group)c.Tick(c==two?other:p);Thread.Sleep(30);}}
 x.Command(1);Loop(15,finish,p,p);x.Command(21);Loop(10,p,p,p);y.Command(5);two.Command(5);y.Command(4);two.Command(4);Loop(20,p,p,p);x.Command(2);Loop(195,p,p,p);
 string server=y.World.Top.Server; y.Ranking=2;string ev=y.Race.EventId;if(ev.Length!=32||y.Race.Results.Length!=3||y.World.Standby!=b)throw new Exception("race setup");Console.WriteLine("PASS bet + race underway");main.StandardInput.Close();main.WaitForExit(1500);
 for(int i=0;i<415;i++){y.Tick(p);foreach(var g in group)g.Tick(p);Thread.Sleep(30);}
 if(y.World?.Leader!=y.Id)throw new Exception("promotion "+y.MovedTo+" "+y.World?.Leader);

 if(y.Players.Length!=7||group.Any(c=>c.World?.Leader!=y.Id||c.Players.Length!=7||c.MovedTo!=b))throw new Exception("group failed "+y.Players.Length);
 Console.WriteLine("PASS 8 clients -> 7 after primary shutdown. Leader and roster match");
 if(y.Race.EventId!=ev||y.Race.Results.Count(v=>v.Ms==-2)!=2)throw new Exception("lost event "+(y.Race.EventId==ev)+" "+string.Join(",",y.Race.Results.Select(t=>t.Ms)));
 for(int i=0;i<180;i++){y.Tick(finish);foreach(var c in group)c.Tick(i>12&&c==two?finish:p);Thread.Sleep(30);}
 if(y.Stats.Wins!=1||two.Stats.Wins!=0||y.Stats.Balance!=1100||two.Stats.Balance!=900||y.Stats.Starts!=1)throw new Exception("award "+y.Stats+" "+two.Stats);
 if(y.World.Top.Server!=server||y.World.Top.Page!=2||!y.World.Top.Rows.Any(row=>row.Name=="Second"&&row.Wins==1&&row.Count==1&&row.Ms>0)||!y.World.Top.Rows.Any(row=>row.Name=="guest31"&&row.Wins==0&&row.Count==1))throw new Exception("ranks after migration");
 Console.WriteLine("PASS server ranking via UDP after loss of host");
 Console.WriteLine("PASS original event ID, DNF departed host, two finishers, bet 1100/900 once");foreach(var c in group)c.Dispose();
 }finally{spare?.StandardInput.Close();main.StandardInput.Close();}
 }}

