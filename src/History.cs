using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace MineTimer {
    internal class Average {
        public double Speed,Power,Seconds,PowerSeconds;
        public double Rate {get{return Seconds>0?Speed/Seconds:0;}}
        public double Watts {get{return PowerSeconds>0?Power/PowerSeconds:0;}}
        public void Add(double th,double watts,double seconds){
            Speed+=th*seconds;Seconds+=seconds;
            if(watts>0){Power+=watts*seconds;PowerSeconds+=seconds;}
        }
        public void Merge(Average other){
            Speed+=other.Speed;Power+=other.Power;Seconds+=other.Seconds;PowerSeconds+=other.PowerSeconds;
        }
        public static string RateText(double th){
            return th.ToString(th>=1?"0.00":th>=0.001?"0.000":"G4",CultureInfo.InvariantCulture);
        }
        public static double ParseRate(string value){
            var m=Regex.Match(value??"",@"^([\d.]+)\s*([KMGTPE]?)H/s$",RegexOptions.IgnoreCase);
            double number;
            if(!m.Success||!double.TryParse(m.Groups[1].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out number))return 0;
            int unit=m.Groups[2].Length==0?0:" KMGTPE".IndexOf(char.ToUpperInvariant(m.Groups[2].Value[0]));
            return number*Math.Pow(1000,unit-4);
        }
    }
    internal sealed class History {
        readonly string root;
        public string Error="";
        public History(string folder){root=folder;}
        // Append compact weighted totals once a minute, independently of UI refreshes.
        string key;
        DateTime bucket,last,flushed;
        double previousRate,previousWatts;
        Average pending=new Average();
        public void Record(string id,DateTime utc,double th,double watts){
            double seconds=(utc-last).TotalSeconds;
            if(id!=key||seconds<=0||seconds>25)seconds=0;
            if(th<=0){Stop();return;}
            double rate=previousRate,power=previousWatts;
            previousRate=th;previousWatts=watts;
            DateTime local=utc.ToLocalTime();
            var period=Bucket(local,10);
            // Split the sample at the local interval boundary without losing the last seconds.
            if(id==key&&last!=default(DateTime)&&period==bucket.AddMinutes(10)&&utc>last&&(utc-last).TotalSeconds<=25){
                double overlap=Math.Max(0,seconds-(local-period).TotalSeconds);
                pending.Add(rate,power,overlap);
                seconds-=overlap;
            }
            last=utc;
            if(id!=key||bucket!=period){Flush();key=id;bucket=period;}
            if(seconds>0)pending.Add(rate,power,seconds);
            if((utc-flushed).TotalSeconds>=60){Flush();flushed=utc;}
        }
        public static DateTime Bucket(DateTime local,int minutes){
            return local.Date.AddMinutes((local.Hour*60+local.Minute)/minutes*minutes);
        }
        public void Stop(){Flush();last=default(DateTime);}
        public void Flush(){
            if(pending.Seconds==0)return;
            try{
                Directory.CreateDirectory(root);
                string path=Path.Combine(root,bucket.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".bin");
                if(!File.Exists(path)){
                    foreach(string f in Directory.GetFiles(root,"????????.bin")){
                        DateTime old;
                        if(DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out old)&&old<bucket.Date.AddDays(-89))
                            try{File.Delete(f);}catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                }
                using(var w=new BinaryWriter(new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read))){
                    w.Write(key);w.Write(bucket.Ticks);w.Write(pending.Speed);w.Write(pending.Power);
                    w.Write(pending.Seconds);w.Write(pending.PowerSeconds);
                }
                Error="";
            }catch(Exception){Error="Could not save some history. Check local storage.";}
            pending=new Average();
        }
        public Dictionary<DateTime,Average> Load(string id,HashSet<string> keys){
            Flush();
            var data=new Dictionary<DateTime,Average>();
            if(!Directory.Exists(root))return data;
            for(int day=0;day<90;day++){
                string path=Path.Combine(root,DateTime.Today.AddDays(-day).ToString("yyyyMMdd",CultureInfo.InvariantCulture)+".bin");
                if(!File.Exists(path))continue;
                try{
                    using(var r=new BinaryReader(File.OpenRead(path))){
                        while(r.BaseStream.Position<r.BaseStream.Length){
                            string device=r.ReadString();
                            var time=new DateTime(r.ReadInt64());
                            var a=new Average{Speed=r.ReadDouble(),Power=r.ReadDouble(),Seconds=r.ReadDouble(),PowerSeconds=r.ReadDouble()};
                            keys.Add(device);
                            if(device!=id)continue;
                            if(!data.ContainsKey(time))data[time]=new Average();
                            data[time].Merge(a);
                        }
                    }
                }catch(Exception){Error="Some local history could not be read.";}
            }
            return data;
        }
        public static SortedDictionary<DateTime,Average> Group(Dictionary<DateTime,Average> data,int minutes){
            var rows=new SortedDictionary<DateTime,Average>(Comparer<DateTime>.Create((a,b)=>b.CompareTo(a)));
            foreach(var item in data){
                var h=Bucket(item.Key,minutes);
                if(!rows.ContainsKey(h))rows[h]=new Average();
                rows[h].Merge(item.Value);
            }
            return rows;
        }
    }
}
