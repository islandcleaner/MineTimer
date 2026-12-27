using System;
using System.IO;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace MineTimer {
    internal sealed class Plan {
        public readonly TimeSpan Start, End;
        public DateTime? Until {get; private set;}
        public readonly bool WholeDay;
        public Plan(TimeSpan start, TimeSpan end, DateTime now, bool manual, bool wholeDay=false) {
            WholeDay=wholeDay;
            if (!wholeDay && start == end) throw new ArgumentException("Choose different start and end times.");
            Start = start;
            End = end;
            if (manual&&!wholeDay) Until = Next(now, End);
        }
        public static DateTime Next(DateTime now, TimeSpan time) {
            var next = now.Date + time;
            return next > now ? next : next.AddDays(1);
        }
        public bool Active(DateTime now) {
            if(WholeDay)return true;
            if (Until.HasValue && now >= Until.Value) Until = null;
            var t = now.TimeOfDay;
            return Until.HasValue || (Start < End ? t >= Start && t < End : t >= Start || t < End);
        }
    }

    internal enum Opening { Off, Scheduled, WholeDay }
    internal class Settings {
        public string FileName = "";
        public string Arguments = "", Log = "";
        public int From = 1380, To = 420;
        public bool WholeDay;
        public Opening OnOpen;
        static string Protect(string value){
            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));
        }
        static string Unprotect(string value){
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value),null,DataProtectionScope.CurrentUser));
        }
        public bool ShowPower=true,ShowTemp,Christmas;
        static string PathName {
            get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MineTimer", "schedule.dat");}
        }
        public static Settings Load(string location=null) {
            if (!File.Exists(location??PathName)) return new Settings();
            var lines = File.ReadAllLines(location??PathName);
            var s = new Settings {FileName=lines[0], From=int.Parse(lines[1]), To=int.Parse(lines[2]), Log=lines[3]};
            s.ShowPower=lines.Length<8||lines[7]!="hide";
            s.ShowTemp=lines.Length>8&&lines[8]=="show";
            s.WholeDay=lines.Length>5 && lines[5]=="whole-day";
            if(lines.Length>6) s.OnOpen=lines[6]=="auto-scheduled"?Opening.Scheduled:
                lines[6]=="auto-whole-day"?Opening.WholeDay:Opening.Off;
            if (s.From<0 || s.From>=1440 || s.To<0 || s.To>=1440) throw new FormatException();
            // v2 stored coins and v3.0 stored miners. Only recover the SRBMiner profile.
            if(lines.Length==10 && lines[9]=="christmas")s.Christmas=true;
            else if(lines.Length>9){
                bool v2=lines.Length==13, v3=lines.Length==12;
                string mode=lines[9];
                if((v2&&(mode=="ERG"||mode=="ZANO"))||(v3&&mode=="WildRig")){
                    s.OnOpen=Opening.Off;
                    s.FileName=s.Arguments=s.Log="";
                    if(lines[10].Length!=0){
                        var fields=Unprotect(lines[10]).Split('\0');
                        if(fields.Length!=3)throw new FormatException();
                        s.FileName=fields[0];s.Arguments=fields[1];s.Log=fields[2];
                    }
                    return s;
                }
                if(!(v2&&mode=="PRL"||v3&&mode=="SRB"))throw new FormatException();
            }
            if (lines.Length>4 && lines[4].Length>0)s.Arguments=Unprotect(lines[4]);
            return s;
        }
        public void Save(string location=null) {
            string path=location??PathName;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string secret=Arguments.Length==0?"":Protect(Arguments);
            string tmp = path+".tmp";
            string action=OnOpen==Opening.Scheduled?"auto-scheduled":OnOpen==Opening.WholeDay?"auto-whole-day":"off";
            var lines=new List<string>{FileName, From.ToString(), To.ToString(), Log, secret, WholeDay?"whole-day":"scheduled",action,ShowPower?"show":"hide",ShowTemp?"show":"hide"};
            if(Christmas)lines.Add("christmas");
            File.WriteAllLines(tmp,lines);
            if (File.Exists(path)) File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        }
        public static bool Exe(string file) { return file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase); }
        public void Check() {
            if (!Path.IsPathRooted(FileName) || !File.Exists(FileName)) throw new ArgumentException("Browse to your mining launcher first.");
            if(Exe(FileName)?!PearlMiner.IsSrb(FileName):
                !Regex.IsMatch(FileName,@"(?i)\.(bat|cmd)$")||!Window.IsSrbScript(FileName))
                throw new ArgumentException("Choose SRBMiner-MULTI.exe or a script that starts SRBMiner-MULTI.exe.");
            if (!Exe(FileName) && FileName.Contains("%")) throw new ArgumentException("Choose a batch path without % characters.");
            if (Log.Length!=0 && !Path.IsPathRooted(Log)) throw new ArgumentException("Use a full path for the optional log.");
        }
    }

    internal class Meter {
        static readonly Regex Ansi = new Regex(@"\x1b\[[0-9;?]*[a-zA-Z]");
        static readonly Regex Speed = new Regex(@"(?i)\b(?:hash\s*rate|total(?:\s+speed)?|speed)\b[^\r\n]{0,64}?(?<![\d.,])(\d+(?:[.,]\d+)?)\s*([kmgtpe]?)h/s\b");
        string rate;
        DateTime stamp;
        readonly string log;
        long offset;
        string partialLine="";
        public Meter(string logFile) {
            log = logFile;
            try { if(File.Exists(log)) offset=new FileInfo(log).Length; } catch(IOException){}
        }
        public void Parse(string s) {
            if (s==null) return;
            string clean=Ansi.Replace(s,"");
            var m=Speed.Match(clean);
            if(!m.Success) return;
            lock(this) {
                rate=m.Groups[1].Value.Replace(',','.')+" "+m.Groups[2].Value.ToUpperInvariant()+"H/s";
                stamp=DateTime.UtcNow;
            }
        }
        public string Read(out DateTime time){lock(this){time=stamp;return Read();}}
        public string Read() {
            lock(this) { return DateTime.UtcNow-stamp < TimeSpan.FromSeconds(150) ? rate : null; }
        }
        // Scan only newly appended bytes. No old rates from previous sessions.
        public void PollLog() {
            if (String.IsNullOrEmpty(log)) return;
            try {
                using(var f=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                    if(f.Length<offset) {offset=0;partialLine="";}
                    if(f.Length==offset) return;
                    if(f.Length-offset>65536) {offset=f.Length-65536;partialLine="";}
                    f.Position=offset;
                    var b=new byte[(int)Math.Min(65536,f.Length-offset)];
                    int count=f.Read(b,0,b.Length);
                    offset+=count;
                    var lines=(partialLine+Encoding.UTF8.GetString(b,0,count)).Split('\n','\r');
                    for(int i=0;i<lines.Length-1;i++) Parse(lines[i]);
                    partialLine=lines[lines.Length-1];
                    if(partialLine.Length>4096) partialLine="";
                }
            } catch(IOException){} catch(UnauthorizedAccessException){} catch(ArgumentException){}
        }
    }

    internal partial class Sensors {
        // Use the NVIDIA driver's read-only API. Never run a shell to sample sensors.
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlInit_v2();
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetCount_v2(out uint count);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetTemperature(IntPtr device, uint sensor, out uint c);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetPowerUsage(IntPtr device,out uint mw);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlShutdown();
        [StructLayout(LayoutKind.Sequential)]
        struct Memory {public ulong total,free,used;}
        [StructLayout(LayoutKind.Sequential)]
        struct GpuProcess {public uint pid;public ulong memory;public uint gpu,compute;}
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetName(IntPtr device,StringBuilder name,uint capacity);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetMemoryInfo(IntPtr device,out Memory info);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetComputeRunningProcesses_v3(IntPtr device,ref uint count,[Out] GpuProcess[] list);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetComputeRunningProcesses_v2(IntPtr device,ref uint count,[Out] GpuProcess[] list);
        [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetGraphicsRunningProcesses_v3(IntPtr device,ref uint count,[Out] GpuProcess[] list);
        static bool Match(IntPtr device,uint[] ids,bool graphics) {
            if(ids==null||ids.Length==0)return false;
            try {
                for(uint size=32;size<=4096;size*=2){
                    uint count=size;
                    var rows=new GpuProcess[size];
                    int code;
                    if(graphics)code=nvmlDeviceGetGraphicsRunningProcesses_v3(device,ref count,rows);
                    else {
                        try {code=nvmlDeviceGetComputeRunningProcesses_v3(device,ref count,rows);}
                        catch(EntryPointNotFoundException){code=nvmlDeviceGetComputeRunningProcesses_v2(device,ref count,rows);}
                    }
                    if(code==7)continue;
                    if(code!=0)return false;
                    for(int i=0;i<count;i++)if(Array.IndexOf(ids,rows[i].pid)>=0)return true;
                    return false;
                }
            }catch(EntryPointNotFoundException){}
            return false;
        }
        // NVML reports capacity and usage. Only label unambiguous GeForce models.
        internal static string MemoryType(string name) {
            const string prefix="NVIDIA GeForce ";
            if(!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return "";
            switch(name.Substring(prefix.Length).Trim().ToUpperInvariant()){
                case "RTX 5090 LAPTOP GPU":case "RTX 5080 LAPTOP GPU":case "RTX 5070 TI LAPTOP GPU":
                case "RTX 5070 LAPTOP GPU":case "RTX 5060 LAPTOP GPU":case "RTX 5050 LAPTOP GPU":
                case "RTX 5090":case "RTX 5080":case "RTX 5070 TI":case "RTX 5070":
                case "RTX 5060 TI":case "RTX 5060":return "GDDR7";
                case "RTX 4090":case "RTX 4080 SUPER":case "RTX 4080":case "RTX 4070 TI SUPER":
                case "RTX 4070 TI":case "RTX 4070 SUPER":case "RTX 3090 TI":case "RTX 3090":
                case "RTX 3080 TI":case "RTX 3080":case "RTX 3070 TI":return "GDDR6X";
                case "RTX 4090 LAPTOP GPU":case "RTX 4080 LAPTOP GPU":case "RTX 4070 LAPTOP GPU":
                case "RTX 4060 LAPTOP GPU":case "RTX 4050 LAPTOP GPU":case "RTX 3080 TI LAPTOP GPU":
                case "RTX 3080 LAPTOP GPU":case "RTX 3070 TI LAPTOP GPU":case "RTX 3070 LAPTOP GPU":
                case "RTX 3060 LAPTOP GPU":case "RTX 3050 TI LAPTOP GPU":case "RTX 3050 LAPTOP GPU":
                case "RTX 5050":case "RTX 4060 TI":case "RTX 4060":case "RTX 3070":case "RTX 3060":
                case "RTX 3050":case "RTX 2080 TI":case "RTX 2080 SUPER":case "RTX 2080":case "RTX 2070 SUPER":
                case "RTX 2070":case "RTX 2060 SUPER":case "RTX 2060":case "GTX 1660 SUPER":case "GTX 1660 TI":return "GDDR6";
                case "GTX 1080":case "GTX 1080 TI":return "GDDR5X";
                case "GTX 1660":case "GTX 1070 TI":case "GTX 1070":case "GTX 1050 TI":case "GTX 1050":return "GDDR5";
                default:return "";
            }
        }
        internal sealed class CardInfo {
            public int Index;
            public long Luid;
            public bool Matched,Windows,Virtual,ConfiguredLimit;
            public uint EnforcedMilliwatts;
            public string LimitText {
                get {
                    return EnforcedMilliwatts==0?"":Math.Round(EnforcedMilliwatts/1000.0,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)+" W";
                }
            }
            public string Uuid;
            public string Name, Vram="VRAM unavailable", Temp="—", Power="—";
        }
        public readonly List<CardInfo> Cards=new List<CardInfo>();
        public List<CardInfo> DisplayCards() {
            var matched=Cards.FindAll(c=>c.Matched);
            return matched.Count==0?Cards:matched;
        }
        public Sensors(uint[] ids=null) { ReadNvidia(ids); AddWindowsCards(); }
        void ReadNvidia(uint[] ids) {
            bool open=false;
            try {
                if(nvmlInit_v2()!=0) return;
                open=true;
                uint n;
                if(nvmlDeviceGetCount_v2(out n)!=0) return;
                for(uint i=0;i<n;i++) {
                    IntPtr handle;
                    if(nvmlDeviceGetHandleByIndex_v2(i,out handle)!=0) continue;
                    var name=new StringBuilder(128);
                    var card=new CardInfo {Index=(int)i};
                    card.Name=nvmlDeviceGetName(handle,name,128)==0?name.ToString():"NVIDIA GPU "+i;
                    var id=new StringBuilder(128);
                    try{if(nvmlDeviceGetUUID(handle,id,128)==0)card.Uuid=id.ToString();}catch(EntryPointNotFoundException){}
                    card.Matched=Match(handle,ids,false)||Match(handle,ids,true);
                    Memory mem;
                    if(nvmlDeviceGetMemoryInfo(handle,out mem)==0 && mem.total>0) {
                        card.Vram=(ids!=null && mem.used<=mem.total?(mem.used/1073741824.0).ToString("0.0",CultureInfo.InvariantCulture)+" / ":"")+Capacity(card.Name,mem.total);
                    }
                    uint v;
                    try {
                        if(nvmlDeviceGetEnforcedPowerLimit(handle,out v)==0 && v>0 && v!=uint.MaxValue)
                            card.EnforcedMilliwatts=v;
                    } catch(EntryPointNotFoundException){}
                    if(card.EnforcedMilliwatts==0)try{
                        if(nvmlDeviceGetPowerManagementLimit(handle,out v)==0&&v>0&&v!=uint.MaxValue){
                            card.EnforcedMilliwatts=v;card.ConfiguredLimit=true;
                        }
                    }catch(EntryPointNotFoundException){}
                    if(nvmlDeviceGetTemperature(handle,0,out v)==0)card.Temp=v+" °C";
                    if(nvmlDeviceGetPowerUsage(handle,out v)==0)card.Power=(v/1000.0).ToString("0.#",CultureInfo.InvariantCulture)+" W";
                    Cards.Add(card);
                }
            } catch(DllNotFoundException){} catch(EntryPointNotFoundException){} catch(BadImageFormatException){}
            finally { if(open) nvmlShutdown(); }
        }
    }
}

