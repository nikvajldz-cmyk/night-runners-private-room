using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Collections.Generic;
namespace LocalRoom;
public static class BinaryWire{
 static void Write(BinaryWriter w,Pose p){
  w.Write(p!=null);if(p==null)return;
  w.Write(p.X);w.Write(p.Y);w.Write(p.Z);w.Write(p.Yaw);w.Write(p.Pitch);w.Write(p.Roll);w.Write(p.Ms);w.Write(p.Vx);w.Write(p.Vy);w.Write(p.Vz);w.Write(p.Steer);
 }
 static Pose PoseOf(BinaryReader r)=>!r.ReadBoolean()?null:new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadInt64(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
 static void Write(BinaryWriter w,Drive d){
  w.Write(d!=null);if(d==null)return;
  if(!d.Valid())throw new InvalidDataException();
  w.Write((short)d.Zone);w.Write((byte)d.Lamps);w.Write((byte)d.Indicator);w.Write((short)d.Rpm);w.Write((byte)d.Gas);w.Write((byte)d.Brake);w.Write((sbyte)d.Gear);w.Write((short)d.Speed);w.Write(d.Smoke);w.Write((short)d.Neon);w.Write((short)d.Mass);w.Write(d.Water);w.Write(d.Oil);w.Write(d.Tyre);w.Write(d.Health);w.Write(d.Measured);if(d.Measured){w.Write(d.Wheels);w.Write(d.Left);w.Write(d.Right);}
 }
 static Drive DriveOf(BinaryReader r){if(!r.ReadBoolean())return null;var d=new Drive(r.ReadInt16(),r.ReadByte(),r.ReadByte(),r.ReadInt16(),r.ReadByte(),r.ReadByte(),r.ReadSByte(),r.ReadInt16(),r.ReadBoolean(),r.ReadInt16(),r.ReadInt16());d=d with {Water=r.ReadInt16(),Oil=r.ReadInt16(),Tyre=r.ReadInt16(),Health=r.ReadInt16()};return r.ReadBoolean()?d with {Measured=true,Wheels=r.ReadUInt64(),Left=r.ReadInt16(),Right=r.ReadInt16()}:d;}
 static void Write(BinaryWriter w,Piece p){
  w.Write(p!=null);if(p==null)return;
  if(!p.Valid())throw new InvalidDataException();
  w.Write((byte)p.Model);w.Write(p.Version);w.Write((byte)p.Index);w.Write((byte)p.Total);w.Write((ushort)p.Data.Length);w.Write(p.Data);
 }
 static Piece PieceOf(BinaryReader r){
  if(!r.ReadBoolean())return null;
  int m=r.ReadByte(),v=r.ReadInt32(),i=r.ReadByte(),n=r.ReadByte(),len=r.ReadUInt16();
  if(len>768)throw new InvalidDataException();var data=r.ReadBytes(len);
  if(data.Length!=len)throw new InvalidDataException();return new(m,v,i,n,data);
 }
 static void Write(BinaryWriter w,Traffic[] cars){
  w.Write((sbyte)(cars?.Length??-1));if(cars==null)return;
  foreach(var t in cars){w.Write(t.Id);w.Write(t.Entry);w.Write(t.Seed);w.Write(t.Lane);w.Write(t.Distance);w.Write(t.Speed);Write(w,t.P);w.Write(t.Pool??"");}
 }
 static Traffic[] Cars(BinaryReader r){
  int n=r.ReadSByte();if(n<0)return null;if(n>48)throw new InvalidDataException();
  var cars=new Traffic[n];for(int i=0;i<n;i++)cars[i]=new(r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadSingle(),r.ReadSingle(),PoseOf(r),r.ReadString());return cars;
 }
 static void Tail<T>(BinaryWriter w,T value)=>w.Write(JsonSerializer.SerializeToUtf8Bytes(value));
 static T Tail<T>(BinaryReader r)=>JsonSerializer.Deserialize<T>(r.BaseStream);
 static byte[] Encode(byte type,Action<BinaryWriter> write){
  using var ms=new MemoryStream();using var w=new BinaryWriter(ms);w.Write(type);write(w);return Packing.Pack(ms.ToArray());
 }
 public static byte[] Encode(Request p)=>Encode(91,w=>{Write(w,p.Car);Write(w,p.State);Write(w,p.Part);Write(w,p.Cars);Tail(w,p with {Car=null,State=null,Part=null,Cars=null});});
 public static Request ReadRequest(byte[] b){
  using var r=new BinaryReader(new MemoryStream(b));if(r.ReadByte()!=91)throw new InvalidDataException();
  var p=PoseOf(r);var d=DriveOf(r);var part=PieceOf(r);var cars=Cars(r);
  var t=Tail<Request>(r)??throw new InvalidDataException();return t with {Car=p,State=d,Part=part,Cars=cars};
 }
 public static byte[] Encode(Snapshot s)=>Encode(92,w=>{
  w.Write((byte)s.Players.Length);
  foreach(var m in s.Players){w.Write(Guid.ParseExact(m.Id,"N").ToByteArray());w.Write(m.Nick);Write(w,m.Car);Write(w,m.State);w.Write(m.Damage);Write(w,m.Bay);w.Write(m.Model);w.Write(m.Revision);}
  Tail(w,s with {Players=null});
 });
 public static Snapshot ReadSnapshot(byte[] b){
  using var r=new BinaryReader(new MemoryStream(b));if(r.ReadByte()!=92)throw new InvalidDataException();
  int n=r.ReadByte();if(n>32)throw new InvalidDataException();var all=new Member[n];
  for(int i=0;i<n;i++){string id=new Guid(r.ReadBytes(16)).ToString("N"),nick=r.ReadString();all[i]=new(id,PoseOf(r),nick,DriveOf(r),r.ReadInt32(),PoseOf(r),r.ReadInt32(),r.ReadInt32());}
  var s=Tail<Snapshot>(r)??throw new InvalidDataException();return s with {Players=all};
 }
 public static byte[] Encode(Relay x)=>Encode(33,w=>{w.Write(x.To);w.Write(x.Seq);w.Write(x.From);w.Write(x.SourceSeq);w.Write((short)x.Zone);Write(w,x.Part);Write(w,x.Cars);if(x.Crowd!=null)Tail(w,x.Crowd);});
 public static Relay ReadRelay(byte[] b){
  using var r=new BinaryReader(new MemoryStream(b));if(r.ReadByte()!=33)throw new InvalidDataException();
  var id=r.ReadString();var seq=r.ReadInt64();var from=r.ReadString();var source=r.ReadInt64();var zone=r.ReadInt16();return new(id,seq,from,PieceOf(r),Cars(r),source,zone,r.BaseStream.Position<b.Length?Tail<Actor[]>(r):null);
 }
 public static bool Bad(Exception e)=>e is JsonException or InvalidDataException or IOException or ArgumentException or FormatException or OverflowException;
}
public sealed class Frames{
 const int Size=1192;
 int serial;
 public long Tx,Rx,Expired;public int Peak;
 sealed class Pending{public long At;public byte[][] Parts;public int Count;}
 readonly Dictionary<(IPEndPoint,int),Pending> parts=new();
 public IEnumerable<byte[]> Split(byte[] b){
  if(b.Length<=1200){yield return b;yield break;}
  if(b.Length>48000)throw new InvalidDataException();
  int id=++serial,n=(b.Length+Size-1)/Size;
  for(int i=0;i<n;i++){
   int len=Math.Min(Size,b.Length-i*Size);var a=new byte[8+len];a[0]=94;a[1]=13;BitConverter.TryWriteBytes(a.AsSpan(2),id);a[6]=(byte)i;a[7]=(byte)n;
   Buffer.BlockCopy(b,i*Size,a,8,len);yield return a;
  }
 }
 public void Send(UdpClient udp,byte[] b,IPEndPoint ep=null){
  foreach(var a in Split(b)){if(ep==null)udp.Send(a,a.Length);else udp.Send(a,a.Length,ep);Tx+=a.Length;Peak=Math.Max(Peak,a.Length);}
 }
 long sweep;
 public byte[] Join(byte[] b,IPEndPoint ep){
  if(b.Length==0||b.Length>1200)return null;Rx+=b.Length;
  if(b[0]!=94)return b;
  if(b.Length<9||b[1]!=13||b[7]<2||b[7]>41||b[6]>=b[7]||b[6]<b[7]-1&&b.Length!=1200)return null;
  long now=Environment.TickCount64;
  if(now>=sweep){sweep=now+250;foreach(var k in new List<(IPEndPoint,int)>(parts.Keys))if(now-parts[k].At>750){parts.Remove(k);Expired++;}}
  var key=(ep,BitConverter.ToInt32(b,2));int index=b[6],n=b[7];
  if(!parts.TryGetValue(key,out var p)){
   if(parts.Count>=256)return null;
   parts[key]=p=new Pending{At=now,Parts=new byte[n][]};
  }
  if(p.Parts.Length!=n||p.Parts[index]!=null)return null;
  p.Parts[index]=b;if(++p.Count!=n)return null;
  parts.Remove(key);var data=new byte[(n-1)*Size+p.Parts[n-1].Length-8];
  for(int i=0;i<n;i++)Buffer.BlockCopy(p.Parts[i],8,data,i*Size,p.Parts[i].Length-8);return data;
 }
}
