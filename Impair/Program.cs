using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using LocalRoom;
class RoadLab{
 static void Main(){
 const int port=37982;
 using var host=new Room(port,"SIM");
 using var a=new Client(port,"SIM",nickname:"A");
 using var proxy=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
 var dest=new IPEndPoint(IPAddress.Loopback,port);
 using var b=new Client(((IPEndPoint)proxy.Client.LocalEndPoint).Port,"SIM",nickname:"B");
 IPEndPoint peer=null;
 var rng=new Random(777);var data=new byte[66022];rng.NextBytes(data);
 a.SetCar(3,data);b.SetCar(5,data);
 var q=new System.Collections.Generic.List<(byte[] d,IPEndPoint ep,int at)>();int drops=0,dup=0;
 for(int t=0;t<670;t++){
 if(t==250){b.Ctl=b.Ctl with {Text="hello"};b.Command(11);}
 if(t==400)b.RefreshVisuals();
 if(t==490){if(!b.Uploaded||!a.Uploaded)throw new Exception("ack");}
 a.Tick(new Pose(0,0,t*.1f,0));b.Tick(new Pose(5,0,t*.1f,0));host.Pump();
 while(proxy.Available>0){
 IPEndPoint src=null;var pkt=proxy.Receive(ref src);if(src.Port!=port)peer=src;
 if(pkt.Length>1200)throw new Exception("mtu");
 if(rng.Next(100)<9||t>=300&&t<355){drops++;continue;}
 var dst=src.Port==port?peer:dest;
 q.Add((pkt,dst,t+rng.Next(1,6)));if(rng.Next(100)<3){dup++;q.Add((pkt,dst,t+7));}
 }
 for(int j=q.Count-1;j>=0;j--)if(q[j].at<=t){var p=q[j];proxy.Send(p.d,p.d.Length,p.ep);q.RemoveAt(j);}
 Thread.Sleep(12);
 }
 Console.WriteLine($"drop={drops} duplicate={dup} gaps={b.Gaps} replies={b.Replies} jitter={b.Jitter}ms");
 if(!a.Skins[b.Id].Data.SequenceEqual(data)||!b.Skins[a.Id].Data.SequenceEqual(data)||a.World.Chat.Count(m=>m.Body=="hello")!=1||b.Players.Length!=2||b.Players.Any(m=>m.Car.Z<63))throw new Exception("sync");
 Console.WriteLine("PASS impaired UDP, two builds, reload, chat once, state recovered");
 }}
