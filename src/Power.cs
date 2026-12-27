using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;
using System.Windows.Forms;
using System.ComponentModel;

namespace MineTimer {
    // Sample the OS package counter on the existing dashboard tick.
    // CPU core and graphics domains overlap PKG and must not be added separately.
    internal sealed class PackageMeter : IDisposable {
        [DllImport("pdh.dll",CharSet=CharSet.Unicode),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhOpenQuery(string source,IntPtr user,out IntPtr query);
        [DllImport("pdh.dll",CharSet=CharSet.Unicode),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhAddEnglishCounter(IntPtr query,string path,IntPtr user,out IntPtr counter);
        [DllImport("pdh.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll",CharSet=CharSet.Unicode),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhGetFormattedCounterArray(IntPtr counter,uint format,ref uint bytes,out uint count,IntPtr data);
        [DllImport("pdh.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhCloseQuery(IntPtr query);
        IntPtr query,counter;
        DateTime last;
        bool disposed;
        public string Read(){
            lock(this){
                if(disposed)return "—";
                try{
                    if(query==IntPtr.Zero){
                        if(PdhOpenQuery(null,IntPtr.Zero,out query)!=0)return "—";
                        if(PdhAddEnglishCounter(query,@"\Energy Meter(*)\Power",IntPtr.Zero,out counter)!=0){Close();return "—";}
                    }
                    // A delta-based counter needs two samples after a long gap.
                    if(DateTime.UtcNow-last>TimeSpan.FromSeconds(12)){
                        if(PdhCollectQueryData(query)!=0)return "—";
                        System.Threading.Thread.Sleep(250);
                    }
                    if(PdhCollectQueryData(query)!=0)return "—";
                    last=DateTime.UtcNow;
                    const uint format=0x200|0x1000; // double, unscaled
                    uint bytes=0,count;
                    if(PdhGetFormattedCounterArray(counter,format,ref bytes,out count,IntPtr.Zero)!=0x800007D2 || bytes==0 || bytes>1048576)return "—";
                    var buffer=Marshal.AllocHGlobal((int)bytes);
                    try{
                        if(PdhGetFormattedCounterArray(counter,format,ref bytes,out count,buffer)!=0||count>bytes/24)return "—";
                        double sum=0;
                        for(int i=0;i<count;i++){
                            // PDH_FMT_COUNTERVALUE_ITEM_W on x64
                            var row=IntPtr.Add(buffer,i*24);
                            string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(row));
                            if(name==null||!name.StartsWith("RAPL_Package",StringComparison.OrdinalIgnoreCase)||!name.EndsWith("_PKG",StringComparison.OrdinalIgnoreCase))continue;
                            if((uint)Marshal.ReadInt32(row,8)>1)return "—";
                            double mw=BitConverter.Int64BitsToDouble(Marshal.ReadInt64(row,16));
                            if(!(mw>=0 && mw<10000000))return "—";
                            sum+=mw;
                        }
                        return sum>0?(sum/1000).ToString("0.0",CultureInfo.InvariantCulture)+" W":"—";
                    }finally{Marshal.FreeHGlobal(buffer);}
                }catch(EntryPointNotFoundException){return "—";}catch(DllNotFoundException){return "—";}
            }
        }
        void Close(){
            if(query!=IntPtr.Zero)PdhCloseQuery(query);
            query=counter=IntPtr.Zero;
        }
        public void Dispose(){lock(this){disposed=true;Close();}}
    }

    internal sealed class Limit {
        public int Index;
        public string Id,Name;
        public uint Minimum,Maximum,Factory,Current,Enforced;
        // Enforced is the driver ceiling shown in the dialog. Maximum is
        // the independent hard constraint on writes reported by NVML.
        public uint Upper {get{return Math.Min(Maximum,Math.Max(Enforced,Factory));}}
        public bool Available {get{
            return !string.IsNullOrEmpty(Id)&&Minimum>0&&Factory>=Minimum&&Factory<=Maximum;
        }}
        public bool Allows(uint mw){return Available && mw>=Minimum && mw<=Upper;}
        public static string Watts(uint mw){return mw==0?"—":(mw/1000m).ToString("0.###",CultureInfo.InvariantCulture)+" W";}
        public override string ToString(){return Name;}
    }
    internal partial class Sensors {
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetUUID(IntPtr handle,StringBuilder id,uint size);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr handle,out uint min,out uint max);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr handle,out uint def);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetPowerManagementLimit(IntPtr handle,out uint current);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr handle,out uint enforced);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceSetPowerManagementLimit(IntPtr handle,uint mw);
        static Limit GetLimit(IntPtr handle,uint index) {
            var item=new Limit{Index=(int)index};
            var name=new StringBuilder(128);
            var id=new StringBuilder(128);
            item.Name="GPU "+index+"   ·   "+(nvmlDeviceGetName(handle,name,128)==0?name.ToString():"NVIDIA");
            if(nvmlDeviceGetUUID(handle,id,128)==0)item.Id=id.ToString();
            uint a,b;
            if(nvmlDeviceGetPowerManagementLimitConstraints(handle,out a,out b)==0){item.Minimum=a;item.Maximum=b;}
            if(nvmlDeviceGetPowerManagementDefaultLimit(handle,out a)==0)item.Factory=a;
            if(nvmlDeviceGetPowerManagementLimit(handle,out a)==0)item.Current=a;
            if(nvmlDeviceGetEnforcedPowerLimit(handle,out a)==0)item.Enforced=a;
            return item;
        }
        internal static List<Limit> Limits(){
            var results=new List<Limit>();
            VisitLimits(delegate(IntPtr handle,Limit l){results.Add(l);return false;});
            return results;
        }
        static void VisitLimits(Func<IntPtr,Limit,bool> visit) {
            bool open=false;
            try{
                if(nvmlInit_v2()!=0)return;
                open=true;
                uint n;
                if(nvmlDeviceGetCount_v2(out n)!=0)return;
                for(uint i=0;i<n;i++){
                    IntPtr handle;
                    if(nvmlDeviceGetHandleByIndex_v2(i,out handle)==0 && visit(handle,GetLimit(handle,i)))break;
                }
            }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}catch(BadImageFormatException){}
            finally{if(open)nvmlShutdown();}
        }
        // Re-read the physical card and its bounds for every write, including
        // after elevation. The launcher's settings and arguments are never loaded.
        internal static int WriteLimit(string id,uint mw){
            int result=100;
            VisitLimits(delegate(IntPtr handle,Limit l){
                if(!String.Equals(id,l.Id,StringComparison.OrdinalIgnoreCase))return false;
                if(!l.Allows(mw)){result=101;return true;}
                result=nvmlDeviceSetPowerManagementLimit(handle,mw);
                if(result==0){
                    uint read;
                    if(nvmlDeviceGetPowerManagementLimit(handle,out read)!=0||read!=mw){
                        if(nvmlDeviceGetEnforcedPowerLimit(handle,out read)!=0||read!=mw)result=102;
                    }
                }
                return true;
            });
            return result;
        }
        internal static int ApplyLimit(Limit card,uint mw){
            if(!card.Allows(mw))return 101;
            int result=WriteLimit(card.Id,mw);
            if(result!=4)return result;
            Guid id;
            if(!card.Id.StartsWith("GPU-")||!Guid.TryParseExact(card.Id.Substring(4),"D",out id))return 100;
            try{
                var si=new ProcessStartInfo(Application.ExecutablePath,"--gpu-limit "+id.ToString("D")+" "+mw.ToString(CultureInfo.InvariantCulture)){
                    UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory
                };
                using(var proc=Process.Start(si)){
                    if(proc==null||!proc.WaitForExit(15000))return 102;
                    return proc.ExitCode;
                }
            }catch(Win32Exception ex){return ex.NativeErrorCode==1223?103:4;}
        }
        internal static int Helper(string[] args) {
            Guid id;uint mw;
            if(args.Length!=3||args[0]!="--gpu-limit"||!Guid.TryParseExact(args[1],"D",out id)||
                !uint.TryParse(args[2],NumberStyles.None,CultureInfo.InvariantCulture,out mw))return 101;
            return WriteLimit("GPU-"+id.ToString("D"),mw);
        }
    }
}
