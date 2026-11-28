using System.Runtime.InteropServices;
namespace AstralSwordBgm;
internal sealed class WaveLoop : IDisposable {
 [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format {public ushort tag,channels;public uint rate,bytesPerSecond;public ushort align,bits,extra;}
 [StructLayout(LayoutKind.Sequential)] struct Header {public IntPtr data;public uint length,recorded;public UIntPtr user;public uint flags,loops;public IntPtr next;public UIntPtr reserved;}
 [DllImport("winmm.dll")]static extern uint waveOutOpen(out IntPtr h,uint device,ref Format f,IntPtr callback,IntPtr instance,uint flags);
 [DllImport("winmm.dll")]static extern uint waveOutPrepareHeader(IntPtr h,IntPtr header,uint size);
 [DllImport("winmm.dll")]static extern uint waveOutWrite(IntPtr h,IntPtr header,uint size);
 [DllImport("winmm.dll")]static extern uint waveOutReset(IntPtr h);
 [DllImport("winmm.dll")]static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr header,uint size);
 [DllImport("winmm.dll")]static extern uint waveOutClose(IntPtr h);
 [DllImport("winmm.dll")]static extern uint waveOutPause(IntPtr h);
 [DllImport("winmm.dll")]static extern uint waveOutRestart(IntPtr h);
 readonly byte[] pcm;readonly int rate,channels;IntPtr handle;float gain;int cursor;bool paused;
 readonly List<(IntPtr header,IntPtr samples)> buffers=new();
 public WaveLoop(byte[] pcm,int rate,int channels){this.pcm=pcm;this.rate=rate;this.channels=channels;}
 public float volume {set{gain=Math.Clamp(value,0,1);}}
 static void Check(uint result){if(result!=0)throw new Exception("waveOut error "+result);}
 internal static void Scale(byte[] input,int offset,byte[] output,float gain){
  for(int i=0;i<output.Length;i+=2){int at=(offset+i)%input.Length;short sample=(short)(input[at]|input[(at+1)%input.Length]<<8);short scaled=(short)Math.Clamp((int)Math.Round(sample*gain),short.MinValue,short.MaxValue);output[i]=(byte)scaled;output[i+1]=(byte)(scaled>>8);}
 }
 void Submit(IntPtr header,IntPtr target){var block=new byte[2048*channels*2];Scale(pcm,cursor,block,gain);cursor=(cursor+block.Length)%pcm.Length;Marshal.Copy(block,0,target,block.Length);Check(waveOutWrite(handle,header,(uint)Marshal.SizeOf<Header>()));}
 public void Play(){Stop();try{
  var f=new Format{tag=1,channels=(ushort)channels,rate=(uint)rate,bytesPerSecond=(uint)(rate*channels*2),align=(ushort)(channels*2),bits=16};Check(waveOutOpen(out handle,uint.MaxValue,ref f,IntPtr.Zero,IntPtr.Zero,0));cursor=0;
  for(int i=0;i<6;i++){var target=Marshal.AllocHGlobal(2048*channels*2);var header=Marshal.AllocHGlobal(Marshal.SizeOf<Header>());buffers.Add((header,target));Marshal.StructureToPtr(new Header{data=target,length=(uint)(2048*channels*2)},header,false);Check(waveOutPrepareHeader(handle,header,(uint)Marshal.SizeOf<Header>()));Submit(header,target);}
 }catch{Stop();throw;}}
 public void Update(){if(handle==IntPtr.Zero||paused)return;foreach(var b in buffers)if((Marshal.PtrToStructure<Header>(b.header).flags&1)!=0)Submit(b.header,b.samples);}
 public void Pause(){if(handle==IntPtr.Zero||paused)return;Check(waveOutPause(handle));paused=true;}
 public void Resume(){if(handle==IntPtr.Zero||!paused)return;Check(waveOutRestart(handle));paused=false;}
 public void Stop(){if(handle!=IntPtr.Zero)waveOutReset(handle);foreach(var b in buffers){if(handle!=IntPtr.Zero)waveOutUnprepareHeader(handle,b.header,(uint)Marshal.SizeOf<Header>());Marshal.FreeHGlobal(b.header);Marshal.FreeHGlobal(b.samples);}buffers.Clear();if(handle!=IntPtr.Zero){waveOutClose(handle);handle=IntPtr.Zero;}paused=false;cursor=0;}
 public void Dispose()=>Stop();
}
