using System;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

// Sender timestamps have an arbitrary origin. Advance a local playback clock in sender seconds.
internal sealed class RoomMotion {
 internal const float Load=410,Unload=490;
 struct Frame {public double time; public V pos,vel; public Q rot;}
 readonly Frame[] history=new Frame[16];
 int count,head;
 double cursor,arrival;
 internal float Delay=.07f;
 internal bool Snap;
 internal V Position;
 internal Q Rotation=Q.Identity;
 internal void Sample(double stamp,V point,V speed,Q rotation,double now,bool parked=false){
  Snap=false;
  var f=new Frame{time=stamp,pos=point,vel=speed,rot=rotation};
  var last=history[(head+(Math.Max(0,count-1)))&15];
  var h=stamp-last.time;
  if(count>0&&h<=0&&!parked)return;
  if(count>0&&h<0)return;
  if(count==0||parked||h>.65||now-arrival>.85||V.Distance(point,last.pos)>Math.Clamp(7+Math.Max(0,h)*185,14,75)){
   history[(head+(0))&15]=f;count=1;cursor=stamp-Delay;arrival=now;Position=point;Rotation=rotation;Snap=true;return;
  }
  if(h<=0)return;
  var jitter=(float)Math.Abs(now-arrival-h);
  var desired=Math.Clamp(.055f+2*jitter,.055f,.24f);
  Delay+=(desired-Delay)*(desired>Delay?.35f:.04f);
  if(count==16){head=(head+1)&15;count--;}
  history[(head+(count++))&15]=f;arrival=now;
 }
 internal void Render(float dt){
  if(count==0)return;
  var b=history[(head+(count-1))&15];
  double diff=b.time-Delay-cursor;
  cursor+=Math.Clamp(dt,0,.1f)*Math.Clamp(1+diff*1.8,.89,1.11);
  cursor=Math.Clamp(cursor,b.time-.32,b.time+.105);
  var a=history[(head+(0))&15];
  if(cursor<=a.time){Position=a.pos;Rotation=a.rot;return;}
  if(cursor>=b.time){
   float t=(float)(cursor-b.time);
   float extra=Math.Max(0,t-.065f);
   float advance=t-extra*extra*12.5f;
   Position=b.pos+b.vel*advance;Rotation=b.rot;
   if(count>1){
    var prior=history[(head+(count-2))&15];float span=(float)(b.time-prior.time);
    if(span>=.012f&&span<=.16f){
     var accel=(b.vel-prior.vel)/span;
     if(accel.LengthSquared()<900)Position+=accel*(.5f*advance*advance);
     if(Math.Abs(Q.Dot(prior.rot,b.rot))>MathF.Cos(2*span))
      Rotation=Q.Normalize(Q.Slerp(prior.rot,b.rot,1+advance/span));
    }
   }
   return;
  }
  int i=count-1;while(i>1&&history[(head+(i-1))&15].time>=cursor)i--;
  a=history[(head+(i-1))&15];b=history[(head+(i))&15];
  float h=(float)(b.time-a.time),u=Math.Clamp((float)(cursor-a.time)/h,0,1);
  float k=u*u*(3-2*u);
  var chord=V.Lerp(a.pos,b.pos,u);
  var curve=V.Lerp(a.pos,b.pos,k)+h*u*(1-u)*((1-u)*a.vel-u*b.vel);
  Position=V.DistanceSquared(curve,chord)>2.25f?chord:curve;
  Rotation=Q.Slerp(a.rot,b.rot,u);
 }
}


