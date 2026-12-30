using System;
using System.Reflection;
using UnityEngine;
using PlanetJem.Roads.Traffic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Runtime;

// 3.4.7 interop emits object conversions for some blittable Vector3 arguments.
// Use the generated metadata for these exact public methods and pass value addresses.
internal static unsafe class RoomTrafficApi {
 static IntPtr Method(Type type,string name){
  System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);
  var field=type.GetField("NativeMethodInfoPtr_"+name,BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
  if(field?.GetValue(null) is IntPtr ptr&&ptr!=IntPtr.Zero&&sizeof(Vector3)==12&&sizeof(Quaternion)==16)return ptr;
  throw new MissingMethodException(type.Name,name);
 }
 static readonly IntPtr spawn=Method(typeof(TrafficCoordinator),"SpawnFromNet_Public_TrafficVehicle_Int32_Int32_Int32_Single_Single_Vector3_Quaternion_0");
 static readonly IntPtr drive=Method(typeof(TrafficVehicle),"DriveFromNet_Public_Void_Vector3_Quaternion_Vector3_Single_Single_0");
 static class ParkedApi{
  internal static readonly IntPtr park=Method(typeof(TrafficParkedCar),"DriveFromNet_Public_Void_Vector3_Quaternion_0");
  internal static readonly IntPtr release=Method(typeof(TrafficParkedCar),"TakeOverFromNet_Public_Void_Vector3_Vector3_0");
 }
 internal static void Park(TrafficParkedCar car,Vector3 pos,Quaternion rot){
  void** args=stackalloc void*[2]{&pos,&rot};IntPtr error=IntPtr.Zero;
  IL2CPP.il2cpp_runtime_invoke(ParkedApi.park,car.Pointer,args,ref error);
  Il2CppInterop.Runtime.Il2CppException.RaiseExceptionIfNecessary(error);
 }
 internal static void Release(TrafficParkedCar car){
  Vector3 v=default,w=default;void** args=stackalloc void*[2]{&v,&w};IntPtr error=IntPtr.Zero;
  IL2CPP.il2cpp_runtime_invoke(ParkedApi.release,car.Pointer,args,ref error);
  Il2CppInterop.Runtime.Il2CppException.RaiseExceptionIfNecessary(error);
 }
 internal static TrafficVehicle Spawn(TrafficCoordinator c,int entry,int seed,int lane,float distance,float speed,Vector3 point,Quaternion rot){
  void** args=stackalloc void*[7]{&entry,&seed,&lane,&distance,&speed,&point,&rot};
  IntPtr error=IntPtr.Zero;
  var result=IL2CPP.il2cpp_runtime_invoke(spawn,c.Pointer,args,ref error);
  Il2CppInterop.Runtime.Il2CppException.RaiseExceptionIfNecessary(error);
  return result==IntPtr.Zero?null:Il2CppObjectPool.Get<TrafficVehicle>(result);
 }
 internal static void Drive(TrafficVehicle vehicle,Vector3 point,Quaternion rot,Vector3 velocity,float speed,float dt){
  void** args=stackalloc void*[5]{&point,&rot,&velocity,&speed,&dt};
  IntPtr error=IntPtr.Zero;
  IL2CPP.il2cpp_runtime_invoke(drive,vehicle.Pointer,args,ref error);
  Il2CppInterop.Runtime.Il2CppException.RaiseExceptionIfNecessary(error);
 }
}

