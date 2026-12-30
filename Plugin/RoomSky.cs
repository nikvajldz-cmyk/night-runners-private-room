using System;
using UnityEngine;
using PlanetJem.Weather;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 WeatherPreset originalSky,selectedSky;
 float checkSky;
 [HideFromIl2Cpp] void StockSky(string wanted){
  try{
   if(wanted==""){
    if(selectedSky&&WeatherSystem.Override==selectedSky)WeatherSystem.SetWeatherOverride(originalSky?originalSky:null,1f);
    originalSky=selectedSky=null;checkSky=0;return;
   }
   if(Time.unscaledTime<checkSky)return;
   checkSky=Time.unscaledTime+2;
   if(selectedSky&&selectedSky.name==wanted&&WeatherSystem.Override==selectedSky)return;
   if(wanted is not ("Clear" or "Cloudy" or "Overcast" or "Rain" or "Storm"))return;
   var available=WeatherSystem.gamePresets_;
   if(available==null)return;
   foreach(var sky in available){
    if(!sky||sky.name!=wanted)continue;
    if(!selectedSky)originalSky=WeatherSystem.Override;
    WeatherSystem.SetWeatherOverride(sky,1.5f);
    selectedSky=sky;
    Debug.Log("Private Room native sky "+wanted+" active="+(WeatherSystem.Override==sky));break;
   }
  }catch(Exception e){checkSky=Time.unscaledTime+60;Debug.LogWarning("Room sky unavailable: "+e.Message);}
 }
}
