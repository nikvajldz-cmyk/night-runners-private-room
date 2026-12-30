using System;
using UnityEngine;
using LocalRoom;
using PlanetJem.Phone;
using PlanetJem.Multiplayer;
using Il2CppInterop.Runtime.Attributes;
public partial class Bridge{
 [HideFromIl2Cpp] void RegisterContribution(PairAction p,string nick,int amount){
  if(p.Kind==2&&p.Reply)new HouseContribution(link.World.Book.Campaign,p.Item,p.Key,amount,nick).Remember(ReceiptDir);
 }
 int selectedHouse;
 [HideFromIl2Cpp] void HouseKeys(StoryBook book){
  if(book.Peer==null||!InCampaign||book.Funded==0)return;
  var partner=Array.Find(link.Players,[Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp] (LocalRoom.Member x)=>x.Id!=link.Id);
  if(partner==null)return;
  var available=book.Funded&book.Peer.Houses&~book.Mine.Houses&4070;
  if(available==0)return;
  if((available&(1<<selectedHouse))==0)selectedHouse=System.Numerics.BitOperations.TrailingZeroCount((uint)available);
  bool several=(available&(available-1))!=0;
  if(several&&GUI.Button(new Rect(531,431,159,32),"Следующий →")){
   do{selectedHouse=selectedHouse%11+1;}while((available&(1<<selectedHouse))==0);
   armedYen="";return;
  }
  for(int i=1;i<=11;i++){
   if(i!=selectedHouse)continue;
   string key="home"+book.Campaign+"/"+i;
   if(!GUI.Button(new Rect(18,431,several?506:672,32),armedYen==key?"Подтвердить запись в карьеру":"Оформить свою долю   •   "+houses[i])||!ConfirmMoney(key))return;
   try{
    var g=GodConstant.Instance;
    if(!g||!source||!net||net.IsOnline||NetSystem.InSession||!CoopGarage(g)||g.quittingGame||link.Silence>850||link.State.Zone!=1023||partner.State.Zone!=1023){Toast("Оба участника должны находиться в гараже");return;}
    var claim=HouseContribution.Paid(ReceiptDir,book.Campaign,i,partner.Nick);
    if(claim==null){Toast("Локальная квитанция за долю не найдена");return;}
    var house=(homegarageSpot.HouseSaveID)i;
    if(claim.Claim(ReceiptDir,()=>PhoneController.CanBuyHouse(house),()=>g.owned_homeGarages.Contains(house),()=>{RealEstateCall.SaveOwnedHouse(g,house);if(g.owned_homeGarages.Contains(house))g.saveGame();}))Toast("Гараж добавлен • "+houses[i]);
    else Toast("Проверьте доступность дома и ранее оформленные права");
   }catch(Exception ex){Debug.LogWarning("Room house "+ex.GetType().Name);Toast("Операция прервана. Проверьте гаражи");}
   return;
  }
 }
}
