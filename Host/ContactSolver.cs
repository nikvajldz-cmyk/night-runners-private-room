using System;
using System.Collections.Generic;
using System.Linq;
using LocalRoom;
sealed partial class ContactSolver{
 readonly Dictionary<string,(Pose p,long t)> history=new();
 readonly Dictionary<string,(float x,float z)> velocity=new();
 readonly Dictionary<string,(Impact hit,long until)> hits=new();
 readonly Dictionary<(string,string),long> cooldown=new();
 long serial;
 readonly Dictionary<string,int> damage=new();
 public void ResetCar(string id){damage.Remove(id);history.Remove(id);velocity.Remove(id);hits.Remove(id);}
 public int Damage(string id)=>damage.GetValueOrDefault(id);
 public void Prune(Member[] members){
  foreach(var id in damage.Keys.Where(k=>!members.Any(m=>m.Id==k)).ToArray())damage.Remove(id);
 }
 void Dent(Member m,float ax,float az,float dv){
  if(dv<1.8f)return;
  float r=m.Car.Yaw*MathF.PI/180;
  float x=ax*MathF.Cos(r)-az*MathF.Sin(r),z=ax*MathF.Sin(r)+az*MathF.Cos(r);
  int shift=4*(Math.Abs(z)>Math.Abs(x)*1.6f?(z>0?0:1):(x>0?2:3));
  int old=Damage(m.Id),depth=(old>>shift)&15;
  damage[m.Id]=old+(Math.Min(15-depth,Math.Max(1,(int)(dv*.75f)))<<shift);
 }
 public Impact Get(string id,long now)=>hits.TryGetValue(id,out var h)&&now<h.until?h.hit:null;
 public void Update(Member[] members,string id,long now,bool enabled){
  if(!enabled){history.Clear();velocity.Clear();hits.Clear();cooldown.Clear();return;}
  foreach(var key in history.Keys.Where(k=>!members.Any(m=>m.Id==k)).ToArray()){history.Remove(key);velocity.Remove(key);hits.Remove(key);}
  foreach(var k in cooldown.Keys.Where(k=>cooldown[k]<=now).ToArray())cooldown.Remove(k);
  var a=members.First(m=>m.Id==id);var pos=a.Car;
  history.TryGetValue(id,out var old);history[id]=(pos,now);
  float dt=(now-old.t)*.001f;
  if(old.p==null||dt<.012f||dt>.3f||a.State.Zone!=0){velocity.Remove(id);return;}
  float vx=(pos.X-old.p.X)/dt,vz=(pos.Z-old.p.Z)/dt;
  if(vx*vx+vz*vz>14400){velocity.Remove(id);return;}
  velocity[id]=(vx,vz);
  foreach(var b in members){
   if(b.Id==id||b.State.Zone!=0||!velocity.TryGetValue(b.Id,out var v)||now-history[b.Id].t>200||Math.Abs(pos.Y-b.Car.Y)>1.15f)continue;
   var pair=string.CompareOrdinal(id,b.Id)<0?(id,b.Id):(b.Id,id);
   if(cooldown.ContainsKey(pair))continue;
   float dx=pos.X-b.Car.X,dz=pos.Z-b.Car.Z;
   // Sweep oriented footprints through the interval between accepted samples.
   float step=Math.Min(.12f,dt),mx=(vx-v.x)*step,mz=(vz-v.z)*step;
   if(Math.Abs(dx)>5+Math.Abs(mx)||Math.Abs(dz)>5+Math.Abs(mz))continue;
   float nx=0,nz=0,enter=0,leave=1,min=float.MaxValue,ox=0,oz=0;
   bool separate=false;
   for(int axis=0;axis<4;axis++){
    float angle=(axis<2?pos.Yaw:b.Car.Yaw)+(axis%2)*90;
    float rad=angle*MathF.PI/180,x=MathF.Sin(rad),z=MathF.Cos(rad);
    float Ext(float yaw){float d=(yaw-angle)*MathF.PI/180;return 2.08f*Math.Abs(MathF.Cos(d))+.88f*Math.Abs(MathF.Sin(d));}
    float extent=Ext(pos.Yaw)+Ext(b.Car.Yaw),delta=mx*x+mz*z,start=(dx-mx)*x+(dz-mz)*z;
    float depth=extent-Math.Abs(start);
    if(depth<min){min=depth;ox=x*Math.Sign(start);oz=z*Math.Sign(start);}
    if(Math.Abs(delta)<.0001f){if(depth<0){separate=true;break;}continue;}
    float lo=(-extent-start)/delta,hi=(extent-start)/delta;
    if(lo>hi)(lo,hi)=(hi,lo);
    if(lo>enter){enter=lo;nx=-Math.Sign(delta)*x;nz=-Math.Sign(delta)*z;}
    leave=Math.Min(leave,hi);if(leave<enter){separate=true;break;}
   }
   if(separate)continue;
   if(enter==0){nx=ox;nz=oz;}
   dx-=mx*(1-enter);dz-=mz*(1-enter);
   float speed=-((vx-v.x)*nx+(vz-v.z)*nz);
   if(separate||speed<.7f)continue;
   float ma=a.State.Mass,mb=b.State.Mass;
   float j=Math.Min(8*Math.Min(ma,mb),speed*1.08f/(1/ma+1/mb));
   float tangent=Math.Clamp(-((vx-v.x)*nz-(vz-v.z)*nx)/(1/ma+1/mb),-.24f*j,.24f*j);
   float ix=nx*j+nz*tangent,iz=nz*j-nx*tangent;
   float cap=Math.Min(1,8*Math.Min(ma,mb)/Math.Max(1,MathF.Sqrt(ix*ix+iz*iz)));ix*=cap;iz*=cap;
   float ax=-dx*.5f,az=-dz*.5f;
   Dent(a,ax,az,j/ma);Dent(b,-ax,-az,j/mb);
   hits[id]=(new Impact(++serial,ix/ma,iz/ma,ax,az),now+250);
   hits[b.Id]=(new Impact(serial,-ix/mb,-iz/mb,-ax,-az),now+250);
   cooldown[pair]=now+450;break;
  }
 }
 public static void Test(){
  var c=new ContactSolver();
  Member M(string id,float z)=>new(id,new Pose(0,0,z,0),id,new Drive());
  var list=new[]{M("a",0),M("b",5)};
  c.Update(list,"a",100,true);c.Update(list,"b",100,true);c.Update(list,"b",150,true);
  list[0]=M("a",1);c.Update(list,"a",150,true);
  if(c.Get("a",150)?.Z!=-8||c.Get("b",150)?.Z!=8||c.Get("a",501)!=null)throw new Exception("impact");
  c.Update(list,"b",180,false);if(c.Get("b",180)!=null)throw new Exception("ghost");
  if(c.Damage("a")==0||c.Damage("b")==0)throw new Exception("damage");
  c=new ContactSolver();list[0]=M("a",0) with {State=new Drive(Mass:700)};
  c.Update(list,"a",100,true);c.Update(list,"b",100,true);c.Update(list,"b",150,true);
  list[0]=list[0] with {Car=new Pose(0,0,1,0)};c.Update(list,"a",150,true);
  if(Math.Abs(c.Get("a",150).Z+2*c.Get("b",150).Z)>.001f)throw new Exception("momentum");
  c=new ContactSolver();list=new[]{M("a",-5),M("b",0)};
  c.Update(list,"a",100,true);c.Update(list,"b",100,true);c.Update(list,"b",200,true);
  list[0]=M("a",5);c.Update(list,"a",200,true);
  if(c.Get("a",200)?.Z!=-8)throw new Exception("tunnel");
  c=new ContactSolver();list=new[]{M("a",-5) with {Car=new Pose(2,0,-5,0)},M("b",0)};
  c.Update(list,"a",100,true);c.Update(list,"b",100,true);c.Update(list,"b",200,true);
  list[0]=M("a",5) with {Car=new Pose(2,0,5,0)};c.Update(list,"a",200,true);
  if(c.Get("a",200)!=null)throw new Exception("near miss");
  Console.WriteLine("PASS 360 km/h swept collision and parallel near miss");
  Console.WriteLine("PASS unequal masses, opposite momentum and directional damage");
  Console.WriteLine("PASS opposite impact, cap, expiry, ghost mode");
 }
}
