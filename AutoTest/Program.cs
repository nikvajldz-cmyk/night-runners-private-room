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
 var p=new Pose(1,0,0,0);
 var gate=new PositionGate();gate.Check(p with {Ms=1000},0);
 if(gate.Check(p with {X=560,Ms=1033},0).X!=1||gate.Check(p with {X=2,Ms=1066},0).X!=2||gate.Check(p with {X=550,Ms=1100},0).X!=2||gate.Check(p with {X=552,Ms=1133},0).X!=552)throw new Exception("jump");
 Console.WriteLine("PASS spike, recovery and confirmed teleport");
 x.State=new Drive(Water:97,Oil:102,Tyre:39,Health:9700);x.SendCrowd=new[]{new Actor(true,12,p),new Actor(false,45,p,12,.3f)};
 
 void Approve(Client c){if(c.Access?.Pending.FirstOrDefault() is Applicant t){c.Ctl=new Control(Target:t.Token);c.Command(16);}}
 for(int i=0;i<180;i++){
 x.Tick(p);y.Tick(p);if(i%10==0)Approve(x);
 if(y.World?.Prepare==true&&spare==null){spare=Start("reserve "+b+" "+a);spare.StandardInput.WriteLine(k);Console.WriteLine("prepare");}
 Thread.Sleep(30);}
 if(y.World?.Standby!=b)throw new Exception("not armed "+y.World?.Leader+" "+x.Players.Length+" "+spare?.HasExited);
 if(y.Crowd?.Length!=2||y.Players.First(m=>m.Id==x.Id).State!=x.State)throw new Exception("crowd or mechanics");
 Console.WriteLine("PASS actors mechanics and armed");main.StandardInput.Close();main.WaitForExit(1500);
 for(int i=0;i<320;i++){y.Tick(p);Thread.Sleep(30);}
 if(y.World?.Leader!=y.Id)throw new Exception("promotion "+y.MovedTo+" "+y.World?.Leader);
 Console.WriteLine("promoted");
 using var z=new Client(36747,k,"127.0.0.23",b,"Third"){Apply=true,AutoStandby=true};
 for(int i=0;i<85;i++){y.Tick(p);z.Tick(p);if(i%10==0)Approve(y);Thread.Sleep(30);}
 if(z.Players.Length!=2)throw new Exception("approval");Console.WriteLine("PASS post transfer join");
 for(int i=0;i<145;i++){
 y.Tick(p);z.Tick(p);
 if(z.World?.Prepare==true&&third==null){third=Start("reserve 127.0.0.23 "+b);third.StandardInput.WriteLine(k);}
 Thread.Sleep(30);}
 if(z.World?.Standby!="127.0.0.23")throw new Exception("second standby");
 spare.StandardInput.Close();
 for(int i=0;i<315;i++){z.Tick(p);Thread.Sleep(30);}
 if(z.World?.Leader!=z.Id)throw new Exception("second promotion");Console.WriteLine("PASS second promotion");
 }finally{third?.StandardInput.Close();spare?.StandardInput.Close();main.StandardInput.Close();}
 }}


