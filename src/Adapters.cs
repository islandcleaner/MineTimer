using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;

namespace MineTimer {
    internal partial class Sensors {
        // IDXGIFactory1::EnumAdapters1 and IDXGIAdapter1::GetDesc1.
        [DllImport("dxgi.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int Enumerate(IntPtr factory,uint index,out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int Describe(IntPtr adapter,out Description desc);
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Description {
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
            public uint Vendor,Device,Subsystem,Revision;
            public UIntPtr Dedicated,SystemMemory,Shared;
            public long Luid;
            public uint Flags;
        }
        static Delegate Method(IntPtr obj,int slot,Type type){
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),type);
        }
        internal static string Capacity(string name,ulong bytes){
            if(bytes==0||bytes==ulong.MaxValue)return "VRAM unavailable";
            double gb=bytes/1073741824.0;
            string type=MemoryType(name);
            if(String.IsNullOrEmpty(type))type="VRAM";
            if(gb<0.01)return "<0.01 GB "+type;
            if(gb>=0.95&&Math.Abs(gb-Math.Round(gb))<(gb>=4?0.15:0.05))gb=Math.Round(gb);
            return gb.ToString("0.##",CultureInfo.InvariantCulture)+" GB "+type;
        }
        internal static CardInfo WindowsCard(string name,ulong bytes,uint vendor,int index){
            string key=name.ToLowerInvariant();
            bool vm=vendor==0x15ad||key.Contains("vmware")||key.Contains("virtual")||key.Contains("remote display")||key.Contains("basic display");
            return new CardInfo{Index=-1-index,Name=name,Vram=Capacity(name,bytes),Virtual=vm,Windows=true};
        }
        static List<CardInfo> ReadAdapters(){
            var list=new List<CardInfo>();
            IntPtr factory=IntPtr.Zero;
            try{
                Guid iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
                if(CreateDXGIFactory1(ref iid,out factory)==0){
                    var enumerate=(Enumerate)Method(factory,12,typeof(Enumerate));
                    for(uint i=0;i<64;i++){
                        IntPtr adapter;
                        if(enumerate(factory,i,out adapter)!=0)break;
                        try{
                            Description d;
                            var describe=(Describe)Method(adapter,10,typeof(Describe));
                            if(describe(adapter,out d)!=0||(d.Flags&2)!=0||String.IsNullOrWhiteSpace(d.Name)||d.Name=="Software Adapter")continue;
                            var card=WindowsCard(d.Name.Trim(),d.Dedicated.ToUInt64(),d.Vendor,(int)i);
                            card.Luid=d.Luid;
                            if(d.Luid==0||!list.Exists(c=>c.Luid==d.Luid))list.Add(card);
                        }finally{Marshal.Release(adapter);}
                    }
                }
            }catch(ExternalException){}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
            finally{if(factory!=IntPtr.Zero)Marshal.Release(factory);}
            if(list.Count==0){
                try{
                    using(var query=new ManagementObjectSearcher("SELECT Name,AdapterRAM FROM Win32_VideoController"))
                    using(var rows=query.Get()){
                        foreach(ManagementObject row in rows)using(row){
                            string name=row["Name"] as string;
                            if(String.IsNullOrWhiteSpace(name))continue;
                            ulong size=Convert.ToUInt64(row["AdapterRAM"]);
                            // AdapterRAM is 32-bit and often saturates just below 4 GiB.
                            list.Add(WindowsCard(name,size>=0xfff00000UL?0:size,0,list.Count));
                        }
                    }
                }catch(ManagementException){}catch(UnauthorizedAccessException){}catch(COMException){}
            }
            list.Sort((a,b)=>a.Virtual!=b.Virtual?a.Virtual.CompareTo(b.Virtual):b.Index.CompareTo(a.Index));
            return list;
        }
        static readonly object adapterLock=new object();
        static List<CardInfo> cache;
        static DateTime refreshAt;
        void AddWindowsCards(){
            lock(adapterLock){
                if(cache==null||DateTime.UtcNow>=refreshAt){
                    cache=ReadAdapters();refreshAt=DateTime.UtcNow.AddMinutes(2);
                }
                var native=new List<CardInfo>(Cards);
                foreach(var device in cache){
                    var match=native.Find(c=>String.Equals(c.Name,device.Name,StringComparison.OrdinalIgnoreCase));
                    if(match!=null){
                        // NVML already includes every physical NVIDIA device of this model.
                        // Virtual display drivers can repeat the same adapter description.
                        if(match.Vram=="VRAM unavailable")match.Vram=device.Vram;
                    }else Cards.Add(device);
                }
            }
        }
    }
}

