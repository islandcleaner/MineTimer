using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MineTimer {
    internal static class Pearl {
        const string Alphabet="qpzry9x8gf2tvdw0s3jn54khce6mua7l";
        static readonly uint[] generators={0x3b6a57b2,0x26508e6d,0x1ea119fa,0x3d4233dd,0x2a1462b3};
        static uint Next(uint state,int symbol){
            uint high=state>>25;
            uint result=((state&0x1ffffff)<<5)^(uint)symbol;
            for(int i=0;i<5;i++)if((high&(1u<<i))!=0)result^=generators[i];
            return result;
        }
        public static string Validate(string address){
            if(address.Length!=63||!Regex.IsMatch(address,@"\A[a-zA-Z0-9]+\z")||
                (address!=address.ToLowerInvariant()&&address!=address.ToUpperInvariant()))return null;
            string a=address.ToLowerInvariant();
            if(!a.StartsWith("prl1p",StringComparison.Ordinal)&&!a.StartsWith("prl1z",StringComparison.Ordinal))return null;
            uint check=1;
            foreach(char c in "prl")check=Next(check,c>>5);
            check=Next(check,0);
            foreach(char c in "prl")check=Next(check,c&31);
            for(int i=4;i<a.Length;i++){
                int v=Alphabet.IndexOf(a[i]);
                if(v<0||(i==56&&(v&15)!=0))return null;
                check=Next(check,v);
            }
            return check==0x2bc830a3?a:null;
        }
        internal static bool ValidWorker(string worker){
            return Regex.IsMatch(worker,@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,31}\z");
        }
        public static string Arguments(string raw,string pool,string worker) {
            string address=Validate(raw.Trim());
            if(address==null)throw new ArgumentException("Invalid PRL mainnet address or checksum.");
            int port;
            var host=pool.Split(':');
            if(host.Length!=2||!Regex.IsMatch(host[0],@"\A[A-Za-z0-9][A-Za-z0-9.-]{0,251}[A-Za-z0-9]\z")||
                Uri.CheckHostName(host[0])==UriHostNameType.Unknown||!Regex.IsMatch(host[1],@"\A[0-9]{1,5}\z")||
                !int.TryParse(host[1],out port)||port<1||port>65535)throw new ArgumentException("Enter a mining pool as host:port.");
            if(!ValidWorker(worker))throw new ArgumentException("Worker must be 1–32 letters, numbers, dashes or underscores.");
            bool kryptex=host[0].EndsWith(".kryptex.network",StringComparison.OrdinalIgnoreCase);
            return "--disable-cpu --algorithm-gpu pearlhash --pool "+pool+" --wallet "+address+(kryptex?".":" --worker ")+worker;
        }
    }

    internal partial class Window {
        Card addressBadge;
        internal Label addressState;
        internal static string ArgumentValue(string command,string key){
            if(String.IsNullOrEmpty(command))return "";
            var tokens=Regex.Matches(command,@"(?:[^\s""]+|""[^""]*"")+");
            string value="";
            for(int i=0;i<tokens.Count;i++){
                string token=tokens[i].Value;
                bool inline=token.StartsWith(key+"=",StringComparison.OrdinalIgnoreCase);
                if(!inline&&!token.Equals(key,StringComparison.OrdinalIgnoreCase))continue;
                if(value.Length!=0||(!inline&&i+1==tokens.Count))return "";
                value=(inline?token.Substring(key.Length+1):tokens[i+1].Value).Trim('"');
                if(value.Length==0||value.StartsWith("--",StringComparison.Ordinal))return "";
            }
            return value;
        }
        internal static string WalletAddress(string command,out string worker){
            string value=ArgumentValue(command,"--wallet");
            worker=ArgumentValue(command,"--worker");
            int dot=value.IndexOf('.');
            if(dot>0&&worker.Length==0&&Pearl.ValidWorker(value.Substring(dot+1))){
                worker=value.Substring(dot+1);
                return value.Substring(0,dot);
            }
            return value;
        }
        static string WalletAddress(string command){
            string ignored;
            return WalletAddress(command,out ignored);
        }
        // Read literal SRBMiner commands only. Never execute scripts to inspect them.
        static readonly Regex SrbLine=new Regex(@"(?i)^\s*@?(?:call\s+)?(?:""(?:[^""]*\\)?SRBMiner-MULTI\.exe""|(?:[^\s""]*\\)?SRBMiner-MULTI\.exe)(?:\s|$)");
        internal static bool IsSrbScript(string path){
            string ignored;
            return ReadScript(path,out ignored);
        }
        internal static string ReadScriptWallet(string path){
            string wallet;
            return ReadScript(path,out wallet)?wallet:"";
        }
        static bool ReadScript(string path,out string wallet){
            wallet="";
            try{
                using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    if(input.Length>65536)return false;
                    using(var reader=new StreamReader(input)){
                        string line;int count=0;
                        while((line=reader.ReadLine())!=null){
                            if(!SrbLine.IsMatch(line))continue;
                            wallet=++count==1?WalletAddress(line):"";
                        }
                        return count>0;
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
            return false;
        }
        void RefreshAddress(string scriptWallet=null){
            bool direct=Settings.Exe(LauncherPath());
            string candidate=direct?WalletAddress(args):scriptWallet;
            bool found=!String.IsNullOrEmpty(candidate)&&Pearl.Validate(candidate)!=null;
            string label=found?"Address Found":"Address Not Found";
            string hint=found?"Valid PRL format and checksum in "+(direct?"launcher options.":"the launcher script.")+" Verify ownership in your wallet.":
                direct?"No valid PRL address detected. Open Options to set up mining.":"No valid PRL address detected. Script variables and external configs are not read.";
            if(addressState.AccessibleDescription!=hint){
                addressState.AccessibleDescription=hint;
                trayHelp.SetToolTip(addressState,hint);
                trayHelp.SetToolTip(addressBadge,hint);
            }
            if(addressState.Text==label)return;
            addressState.Text=label;
            addressState.ForeColor=found?Hex(0x137643):Red;
            addressBadge.BackColor=addressState.BackColor=Hex(found?0xE2F7EA:0xFCE3E5);
            addressBadge.Invalidate();
        }
        internal void InitializeMiner(string exe,string address,string pool,string worker,string location){
            if(plan!=null)throw new InvalidOperationException("Stop the schedule before changing launchers.");
            if(!PearlMiner.IsSrb(exe)||!File.Exists(exe)||!Path.IsPathRooted(exe))
                throw new ArgumentException("Browse to a trusted "+PearlMiner.Exe+" on this PC.");
            var s=Snapshot();
            s.FileName=exe;s.Arguments=Pearl.Arguments(address,pool,worker);s.Log="";
            s.Check();s.Save(location);
            file.Text=exe;args=s.Arguments;log="";RefreshAddress();
            Message("SRBMiner ready. Select Start schedule or Start mining to begin.",false);
        }
        bool MinerSetup(Form owner){
            using(var setup=BuildSetup())return setup.ShowDialog(owner)==DialogResult.OK;
        }
        internal Form BuildSetup(){
            const string label="SRBMiner";
            var d=new SkinForm{Text="Launcher settings",AutoScaleMode=AutoScaleMode.None,ClientSize=UI.R(0,0,560,555).Size,
                StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,BackColor=Pale,
                MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false};
                Note(d,"PEARL · "+label,21,12,515,40,24,Ink,true);
                Note(d,"GPU only   ·   PearlHash   ·   Mainnet",22,53,514,23,13,Muted,false);
                var box=Area(d,20,89,520,306,White);
                Note(box,PearlMiner.Exe,15,12,470,24,14,Ink,true);
                var path=new TextBox{Name="MinerPath",Bounds=UI.R(18,44,375,29),Font=Face(14,false),AccessibleName="Miner executable"};
                box.Controls.Add(path);
                path.Text=PearlMiner.Suggest(LauncherPath(),testing?Environment.CurrentDirectory:null);
                ActionButton(box,"Browse…",404,40,98,33,Soft,Blue,delegate{
                    using(var picker=new OpenFileDialog{Filter=label+"|"+PearlMiner.Exe,RestoreDirectory=true}){
                        if(picker.ShowDialog(d)==DialogResult.OK)path.Text=picker.FileName;
                    }
                });
                Note(box,"PRL receive address",15,88,451,23,14,Ink,true);
                var wallet=new TextBox{Name="Wallet",Bounds=UI.R(18,120,484,30),Font=Face(13,false),AccessibleName="Public PRL receive address"};
                box.Controls.Add(wallet);
                var result=Note(box,PearlMiner.Hint+" Never enter a seed phrase.",15,149,495,38,13,Muted,false);
                Note(box,"Pool",15,200,260,25,14,Ink,true);
                Note(box,"Worker name",334,200,165,25,14,Ink,true);
                var pool=new ComboBox{Name="Pool",FlatStyle=FlatStyle.Flat,Bounds=UI.R(18,233,300,29),Font=Face(14,false),AccessibleName="Mining pool host and port"};
                pool.Items.AddRange(PearlMiner.Pools);
                pool.SelectedIndex=0;
                var worker=new TextBox{Name="Worker",Bounds=UI.R(337,233,165,29),Font=Face(14,false),Text="prl-worker",AccessibleName="Worker name"};
                box.Controls.AddRange(new Control[]{pool,worker});
                Note(box,"Use a different worker name on each PC for separate pool statistics.",15,268,490,24,12,Muted,false);
                var info=Note(d,"Initialization replaces the launcher and arguments in MineTimer only. Check the address against your wallet. Ownership cannot be verified here.",22,401,518,67,13,Muted,false);
                var cancel=ActionButton(d,"Cancel",233,485,110,43,White,Ink,d.Close);
                var init=ActionButton(d,"Initialize mining",354,485,186,43,Blue,White,delegate{
                    try{
                        string a=wallet.Text.Trim(),p=pool.Text.Trim(),w=worker.Text.Trim(),exe=path.Text.Trim().Trim('"');
                        Pearl.Arguments(a,p,w);
                        if(!File.Exists(exe)||!PearlMiner.IsSrb(exe))
                            throw new ArgumentException("Browse to a trusted "+PearlMiner.Exe+" on this PC.");
                        using(var prompt=Bubble.Setup(a,p,w,opening))
                            if(prompt.ShowDialog(d)!=DialogResult.OK)return;
                        InitializeMiner(exe,a,p,w,null);
                        d.DialogResult=DialogResult.OK;
                    }catch(Exception ex){info.Text=ex.Message;info.ForeColor=Red;}
                });
                init.Name="Initialize";
                init.Enabled=false;
                wallet.TextChanged+=delegate{
                    bool ok=Pearl.Validate(wallet.Text.Trim())!=null;
                    init.Enabled=ok;
                    result.Text=ok?"✓  PRL mainnet format and checksum verified.":wallet.Text.Length==0?PearlMiner.Hint:"Address or checksum invalid. Paste a complete mainnet address.";
                    result.ForeColor=ok?Hex(0x137643):Red;
                };
                var source=Snapshot();
                if(PearlMiner.IsSrb(source.FileName)){
                    string savedWorker;
                    string saved=WalletAddress(source.Arguments,out savedWorker);
                    if(Pearl.Validate(saved)!=null){
                        string savedPool=ArgumentValue(source.Arguments,"--pool");
                        if(savedPool.Length!=0){
                            int item=pool.Items.IndexOf(savedPool);
                            pool.SelectedIndex=item<0?pool.Items.Add(savedPool):item;
                        }
                        if(savedWorker.Length!=0)worker.Text=savedWorker;
                        wallet.Text=saved;
                    }
                }
                d.CancelButton=cancel;
                return d;
        }
    }
}
