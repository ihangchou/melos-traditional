using System.Diagnostics;
using System.IO;
namespace AFMediaBar.Classes.Services;
internal static class AppleMusicPresence
{
    internal static bool FollowEnabled => File.Exists(Path.Combine(AppContext.BaseDirectory,"follow-apple-music.enabled"));
    internal static bool? Read()
    {
        try
        {
            using var self=Process.GetCurrentProcess();
            int session=self.SessionId;
            var processes=Process.GetProcessesByName("AppleMusic");
            bool unknown=false;
            try
            {
                foreach(var p in processes)
                {
                    try { if(!p.HasExited && p.SessionId==session)return true; }
                    catch(InvalidOperationException) { }
                    catch(System.ComponentModel.Win32Exception) { unknown=true; }
                }
                return unknown?null:false;
            }
            finally { foreach(var p in processes)p.Dispose(); }
        }
        catch { return null; }
    }
}
internal sealed class AppleMusicPresenceDebouncer(int samples=2)
{
    private bool? _stable,_candidate;
    private int _count;
    internal bool? Observe(bool? value)
    {
        if(!value.HasValue){_candidate=null;_count=0;return null;}
        if(_candidate==value)_count++;else{_candidate=value;_count=1;}
        if(_count<samples||_stable==value)return null;
        _stable=value;return value;
    }
}