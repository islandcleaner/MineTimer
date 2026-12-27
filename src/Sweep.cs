using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

namespace MineTimer {
    internal sealed class ResultPoint : Average {
        public int Cap;
    }
    internal sealed class Trial {
        public readonly int First,Last,Step,Minutes;
        public readonly List<ResultPoint> Results=new List<ResultPoint>();
        public ResultPoint Current;
        public DateTime Since;
        DateTime previous;
        public Trial(int first,int last,int step,int minutes){
            if(first<=0||last<=first||step<=0||minutes<=0||first%5!=0||last%5!=0||step%5!=0||minutes%5!=0||(last-first)%step!=0)
                throw new ArgumentException("Use multiples of 5. The step must divide the range evenly.");
            First=first;Last=last;Step=step;Minutes=minutes;
        }
        public void Begin(DateTime utc){
            Since=previous=utc;
            Current=new ResultPoint{Cap=First+Results.Count*Step};
        }
        public bool Sample(DateTime now,DateTime report,double rate,double watts){
            double elapsed=(now-previous).TotalSeconds;
            if(elapsed>35||elapsed<0)throw new InvalidOperationException("Sampling interrupted. Test stopped.");
            previous=now;
            // Allow clocks to settle and require a new miner report at this limit.
            if(report>=Since.AddSeconds(30)&&rate>0&&watts>0)
                Current.Add(rate,watts,Math.Min(15,elapsed));
            if(now<Since.AddMinutes(Minutes))return false;
            if(Current.Seconds<Minutes*30)throw new InvalidOperationException("Too few fresh readings at this limit. Test stopped.");
            Results.Add(Current);Current=null;return true;
        }
    }

    // The helper can only advance through the confirmed limits on one UUID.
    // Closing the parent or losing its heartbeat also triggers restoration.
    internal sealed class PowerSession:IDisposable {
        readonly string token=Guid.NewGuid().ToString("N");
        readonly EventWaitHandle next,stop,ready,pulse;
        Process proc;
        public PowerSession(){
            next=Signal(token,"next",true);stop=Signal(token,"stop",true);
            ready=Signal(token,"ready",true);pulse=Signal(token,"pulse",true);
        }
        static EventWaitHandle Signal(string key,string part,bool create){
            string name=@"Local\MineTimer-"+key+part;
            return create?new EventWaitHandle(false,EventResetMode.AutoReset,name):EventWaitHandle.OpenExisting(name);
        }
        public void Start(Limit l,Trial test){
            var args=String.Join(" ",new[]{"--power-test",token,Process.GetCurrentProcess().Id.ToString(),l.Id,
                test.First.ToString(),test.Last.ToString(),test.Step.ToString(),test.Minutes.ToString(),l.Current.ToString()});
            proc=Process.Start(new ProcessStartInfo(Application.ExecutablePath,args){
                UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory});
            if(proc==null)throw new InvalidOperationException("Power helper did not start.");
            Await();
        }
        public void Check(){
            if(proc.HasExited)throw new InvalidOperationException("Power helper exited ("+proc.ExitCode+"). Check the GPU limit.");
            pulse.Set();
        }
        public void Advance(){next.Set();Await();}
        void Await(){
            for(int i=0;i<100;i++){
                Check();
                if(ready.WaitOne(100))return;
            }
            throw new InvalidOperationException("Timed out waiting for the GPU driver.");
        }
        public int Finish(){
            stop.Set();
            if(proc==null)return 0;
            return proc.WaitForExit(8000)?proc.ExitCode:110;
        }
        public void Dispose(){
            stop.Set();
            if(proc!=null)proc.Dispose();
            next.Dispose();stop.Dispose();ready.Dispose();pulse.Dispose();
        }
        internal static int Run(string[] args){
            try{
                Guid key,id;
                if(args.Length!=9||!Guid.TryParseExact(args[1],"N",out key)||!args[3].StartsWith("GPU-")||
                    !Guid.TryParseExact(args[3].Substring(4),"D",out id))return 100;
                var t=new Trial(int.Parse(args[4]),int.Parse(args[5]),int.Parse(args[6]),int.Parse(args[7]));
                if(t.Last>5000||t.Minutes>1440)return 101;
                using(var parent=Process.GetProcessById(int.Parse(args[2])))
                using(var stop=Signal(args[1],"stop",false))
                using(var next=Signal(args[1],"next",false))
                using(var ready=Signal(args[1],"ready",false))
                using(var pulse=Signal(args[1],"pulse",false)){
                    var gpu=Sensors.Limits().Find(l=>l.Id==args[3]);
                    if(gpu==null||!gpu.Available||gpu.Current!=uint.Parse(args[8])||gpu.Current<gpu.Minimum||gpu.Current>gpu.Maximum||
                        !gpu.Allows((uint)t.First*1000)||!gpu.Allows((uint)t.Last*1000))return 101;
                    return Sequence(gpu,t,delegate(int cap){
                        ready.Set();
                        var clock=Stopwatch.StartNew();
                        var heart=Stopwatch.StartNew();
                        while(!parent.HasExited&&heart.Elapsed.TotalSeconds<45&&clock.Elapsed.TotalMinutes<t.Minutes+1){
                            int signal=WaitHandle.WaitAny(new WaitHandle[]{stop,next,pulse},1000);
                            if(signal==0)return false;
                            if(signal==1)return clock.Elapsed.TotalSeconds>=t.Minutes*60-2;
                            if(signal==2)heart.Restart();
                        }
                        return false;
                    },Sensors.TestWrite);
                }
            }catch(Exception){return 110;}
        }
        internal static int Sequence(Limit gpu,Trial t,Func<int,bool> wait,Func<Limit,uint,int> write){
            int result=0,restore=0;
            try{
                for(int cap=t.First;cap<=t.Last;cap+=t.Step){
                    result=write(gpu,(uint)cap*1000);
                    if(result!=0||!wait(cap))break;
                }
            }finally{restore=write(gpu,gpu.Current);}
            return restore==0?result:110;
        }
    }
    internal partial class Sensors {
        internal static int TestWrite(Limit initial,uint mw){
            if(mw!=initial.Current&&!initial.Allows(mw))return 101;
            int result=100;
            VisitLimits(delegate(IntPtr handle,Limit live){
                if(live.Id!=initial.Id)return false;
                if(!live.Available||mw<live.Minimum||mw>live.Maximum){result=101;return true;}
                result=nvmlDeviceSetPowerManagementLimit(handle,mw);
                uint actual;
                if(result==0&&(nvmlDeviceGetPowerManagementLimit(handle,out actual)!=0||actual!=mw))result=102;
                return true;
            });
            return result;
        }
    }
}
