using System;
using System.IO;

namespace MineTimer {
    internal static class PearlMiner {
        public static readonly string[] Pools={"prl.kryptex.network:7048","de.pearl.herominers.com:1200","pearl-eu2.luckypool.io:3360"};
        public const string Hint="PRL mainnet address starting with prl1p or prl1z.";
        public const string Exe="SRBMiner-MULTI.exe";
        public static bool IsSrb(string path){
            return String.Equals(Path.GetFileName(path),Exe,StringComparison.OrdinalIgnoreCase);
        }
        public static string Suggest(string path,string baseFolder=null){
            const string exe=Exe;
            try {
                if(!String.IsNullOrEmpty(path)){
                    var current=Path.Combine(Path.GetDirectoryName(path),exe);
                    if(File.Exists(current))return current;
                }
                string root=baseFolder??AppDomain.CurrentDomain.BaseDirectory;
                foreach(var parent in new[]{root,Path.GetFullPath(Path.Combine(root,".."))}){
                    var folder=Path.Combine(parent,"SRBMiner-Multi-4-0-0-win64");
                    foreach(var dir in new[]{folder,Path.Combine(folder,Path.GetFileName(folder))}){
                        var candidate=Path.Combine(dir,exe);
                        if(File.Exists(candidate))return candidate;
                    }
                }
            }catch(ArgumentException){}catch(IOException){}catch(NotSupportedException){}
            return "";
        }
    }
}
