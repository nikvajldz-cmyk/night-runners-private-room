using System;
using System.Reflection;
using UnityEngine;
using PlanetJem.Races;
using Il2CppInterop.Runtime;
internal static unsafe class RouteRunner {
 static IntPtr Method(string name)=>(IntPtr)typeof(RaceCheckpointProgress).GetField("NativeMethodInfoPtr_"+name,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static).GetValue(null);
 static readonly IntPtr begin=Method("Begin_Public_Boolean_RaceCheckpoints_Int32_Vector3_0"),tick=Method("Tick_Public_Void_Vector3_Single_0");
 internal static bool Begin(RaceCheckpointProgress p,RaceCheckpoints t,int laps,Vector3 pos){
  void** args=stackalloc void*[3];args[0]=(void*)t.Pointer;args[1]=&laps;args[2]=&pos;
  IntPtr err=default;var result=IL2CPP.il2cpp_runtime_invoke(begin,p.Pointer,args,ref err);
  Il2CppException.RaiseExceptionIfNecessary(err);
  return result!=IntPtr.Zero&&*(byte*)IL2CPP.il2cpp_object_unbox(result)!=0;
 }
 internal static void Tick(RaceCheckpointProgress p,Vector3 pos,float dt){
  void** args=stackalloc void*[2];args[0]=&pos;args[1]=&dt;
  IntPtr err=default;IL2CPP.il2cpp_runtime_invoke(tick,p.Pointer,args,ref err);
  Il2CppException.RaiseExceptionIfNecessary(err);
 }
}
