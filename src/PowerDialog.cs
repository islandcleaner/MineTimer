using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace MineTimer {
    internal partial class Window {
        static string LimitError(int status) {
            switch(status){
                case 2: return "The driver rejected that value. Choose a supported wattage.";
                case 3: return "This GPU or its firmware does not support changing the power limit.";
                case 4: return "Permission denied. The driver may require administrator approval or block power changes.";
                case 100: return "The selected GPU or its power controls are unavailable. Reopen this panel.";
                case 101: return "The value is outside the current GPU range. Reopen this panel.";
                case 102: return "The requested limit could not be verified. Check the current driver limit before trying again.";
                case 103: return "Administrator approval was canceled. No limit was applied.";
                default: return "The NVIDIA driver could not apply the limit (code "+status+").";
            }
        }
        internal Form BuildPowerDialog(List<Limit> devices,int preferred,Func<Limit,uint,int> apply) {
            var dialog=new SkinForm{Text="MineTimer settings",BackColor=Pale,StartPosition=FormStartPosition.CenterParent,
                AutoScaleMode=AutoScaleMode.None,ClientSize=UI.R(0,0,478,532).Size,MaximizeBox=false,MinimizeBox=false,
                ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog};
            Note(dialog,"GPU power limit",23,12,411,42,24,Ink,true);
            var hardware=Area(dialog,24,65,430,172,White);
            var selector=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
                AccessibleName="GPU to configure",Font=Face(14,true),ForeColor=Ink,BackColor=White,Bounds=UI.R(16,15,398,32)};
            hardware.Controls.Add(selector);
            var deviceName=Note(hardware,"",17,9,396,32,14,Ink,true);
            Label[] fields=new Label[3];
            string[] captions={"Factory default","Driver ceiling","Minimum"};
            for(int i=0;i<3;i++){
                int y=53+i*37;
                Note(hardware,captions[i],17,y,226,33,14,Muted,false);
                fields[i]=Note(hardware,"—",249,y,163,33,15,i==0?Blue:Ink,true);
                fields[i].TextAlign=ContentAlignment.MiddleRight;
            }
            hardware.Paint+=delegate(object o,PaintEventArgs e){
                using(var pen=new Pen(Hex(0xE5E5EA),1))
                    e.Graphics.DrawLine(pen,UI.Px(17),UI.Px(49),UI.Px(413),UI.Px(49));
            };
            var editBox=Area(dialog,24,250,430,133,White);
            Note(editBox,"Maximum power",17,12,210,38,16,Ink,true);
            var current=Note(editBox,"—",216,13,197,36,18,Ink,true);
            current.TextAlign=ContentAlignment.MiddleRight;
            var input=new NumericUpDown{Name="Watts",AccessibleName="Maximum power in watts",Bounds=UI.R(248,16,128,36),
                DecimalPlaces=0,Increment=1,TextAlign=HorizontalAlignment.Right,ThousandsSeparator=false,
                BackColor=White,Font=Face(17,true),ForeColor=Ink,Visible=false,Enabled=false};
            editBox.Controls.Add(input);
            var units=Note(editBox,"W",382,14,30,31,15,Muted,true);
            var range=Note(editBox,"",17,48,397,26,12,Muted,false);
            var hint=Note(dialog,"",25,388,427,65,13,Muted,false);
            Limit item=null;
            bool editing=false,busy=false;
            Button edit=null,reset=null,close=null;
            Action refresh=delegate {
                bool valid=item!=null&&item.Available;
                selector.Visible=selector.Enabled=!busy&&!editing&&devices.Count>1;
                deviceName.Text=selector.GetItemText(selector.SelectedItem);
                deviceName.Visible=busy||editing||devices.Count<=1;
                current.Visible=!editing;
                input.Visible=units.Visible=editing;
                input.Enabled=editing&&!busy;
                edit.Enabled=valid&&!busy;
                edit.Text=busy?"Applying…":editing?"Apply limit":"Edit power limit";
                reset.Enabled=valid&&editing&&!busy;
                close.Enabled=!busy;
                close.Text=editing?"Cancel":"Done";
                if(item==null)return;
                fields[0].Text=Limit.Watts(item.Factory);
                fields[1].Text=Limit.Watts(item.Enforced);
                fields[2].Text=Limit.Watts(item.Minimum);
                current.Text=item.Current>0?Limit.Watts(item.Current):"Not reported";
                range.Text=valid?"Allowed range   "+Limit.Watts(item.Minimum)+" – "+Limit.Watts(item.Upper):"The driver did not provide a safe adjustment range.";
            };
            Action choose=delegate {
                item=selector.SelectedItem as Limit;
                editing=false;
                hint.ForeColor=Muted;
                hint.Text=item==null||!item.Available?"Power controls require an NVIDIA card with a reported factory limit and supported range.":
                    "Applies to the entire GPU, including other apps. The cap stays in effect after mining stops and may reset when the driver restarts.";
                refresh();
            };
            Action<int> complete=delegate(int code){
                if(dialog.IsDisposed)return;
                busy=false;editing=false;
                if(!testing) {
                    var updated=Sensors.Limits().Find(l=>l.Id==item.Id);
                    if(updated!=null){
                        item.Minimum=updated.Minimum;item.Maximum=updated.Maximum;item.Factory=updated.Factory;
                        item.Current=updated.Current;item.Enforced=updated.Enforced;
                    }
                }
                refresh();
                hint.ForeColor=code==0?Hex(0x137643):Red;
                hint.Text=code==0?"Driver confirmed "+Limit.Watts((uint)(input.Value*1000m))+". The change is active for this GPU across all apps.":LimitError(code);
            };
            edit=ActionButton(editBox,"Edit power limit",17,80,175,38,Blue,White,delegate{
                if(busy||item==null||!item.Available)return;
                if(!editing){
                    input.Minimum=0;
                    input.Maximum=item.Upper/1000m;
                    input.Minimum=item.Minimum/1000m;
                    input.DecimalPlaces=(item.Factory%1000!=0||item.Minimum%1000!=0||item.Current%1000!=0||item.Upper%1000!=0)?3:0;
                    input.Value=(item.Allows(item.Current)?item.Current:item.Factory)/1000m;
                    editing=true;refresh();input.Focus();input.Select(0,input.Text.Length);
                    hint.ForeColor=Muted;
                    hint.Text="Apply limit changes this GPU for all apps. Windows may ask for administrator approval. Laptop firmware may restrict changes.";
                    return;
                }
                uint request=(uint)(input.Value*1000m);
                if(!item.Allows(request)){hint.ForeColor=Red;hint.Text=LimitError(101);return;}
                busy=true;refresh();
                hint.Text="Asking the NVIDIA driver to set "+Limit.Watts(request)+"…";
                ThreadPool.QueueUserWorkItem(delegate{
                    int code;
                    try{code=apply(item,request);}catch(Exception){code=102;}
                    try{dialog.BeginInvoke(complete,code);}catch(InvalidOperationException){}
                });
            });
            edit.Name="Edit";
            reset=ActionButton(editBox,"Use default power limit",202,80,211,38,Soft,Blue,delegate {
                if(!editing||busy||item==null)return;
                input.Value=item.Factory/1000m;
                hint.ForeColor=Muted;
                hint.Text="Factory default selected. Click Apply limit to restore "+Limit.Watts(item.Factory)+" for this GPU.";
            });
            reset.Name="Default";
            close=ActionButton(dialog,"Done",332,466,122,41,White,Blue,delegate{
                if(busy)return;
                if(editing)choose();else dialog.Close();
            });
            dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e){
                if(busy&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;
            };
            selector.SelectedIndexChanged+=delegate{choose();};
            foreach(var device in devices)selector.Items.Add(device);
            if(devices.Count>0){
                int match=devices.FindIndex(l=>l.Index==preferred);
                selector.SelectedIndex=Math.Max(0,match);
            } else {
                selector.Items.Add("No supported NVIDIA GPU");
                selector.SelectedIndex=0;
            }
            return dialog;
        }
    }
}
