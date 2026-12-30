using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

internal sealed partial class HarunaWeather
{
    private AudioSource rainBed,roofBed;
    private bool audioFault;
    private AudioSource Bed(bool roof){
        var samples=RainSynthesis.Render(roof,Read(0),System.Random.Shared.Next());
        int n=samples.Length/2,hz=RainSynthesis.Hz;
        var clip=Keep(AudioClip.Create(roof?"Roof taps":"Haruna showers",n,2,hz,false));
        if(!clip.SetData(new Il2CppStructArray<float>(samples),0))throw new Exception("SetData failed");
        var source=landscape.AddComponent<AudioSource>();
        source.clip=clip;source.loop=true;source.volume=0;source.Play();
        log.LogInfo($"Weather audio {clip.name} playing={source.isPlaying}");
        return source;
    }
    private void Quiet(){
        if(rainBed)rainBed.volume=0;
        if(roofBed)roofBed.volume=0;
    }
    private void RainAudio(bool cabin,bool mute){
        if(audioFault)return;
        try{
            float amount=mute?0:Read(0)*.01f;
            if(amount>0 && Read(18)>0 && !rainBed)rainBed=Bed(false);
            if(amount>0 && cabin && Read(19)>0 && !roofBed)roofBed=Bed(true);
            float step=1-MathF.Exp(-5*Time.unscaledDeltaTime);
            if(rainBed)rainBed.volume+=(RainSynthesis.Gain(amount,false,cabin,Read(18))-rainBed.volume)*step;
            if(roofBed)roofBed.volume+=(RainSynthesis.Gain(amount,true,cabin,Read(19))-roofBed.volume)*step;
        }catch(Exception e){audioFault=true;Quiet();log.LogWarning("Rain sound: "+e.Message);}
    }
}

