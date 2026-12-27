using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MineTimer {
    // Owned prompts share MineTimer's palette. No always-running overlay or timer.
    internal sealed class Bubble : SkinForm {
        readonly int width;
        readonly string glyph;
        int next=68;
        static Color Ink {get{return UI.C(0x1C1C21);}}
        static Color Muted {get{return UI.C(0x666872);}}
        static Color Blue {get{return UI.C(0x006AE5);}}

        Bubble(string title,string icon,int logicalWidth=414){
            width=logicalWidth;glyph=icon;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.CenterParent;
            Text=AccessibleName=title;
            AccessibleRole=AccessibleRole.Dialog;
            BackColor=Appearance.Surface;
            ClientSize=UI.R(0,0,width,100).Size;
            Line(this,title,68,18,width-86,36,19,Ink,true);
        }
        protected override CreateParams CreateParams {
            get{var cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;} // CS_DROPSHADOW
        }
        protected override void OnSizeChanged(EventArgs e){
            base.OnSizeChanged(e);
            if(Width>0&&Height>0)using(var shape=UI.Curve(ClientRectangle,UI.Px(21)))
                Region=new Region(shape);
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var edge=UI.Curve(new RectangleF(.7f,.7f,Width-1.5f,Height-1.5f),UI.Px(21)))
            using(var pen=new Pen(UI.C(0xD6D7DE),UI.Scale))g.DrawPath(pen,edge);
            bool warning=glyph=="warning";
            UI.Fill(g,UI.R(21,18,36,36),14,UI.C(warning?0xFFF1DD:0xE4EFFF));
            if(warning)using(var font=UI.Face(22,true))
                UI.Text(g,"!",font,UI.R(21,18,36,36),UI.C(0xA2490C));
            else UI.Glyph(g,glyph,29,26,Blue);
        }
        static Label Line(Control parent,string value,int x,int y,int w,int h,float size,Color color,bool strong){
            var label=new Label{Bounds=UI.R(x,y,w,h),AutoSize=false,Text=value,UseMnemonic=false,
                TextAlign=ContentAlignment.MiddleLeft,Font=UI.Face(size,strong),ForeColor=color,BackColor=parent.BackColor};
            parent.Controls.Add(label);
            return label;
        }
        static int Paragraph(Control parent,string text,int x,int y,int w,float size,Color color,bool strong=false){
            var label=Line(parent,text,x,y,w,1,size,color,strong);
            // Insert line breaks even in continuous identifiers. Keep the original accessible.
            label.AccessibleName=text;
            var result=new System.Collections.Generic.List<string>();
            foreach(var piece in text.Replace("\r","").Split('\n')){
                string rest=piece;
                while(rest.Length>0){
                    int low=1,high=rest.Length;
                    while(low<high){
                        int n=(low+high+1)/2;
                        if(TextRenderer.MeasureText(rest.Substring(0,n),label.Font).Width<=label.Width-UI.Px(3))low=n;
                        else high=n-1;
                    }
                    if(low==rest.Length)break;
                    int space=rest.LastIndexOf(' ',low);
                    int cut=space>0?space:low;
                    result.Add(rest.Substring(0,cut));
                    rest=rest.Substring(cut).TrimStart();
                }
                result.Add(rest);
            }
            label.Text=String.Join("\n",result);
            label.Height=label.PreferredHeight+UI.Px(3);
            return (int)Math.Ceiling(label.Height/UI.Scale);
        }
        SoftButton Action(string text,DialogResult value,int x,int w,bool primary){
            var b=new SoftButton{Text=text,Bounds=UI.R(x,next,w,40),DialogResult=value,FlatStyle=FlatStyle.Flat,
                BackColor=primary?Blue:UI.C(0xEDEDF1),ForeColor=primary?Appearance.Surface:Ink,
                Font=UI.Face(14,true),Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
            Controls.Add(b);return b;
        }
        void Finish(string action){
            next+=18;
            if(action!=null){
                var cancel=Action("Cancel",DialogResult.Cancel,22,(width-54)/2,false);
                CancelButton=cancel;ActiveControl=cancel;
                Action(action,DialogResult.OK,32+(width-54)/2,(width-54)/2,true);
                // No default affirmative action. Enter on the initial focus cancels.
            }else{
                var done=Action("Done",DialogResult.OK,22,width-44,true);
                AcceptButton=CancelButton=done;
            }
            ClientSize=UI.R(0,0,width,next+62).Size;
        }
        internal static Bubble Setup(string address,string pool,string worker,Opening opening){
            var d=new Bubble("Confirm mining setup","check",442);
            d.next+=Paragraph(d,"Check the payout address against your PEARL wallet.",22,d.next,398,14,Muted)+14;
            var details=new Card{Radius=14,Bounds=UI.R(22,d.next,398,200),BackColor=UI.C(0xF3F4F8)};
            d.Controls.Add(details);
            Line(details,"PRL receive address",14,10,366,20,12,Blue,true);
            int y=32+Paragraph(details,address,14,32,368,14,Ink,true)+9;
            foreach(var item in new[]{new[]{"Pool",pool},new[]{"Worker",worker}}){
                Line(details,item[0],14,y,65,23,13,Muted,false);
                y+=Math.Max(23,Paragraph(details,item[1],82,y,300,14,Ink,true))+4;
            }
            details.Height=UI.Px(y+9);d.next+=y+23;
            string note="Saving leaves mining stopped and keeps your batch files unchanged.";
            if(opening!=Opening.Off)note+=" Automatic mining applies next time MineTimer opens.";
            d.next+=Paragraph(d,note,22,d.next,398,13,Muted);
            d.Finish("Save setup");
            return d;
        }
        static Bubble MessagePrompt(string title,string body,string glyph,string action){
            var d=new Bubble(title,glyph);
            d.next+=Paragraph(d,body,22,d.next,d.width-44,14,Ink);
            d.Finish(action);
            return d;
        }
        internal static Bubble Confirm(string title,string body,string action){
            return MessagePrompt(title,body,"power",action);
        }
        internal static void Info(Form owner,string title,string message){
            using(var d=MessagePrompt(title,message,"time",null))d.ShowDialog(owner);
        }
        internal static void Warn(Form owner,string title,string message){
            using(var d=MessagePrompt(title,message,"warning",null))d.ShowDialog(owner);
        }
    }
}
