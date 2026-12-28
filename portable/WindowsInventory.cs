using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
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
                    foreach(var field in fields.Split(',')){
                        var val=row[field];
                        if(className=="WmiMonitorID"&&(field is "ManufacturerName" or "ProductCodeID" or "SerialNumberID" or "UserFriendlyName")&&val is ushort[] codes)
                            map[field]=new string(codes.Take(128).TakeWhile(n=>n!=0).Where(n=>n>=32&&n<=126).Select(n=>(char)n).ToArray()).Trim();
                        else map[field]=Convert.ToString(val,CultureInfo.InvariantCulture);
                    }
                    result.Add(map);
                }
                if(result.Count==128)break;
            }
            return result;
        } catch(ManagementException){return null;}catch(UnauthorizedAccessException){return null;}catch(System.Runtime.InteropServices.COMException){return null;}catch(InvalidOperationException){return null;}
    }
    internal string? ReadOemProductKey(){
        // OEM firmware query; authorized local view or explicitly approved protected capture only.
        var rows=Read("SoftwareLicensingService","OA3xOriginalProductKey");
        var keys=(rows??[]).Select(r=>r.GetValueOrDefault("OA3xOriginalProductKey")).Where(k=>k!=null&&Regex.IsMatch(k,@"^[A-Z0-9]{5}(?:-[A-Z0-9]{5}){4}$",RegexOptions.IgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return keys.Length==1?keys[0]:null;
    }
    public IReadOnlyList<Dictionary<string,string?>>? BitLockerConversion(){
        try {
            using var q=new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftVolumeEncryption","SELECT DriveLetter FROM Win32_EncryptableVolume");
            q.Options.Timeout=TimeSpan.FromSeconds(5);using var rows=q.Get();
            var result=new List<Dictionary<string,string?>>();
            foreach(ManagementObject row in rows){using(row){
                var drive=Convert.ToString(row["DriveLetter"],CultureInfo.InvariantCulture);
                if(drive==null||!Regex.IsMatch(drive,"^[A-Z]:$"))continue;
                var item=new Dictionary<string,string?>{{"DriveLetter",drive},{"ConversionStatus",null},{"EncryptionPercentage",null}};
                try{using var input=row.GetMethodParameters("GetConversionStatus");input["PrecisionFactor"]=0u;using var output=row.InvokeMethod("GetConversionStatus",input,null);
                    if(output!=null&&Convert.ToUInt32(output["ReturnValue"],CultureInfo.InvariantCulture)==0){item["ConversionStatus"]=Convert.ToString(output["ConversionStatus"],CultureInfo.InvariantCulture);item["EncryptionPercentage"]=Convert.ToString(output["EncryptionPercentage"],CultureInfo.InvariantCulture);}
                }catch(ManagementException){}catch(UnauthorizedAccessException){}catch(System.Runtime.InteropServices.COMException){}catch(InvalidOperationException){}
                result.Add(item);if(result.Count>=16)break;
            }}
            return result;
        }catch(ManagementException){return null;}catch(UnauthorizedAccessException){return null;}catch(System.Runtime.InteropServices.COMException){return null;}catch(InvalidOperationException){return null;}
    }
    static string? Metadata(string? s,int max=160){
        if(string.IsNullOrWhiteSpace(s)||s.Trim().Length>max||s.Any(char.IsControl)||Regex.IsMatch(s,@"\b[A-Z0-9]{5}(?:-[A-Z0-9]{5}){4}\b",RegexOptions.IgnoreCase)||s.StartsWith(@"\\")||new[]{"RustDesk","AnyDesk","TeamViewer"}.Any(x=>s.Contains(x,StringComparison.OrdinalIgnoreCase)))return null;
        return s.Trim();
    }
    static string? Address(IPAddress a){
        if(a.AddressFamily!=AddressFamily.InterNetwork&&a.AddressFamily!=AddressFamily.InterNetworkV6)return null;
        if(IPAddress.IsLoopback(a)||a.Equals(IPAddress.Any)||a.Equals(IPAddress.IPv6Any))return null;
        return new IPAddress(a.GetAddressBytes()).ToString();
    }
    public LocalNetwork NetworkSettings(){
        NetworkInterface[] all;
        try{all=NetworkInterface.GetAllNetworkInterfaces();}catch(NetworkInformationException){return new(false,false,[]);}catch(PlatformNotSupportedException){return new(false,false,[]);}
        var result=new List<LocalNetworkInterface>();bool truncated=false;
        foreach(var nic in all.Where(x=>x.NetworkInterfaceType!=NetworkInterfaceType.Loopback)){
            var name=Metadata(nic.Name);var description=Metadata(nic.Description);
            if(name==null||new[]{"RustDesk","AnyDesk","TeamViewer"}.Any(x=>nic.Description.Contains(x,StringComparison.OrdinalIgnoreCase)))continue;
            if(result.Count>=32){truncated=true;break;}
            string? mac=null;double? speed=null;bool? dhcp=null;int? mtu=null;bool available=false;
            var addresses=new List<LocalAddress>();var gateways=new List<string>();var dns=new List<string>();
            try{var bytes=nic.GetPhysicalAddress().GetAddressBytes();if(bytes.Length==6&&bytes.Any(x=>x!=0))mac=string.Join(":",bytes.Select(x=>x.ToString("X2")));if(nic.Speed>=0&&nic.Speed<=10000000000000L)speed=Math.Round(nic.Speed/1000000d,2);}catch(NetworkInformationException){}
            try{
                var props=nic.GetIPProperties();
                foreach(var x in props.UnicastAddresses){var ip=Address(x.Address);if(ip==null)continue;if(addresses.Count>=24){truncated=true;break;}var prefix=x.PrefixLength;if(prefix>=0&&prefix<=(x.Address.AddressFamily==AddressFamily.InterNetwork?32:128))addresses.Add(new(ip,prefix));}
                foreach(var x in props.GatewayAddresses){var ip=Address(x.Address);if(ip==null||gateways.Contains(ip))continue;if(gateways.Count>=12){truncated=true;break;}gateways.Add(ip);}
                foreach(var x in props.DnsAddresses){var ip=Address(x);if(ip==null||dns.Contains(ip))continue;if(dns.Count>=12){truncated=true;break;}dns.Add(ip);}
                available=true;
                try{var ipv4=props.GetIPv4Properties();dhcp=ipv4?.IsDhcpEnabled;if(ipv4?.Mtu is int m&&m>0&&m<=1000000)mtu=m;}catch(NetworkInformationException){}catch(PlatformNotSupportedException){}
            }catch(NetworkInformationException){addresses.Clear();gateways.Clear();dns.Clear();}catch(PlatformNotSupportedException){addresses.Clear();gateways.Clear();dns.Clear();}
            result.Add(new(name,description,nic.NetworkInterfaceType.ToString(),nic.OperationalStatus.ToString(),mac,speed,available,dhcp,mtu,addresses.Distinct().ToArray(),gateways,dns));
        }
        return new(true,truncated,result);
    }
    public WindowsSettings WindowsConfiguration(){
        string? display=null,edition=null,type=null,zone=null;int? ubr=null;
        try{
            using var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion",false);
            display=Metadata(key?.GetValue("DisplayVersion") as string,32);
            edition=Metadata(key?.GetValue("EditionID") as string,64);
            type=Metadata(key?.GetValue("InstallationType") as string,64);
            if(key?.GetValue("UBR") is int n&&n>=0&&n<=1000000)ubr=n;
        }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(System.IO.IOException){}
        try{zone=Metadata(TimeZoneInfo.Local.Id,128);}catch(TimeZoneNotFoundException){}catch(InvalidTimeZoneException){}
        return new(display,edition,type,ubr,zone);
    }
    public bool? RebootPending(){
        try{
            using var cbs=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending",false);
            using var wu=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired",false);
            return cbs!=null||wu!=null;
        }catch(UnauthorizedAccessException){return null;}catch(System.Security.SecurityException){return null;}catch(System.IO.IOException){return null;}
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
        var rows=new HashSet<ApplicationInfo>();bool available=false,truncated=false;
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
                        if(new[]{"RustDesk","AnyDesk","TeamViewer"}.Any(x=>name.Contains(x,StringComparison.OrdinalIgnoreCase)))continue;
                        var version=SafeValue(item.GetValue("DisplayVersion") as string,64);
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
        return new ApplicationSet(available,truncated,result);
    }
}