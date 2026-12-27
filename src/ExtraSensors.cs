using System;
using System.Globalization;
using System.Management;
using System.Diagnostics;

namespace MineTimer {
    internal static class ExtraSensors {
        static DateTime retry;
        internal static void Read(ref string watts,ref string temperature,bool power,bool temp){
            if(DateTime.UtcNow<retry)return;
            foreach(string host in new[]{"LibreHardwareMonitor","OpenHardwareMonitor"}){
                try{
                    var processes=Process.GetProcessesByName(host);
                    foreach(var p in processes)p.Dispose();
                    if(processes.Length==0)continue;
                    using(var search=new ManagementObjectSearcher(@"root\"+host,"SELECT Identifier, Name, SensorType, Value FROM Sensor WHERE SensorType='Power' OR SensorType='Temperature'")){
                        search.Options.Timeout=TimeSpan.FromSeconds(2);
                        using(var results=search.Get()){
                            double package=0,peak=-100,preferred=-100;
                            foreach(ManagementObject sensor in results)using(sensor){
                                if(sensor["Value"]==null)continue;
                                string id=Convert.ToString(sensor["Identifier"]).ToLowerInvariant();
                                if(!id.StartsWith("/intelcpu/")&&!id.StartsWith("/amdcpu/"))continue;
                                string name=Convert.ToString(sensor["Name"]).ToLowerInvariant();
                                double value=Convert.ToDouble(sensor["Value"]);
                                if((string)sensor["SensorType"]=="Power"){
                                    if(name.Contains("package")&&value>0&&value<5000)package+=value;
                                }else if(value>0&&value<150){
                                    if(name.Contains("package")||name.Contains("tctl")||name.Contains("tdie"))preferred=Math.Max(preferred,value);
                                    else if(name.Contains("core"))peak=Math.Max(peak,value);
                                }
                            }
                            if(power&&watts=="—"&&package>0)watts=package.ToString("0.0",CultureInfo.InvariantCulture)+" W";
                            if(temp&&(preferred>0||peak>0))temperature=(preferred>0?preferred:peak).ToString("0",CultureInfo.InvariantCulture)+" °C";
                            if((!temp||temperature!="—")&&(!power||watts!="—"))return;
                        }
                    }
                }catch(Exception){/* Optional provider missing or closed during a read. */}
            }
            retry=DateTime.UtcNow.AddSeconds(30);
        }
    }
}
