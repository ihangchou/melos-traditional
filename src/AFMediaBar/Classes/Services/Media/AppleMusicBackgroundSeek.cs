using System.Runtime.InteropServices;
using AFMediaBar.Classes.Interop;
namespace AFMediaBar.Classes.Services;

// An accessibility provider may activate its owning window while processing a seek.
// Preserve only the verified Apple Music window's original presentation and yield
// immediately if new user input indicates that the user intentionally switched apps.
internal static class AppleMusicBackgroundSeek
{
    const int ExtendedStyle=-20, Layered=0x80000, NoActivate=0x08000000;
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(nint hwnd,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint hwnd,int command);
    [DllImport("user32.dll")] static extern bool LockSetForegroundWindow(uint code);
    [DllImport("user32.dll")] static extern bool IsWindow(nint hwnd);
    [StructLayout(LayoutKind.Sequential)] struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hwnd,out Rect rect);
    static bool PointerStillOverMelos(nint hwnd) => BackgroundPlayerWindow.Owns(hwnd,Environment.ProcessId)
        && GetCursorPos(out var p) && GetWindowRect(hwnd,out var r)
        && p.X>=r.Left && p.X<r.Right && p.Y>=r.Top && p.Y<r.Bottom;
    static uint? LastInput()
    {
        var info=new NativeMethods.LastInputInfo {Size=(uint)Marshal.SizeOf<NativeMethods.LastInputInfo>()};
        return NativeMethods.GetLastInputInfo(ref info)?info.Time:null;
    }
    internal static bool ShouldRestore(bool wasForeground,bool isForeground,bool wasHidden,bool isRestored,bool newInput)
        => !wasForeground && !newInput && (isForeground || wasHidden && isRestored);
    internal static bool TryRun(nint hwnd,int pid,Func<bool> seek)
    {
        bool Owns()=>BackgroundPlayerWindow.Owns(hwnd,pid);
        if(!Owns())return false;
        nint foreground=NativeMethods.GetForegroundWindow();
        bool wasForeground=foreground==hwnd || BackgroundPlayerWindow.Owns(foreground,pid);
        bool visible=NativeMethods.IsWindowVisible(hwnd),minimized=NativeMethods.IsIconic(hwnd),hidden=!visible||minimized;
        if(wasForeground && !hidden)return seek();
        uint? input=LastInput();int added=0;bool locked=false, dispatched=false;
        try
        {
            int prior=NativeMethods.GetWindowLong(hwnd,ExtendedStyle);
            if(hidden && (prior&Layered)!=0)return false;
            added=(NoActivate|(hidden?Layered:0))&~prior;
            if(added!=0)
            {
                NativeMethods.SetWindowLong(hwnd,ExtendedStyle,prior|added);
                if(!Owns() || (NativeMethods.GetWindowLong(hwnd,ExtendedStyle)&added)!=added)return false;
            }
            if(hidden && !SetLayeredWindowAttributes(hwnd,0,0,2))return false;
            // Only the existing foreground process can successfully acquire this short lock.
            if(BackgroundPlayerWindow.Owns(foreground,Environment.ProcessId))locked=LockSetForegroundWindow(1);
            if(!Owns())return false;
            dispatched=seek();
            // Allow delayed provider activation to settle while the invisible/minimized window is shielded.
            if(dispatched)Thread.Sleep(220);
            return dispatched;
        }
        finally
        {
            try
            {
                if(Owns())
                {
                    bool currentForeground=BackgroundPlayerWindow.Owns(NativeMethods.GetForegroundWindow(),pid);
                    bool restored=NativeMethods.IsWindowVisible(hwnd)&&!NativeMethods.IsIconic(hwnd);
                    bool newInput=(!input.HasValue || LastInput()!=input) && !PointerStillOverMelos(foreground);
                    bool restore=ShouldRestore(wasForeground,currentForeground,hidden,restored,newInput);
                    if(restore && hidden && restored)
                    {
                        ShowWindowAsync(hwnd,visible?7:0);
                        for(int i=0;i<12 && Owns() && NativeMethods.IsWindowVisible(hwnd)&&!NativeMethods.IsIconic(hwnd);i++)Thread.Sleep(15);
                    }
                    if(locked){LockSetForegroundWindow(2);locked=false;}
                    if(restore && currentForeground && foreground!=0 && IsWindow(foreground) &&
                        BackgroundPlayerWindow.Owns(NativeMethods.GetForegroundWindow(),pid))
                        NativeMethods.SetForegroundWindow(foreground);
                    AppLogService.Current?.Info("Transport",$"Apple Music background seek sent={dispatched} hidden={hidden} activation={currentForeground} restored={restore} userInput={newInput}");
                }
            }
            finally
            {
                if(locked)LockSetForegroundWindow(2);
                if(added!=0 && Owns())NativeMethods.SetWindowLong(hwnd,ExtendedStyle,NativeMethods.GetWindowLong(hwnd,ExtendedStyle)&~added);
            }
        }
    }
}