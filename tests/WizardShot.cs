using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
class WizardShot {
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds {public int left,top,right,bottom;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Bounds bounds);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static int Main(string[] args){
        SetProcessDPIAware();
        var h=new IntPtr(long.Parse(args[0]));
        uint pid;
        GetWindowThreadProcessId(h,out pid);
        var proc=System.Diagnostics.Process.GetProcessById((int)pid);
        if(proc.ProcessName!="EimeWizardPreview")return 2;
        Thread.Sleep(950);
        Bounds b;
        if(!GetWindowRect(h,out b))return 3;
        using(var bm=new Bitmap(b.right-b.left,b.bottom-b.top,PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(bm)){
                var dc=g.GetHdc();
                if(!PrintWindow(h,dc,2))return 4;
                g.ReleaseHdc(dc);
            }
            bm.Save(args[1],ImageFormat.Png);
        }
        PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero);
        return 0;
    }
}
