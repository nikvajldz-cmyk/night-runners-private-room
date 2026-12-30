using System;
using LocalRoom;
using System.IO;
using System.Threading;
class RoadLab{
 static void Main(){
 string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
 for(int k=0;k<=4;k++){
 using var s=new Room(0,"TEST","127.0.0.67","127.0.0.68"){journey=new Room.Journey(path)};
 using var a=new Client(s.Port,"TEST","127.0.0.67","127.0.0.67","Owner");
 using var b=new Client(s.Port,"TEST","127.0.0.68","127.0.0.67",k==1?"Other":"Guest"){Apply=true};
 var first=new int[13];var other=new int[13];first[0]=k>0?2:1;other[0]=k>2?7:6;
 a.Story=new Chapter(1,4,1,1,0,0,0,0,0,0,0,first);
 b.Story=a.Story with {Counts=other};
 a.State=b.State=new Drive(Zone:1023);a.SetCar(4,new byte[]{4});b.SetCar(7,new byte[]{7});
 void Tick(){for(int i=0;i<38;i++){a.Tick(new Pose(0,0,0,0));Thread.Sleep(3);s.Pump();b.Tick(new Pose(0,0,5,0));Thread.Sleep(3);s.Pump();}}
 void Vote(int n){a.Ctl=b.Ctl=new Control(Objective:n);a.Command(28);b.Command(28);Tick();}
 Tick();
 if(k==0){
 var prizeId=Guid.NewGuid().ToString("N");int inventory=0,issues=0;
 if(DuoPrize.New(1,3,true,true)!=2||DuoPrize.New(1,3,false,true)!=0||DuoPrize.New(0,3,true,false)!=0)throw new Exception("award gate");
 bool Issue()=>DuoPrize.Issue(path+"-rewards",prizeId,2,2,()=>inventory,b=>{inventory|=b;issues++;});
 if(!Issue())throw new Exception("reward");inventory=0;
 if(Issue()||issues!=1)throw new Exception("reward replay");
 Console.WriteLine("PASS prize receipt");
 var root=path+"-keys";var sale=new HouseContribution(prizeId,6,Guid.NewGuid().ToString("N"),1000,"Buyer");
 sale.Remember(root);bool entitled=false,owns=false;int issued=0;
 bool Access()=>sale.Claim(root,()=>entitled,()=>owns,()=>{owns=true;issued++;});
 string receipt=Path.Combine(root,sale.Token+".receipt");
 if(Access())throw new Exception("missing receipt");
 File.WriteAllText(receipt,"pending|-1000|Buyer|25000");
 entitled=true;if(Access())throw new Exception("pending");
 File.WriteAllText(receipt,"-1000|Buyer");entitled=false;
 if(Access()||HouseContribution.Paid(root,prizeId,6,"Stranger")!=null)throw new Exception("eligibility");
 entitled=true;if(!Access())throw new Exception("claim");owns=false;
 if(Access()||issued!=1)throw new Exception("claim replay");
 Console.WriteLine("PASS contribution, eligibility, duplicate key");

 a.Story=a.Story with{Phone=4,Line="demo-dialogue",Captions=true,House=2};b.Story=b.Story with{House=2};
 Tick();if(b.World.Book.Peer.Line!="")throw new Exception("privacy");
 b.Story=b.Story with{Captions=true};Tick();Tick();
 if(b.World.Book.Peer.Line!="demo-dialogue"||a.World.Book.Visited!=4)throw new Exception("captions or house");
 if(File.ReadAllText(path+".story").Contains("demo-dialogue"))throw new Exception("persistent line");
 foreach(int kind in new[]{1,2,3}){
 var offer=new PairAction(Guid.NewGuid().ToString("N"),kind,2,kind==1?2:2000000,1,kind==1?"Yes|No":"");
 if(kind==1){
  var q=offer with{Prompt=new string('A',64)};
  var response=q with{Reply=true};var approved=q with{Submitted=true};
  if(!response.CanConfirmCopy(approved,q.Prompt)||response.CanConfirmCopy(q,q.Prompt)||response.CanConfirmCopy(approved,"")||response.CanConfirmCopy(approved with{Choice=2},q.Prompt)||response.CanConfirmCopy(approved with{Key=Guid.NewGuid().ToString("N")},q.Prompt)||(response with{Submitted=true}).Valid())throw new Exception("choice guard");
  a.Story=a.Story with{Pair=approved};b.Story=b.Story with{Pair=response};Tick();
  if(!response.CanConfirmCopy(b.World.Book.Peer.Pair,q.Prompt))throw new Exception("choice wire");
  Console.WriteLine("PASS two-phone confirmation tied to same prompt, answer and initiator");
 }
 a.Story=a.Story with{Houses=kind==2?0:4,Pair=offer,Prize=new Earned(offer.Key,3)};b.Story=b.Story with{Pair=offer with{Reply=true}};Tick();
 if(b.World.Book.Peer.Prize?.Key!=offer.Key)throw new Exception("prize wire");if(!offer.Agreed(a.World.Book.Peer.Pair)||!b.World.Book.Peer.Pair.Agreed(b.Story.Pair)||offer.Agreed(offer)||offer.Agreed(offer with{Reply=true,Choice=0}))throw new Exception("pair "+kind);
 if(kind==2){
  void Pay(Client c,int action,string peer){c.Ctl=new Control(Target:peer,Ticket:offer.Key,Yen:1000000);c.Command(action);Tick();}
  if(a.World.Book.Funded!=0)throw new Exception("granted before payment");
  Pay(b,23,a.Id);Pay(a,24,b.Id);Pay(b,25,a.Id);
  if(a.World.Book.Funded!=0)throw new Exception("missing credit");
  Pay(a,26,b.Id);Tick();if(a.World.Book.Funded!=0)throw new Exception("no property");if(kind==1){
  var q=offer with{Prompt=new string('A',64)};
  var response=q with{Reply=true};var approved=q with{Submitted=true};
  if(!response.CanConfirmCopy(approved,q.Prompt)||response.CanConfirmCopy(q,q.Prompt)||response.CanConfirmCopy(approved,"")||response.CanConfirmCopy(approved with{Choice=2},q.Prompt)||response.CanConfirmCopy(approved with{Key=Guid.NewGuid().ToString("N")},q.Prompt)||(response with{Submitted=true}).Valid())throw new Exception("choice guard");
  a.Story=a.Story with{Pair=approved};b.Story=b.Story with{Pair=response};Tick();
  if(!response.CanConfirmCopy(b.World.Book.Peer.Pair,q.Prompt))throw new Exception("choice wire");
  Console.WriteLine("PASS two-phone confirmation tied to same prompt, answer and initiator");
 }
 a.Story=a.Story with{Houses=4,Pair=null};Tick();
  if(a.World.Book.Funded!=4||b.World.Book.Funded!=4)throw new Exception("receipt");
 }
 Console.WriteLine("PASS pair "+kind);
 }
 a.Story=a.Story with{Pair=new PairAction(Guid.NewGuid().ToString("N"),1,2,2,1,"Yes|No")};
 b.Story=b.Story with{Captions=false,Pair=null};Tick();if(b.World.Book.Peer.Line!=""||b.World.Book.Peer.Pair!=null)throw new Exception("withdraw");
 Console.WriteLine("PASS opt-in, withdrawal, nonpersistent line, shared garage");
 Vote(2);Vote(0);if(a.World.Book.Active!=0)throw new Exception("cancel");Vote(1);if(b.World.Book.Active!=1)throw new Exception("vote");}
 if(k==1&&b.World.Book.Joint!=null)throw new Exception("pair");
 if(k==2&&a.World.Book.Funded!=4)throw new Exception("lost receipt");
 if(k==2&&(!a.World.Book.Won||b.World.Book.Won))throw new Exception("restart");
 if(k>=3&&b.World.Book.Done!=1)throw new Exception("persist");
 if(k==4){var rev=a.World.Book.Revision;b.Story=b.Story with {Counts=new int[1],Houses=8};Tick();if(a.World.Book.Revision!=rev)throw new Exception("invalid");}
 Console.WriteLine("PASS "+k);
 }
 }
}

