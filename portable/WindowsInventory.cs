using System.Management;
using System.DirectoryServices.AccountManagement;
using Microsoft.Win32;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Arpynet.Portable;
internal sealed class WindowsInventory:IInventoryRead
{
    public IReadOnlyList<Dictionary<string,string?>>? Read(string className,string fields,string ns="CIMV2")
    {
        try {
            using var query=new ManagementObjectSearcher(@"root\"+ns,"SELECT "+fields+" FROM "+className);
            query.Options.Timeout=TimeSpan.FromSeconds(5);
            using var rows=query.Get();
            var result=new List<Dictionary<string,string?>>();
            foreach(ManagementObject row in rows) {
                using(row) {
                    var map=new Dictionary<string,string?>();
                    foreach(var field in fields.Split(','))map[field]=Convert.ToString(row[field],CultureInfo.InvariantCulture);
                    result.Add(map);
                }
                if(result.Count==128)break;
            }
            return result;
        } catch(ManagementException){return null;}catch(UnauthorizedAccessException){return null;}catch(System.Runtime.InteropServices.COMException){return null;}catch(InvalidOperationException){return null;}
    }
    public long? UptimeMinutes=>Math.Min(100000000,Environment.TickCount64/60000);
    public bool? SecureBoot {
        get {try{return Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State","UEFISecureBootEnabled",null) switch {1=>true,0=>false,_=>null};}catch(UnauthorizedAccessException){return null;}catch(System.Security.SecurityException){return null;}}
    }
    public Account? CurrentAccount(bool joined)
    {
        var username=Environment.UserName;var domain=Environment.UserDomainName;
        if(string.IsNullOrWhiteSpace(username)||string.IsNullOrWhiteSpace(domain)||username.Length>64||domain.Length>64||username.Any(char.IsControl)||domain.Any(char.IsControl))return null;
        if(new[]{"SYSTEM","LOCAL SERVICE","NETWORK SERVICE"}.Contains(username,StringComparer.OrdinalIgnoreCase))return null;
        var fallback=new Account(domain,username,null,null,"windows_session");
        try {
            var lookup=Task.Run(()=>{
                using var current=UserPrincipal.Current;
                var display=current?.DisplayName?.Trim();
                if(string.IsNullOrWhiteSpace(display)||display.Length>160||display.Any(char.IsControl))return fallback;
                return new Account(domain,username,display,null,joined&&!domain.Equals(Environment.MachineName,StringComparison.OrdinalIgnoreCase)?"active_directory":"local_account");
            });
            return lookup.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
        } catch(TimeoutException){return fallback;}catch(PrincipalException){return fallback;}catch(UnauthorizedAccessException){return fallback;}catch(System.Runtime.InteropServices.COMException){return fallback;}catch(InvalidOperationException){return fallback;}
    }
    public (bool Available,IReadOnlyList<Software> Items) Software()
    {
        var catalog=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"Microsoft 365 Apps","Microsoft 365 Apps"},{"Microsoft Office","Microsoft Office"},{"Microsoft OneDrive","OneDrive"},{"Microsoft Teams","Teams"},{"FortiClient","FortiClient"},{"CrowdStrike","CrowdStrike"},{"Foxit PDF Editor","Foxit PDF Editor"},{"SAP GUI","SAP GUI"},{"Microsoft Power BI Desktop","Power BI Desktop"}};
        var result=new HashSet<Software>();bool available=false;
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}) {
            try {
                using var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view);
                using var uninstall=hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",false);
                if(uninstall==null)continue;available=true;
                foreach(var key in uninstall.GetSubKeyNames().Take(2048)) {
                    using var item=uninstall.OpenSubKey(key,false);
                    if(item?.GetValue("DisplayName") is not string name)continue;
                    var found=catalog.FirstOrDefault(x=>name.StartsWith(x.Key,StringComparison.OrdinalIgnoreCase));
                    if(found.Key==null)continue;
                    var version=item.GetValue("DisplayVersion") as string;
                    result.Add(new Software(found.Value,version!=null&&Regex.IsMatch(version,@"^[A-Za-z0-9. _+\-]{1,64}$")?version:null));
                }
            }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(System.IO.IOException){}
        }
        return (available,result.OrderBy(x=>x.product).ThenBy(x=>x.version).Take(32).ToArray());
    }
    // Only display metadata, no uninstall strings, locations, registry blobs or keys.
    public ApplicationSet Applications()
    {
        var rows=new HashSet<ApplicationInfo>();var remote=new HashSet<RemoteTool>();bool available=false,truncated=false;
        static string? SafeValue(string? s,int max){
            if(string.IsNullOrWhiteSpace(s)||s.Trim().Length>max||s.Any(char.IsControl)||Regex.IsMatch(s,@"\b[A-Z0-9]{5}(?:-[A-Z0-9]{5}){4}\b",RegexOptions.IgnoreCase))return null;
            return s.Trim();
        }
        foreach(var pair in new[]{(RegistryHive.LocalMachine,RegistryView.Registry64,"machine"),(RegistryHive.LocalMachine,RegistryView.Registry32,"machine"),(RegistryHive.CurrentUser,RegistryView.Registry64,"currentUser"),(RegistryHive.CurrentUser,RegistryView.Registry32,"currentUser")}){
            try{
                using var hive=RegistryKey.OpenBaseKey(pair.Item1,pair.Item2);
                using var uninstall=hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",false);
                if(uninstall==null)continue;
                available=true;
                var keys=uninstall.GetSubKeyNames();if(keys.Length>4096)truncated=true;
                foreach(var key in keys.Take(4096)){
                    try {
                        using var item=uninstall.OpenSubKey(key,false);
                        if(item==null||item.GetValue("SystemComponent") is int hidden&&hidden==1)continue;
                        var name=SafeValue(item.GetValue("DisplayName") as string,160);
                        if(name==null)continue;
                        var version=SafeValue(item.GetValue("DisplayVersion") as string,64);
                        var remoteProduct=new[]{"RustDesk","AnyDesk","TeamViewer"}.FirstOrDefault(x=>name.StartsWith(x,StringComparison.OrdinalIgnoreCase));
                        if(remoteProduct!=null){remote.Add(new RemoteTool(remoteProduct,version!=null&&Regex.IsMatch(version,@"^[A-Za-z0-9. _+\-]{1,64}$")?version:null));continue;}
                        if(new[]{"RustDesk","AnyDesk","TeamViewer"}.Any(x=>name.Contains(x,StringComparison.OrdinalIgnoreCase)))continue;
                        var publisher=SafeValue(item.GetValue("Publisher") as string,96);
                        var dt=SafeValue(item.GetValue("InstallDate") as string,8);
                        var date=dt!=null&&DateTime.TryParseExact(dt,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)?dt:null;
                        rows.Add(new ApplicationInfo(name,version,publisher,date,pair.Item3));
                        if(rows.Count>=4096){truncated=true;break;}
                    }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(System.IO.IOException){}
                }
            }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(System.IO.IOException){}
        }
        var unique=rows.OrderBy(x=>x.name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.version).ThenBy(x=>x.scope).ToArray();
        var result=new List<ApplicationInfo>();int bytes=0;
        foreach(var item in unique){
            int size=System.Text.Encoding.UTF8.GetByteCount(System.Text.Json.JsonSerializer.Serialize(item))+1;
            if(result.Count==512||bytes+size>150000){truncated=true;break;}
            result.Add(item);bytes+=size;
        }
        return new ApplicationSet(available,truncated,result,remote.OrderBy(x=>x.product).ThenBy(x=>x.version).Take(12).ToArray());
    }
}