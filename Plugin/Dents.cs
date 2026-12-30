using System;
using System.Collections.Generic;
using UnityEngine;
using U=UnityEngine.Object;
sealed class RoomDents{
 readonly List<(MeshFilter mesh,Mesh original,Mesh copy)> copies=new();
 int damage;
 public void Reset(){
  damage=0;
  foreach(var pair in copies){
   if(pair.mesh&&pair.mesh.sharedMesh==pair.copy)pair.mesh.sharedMesh=pair.original;
   if(pair.copy)U.Destroy(pair.copy);
  }
  copies.Clear();
 }
 public void Apply(Transform car,int value){
  if(!car||value==damage)return;
  Reset();damage=value;if(value==0)return;
  try{
   int remaining=90000;
   foreach(var f in car.GetComponentsInChildren<MeshFilter>(true)){
    if(!f||!f.GetComponent<MeshRenderer>())continue;
    var original=f.sharedMesh;
    if(!original||!original.isReadable||original.vertexCount>remaining)continue;
    string name=(f.name+" "+original.name).ToLowerInvariant();
    if(!(name.Contains("bumper")||name.Contains("fender")||name.Contains("bonnet")||name.Contains("hood")||name.Contains("door")||name.Contains("body")||name.Contains("trunk")))continue;
    if(name.Contains("glass")||name.Contains("interior")||name.Contains("wheel"))continue;
    var v=original.vertices;remaining-=v.Length;
    var into=car.worldToLocalMatrix*f.transform.localToWorldMatrix;
    var back=into.inverse;bool changed=false;
    for(int i=0;i<v.Length;i++){
     var p=into.MultiplyPoint3x4(v[i]);
     if(p.y>1.35f||p.y<-.6f)continue;
     float end=(p.z>0?value&15:(value>>4)&15)*.012f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.22f,2.1f,Mathf.Abs(p.z)));
     float side=(p.x>0?(value>>8)&15:(value>>12)&15)*.007f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.93f,Mathf.Abs(p.x)));
     if(end+side<.0001f)continue;
     p.x-=Mathf.Sign(p.x)*side;p.z-=Mathf.Sign(p.z)*end;p.y+=(end+side)*.19f*Mathf.Sin(p.x*14+p.z*8);
     v[i]=back.MultiplyPoint3x4(p);changed=true;
    }
    if(!changed)continue;
    var clone=U.Instantiate(original).Cast<Mesh>();copies.Add((f,original,clone));
    clone.vertices=v;clone.RecalculateBounds();f.sharedMesh=clone;
   }
  Debug.Log("Room dents applied "+copies.Count+" meshes damage "+value);
  }catch(Exception ex){Reset();damage=value;Debug.LogWarning("Room dent skipped: "+ex.Message);}
 }
}
