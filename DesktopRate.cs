using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
partial class Probe {
    // Only consume DXGI frame metadata. Never map, read, copy or persist a surface.
    sealed class DesktopRate:IDisposable {
        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr software,uint flags,IntPtr levels,
            uint count,uint sdk,out IntPtr dev,out int level,out IntPtr ctx);
        delegate int GetAdapter(IntPtr self,out IntPtr adapter);
        delegate int EnumOutput(IntPtr self,uint index,out IntPtr output);
        delegate int Duplicate(IntPtr self,IntPtr device,out IntPtr stream);
        delegate int Acquire(IntPtr self,uint timeout,out Info info,out IntPtr surface);
        delegate int ReleaseFrame(IntPtr self);
        [StructLayout(LayoutKind.Explicit,Size=48)]
        struct Info {
            [FieldOffset(0)] public long LastPresent;
            [FieldOffset(16)] public uint Frames;
        }
        static T Method<T>(IntPtr self,int index) where T:class {
            IntPtr address=Marshal.ReadIntPtr(Marshal.ReadIntPtr(self),index*IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer(address,typeof(T)) as T;
        }
        static void Drop(ref IntPtr value){if(value!=IntPtr.Zero){Marshal.Release(value);value=IntPtr.Zero;}}
        IntPtr device,stream;
        long last;
        long count;
        long consecutive;
        Thread worker;
        volatile bool stopping,available;
        DateTime retry;
        Acquire next;
        ReleaseFrame release;
        void Open(){
            IntPtr dx=IntPtr.Zero,adapter=IntPtr.Zero,output=IntPtr.Zero,out1=IntPtr.Zero,ctx=IntPtr.Zero;
            try {
                int level;
                Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,0,IntPtr.Zero,0,7,out device,out level,out ctx));
                var di=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
                var oi=new Guid("00cddea8-939b-4b83-a340-a685226666cc");
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device,ref di,out dx));
                Marshal.ThrowExceptionForHR(Method<GetAdapter>(dx,7)(dx,out adapter));
                Marshal.ThrowExceptionForHR(Method<EnumOutput>(adapter,7)(adapter,0,out output));
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(output,ref oi,out out1));
                Marshal.ThrowExceptionForHR(Method<Duplicate>(out1,22)(out1,device,out stream));
                next=Method<Acquire>(stream,8);release=Method<ReleaseFrame>(stream,14);
            }finally{Drop(ref out1);Drop(ref output);Drop(ref adapter);Drop(ref dx);Drop(ref ctx);}
        }
        void Run(){
            try{
                Open();
                while(!stopping){
                    Info info;IntPtr surface;
                    int hr=next(stream,100,out info,out surface);
                    if(hr==unchecked((int)0x887A0027)){available=true;continue;}
                    Marshal.ThrowExceptionForHR(hr);
                    try{
                        if(info.LastPresent!=0){
                            Interlocked.Add(ref count,Math.Max(1,info.Frames));
                            Interlocked.Increment(ref consecutive);
                        }
                    }finally{Drop(ref surface);Marshal.ThrowExceptionForHR(release(stream));}
                    available=true;
                }
            }catch(Exception e){
                retry=DateTime.UtcNow.AddSeconds(12);
                available=false;
                Frames.Message="桌面统计不可用 "+e.HResult.ToString("X8");
            }finally{Drop(ref stream);Drop(ref device);}
        }
        public void Read(Sample s){
            long now=Stopwatch.GetTimestamp();
            if(worker==null||!worker.IsAlive){
                if(DateTime.UtcNow<retry)return;
                stopping=available=false;last=now;
                Interlocked.Exchange(ref count,0);Interlocked.Exchange(ref consecutive,0);
                worker=new Thread(Run){IsBackground=true,Name="Desktop timing"};
                worker.Start();return;
            }
            if(!available)return;
            long n=Interlocked.Exchange(ref count,0);
            long updates=Interlocked.Exchange(ref consecutive,0);
            double elapsed=(now-last)/(double)Stopwatch.Frequency;
            last=now;
            if(elapsed>.1&&elapsed<5)s.Fps=n/elapsed;
            Frames.Message=n>0?"桌面更新 · DXGI  "+updates:"未检测到桌面更新";
        }
        public void Dispose(){
            stopping=true;
            if(worker!=null&&worker.Join(350))worker=null;
        }
    }
}