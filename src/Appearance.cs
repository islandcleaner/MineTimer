using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;
using Microsoft.Win32;

namespace MineTimer {
    internal static class Appearance {
        // Each row holds the original drawing token and the day/night pair.
        static readonly int[,] tones={
            {0xFFFFFF,0xFFFFFF,0x25262C}, {0x1C1C21,0x20212B,0xF5F5FA},
            {0x666872,0x606272,0xB6B7C5}, {0x006AE5,0x4846C9,0xADAEFF},
            {0xF4F5F9,0xF1F2F7,0x17181D}, {0xE4EFFF,0xECECFF,0x38385B},
            {0xC72C39,0xB82741,0xFF8590}, {0xEDEDF1,0xE7E7EF,0x3A3B42},
            {0xF3F4F8,0xF4F5F9,0x303139}, {0xEDEEF3,0xEDEDF3,0x191A20},
            {0xE6E7EC,0xE4E5EA,0x2B2C33}, {0x777882,0x717281,0x999BA8},
            {0xD6D7DE,0xD9DAE2,0x121318}, {0xE5E5EA,0xE4E4EB,0x3E3F47},
            {0xFCE3E5,0xFFE9EB,0x4A2932}, {0xFFE9E9,0xFFE8EC,0x512D38},
            {0x137643,0x0B744A,0x71E3AE}, {0xE2F7EA,0xE4F7EE,0x183F34},
            {0xA2490C,0x934508,0xFFBD77}, {0xFFF1DD,0xFFF0DC,0x48331F},
            {0xE7F2FF,0xEBECFF,0x383953}, {0xE44545,0xCE394D,0xFF848C},
            {0xFFEAE8,0xFFE9E8,0x4E3036}, {0x7450CC,0x7242CA,0xBA9CFF},
            {0xF0EAFE,0xF3EDFF,0x403353}, {0x008A7B,0x007C70,0x65DBC5},
            {0xDFF7EF,0xDCF6F0,0x20433E}, {0xDC8900,0xC67900,0xFFBC51},
            {0xFFF3D8,0xFFF1D6,0x493921}, {0x656570,0x666776,0xBABCCA},
            {0x0072EE,0x514DD9,0xAFAEFF}, {0xD4E6FF,0xDBDFFF,0x494D78},
            {0x5355C7,0x564BCE,0xABA5FF}, {0xDC8800,0xC77600,0xFFBF55},
            {0x696A72,0x676979,0xABADBC}, {0x777982,0x737580,0xB8BACA},
            {0xE9EAF0,0xE9EBF3,0x393A44}, {0xC7C7CC,0xC7C7CF,0x5B5C66}
        };
        static readonly Dictionary<int,int> keys=new Dictionary<int,int>(),reverse=new Dictionary<int,int>();
        static Appearance(){
            for(int i=0;i<tones.GetLength(0);i++){
                keys[tones[i,0]]=i;
                reverse[tones[i,1]]=i;reverse[tones[i,2]]=i;
            }
            Dark=Read();
        }
        public static bool Dark{get;private set;}
        public static bool? Preview{get;set;}
        public static Color Surface{get{return Get(0xFFFFFF);}}
        public static Color Get(int key){
            int i;
            return Color.FromArgb(255,Color.FromArgb(keys.TryGetValue(key,out i)?tones[i,Dark?2:1]:key));
        }
        public static Color Match(Color c){
            int i;
            return reverse.TryGetValue(c.ToArgb()&0xFFFFFF,out i)?Get(tones[i,0]):c;
        }
        static bool Read(){
            if(Preview.HasValue)return Preview.Value;
            try {
                return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;
            }catch(Exception){return false;}
        }
        public static void Sync(){
            bool dark=Read();
            if(dark==Dark)return;
            Dark=dark;
            foreach(Form f in Application.OpenForms){
                var window=f as SkinForm;
                if(window!=null&&!window.IsDisposed)window.ApplySkin();
            }
        }
        public static void PaintTree(Control control){
            if(control is TextBoxBase || control is NumericUpDown || control is ComboBox){
                control.BackColor=Get(0xF3F4F8);
                control.ForeColor=Get(0x1C1C21);
                var box=control as TextBoxBase;
                if(box!=null&&box.BorderStyle!=BorderStyle.None)box.BorderStyle=BorderStyle.FixedSingle;
            }else{
                control.BackColor=Match(control.BackColor);
                control.ForeColor=Match(control.ForeColor);
            }
            foreach(Control child in control.Controls)PaintTree(child);
            control.Invalidate();
        }
    }

    internal class SkinForm : Form {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
        public SkinForm(){DoubleBuffered=true;}
        internal void ApplySkin(){
            if(!IsHandleCreated||IsDisposed)return;
            int dark=Appearance.Dark?1:0;
            try{
                if(DwmSetWindowAttribute(Handle,20,ref dark,4)!=0)DwmSetWindowAttribute(Handle,19,ref dark,4);
            }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
            SuspendLayout();
            try{Appearance.PaintTree(this);}finally{ResumeLayout(false);}
        }
        protected override void OnLoad(EventArgs e){
            Appearance.Sync();ApplySkin();
            // Keep every command reachable on small displays.
            var area=Screen.FromControl(this).WorkingArea;
            if(Height>area.Height||Width>area.Width){
                var content=ClientSize;
                AutoScroll=true;AutoScrollMinSize=content;
                Size=new Size(Math.Min(Width+SystemInformation.VerticalScrollBarWidth,area.Width),Math.Min(Height,area.Height));
                Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            }
            base.OnLoad(e);
        }
        protected override void OnActivated(EventArgs e){Appearance.Sync();base.OnActivated(e);}
        protected override void WndProc(ref Message m){
            base.WndProc(ref m);
            // Windows broadcasts WM_SETTINGCHANGE and WM_THEMECHANGED to top-level windows.
            if((m.Msg==0x1A || m.Msg==0x31A || m.Msg==0x15)&&IsHandleCreated&&!IsDisposed)
                BeginInvoke((Action)Appearance.Sync);
        }
    }

    internal sealed class MenuPalette : ProfessionalColorTable {
        public override Color ToolStripDropDownBackground{get{return Appearance.Surface;}}
        public override Color MenuBorder{get{return UI.C(0xE5E5EA);}}
        public override Color MenuItemSelected{get{return UI.C(0xE4EFFF);}}
        public override Color MenuItemBorder{get{return UI.C(0xE4EFFF);}}
        public override Color SeparatorDark{get{return UI.C(0xE5E5EA);}}
        public override Color SeparatorLight{get{return Appearance.Surface;}}
    }
}
