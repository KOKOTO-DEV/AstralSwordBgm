using System.Reflection;
using HarmonyLib;
using UnityEngine.EventSystems;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Networking;
using AstralPartySimpleStats;
namespace AstralSwordBgm;
[BepInPlugin("local.astral.sword-bgm", "Astral Sword BGM", "1.0.0")]
public class Plugin : BasePlugin
{
 internal static Plugin Instance;
 internal static void Info(string message) { Instance.Log.LogInfo(message); try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "sword-bgm.log"), DateTime.Now.ToString("s")+" "+message+Environment.NewLine); } catch {} }
  Harmony harmony; Driver driver; int frame=-1;
 public override void Load() {
  Instance=this; driver=new Driver(); harmony=new Harmony("local.astral.sword-bgm");
  harmony.Patch(typeof(EventSystem).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public),postfix:new HarmonyMethod(typeof(Plugin).GetMethod(nameof(Tick),BindingFlags.Static|BindingFlags.NonPublic)));
  Info("Sword BGM 1.0.0 ready without class injection; watching sword mission and hero buff.");
 }
 static void Tick(){var p=Instance;if(p==null||p.frame==Time.frameCount)return;p.frame=Time.frameCount;p.driver.Update();}
 public override bool Unload(){harmony?.UnpatchSelf();driver?.Shutdown();Instance=null;return true;}
}
internal class Driver
{
 bool started; float initializeAfter=-1; 
 readonly NativeGameData data=new();
 WaveLoop source;
 float nextTick; bool active, failed, suspended; float savedVolume=50; int lastId=-1;
 IntPtr settings;
 string lastSwordState=""; float lastGain=-1;
 unsafe IntPtr StaticCall(IntPtr klass,string method) {
  if(klass==IntPtr.Zero)return IntPtr.Zero;
  var m=IL2CPP.il2cpp_class_get_method_from_name(klass,method,0);
  if(m==IntPtr.Zero)throw new MissingMethodException(method);
  IntPtr ex=IntPtr.Zero;var r=IL2CPP.il2cpp_runtime_invoke(m,IntPtr.Zero,null,ref ex);
  if(ex!=IntPtr.Zero)throw new Exception("Static getter failed: "+method);return r;
 }
 float Volume(string method){var v=StaticCall(settings,method); if(v==IntPtr.Zero)throw new Exception("Volume unavailable");return System.Runtime.InteropServices.Marshal.PtrToStructure<float>(IL2CPP.il2cpp_object_unbox(v));}
 int FieldInt(IntPtr obj,string name)=>data.ReadInt32(obj,name);
 unsafe IntPtr IntArg(IntPtr instance,string name,int value){
  if(instance==IntPtr.Zero)return IntPtr.Zero;
  var klass=IL2CPP.il2cpp_object_get_class(instance);IntPtr method=IntPtr.Zero;
  for(var k=klass;k!=IntPtr.Zero && method==IntPtr.Zero;k=IL2CPP.il2cpp_class_get_parent(k)){
   IntPtr iter=IntPtr.Zero,m;
   while((m=IL2CPP.il2cpp_class_get_methods(k,ref iter))!=IntPtr.Zero){
    if(System.Runtime.InteropServices.Marshal.PtrToStringAnsi(IL2CPP.il2cpp_method_get_name(m))==name && IL2CPP.il2cpp_method_get_param_count(m)==1 && IL2CPP.il2cpp_type_get_type(IL2CPP.il2cpp_method_get_param(m,0))==8){method=m;break;}
   }
  }
  if(method==IntPtr.Zero)throw new MissingMethodException(name+"(Int32)");
  IntPtr ex=IntPtr.Zero;void* arg=&value;var result=IL2CPP.il2cpp_runtime_invoke(method,instance,&arg,ref ex);
  if(ex!=IntPtr.Zero)throw new Exception("Sword getter failed: "+name);return result;
 }
 bool SwordReady(IntPtr roomInfo){
  int stage=data.InvokeInt32(roomInfo,"GetLandBuildingMissionStage");bool hero=false;
  var players=data.ReadObject(roomInfo,"Players");int count=players==IntPtr.Zero?0:data.InvokeInt32(players,"get_Count");
  if(count<0||count>32)throw new Exception("Unexpected player count");
  for(int i=0;i<count;i++){
   var player=IntArg(players,"get_Item",i);var buffs=data.ReadObject(player,"buffContainer");
   if(buffs!=IntPtr.Zero && IntArg(buffs,"GetBuff",8000002)!=IntPtr.Zero){hero=true;break;}
  }
  string state="stage="+stage+", swordHero="+hero;
  if(state!=lastSwordState){Plugin.Info("Sword state: "+state);lastSwordState=state;}
  return stage>=2||hero;
 }
 void Start(){
  try{

   var path=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"hero.wav");
   using var reader=new BinaryReader(File.OpenRead(path));
   if(new string(reader.ReadChars(4))!="RIFF")throw new Exception("Not a WAV file");reader.ReadInt32();reader.ReadChars(4);
   int channels=0,rate=0,bits=0;byte[] pcm=null;
   while(reader.BaseStream.Position+8<=reader.BaseStream.Length){
    var tag=new string(reader.ReadChars(4));int size=reader.ReadInt32();long end=reader.BaseStream.Position+size;
    if(tag=="fmt "){int format=reader.ReadInt16();channels=reader.ReadInt16();rate=reader.ReadInt32();reader.ReadInt32();reader.ReadInt16();bits=reader.ReadInt16();if(format!=1)throw new Exception("WAV must be PCM");}
    else if(tag=="data")pcm=reader.ReadBytes(size);
    reader.BaseStream.Position=end+(size%2);
   }
   if(pcm==null||bits!=16||channels<1||rate<=0)throw new Exception("Invalid PCM WAV");
   source=new WaveLoop(pcm,rate,channels);Plugin.Info("PCM audio prepared via Windows audio: "+pcm.Length/(float)(rate*channels*2)+" seconds");
  }catch(Exception e){Fail(e);}
 }
 public void Update(){
  if(initializeAfter<0)initializeAfter=Time.unscaledTime+8f;
  if(Time.unscaledTime<initializeAfter)return;
  if(!started){started=true;Start();}
  if(failed || Time.unscaledTime<nextTick)return; nextTick=Time.unscaledTime+0.1f;
  try{
   var klass=data.FindClass("AstralParty.Runtime","GameLogic","GameLogicManager");
   if(klass==IntPtr.Zero)return;
   if(settings==IntPtr.Zero)settings=data.FindClass("AstralParty.Runtime","Core","GameSettings");
   var manager=data.ReadStaticObject(klass,"_inst");
   int id=0;bool sword=false,inFight=false;
   if(manager!=IntPtr.Zero){
    var fight=data.Invoke(manager,"get_fight");
    if(fight!=IntPtr.Zero){var flag=data.ReadObject(fight,"fightStatus");inFight=flag!=IntPtr.Zero && System.Runtime.InteropServices.Marshal.ReadByte(IL2CPP.il2cpp_object_unbox(flag))!=0;}
    var room=data.Invoke(manager,"get_room");
    var controller=data.ReadObject(room,"roomController");
    if(controller!=IntPtr.Zero && FieldInt(controller,"roomStateType")==4){
     var battle=data.Invoke(manager,"get_battle");var bgm=data.Invoke(battle,"get_BattleBGM");
     if(bgm!=IntPtr.Zero)id=FieldInt(bgm,"_BGMId");
     if(id==201601||id==201602){var info=data.Invoke(room,"get_curRoomInfo");if(info!=IntPtr.Zero)sword=SwordReady(info);}
    }
   }
   if(id!=lastId){Plugin.Info("Battle BGM: "+id);lastId=id;}
   var shouldPlay=id==201602||sword;
   if(shouldPlay){
    var bgmVolume=Math.Clamp(Volume("GetBGMVolume"),0,100);var master=Math.Clamp(Volume("GetMasterVolume"),0,100);
    float gain=bgmVolume*master/10000f;source.volume=gain;
    if(Math.Abs(gain-lastGain)>0.0001f){Plugin.Info("Software volume: BGM="+bgmVolume+", master="+master+", gain="+gain);lastGain=gain;}
    if(inFight){
     if(active&&!suspended){source.Pause();suspended=true;AkSoundEngine.SetRTPCValue("BGMVolume",bgmVolume);Plugin.Info("Fight started: sword music paused, game music restored");}
    }else{
     if(!active){savedVolume=bgmVolume;source.Play();active=true;suspended=false;Plugin.Info("Holy sword music started");}
     else if(suspended){source.Resume();suspended=false;Plugin.Info("Fight ended: sword music resumed");}
     AkSoundEngine.SetRTPCValue("BGMVolume",0f);
    }
   }else Restore();
   source?.Update();  }catch(Exception e){Fail(e);}
 }
 void Restore(){if(!active)return;source.Stop();active=false;suspended=false;var volume=savedVolume;try{volume=Volume("GetBGMVolume");}catch{} AkSoundEngine.SetRTPCValue("BGMVolume",volume);Plugin.Info("Original music restored");}
 void Fail(Exception e){Restore();failed=true;Plugin.Info("ERROR: "+e);}
 public void Shutdown(){Restore();source?.Dispose();}
}












