using System;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;
namespace MineTimer {
    internal static class Idle {
        [STAThread]
        static void Main() {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using(var w=new Window(true,true)) {
                w.Opacity=0;w.ShowInTaskbar=false;w.Show();Application.DoEvents();
                w.from.Value=DateTime.Now.AddHours(2);
                w.to.Value=DateTime.Now.AddHours(4);
                w.file.Text=System.IO.Path.GetFullPath("work\\dummy & child.bat");
                w.Arm(false);
                if(w.plan==null||w.job!=null)throw new Exception("Expected a future start");
                w.Close();
                Application.DoEvents();
                using(var p=Process.GetCurrentProcess())
                using(var sample=new System.Windows.Forms.Timer())
                using(var done=new System.Windows.Forms.Timer()) {
                    var before=p.TotalProcessorTime;
                    var clock=Stopwatch.StartNew();
                    sample.Interval=15000; sample.Tick+=delegate { w.TickAt(DateTime.Now); };sample.Start();
                    done.Interval=18000;done.Tick+=delegate { Application.ExitThread(); };done.Start();
                    Application.Run();
                    p.Refresh();
                    Console.WriteLine("Seconds {0:F1}, CPU time {1} ms, private bytes {2:F1} MiB, working set {3:F1} MiB",
                        clock.Elapsed.TotalSeconds,(p.TotalProcessorTime-before).TotalMilliseconds,p.PrivateMemorySize64/1048576.0,p.WorkingSet64/1048576.0);
                }
            }
        }
    }
}
