using System;
using UnityEngine;
using PlanetJem.Core.FloatingOrigin;
using Il2CppInterop.Runtime;
internal static class RoomOrigin {
 static IntPtr field;
 internal static unsafe Vector3 Read(FloatingOriginManager manager){
  if(!manager)return Vector3.zero;
  if(field==IntPtr.Zero){
   var f=IL2CPP.GetIl2CppField(Il2CppClassPointerStore<FloatingOriginManager>.NativeClassPtr,"accumulatedOriginOffset_");
   if(f==IntPtr.Zero)throw new InvalidOperationException("Origin missing");
   var type=IL2CPP.il2cpp_field_get_type(f);
   if(type==IntPtr.Zero||IL2CPP.il2cpp_class_from_type(type)!=Il2CppClassPointerStore<Vector3>.NativeClassPtr||sizeof(Vector3)!=12)throw new InvalidOperationException("Unexpected origin type");
   field=f;
  }
  Vector3 result=default;
  IL2CPP.il2cpp_field_get_value(manager.Pointer,field,&result);
  if(!float.IsFinite(result.x)||!float.IsFinite(result.y)||!float.IsFinite(result.z))throw new InvalidOperationException("Nonfinite origin");
  return result;
 }
}
