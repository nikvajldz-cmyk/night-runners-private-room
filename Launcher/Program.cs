using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Security.Cryptography;
using LocalRoom;
partial class PanelRoom:Form{
 readonly string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../.."));
 FlowLayoutPanel box=new(){Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};
 TextBox nick=new(){Text="Driver",MaxLength=16},code=new(){UseSystemPasswordChar=true},title=new(){Text="Haruna",MaxLength=30},log=new(){ReadOnly=true,Multiline=true,Height=80,ScrollBars=ScrollBars.Vertical};
 ComboBox sky=new(),raceRule=new(),climate=new(),role=new(),ip=new(),host=new(),preset=new(),mode=new();
 NumericUpDown port=new(){Minimum=1024,Maximum=65535,Value=36747},cap=new(){Minimum=2,Maximum=32,Value=8};
 ComboBox accessMode=new();
 Button applyRoom=new(){Text="Применить на сервере"};
 void PushProfile(){
  if(!independent||server==null||server.HasExited)throw new Exception("Сначала запустите выделенный сервер");
  Contact(server,"access",(byte)(46+accessMode.SelectedIndex));
  if(!test&&!tape.Checked){Contact(server,"look",3);Say("Доступ обновлён.");return;}
  Contact(server,"look",(byte)(mode.SelectedIndex==0?3:4+7*climate.SelectedIndex+preset.SelectedIndex));
  Say(mode.SelectedIndex==0?"Управление возвращено игрокам":"Профиль отправлен согласившимся участникам");
 }
 ComboBox coop=new();decimal normalSize=8;
 CheckBox tape=new(){Text="Night Tape"},music=new(){Text="Custom Music"},spec=new(){Text="AnySpec"},sync=new(){Text="Принимать настройки и музыку ведущего"};
 Button track=new(){Text="Выбрать локальный трек"},go=new(){Text="Запустить игру"},run=new(){Text="Поднять сервер"},stop=new(){Text="Остановить"},copy=new(){Text="Скопировать приглашение"},scan=new(){Text="Найти комнаты"};
 Process server;string digest="";bool test,gameTest;
 void Row(string name,params System.Windows.Forms.Control[] controls){
 var r=new FlowLayoutPanel(){Width=620,Height=controls.Max(c=>c.Height)+12};
 r.Controls.Add(new Label(){Width=164,Text=name,Height=32,Padding=new Padding(0,5,0,0)});
 foreach(var c in controls){c.Width=430/controls.Length;c.Height=Math.Max(c.Height,29);r.Controls.Add(c);}box.Controls.Add(r);}
 void Say(string text){log.AppendText(text+Environment.NewLine);}
 void Choice(ComboBox c,params string[] values){c.DropDownStyle=ComboBoxStyle.DropDownList;c.Items.AddRange(values);if(values.Length>0)c.SelectedIndex=0;}
 readonly CheckBox stock=new(){Text="Ванильная музыка",Checked=true};
 Button solo=new(){Text="Одиночная игра"};
 string AudioFile=>Path.Combine(root,"BepInEx","config","PrivateRoom-audio.txt");
 void SaveAudio(){
  Directory.CreateDirectory(Path.GetDirectoryName(AudioFile)!);
  string tmp=AudioFile+Guid.NewGuid().ToString("N");
  File.WriteAllLines(tmp,new[]{!stock.Checked?"off":"on",music.Checked?"custom":"none"});
  File.Move(tmp,AudioFile,true);
 }
 public PanelRoom(bool lab,string audioLab=null){
 if(audioLab!=null)root=audioLab;
 test=lab;Text="Private Room   /   3.4.7";ClientSize=new(670,710);Controls.Add(box);
 Choice(climate,"Сухо","Дождь","Снег");Choice(role,"Radmin · создать","Radmin · подключиться","Выделенный сервер");
 Choice(ip,lab?new[]{"127.0.0.1"}:RoomLogin.Detect());
 Choice(mode,"Только локальные настройки","Общий профиль с согласия игроков");
 Choice(preset,"Original","Handycam","Street VHS","Worn Tape","Camcorder","Night Trip","Midnight");
 Choice(sky,"По игре","Ясно","Облачно","Пасмурно","Дождь","Гроза");Choice(raceRule,"От точки до точки","Драг","Выживание • HP");Choice(coop,"Обычный МП","Кампания · 2 игрока");
 Choice(accessMode,"Код и одобрение в F4","Закрыть новые заявки");
 applyRoom.Click+=(_,_)=>Safe(PushProfile);
 coop.SelectedIndexChanged+=(_,_)=>{raceRule.Parent.Visible=coop.SelectedIndex==0&&role.SelectedIndex!=1;if(coop.SelectedIndex==1){normalSize=cap.Value;cap.Value=2;cap.Enabled=false;}else{cap.Value=normalSize;cap.Enabled=true;}};
 Row("Подключение",role);Row("Режим игры",coop);Row("МП • гонка / небо",raceRule,sky);role.SelectedIndexChanged+=(_,_)=>raceRule.Parent.Visible=coop.SelectedIndex==0&&role.SelectedIndex!=1;Row("Мой адрес / UDP",ip,port);Row("Имя / мест",title,cap);Row("Сервер",run,stop);Row("Доступ",accessMode,applyRoom);Row("Приглашение",copy,scan);Row("Ник",nick);Row("IP хоста",host);Row("Код комнаты",code);var mods=new Button{Text="Mods · плагины и экспорт"};mods.Click+=(_,_)=>Safe(ModsWindow);var mus=new Button{Text="Music · библиотека"};mus.Click+=(_,_)=>Safe(MusicWindow);Row("Управление",mods,mus);Row("Модули",tape,music,spec);
 Row("Звук игры",stock);
 if(!lab||audioLab!=null){
 var audio=File.Exists(AudioFile)?File.ReadAllLines(AudioFile):Array.Empty<string>();
 stock.Checked=audio.FirstOrDefault()!="off";
 music.Checked=audio.ElementAtOrDefault(1)!="none";
 }
 Row("Без сервера",solo);solo.Click+=(_,_)=>Safe(()=>Launch(true));Row("Профиль",mode);Row("Картинка / погода",preset,climate);Row("Музыка",track);Row("Вход",go);Row("Диагностика",log);
 if(!lab){
  void RefreshModules(){
   foreach(var (check,file) in new[]{(tape,"NR.RoomTape.dll"),(music,"NR.RoomMusic.dll"),(spec,"NR.RoomSpec.dll")}){
    bool exists=File.Exists(Path.Combine(root,"BepInEx","plugins","PrivateRoom",file))||File.Exists(Path.Combine(root,"Profiles","Room","PrivateRoom",file));
    check.Visible=exists;if(!exists)check.Checked=false;
   }
   preset.Parent.Visible=tape.Checked;track.Parent.Visible=music.Checked;
   mode.Parent.Visible=tape.Checked||music.Checked||spec.Checked;
   tape.Parent.Visible=true;
  }
  Shown+=(_,_)=>RefreshModules();
  tape.CheckedChanged+=(_,_)=>RefreshModules();music.CheckedChanged+=(_,_)=>RefreshModules();spec.CheckedChanged+=(_,_)=>RefreshModules();
 }
 if(!lab||audioLab!=null){stock.CheckedChanged+=(_,_)=>Safe(SaveAudio);music.CheckedChanged+=(_,_)=>Safe(SaveAudio);}run.Click+=(_,_)=>Safe(StartServer);stop.Click+=(_,_)=>Safe(Stop);FormClosing+=(_,_)=>{if(!independent)Stop();};
 if(!lab){
  Shown+=(_,_)=>Safe(Attach);
  var monitor=new System.Windows.Forms.Timer{Interval=1800};
  monitor.Tick+=(_,_)=>Safe(()=>{
   if(server!=null){if(server.HasExited){Stop();Say("Соединение с процессом сервера потеряно");}return;}
   var options=RoomLogin.Detect();if(options.SequenceEqual(ip.Items.Cast<string>()))return;
   var before=ip.Text;ip.Items.Clear();ip.Items.AddRange(options);
   if(options.Length!=0)ip.SelectedIndex=Math.Max(0,Array.IndexOf(options,before));
   if(before!=ip.Text){host.Text="";code.Clear();Say("Изменился адрес Radmin. Проверьте подключение.");}
  });monitor.Start();FormClosed+=(_,_)=>monitor.Dispose();
 }
 copy.Click+=(_,_)=>Safe(()=>{if(server?.HasExited==false&&code.Text.Length==12)Clipboard.SetText(RoomInvite.Link(ip.Text,code.Text,(int)port.Value,coop.SelectedIndex==1));});
 async System.Threading.Tasks.Task FindRooms(){
  if(!scan.Enabled||server!=null||IsDisposed)return;
  if(!RoomLogin.Address(ip.Text)){Say("Включите Radmin VPN");return;}
  var selected=ip.Text;var udp=(int)port.Value;var manual=host.Text;
  try{
   using var browser=new RoomBrowser(selected,udp);scan.Enabled=false;
   for(int i=0;i<12;i++){
    if(IsDisposed||selected!=ip.Text||udp!=port.Value||server!=null)return;
    browser.Tick();await System.Threading.Tasks.Task.Delay(150);
   }
   if(IsDisposed||selected!=ip.Text||udp!=port.Value||server!=null)return;
   var found=browser.Visible(Environment.TickCount64);
   var current=host.Text;host.Items.Clear();host.Items.AddRange(found);host.Text=current;
   if(current==manual&&string.IsNullOrWhiteSpace(current)){
    var match=code.Text.Length==12?found.Where(x=>browser.Matches(x,code.Text.Trim().ToUpperInvariant())).ToArray():found;
    if(match.Length==1)host.Text=match[0];
   }
   Say("Комнат найдено "+found.Length);
  }catch(Exception e){if(!IsDisposed)Say(e.Message);}finally{if(!IsDisposed)scan.Enabled=true;}
 }
 scan.Click+=async(_,_)=>await FindRooms();
 if(!lab){
  role.SelectedIndexChanged+=async(_,_)=>{if(role.SelectedIndex==1&&RoomLogin.Address(ip.Text)&&string.IsNullOrWhiteSpace(host.Text))await FindRooms();};
  ip.SelectedIndexChanged+=async(_,_)=>{if(role.SelectedIndex==1&&RoomLogin.Address(ip.Text)&&string.IsNullOrWhiteSpace(host.Text))await FindRooms();};
 }
 track.Click+=(_,_)=>Safe(()=>{using var f=new OpenFileDialog{InitialDirectory=new MusicFolders(root).Library,Filter="Music|*.mp3;*.wav;*.ogg"};if(f.ShowDialog()!=DialogResult.OK)return;using var s=f.OpenFile();digest=Convert.ToHexString(SHA256.HashData(s));track.Text=f.SafeFileName;music.Checked=true;});
 code.TextChanged+=(_,_)=>{
  if(server!=null||role.SelectedIndex!=1)return;
  if(RoomInvite.Read(code.Text.Trim().ToUpperInvariant(),out var endpoint,out var secret,out var udp,out var campaign)){
   host.Text=endpoint;port.Value=udp;coop.SelectedIndex=campaign?1:0;code.Text=secret;
   Say("Приглашение загружено • "+coop.Text);
  }else if(RoomInvite.Split(code.Text,out endpoint,out secret)){host.Text=endpoint;code.Text=secret;}
 };
 go.Click+=(_,_)=>Safe(()=>Launch(false));
 }
 void Safe(Action work){try{work();}catch(Exception e){Say(e.Message);}}
 ProcessStartInfo Info(string file){
 var p=new ProcessStartInfo(file){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root};
 void Set(string k,string v)=>p.Environment["NR_ROOM_"+k]=v;
 Set("SKY",coop.SelectedIndex==0?new[]{"","Clear","Cloudy","Overcast","Rain","Storm"}[sky.SelectedIndex]:"");Set("RACE",coop.SelectedIndex==0?raceRule.SelectedIndex.ToString():"0");Set("LOCKED",accessMode.SelectedIndex.ToString());Set("CLIMATE",climate.SelectedIndex.ToString());Set("TITLE",title.Text.Trim());Set("COOP",coop.SelectedIndex.ToString());Set("PORT",port.Value.ToString());Set("LIMIT",cap.Value.ToString());Set("IP",ip.Text);Set("NICK",nick.Text);Set("ROLE",role.SelectedIndex==0?"host":"join");Set("HOST",host.Text);Set("CODE",code.Text);Set("PRESET",preset.SelectedIndex.ToString());Set("TRACK",digest);
 if(!test&&music.Checked&&file!=Path.Combine(AppContext.BaseDirectory,"PrivateHost.exe"))Set("LIBRARY",new MusicFolders(root).Library);Set("MODS",inventory);Set("TAPE",tape.Checked?"1":"0");Set("VANILLA",!stock.Checked?"0":"1");Set("MUSIC",music.Checked?"1":"0");Set("SPEC",spec.Checked?"1":"0");foreach(string k in new[]{"FREE","AUDIO","VISUAL","WEATHER"})Set(k,mode.SelectedIndex.ToString());return p;
 }
 void StartServer(){
 if(server!=null&&server.HasExited)Stop();
 if(!test&&(!RoomLogin.Address(ip.Text)||!RoomLogin.Detect().Contains(ip.Text)))throw new Exception("Выберите активный адрес Radmin VPN");
 if(server?.HasExited==false||role.SelectedIndex!=2)throw new Exception("Выберите выделенный режим и остановите предыдущий сервер.");
 if(string.IsNullOrWhiteSpace(title.Text))throw new Exception("Задайте имя сервера");
 var p=Info(Path.Combine(AppContext.BaseDirectory,"PrivateHost.exe"));p.Arguments=(test&&gameTest?"game ":"dedicated ")+ip.Text;p.RedirectStandardInput=p.RedirectStandardOutput=true;
 independent=!(test&&gameTest);if(independent)p.Environment["NR_ROOM_DETACH"]="1";
 server=Process.Start(p);role.Enabled=coop.Enabled=title.Enabled=false;
 var line=server.StandardOutput.ReadLineAsync();
 if(!line.Wait(5000)||line.Result?.StartsWith(ip.Text+":"+port.Value+" code ")!=true){
  if(server.WaitForExit(600))Stop();
  else try{Stop();}catch(TimeoutException){Say("Сервер не подтвердил запуск. Проверьте его состояние.");}
  throw new Exception("Сервер не запущен. Проверьте занятость UDP-порта и адрес.");
 }
 sky.Enabled=raceRule.Enabled=false;host.Enabled=false;host.Text=ip.Text;code.Text=line.Result.Split(' ').Last();Say(title.Text+"  "+host.Text+"  UDP "+port.Value);ip.Enabled=port.Enabled=cap.Enabled=code.Enabled=false;
 if(independent)PushProfile();
 if(independent)Say("Сервер продолжит работу после закрытия окна. Для завершения нажмите Остановить.");else if(!test)Watch(server);
 }
 async void Watch(Process proc){
 try{while(await proc.StandardOutput.ReadLineAsync() is string line && proc==server&&!IsDisposed)Say(line);}
 catch(Exception e)when(e is IOException or InvalidOperationException){}
 }
 void Stop(){if(server==null)return;if(!server.HasExited){if(independent){Contact(server,"stop");}else server.StandardInput.Close();if(!server.WaitForExit(2500)){Say("Сервер завершает работу");return;}}server.Dispose();server=null;sky.Enabled=raceRule.Enabled=true;host.Enabled=true;role.Enabled=coop.Enabled=title.Enabled=true;ip.Enabled=port.Enabled=cap.Enabled=code.Enabled=true;cap.Enabled=coop.SelectedIndex==0;code.Clear();Say("Сервер остановлен");}
 internal Action<ProcessStartInfo> StartGame=p=>{using var launched=Process.Start(p)??throw new IOException("Не удалось запустить игру");};
 void Launch(bool offline){
 if(!test)SaveAudio();
 if(!offline){
 if(role.SelectedIndex==2&&(server==null||server.HasExited))throw new Exception("Сначала поднимите выделенный сервер");
 if(!RoomLogin.Detect().Contains(ip.Text))throw new Exception("Адрес изменился. Проверьте Radmin VPN");
 if(!RoomLogin.Address(ip.Text)||!Member.Valid(nick.Text))throw new Exception("Для игры выберите Radmin и корректный ник.");
 if(role.SelectedIndex!=0){var err=RoomLogin.Error(nick.Text,host.Text,code.Text,ip.Text);if(err!="")throw new Exception(err);}
 }

 if(!offline&&coop.SelectedIndex==1&&role.SelectedIndex!=1&&string.IsNullOrWhiteSpace(title.Text))throw new Exception("Задайте имя кампании");
 if(Process.GetProcessesByName("NIGHT-RUNNERS PRIVATE ALPHA").Length!=0)throw new Exception("Игра уже работает");
 var path=Path.Combine(root,"BepInEx","plugins","PrivateRoom");
 if(!File.Exists(Path.Combine(path,"NR.PrivateRoom.dll")))path=Path.Combine(root,"Profiles","Room","PrivateRoom");
 var scanned=new Mods(root);
 foreach(var m in scanned.Rows.Where(x=>x.On)){var issue=scanned.Issue(m,tape.Checked,spec.Checked,music.Checked);if(issue!="")throw new Exception("Mods: "+m.Name+" "+issue);}
 inventory=string.Join(",",scanned.Rows.Where(x=>x.On).Select(x=>x.Stamp).OrderBy(x=>x).Take(128));
 if(Directory.Exists(path)){
  var plugins=Directory.GetParent(path)!.FullName;
  foreach(var file in Directory.EnumerateFiles(plugins,"*.dll",SearchOption.AllDirectories)){
   string name=Path.GetFileName(file);
   if(music.Checked&&name.Equals("NR.CustomMusic.dll",StringComparison.OrdinalIgnoreCase)||(name.Equals("NR.RoomMusic.dll",StringComparison.OrdinalIgnoreCase)&&!string.Equals(Path.GetDirectoryName(file),path,StringComparison.OrdinalIgnoreCase)))
    throw new Exception("Два музыкальных плагина. Перенесите лишнюю копию из активного профиля в резерв: "+file);
  }
 }
 foreach(var item in new[]{("NR.PrivateRoom",true),("RoomWire",true),("NR.RoomTape",tape.Checked),("NR.RoomMusic",music.Checked),("NR.RoomSpec",spec.Checked)}){
 if(!item.Item2)continue;string dll=Path.Combine(path,item.Item1+".dll");
 if(!File.Exists(dll)&&item.Item1.StartsWith("NR.Room")){
  (item.Item1=="NR.RoomTape"?tape:item.Item1=="NR.RoomMusic"?music:spec).Checked=false;
  Say(item.Item1+" отсутствует, вход без этого модуля");continue;
 }
 var ver=System.Reflection.AssemblyName.GetAssemblyName(dll).Version;
 Say(item.Item1+" "+ver+" "+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dll))).Substring(0,12));}
 string executable=Path.Combine(root,"NIGHT-RUNNERS PRIVATE ALPHA.exe");
 string loader=Path.Combine(root,"BepInEx","core","BepInEx.Unity.IL2CPP.dll");
 foreach(var f in new[]{executable,loader,Path.Combine(root,"BepInEx","interop","Assembly-CSharp.dll")})if(!File.Exists(f))throw new FileNotFoundException("Не найден "+f);
 var direct=Info(executable);direct.Environment["NR_ROOM_SOLO"]=offline?"1":"0";
 direct.ArgumentList.Add("--doorstop-target-assembly");direct.ArgumentList.Add(loader);direct.ArgumentList.Add("-force-d3d11");
 Mods.WithRoom(root,()=>StartGame(direct));Say(offline?"Запуск одиночной игры":"Запуск профиля Room");
 }
 [STAThread]static void Main(string[] args){
 Application.EnableVisualStyles();bool test=args.Contains("--test");using var f=new PanelRoom(test);
 if(!test){Application.Run(f);return;}
 string sandbox=Path.Combine(Path.GetTempPath(),"RoomAudio-"+Guid.NewGuid().ToString("N"));
 foreach(int v in new[]{1,0})foreach(bool c in new[]{true,false}){
  using(var ui=new PanelRoom(true,sandbox)){ui.stock.Checked=v==0;ui.music.Checked=c;ui.SaveAudio();}
  using var restored=new PanelRoom(true,sandbox);
  foreach(int role in new[]{0,1,2})foreach(int mode in new[]{0,1}){
   restored.role.SelectedIndex=role;restored.coop.SelectedIndex=mode;
   var env=restored.Info("check").Environment;
   if(env["NR_ROOM_VANILLA"]!=(v==1?"0":"1")||env["NR_ROOM_MUSIC"]!=(c?"1":"0"))throw new Exception("Audio persistence");
  }
 }
 f.role.SelectedIndex=1;
 f.code.Text=RoomInvite.Link("26.1.2.3","012345ABCDEF",40123,true);
 if(f.port.Value!=40123||f.host.Text!="26.1.2.3"||f.coop.SelectedIndex!=1||f.code.Text!="012345ABCDEF")throw new Exception("invite");
 f.coop.SelectedIndex=0;f.code.Clear();f.role.SelectedIndex=2; f.port.Value=39747;
 if(args.Contains("--detached-probe")){f.port.Value=39751;f.StartServer();return;}
 using(var busy=new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback,39747))){
  bool refused=false;try{f.StartServer();}catch(Exception e)when(e.Message.StartsWith("Сервер не запущен")){refused=true;}
  if(!refused||f.server!=null||!f.role.Enabled||!f.port.Enabled)throw new Exception("occupied port recovery");
 }
 if(RoomInvite.Read("26.1.2.3/012345ABCDEF/65536/M",out _,out _,out _,out _)||RoomLogin.Error("","26.1.2.3","BAD","26.1.2.4")=="")throw new Exception("validation");
 string key=Guid.NewGuid().ToString("N");f.title.Text="Lab"+key.Substring(0,6);
 var probe=new ProcessStartInfo(Environment.ProcessPath){UseShellExecute=false,CreateNoWindow=true};
 if(string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath),"dotnet",StringComparison.OrdinalIgnoreCase))probe.ArgumentList.Add(typeof(PanelRoom).Assembly.Location);
 probe.ArgumentList.Add("--test");probe.ArgumentList.Add("--detached-probe");
 using(var child=Process.Start(probe)){
  if(!child.WaitForExit(9000)||child.ExitCode!=0)throw new Exception("child launcher");
  f.Attach();if(f.server==null||f.port.Value!=39751)throw new Exception("independent process");
  try{
   using var host=new Client(39751,f.code.Text,"127.0.0.1","127.0.0.1","Host");
   using var other=new Client(39751,f.code.Text,"127.0.0.2","127.0.0.1","Other"){Apply=true};
   for(int i=0;i<140;i++){if(i<80)host.Tick(new Pose(0,0,0,0));if(i==80)host.Dispose();
    other.Tick(new Pose(5,0,0,0));if(i<80&&host.Access?.Pending.Length>0){host.Ctl=new LocalRoom.Control(Target:host.Access.Pending[0].Token);host.Command(16);}System.Threading.Thread.Sleep(10);}
   if(other.World?.Leader!=other.Id||other.Players.Length!=1||other.Silence>150||f.server.HasExited)throw new Exception("first left");
  }finally{f.Stop();}
 }
 f.port.Value=39747;
 for(int k=0;k<4;k++){
 f.gameTest=k>=2; f.coop.SelectedIndex=k==1||k==2?1:0;
 try{
 f.StartServer();
 if(k==1){var original=f.server;f.server=null;f.code.Clear();f.Attach();if(f.server?.Id!=original.Id||f.code.Text.Length!=12)throw new Exception("reattach");original.Dispose();}
 using var c=new Client(39747,f.code.Text,"127.0.0.1","127.0.0.1","Owner");
 using var guest=new Client(39747,f.code.Text,"127.0.0.2","127.0.0.1","Guest"){Apply=true};
 string module=new string('B',64);
 c.Options=guest.Options=new Features(module,"","",true,false,false,1,null,true);
 if(k==0){f.mode.SelectedIndex=1;f.climate.SelectedIndex=2;f.preset.SelectedIndex=4;f.PushProfile();}
 bool accepted=false;
 void Run(int n){for(int i=0;i<n;i++){c.Tick(new Pose(1,2,3,4));if(i>=10||accepted)guest.Tick(new Pose(4,5,6,7));if(!accepted&&c.Access?.Pending.Length>0){c.Ctl=new LocalRoom.Control(Target:c.Access.Pending[0].Token);c.Command(16);accepted=true;}System.Threading.Thread.Sleep(10);}}
 Run(85);
 if(k==0){
  if(guest.World?.Compatible is not {Directed:true,Preset:4,Climate:2})throw new Exception("live preset");
  guest.Options=guest.Options with{Visual=false,Climate=false};Run(28);
  if(guest.World?.Compatible is not {Visual:false,Climate:-1})throw new Exception("opt out");
  guest.Options=guest.Options with{Visual=true,Climate=true,Tape=""};Run(40);
  if(guest.World?.Compatible is not {Visual:false,Preset:-1,Climate:-1}||guest.Players.Length!=2)throw new Exception("missing module");
  c.Options=guest.Options;Run(40);
  if(guest.World?.Compatible is not {Visual:false,Preset:-1,Climate:-1})throw new Exception("no modules");
  c.Options=c.Options with{Tape=module};guest.Options=guest.Options with{Tape=new string('D',64)};Run(40);
  if(guest.World?.Compatible is not {Visual:false,Preset:-1,Climate:-1})throw new Exception("different modules");
  guest.Options=c.Options;Run(40);
  if(guest.World?.Compatible is not {Visual:true,Preset:4,Climate:2})throw new Exception("re-enable");
  f.mode.SelectedIndex=0;f.PushProfile();Run(20);
  if(c.World?.Compatible?.Directed!=false)throw new Exception("release preset");
 }
 if(!accepted||guest.Players.Length!=2)throw new Exception("approval "+k);
 if(c.World?.Limit!=f.cap.Value||f.cap.Value!=(f.coop.SelectedIndex==1?2:8)||(guest.World.Mission!=null)!=(f.coop.SelectedIndex==1))throw new Exception("mode "+k+" "+guest.World.Mission);
 void Act(Client a,int action){a.Ctl=new LocalRoom.Control(Target:a==c?guest.Id:c.Id,Ticket:key,Yen:100);a.Command(action);Run(22);}
 if(k==0||k==3){
 c.Story=new Chapter(1,2,3,4,5,6,7,8,9,10,11);Act(c,23);Act(guest,24);Act(c,25);Act(c,28);
 if(c.World.Book!=null||guest.World.Payment!=null||c.World.PayError!=null||c.World.Workshop!=null||c.World.Mission!=null||guest.Players.Length!=2)throw new Exception("MP isolation");
 }
 if(k==1){Act(c,23);Act(guest,24);Act(c,25);if(guest.World.Payment?.Stage!=3)throw new Exception("debit");}
 if(k==2){if(guest.World.Payment?.Token!=key)throw new Exception("restore");Act(guest,26);Act(c,23);if(guest.World.Payment!=null)throw new Exception("replay");}
 }finally{f.Stop();}
 }
 }
}
