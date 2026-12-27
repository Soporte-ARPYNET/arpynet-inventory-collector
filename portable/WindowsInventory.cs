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
}