using System;
using System.IO;
using System.IO.Pipes;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;

namespace MineTimer {
    // Start suspended, assign to a private job, then resume. Even a batch file
    // which immediately starts another process cannot race past ownership.
    internal sealed class MiningJob : IDisposable {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Startup {
            public int size;
            public IntPtr reserved,desktop,title;
            public int x,y,w,h,cols,rows,fill,flags;
            public short show,bytes;
            public IntPtr extra,input,output,error;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Info { public IntPtr process,thread; public int pid,tid; }
        [StructLayout(LayoutKind.Sequential)]
        struct Accounting {
            public long user,kernel,periodUser,periodKernel;
            public uint faults,total,active,terminated;
        }
        [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr attr,string name);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetInformationJobObject(IntPtr job,int kind,byte[] data,int size);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool QueryInformationJobObject(IntPtr job,int kind,out Accounting data,int size,IntPtr len);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool QueryInformationJobObject(IntPtr job,int kind,[Out] long[] data,int size,IntPtr len);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool CreateProcess(string app,StringBuilder cmd,IntPtr p,IntPtr t,bool inherit,int flags,IntPtr env,string cwd,ref Startup startup,out Info info);
        [DllImport("kernel32.dll", SetLastError=true)] static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,int code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job,int code);
        IntPtr job;
        public readonly Meter Meter;
        public readonly DateTime Started = DateTime.UtcNow;
        // Snapshot the entire launcher's process tree, including batch children.
        public uint[] ProcessIds() {
            for(int capacity=16;capacity<=4096;capacity*=2) {
                long[] list=new long[capacity+1];
                if(QueryInformationJobObject(job,3,list,list.Length*8,IntPtr.Zero)) {
                    int count=(int)(list[0]>>32);
                    var ids=new uint[count];
                    for(int i=0;i<count;i++)ids[i]=(uint)list[i+1];
                    return ids;
                }
                if(Marshal.GetLastWin32Error()!=234)break;
            }
            return new uint[0];
        }
        public bool Alive {
            get {
                if (job==IntPtr.Zero) return false;
                Accounting a;
                if(!QueryInformationJobObject(job,1,out a,Marshal.SizeOf(typeof(Accounting)),IntPtr.Zero))
                    throw new Win32Exception();
                return a.active>0;
            }
        }
        public MiningJob(Settings settings) {
            settings.Check();
            Meter=new Meter(settings.Log);
            string path=settings.FileName;
            bool exe=Settings.Exe(path);
            string app=exe?path:Path.Combine(Environment.SystemDirectory,"cmd.exe");
            string command="\""+app+"\" "+(exe?settings.Arguments:"/d /q /v:off /s /c \"\""+path+"\"\"");
            job=CreateJobObject(IntPtr.Zero,null);
            if(job==IntPtr.Zero) throw new Win32Exception();
            var pi=new Info();
            AnonymousPipeServerStream pipe=null;
            try {
                // x64 JOBOBJECT_EXTENDED_LIMIT_INFORMATION, KILL_ON_JOB_CLOSE.
                byte[] limits=new byte[144];
                BitConverter.GetBytes(0x2000).CopyTo(limits,16);
                if(!SetInformationJobObject(job,9,limits,limits.Length)) throw new Win32Exception();
                pipe=new AnonymousPipeServerStream(PipeDirection.In,HandleInheritability.Inheritable);
                var si=new Startup();
                si.size=Marshal.SizeOf(typeof(Startup));
                si.flags=0x101; // STARTF_USESHOWWINDOW | STARTF_USESTDHANDLES
                si.output=si.error=pipe.ClientSafePipeHandle.DangerousGetHandle();
                using(var stdin=new AnonymousPipeServerStream(PipeDirection.Out,HandleInheritability.Inheritable)) {
                    si.input=stdin.ClientSafePipeHandle.DangerousGetHandle();
                    if(!CreateProcess(app,new StringBuilder(command),IntPtr.Zero,IntPtr.Zero,true,
                           0x08000004,IntPtr.Zero,Path.GetDirectoryName(path),ref si,out pi)) throw new Win32Exception();
                    stdin.DisposeLocalCopyOfClientHandle(); // EOF instead of waiting on "pause"
                }
                pipe.DisposeLocalCopyOfClientHandle();
                if(!AssignProcessToJobObject(job,pi.process) || ResumeThread(pi.thread)==uint.MaxValue) throw new Win32Exception();
                var source=pipe;
                new Thread(delegate(){Drain(source);}) {IsBackground=true,Name="Miner output"}.Start();
                pipe=null;
            } catch {
                if(pi.process!=IntPtr.Zero) TerminateProcess(pi.process,1);
                Dispose();
                throw;
            } finally {
                if(pi.thread!=IntPtr.Zero) CloseHandle(pi.thread);
                if(pi.process!=IntPtr.Zero) CloseHandle(pi.process);
                if(pipe!=null) pipe.Dispose();
            }
        }
        void Drain(AnonymousPipeServerStream source) {
            try {
                using(source) using(var reader=new StreamReader(source,Encoding.UTF8)) {
                    char[] buf=new char[2048];
                    var line=new StringBuilder();
                    int n;
                    while((n=reader.Read(buf,0,buf.Length))>0) {
                        for(int i=0;i<n;i++) {
                            if(buf[i]=='\r'||buf[i]=='\n') {
                                if(line.Length>0) Meter.Parse(line.ToString());
                                line.Clear();
                            } else if(line.Length<8192) line.Append(buf[i]);
                        }
                    }
                    if(line.Length>0) Meter.Parse(line.ToString());
                }
            } catch(IOException){} catch(ObjectDisposedException){}
        }
        public void Dispose() {
            if(job==IntPtr.Zero) return;
            TerminateJobObject(job,0);
            CloseHandle(job);
            job=IntPtr.Zero;
        }
    }
}
