using System.Diagnostics;
using AFMediaBar.Classes.Services;
internal static class Program
{
    private static readonly string LogFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AFMediaBar","logs","apple-music-follower.log");
    private static void Log(string message){try{Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);File.AppendAllText(LogFile,$"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}\n");}catch{}}
    static int Main(string[] args)
    {
        if(args.Contains("--self-test"))
        {
            var d=new AppleMusicPresenceDebouncer();
            return d.Observe(false)==null && d.Observe(false)==false && d.Observe(true)==null && d.Observe(true)==true && d.Observe(true)==null && d.Observe(false)==null && d.Observe(null)==null && d.Observe(false)==null && d.Observe(false)==false?0:1;
        }
        using var mutex=new Mutex(true,@"Local\MelosAppleMusicFollower",out bool created);
        if(!created)return 0;
        try
        {
            if(!AppleMusicPresence.FollowEnabled)return 0;
            if(File.Exists(LogFile)&&new FileInfo(LogFile).Length>65536)File.WriteAllText(LogFile,"");
            string exe=Path.Combine(AppContext.BaseDirectory,"AFMediaBar.exe");
            Log("Watcher started; awaiting Apple Music");
            var state=new AppleMusicPresenceDebouncer();
            while(AppleMusicPresence.FollowEnabled)
            {
                if(state.Observe(AppleMusicPresence.Read()) is bool opened)
                {
                    Log(opened?"Apple Music opened":"Apple Music closed");
                    if(opened && File.Exists(exe))
                    {
                        // Ignore the retained original install; launch only if no Melos instance is running.
                        var running=Process.GetProcessesByName("AFMediaBar");
                        bool exists;
                        try{using var self=Process.GetCurrentProcess();exists=running.Any(p=>{try{return !p.HasExited&&p.SessionId==self.SessionId;}catch{return false;}});}
                        finally{foreach(var p in running)p.Dispose();}
                        if(!exists){try{using var p=Process.Start(new ProcessStartInfo(exe,"--startup"){UseShellExecute=true,WorkingDirectory=AppContext.BaseDirectory});Log($"Started Melos PID {p?.Id}");}catch(Exception ex){Log($"Launch failed: {ex.Message}");}}
                    }
                }
                Thread.Sleep(750);
            }
            Log("Follower disabled");return 0;
        }
        catch(Exception ex){Log($"Watcher error: {ex.Message}");return 1;}
        finally{mutex.ReleaseMutex();}
    }
}