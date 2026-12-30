using System;
using UnityEngine;
using PlanetJem.Rendering;

internal sealed partial class HarunaWeather
{
    private void RainSpace(Camera cam,float[] a){
        var view=cam.transform;
        var p=view.position-network.transform.position;
        var x=view.InverseTransformDirection(Vector3.right);
        var z=view.InverseTransformDirection(Vector3.forward);
        Put(a,43,x,p.x);Put(a,47,z,p.z);
        a[51]=Read(1)*.01f;
        // 3.4.7 IL2CPP can terminate the process in the cabin geometry binding.
        // Leave only the pane mask off. Never extend wipers over the entire view.
        a[34]=0;
    }
}
