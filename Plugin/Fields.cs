extern alias il;
using PlanetJem.Input.Cursor;
using PlanetJem.Input;
using System;
using System.Linq;
using UnityEngine;
public partial class Bridge {
 int focus,caret;
 bool selectAll;
 il::Il2CppSystem.IDisposable cursorLease;
 il::Il2CppSystem.IDisposable worldLease,lookLease,gateLease;
 bool gateFailed;
 void BlockGame(){
  if(gateFailed||!GameInput.IsReady)return;
  try{
   worldLease??=GameInput.AcquireWorldInputBlock();
   lookLease??=GameInput.AcquireLookInputBlock();
   if(gateLease==null&&!GameInput.HasInputGate){
    var empty=new il::Il2CppSystem.Collections.Generic.List<InputActionId>();
    gateLease=GameInput.PushInputGate(empty.Cast<il::Il2CppSystem.Collections.Generic.IReadOnlyList<InputActionId>>());
   }
  }catch(Exception e){gateFailed=true;Console.WriteLine("PrivateRoom input: "+e.Message);}
 }
 static void Drop(ref il::Il2CppSystem.IDisposable slot){
  var token=slot;slot=null;
  try{token?.Dispose();}catch(Exception e){Console.WriteLine("PrivateRoom release: "+e.Message);}
 }
 void ReleaseCursor(){
   Drop(ref gateLease);Drop(ref lookLease);Drop(ref worldLease);gateFailed=false;
   var lease=cursorLease;cursorLease=null;
   if(lease!=null)lease.Dispose();
 }
 void KeepCursor(){
  if(!menu)return;
  BlockGame();
  if(cursorLease==null&&GameCursor.IsReady)cursorLease=GameCursor.Acquire((InputCursorMode)InputCursorMode.Unlocked,this,1000);
  if((int)Cursor.lockState!=CursorLockMode.None)Cursor.lockState=(CursorLockMode)CursorLockMode.None;
  if(!Cursor.visible)Cursor.visible=true;
 }
 public void LateUpdate(){
  KeepCursor();
  if(link==null||!source)return;
  foreach(var g in ghosts.Values){
   if(!g.root||!g.built||!g.root.activeInHierarchy)continue;
   var t=g.built.transform;
   if(t.parent!=g.root.transform)continue;
   var body=g.built.GetComponent<Rigidbody>();
   if(body&&!body.isKinematic){body.isKinematic=true;body.detectCollisions=false;}
   if(t.localPosition.sqrMagnitude>.0001f||Quaternion.Angle(t.localRotation,Quaternion.identity)>.2f){
    if(body){body.position=g.root.transform.position;body.rotation=g.root.transform.rotation;}
    t.localPosition=Vector3.zero;t.localRotation=Quaternion.identity;
   }
  }
 }
 string Field(Rect box,string value,int limit,int id,bool secret=false){
  var ev=Event.current;
  if(focus==id){
   caret=Math.Clamp(caret,0,value.Length);
   if((int)ev.type==EventType.KeyDown){
    int k=(int)ev.keyCode;
    string add=null;
    bool handled=true;
    if(ev.control&&k==KeyCode.A)selectAll=true;
    else if(ev.control&&k==KeyCode.V){add=(GUIUtility.systemCopyBuffer??"").Trim();if(secret)selectAll=true;}
    else if(k==KeyCode.Backspace||k==KeyCode.Delete){
     if(selectAll){caret=0;value="";}
     else if(k==KeyCode.Backspace&&caret>0)value=value.Remove(--caret,1);
     else if(k==KeyCode.Delete&&caret<value.Length)value=value.Remove(caret,1);
     selectAll=false;
    }else if(k==KeyCode.Home||k==KeyCode.End||k==KeyCode.LeftArrow||k==KeyCode.RightArrow){
     caret=k==KeyCode.Home?0:k==KeyCode.End?value.Length:Math.Clamp(caret+(k==KeyCode.LeftArrow?-1:1),0,value.Length);selectAll=false;
    }else if(!ev.control&&!ev.alt&&ev.character>=' '&&!char.IsControl(ev.character)&&!char.IsSurrogate(ev.character))add=ev.character.ToString();
    else handled=false;
    if(add!=null){
     add=new string(add.Where(c=>!char.IsControl(c)&&!char.IsSurrogate(c)&&c!='<'&&c!='>').Take(limit).ToArray());
     if(add.Length>0){
      if(selectAll){value="";caret=0;selectAll=false;}
      add=add[..Math.Min(limit-value.Length,add.Length)];
      value=value.Insert(caret,add);caret+=add.Length;
     }
    }
    if(handled)ev.Use();
   }
  }
  var display=secret?new string('*',value.Length):value;
  if(focus==id)display=selectAll?"[ "+display+" ]":display.Insert(caret,"|");
  if(display.Length>51)display=display.Substring(Math.Clamp(caret-42,0,display.Length-51),51);
  if(id==4?GUI.Button(box,display.Length==0?"...":display):LoginButton(box,display.Length==0?"...":display)){
   selectAll=focus!=id&&id!=4;focus=id;caret=value.Length;
  }
  return value;
 }
}




