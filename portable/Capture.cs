using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Arpynet.Portable;
public sealed record Account(string domain,string username,string? displayName,object? sid,string source);
public sealed record Software(string product,string? version);
public sealed record ApplicationInfo(string name,string? version,string? publisher,string? installDate,string scope);
public sealed record ApplicationSet(bool available,bool truncated,IReadOnlyList<ApplicationInfo> items);
public sealed record LocalAddress(string address,int prefixLength);
public sealed record LocalNetworkInterface(string name,string? description,string type,string status,string? mac,double? speedMbps,bool configurationAvailable,bool? dhcpEnabled,int? mtu,IReadOnlyList<LocalAddress> addresses,IReadOnlyList<string> gateways,IReadOnlyList<string> dnsServers);
public sealed record LocalNetwork(bool available,bool truncated,IReadOnlyList<LocalNetworkInterface> interfaces);
public sealed record WindowsSettings(string? displayVersion,string? editionId,string? installationType,int? updateBuildRevision,string? timeZone);
public interface IInventoryRead
{
    IReadOnlyList<Dictionary<string,string?>>? Read(string className,string fields,string ns="CIMV2");
    (bool Available, IReadOnlyList<Software> Items) Software();
    ApplicationSet Applications();
    LocalNetwork NetworkSettings();
    WindowsSettings WindowsConfiguration();
    bool? RebootPending();
    IReadOnlyList<Dictionary<string,string?>>? BitLockerConversion();
    Account? CurrentAccount(bool joined);
    long? UptimeMinutes { get; }
    bool? SecureBoot { get; }
}
public static class Capture
{
    public const string Version="1.1.3-portable";
    static string? Clean(string? s,int max=160) => string.IsNullOrWhiteSpace(s)||s.Trim().Length>max||s.Any(char.IsControl)?null:s.Trim();
    static string? Serial(string? s) {
        s=Clean(s); if(s is null)return null;
        var key=Regex.Replace(s.ToUpperInvariant(),"[^A-Z0-9]","");
        return key.Length==0||new[]{"DEFAULTSTRING","TOBEFILLEDBYOEM","SYSTEMSERIALNUMBER","NOTSPECIFIED","NOTAPPLICABLE","UNKNOWN","NONE","NA","OEM","SERIALNUMBER","123456789","0123456789","SINSERIE","NOAPLICA"}.Contains(key)||key.All(c=>c=='0')||key.All(c=>c=='F')?null:s;
    }
    static string? Uuid(string? s)=>Guid.TryParse(s,out var g)&&g!=Guid.Empty&&g!=Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff")?g.ToString("D"):null;
    static string? Val(Dictionary<string,string?>? row,string key,int max=160)=>row!=null&&row.TryGetValue(key,out var v)?Clean(v,max):null;
    static double? Num(Dictionary<string,string?>? row,string key,double max,double factor=1) =>
        double.TryParse(Val(row,key),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)&&n>=0&&n/factor<=max?Math.Round(n/factor,2):null;
    static int? Int(Dictionary<string,string?>? row,string key,int max)=>int.TryParse(Val(row,key),NumberStyles.Integer,CultureInfo.InvariantCulture,out var n)&&n>=0&&n<=max?n:null;
    static bool? Flag(Dictionary<string,string?>? row,string key)=>Val(row,key)?.ToLowerInvariant() switch {"true" or "1"=>true,"false" or "0"=>false,_=>null};
    static string? Date(Dictionary<string,string?>? row,string key)=>Val(row,key) is string s&&Regex.IsMatch(s,@"^\d{14}\.\d{6}[+-]\d{3}$")?s:null;
    static double? Percent(double? part,double? total)=>part is double p&&total is double t&&t>0&&p>=0&&p<=t?Math.Round(p/t*100,2):null;
    static string? Drive(string? value)=>value is string s&&Regex.IsMatch(s,"^[A-Z]:$")?s:null;
    static bool RemoteLabel(string? value)=>value!=null&&new[]{"RustDesk","AnyDesk","TeamViewer"}.Any(n=>value.Contains(n,StringComparison.OrdinalIgnoreCase));
    static string? Safe(string? value,int max=160) {
        var text=Clean(value,max);
        return text is not null&&!Regex.IsMatch(text,@"(?:[A-Z0-9]{5}-){4}[A-Z0-9]{5}",RegexOptions.IgnoreCase)&&!RemoteLabel(text)&&!text.StartsWith(@"\\")?text:null;
    }
    static string? Channel(string? value) {
        var d=value?.ToUpperInvariant()??"";
        foreach(var (marker,label) in new[]{("VOLUME_KMSCLIENT","VOLUME_KMSCLIENT"),("VOLUME_MAK","VOLUME_MAK"),("OEM_DM","OEM_DM"),("OEM_COA","OEM_COA"),("OEM_SLP","OEM_SLP"),("RETAIL","RETAIL"),("TIMEBASED","TIMEBASED")})if(d.Contains(marker,StringComparison.Ordinal))return label;
        return null;
    }
    static object EquipmentProfile(IInventoryRead source) {
        var cpu=source.Read("Win32_Processor","MaxClockSpeed,SocketDesignation,L2CacheSize,L3CacheSize")?.FirstOrDefault();
        var bios=source.Read("Win32_BIOS","Manufacturer,SMBIOSMajorVersion,SMBIOSMinorVersion")?.FirstOrDefault();
        var mem=source.Read("Win32_PhysicalMemoryArray","MaxCapacityEx,MemoryDevices")?.FirstOrDefault();
        var os=source.Read("Win32_OperatingSystem","SerialNumber,OSLanguage,ProductType,OSArchitecture")?.FirstOrDefault();
        var gpu=source.Read("Win32_VideoController","Name,DriverVersion,DriverDate,VideoProcessor,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate");
        var audio=source.Read("Win32_SoundDevice","Name,Manufacturer,Status");
        var batteries=source.Read("Win32_Battery","Name,Chemistry,DesignVoltage,Status");
        var productId=Val(os,"SerialNumber",32);
        return new {
            cpuMaxMHz=Int(cpu,"MaxClockSpeed",100000),cpuSocket=Safe(Val(cpu,"SocketDesignation")),cpuL2KiB=Int(cpu,"L2CacheSize",100000000),cpuL3KiB=Int(cpu,"L3CacheSize",100000000),
            biosVendor=Safe(Val(bios,"Manufacturer")),smbiosMajor=Int(bios,"SMBIOSMajorVersion",255),smbiosMinor=Int(bios,"SMBIOSMinorVersion",255),
            maximumRamGiB=Num(mem,"MaxCapacityEx",65536,1024*1024) is double ex&&ex>0?(double?)ex:null,memorySockets=Int(mem,"MemoryDevices",128),
            windowsProductId=productId!=null&&Regex.IsMatch(productId,@"^[0-9]{5}-[0-9]{5}-[0-9]{5}-[A-Z0-9]{5}$",RegexOptions.IgnoreCase)?productId:null,
            osLanguage=Int(os,"OSLanguage",65535),osProductType=Int(os,"ProductType",3),osArchitecture=Safe(Val(os,"OSArchitecture",64)),
            graphics=gpu?.Select(x=>new{name=Safe(Val(x,"Name")),driverVersion=Safe(Val(x,"DriverVersion",64)),driverDate=Date(x,"DriverDate"),processor=Safe(Val(x,"VideoProcessor")),width=Int(x,"CurrentHorizontalResolution",32768),height=Int(x,"CurrentVerticalResolution",32768),refreshHz=Int(x,"CurrentRefreshRate",2000)}).Where(x=>x.name!=null).Distinct().Take(8).ToArray(),
            audio=audio?.Select(x=>new{name=Safe(Val(x,"Name")),manufacturer=Safe(Val(x,"Manufacturer")),status=Safe(Val(x,"Status",32))}).Where(x=>x.name!=null).Distinct().Take(16).ToArray(),
            batteries=batteries?.Select(x=>new{name=Safe(Val(x,"Name")),chemistry=Int(x,"Chemistry",255),designMilliVolts=Int(x,"DesignVoltage",100000),status=Safe(Val(x,"Status",32))}).Where(x=>x.name!=null).Distinct().Take(8).ToArray()
        };
    }
    static object LocalDeviceProfile(IInventoryRead source) {
        const string classes="PNPClass='Camera' OR PNPClass='Image' OR PNPClass='Bluetooth' OR PNPClass='Keyboard' OR PNPClass='Mouse' OR PNPClass='USB' OR PNPClass='Biometric' OR PNPClass='HIDClass'";
        const string driverClasses="DeviceClass='CAMERA' OR DeviceClass='IMAGE' OR DeviceClass='BLUETOOTH' OR DeviceClass='KEYBOARD' OR DeviceClass='MOUSE' OR DeviceClass='DISPLAY' OR DeviceClass='NET' OR DeviceClass='MEDIA' OR DeviceClass='USB' OR DeviceClass='BIOMETRIC' OR DeviceClass='HIDCLASS'";
        var devices=source.Read("Win32_PnPEntity WHERE "+classes,"Name,Manufacturer,PNPClass,Status,ConfigManagerErrorCode");
        var drivers=source.Read("Win32_PnPSignedDriver WHERE "+driverClasses,"DeviceName,Manufacturer,DeviceClass,DriverVersion,DriverDate,IsSigned");
        var monitors=source.Read("WmiMonitorID","Active,ManufacturerName,ProductCodeID,SerialNumberID,UserFriendlyName,YearOfManufacture,WeekOfManufacture","wmi");
        string? Metadata(string? s,int max=160)=>Safe(s,max) is string x&&!new[]{"RustDesk","AnyDesk","TeamViewer"}.Any(n=>x.Contains(n,StringComparison.OrdinalIgnoreCase))&&!x.StartsWith(@"\\")?x:null;
        string? Kind(string? s)=>s?.ToLowerInvariant() switch {"camera"=>"camera","image"=>"image","bluetooth"=>"bluetooth","keyboard"=>"keyboard","mouse"=>"mouse","usb"=>"usb","biometric"=>"biometric","hidclass"=>"hid","display"=>"display","net"=>"network","media"=>"audio",_=>null};
        return new {
            deviceQueryAvailable=devices!=null,devicesTruncated=(devices?.Count??0)>96,devices=(devices??[]).Select(x=>new{name=Metadata(Val(x,"Name")),manufacturer=Metadata(Val(x,"Manufacturer")),category=Kind(Val(x,"PNPClass")),status=Metadata(Val(x,"Status",32)),errorCode=Int(x,"ConfigManagerErrorCode",255)}).Where(x=>x.name!=null&&x.category!=null).Distinct().Take(96).ToArray(),
            driverQueryAvailable=drivers!=null,driversTruncated=(drivers?.Count??0)>96,drivers=(drivers??[]).Select(x=>new{name=Metadata(Val(x,"DeviceName")),manufacturer=Metadata(Val(x,"Manufacturer")),category=Kind(Val(x,"DeviceClass")),version=Metadata(Val(x,"DriverVersion",64)),date=Date(x,"DriverDate"),signed=Flag(x,"IsSigned")}).Where(x=>x.name!=null&&x.category!=null).Distinct().Take(96).ToArray(),
            monitorIdentityAvailable=monitors!=null,monitorIdentities=(monitors??[]).Where(x=>Flag(x,"Active")==true).Select(x=>new{name=Metadata(Val(x,"UserFriendlyName")),manufacturer=Metadata(Val(x,"ManufacturerName",32)),modelCode=Metadata(Val(x,"ProductCodeID",64)),serial=Metadata(Serial(Val(x,"SerialNumberID")),64),year=Int(x,"YearOfManufacture",2100),week=Int(x,"WeekOfManufacture",53)}).Where(x=>x.name!=null||x.modelCode!=null||x.serial!=null).Distinct().Take(16).ToArray()
        };
    }
    static object MaintenanceProfile(IInventoryRead source,double? batteryHealth) {
        const string storageNs=@"Microsoft\Windows\Storage";
        var disks=source.Read("MSFT_PhysicalDisk","DeviceId,FriendlyName,FirmwareVersion,BusType,HealthStatus,Size",storageNs);
        var counters=source.Read("MSFT_StorageReliabilityCounter","DeviceId,Temperature,TemperatureMax,Wear,PowerOnHours,ReadErrorsUncorrected,WriteErrorsUncorrected",storageNs);
        var logicalDisks=source.Read("MSFT_Disk","Number,BusType,PartitionStyle,IsBoot,IsSystem",storageNs);
        var partitions=source.Read("MSFT_Partition","DiskNumber,PartitionNumber,Size,DriveLetter,IsBoot,IsSystem",storageNs);
        var ram=source.Read("Win32_PhysicalMemory","DeviceLocator,FormFactor,Speed,ConfiguredVoltage,SMBIOSMemoryType,Capacity");
        var cpus=source.Read("Win32_Processor","Name,Manufacturer,CurrentClockSpeed,MaxClockSpeed");
        var gpus=source.Read("Win32_VideoController","Name,AdapterRAM");
        var firewall=source.Read("MSFT_NetFirewallProfile","Name,Enabled","StandardCimv2");
        var tpm=source.Read("Win32_Tpm","SpecVersion",@"CIMV2\Security\MicrosoftTpm")?.FirstOrDefault();
        var defender=source.Read("MSFT_MpComputerStatus","AntivirusSignatureVersion,AntivirusSignatureAge,AntivirusSignatureLastUpdated",@"Microsoft\Windows\Defender")?.FirstOrDefault();
        var updates=source.Read("Win32_QuickFixEngineering","HotFixID,InstalledOn");
        var printers=source.Read("Win32_Printer WHERE Local=True AND Network=False","Name,Default,PrinterStatus,WorkOffline");
        var monitors=source.Read("WmiMonitorBasicDisplayParams","Active,MaxHorizontalImageSize,MaxVerticalImageSize","wmi");
        var dhcp=source.Read("Win32_NetworkAdapterConfiguration WHERE IPEnabled=True","Description,DHCPEnabled,DHCPLeaseObtained,DHCPLeaseExpires");
        string? Meta(string? s,int max=160)=>Safe(s,max) is string x&&!new[]{"RustDesk","AnyDesk","TeamViewer"}.Any(n=>x.Contains(n,StringComparison.OrdinalIgnoreCase))&&!x.StartsWith(@"\\")?x:null;
        string? Id(Dictionary<string,string?> x)=>Val(x,"DeviceId",16) is string s&&Regex.IsMatch(s,@"^[0-9]{1,10}$")?s:null;
        var internalDisks=(disks??[]).Where(x=>Int(x,"BusType",255) is int bus&&bus!=7&&bus!=0&&Id(x)!=null).Take(16).ToArray();
        var diskNumbers=(logicalDisks??[]).Where(x=>Int(x,"BusType",255) is int bus&&bus!=7&&bus!=0).Select(x=>Int(x,"Number",100000)).OfType<int>().ToHashSet();
        var storage=internalDisks.Select(x=>new {deviceId=Id(x)!,name=Meta(Val(x,"FriendlyName")),firmware=Meta(Val(x,"FirmwareVersion",64)),busType=Int(x,"BusType",255),healthStatus=Int(x,"HealthStatus",255),sizeGiB=Num(x,"Size",1e7,1073741824)}).Take(16).ToArray();
        var reportedCounters=(counters??[]).Where(x=>Id(x) is string id&&internalDisks.Count(d=>Id(d)==id)==1&&(counters??[]).Count(r=>Id(r)==id)==1).Select(x=>new {deviceId=Id(x)!,temperatureC=Int(x,"Temperature",254) is int temp&&temp>0?(int?)temp:null,maximumTemperatureC=Int(x,"TemperatureMax",254) is int max&&max>0?(int?)max:null,wearPercent=Int(x,"Wear",100),powerOnHours=Int(x,"PowerOnHours",1000000),readErrorsUncorrected=Num(x,"ReadErrorsUncorrected",1e12),writeErrorsUncorrected=Num(x,"WriteErrorsUncorrected",1e12)}).Take(16).ToArray();
        string? Installed(string? s){if(string.IsNullOrWhiteSpace(s))return null;if(DateTime.TryParse(s,CultureInfo.CurrentCulture,DateTimeStyles.AllowWhiteSpaces,out var d)||DateTime.TryParse(s,CultureInfo.InvariantCulture,DateTimeStyles.AllowWhiteSpaces,out d))return d.Year>=1990&&d.Year<=2100?d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture):null;return null;}
        return new {
            storageAvailable=disks!=null,storage,
            reliabilityAvailable=counters!=null&&disks!=null,reliability=reportedCounters,
            partitionsAvailable=partitions!=null&&logicalDisks!=null,partitions=(partitions??[]).Where(x=>Int(x,"DiskNumber",100000) is int n&&diskNumbers.Contains(n)).Select(x=>new{diskNumber=Int(x,"DiskNumber",100000),partitionNumber=Int(x,"PartitionNumber",100000),sizeGiB=Num(x,"Size",1e7,1073741824),drive=Val(x,"DriveLetter",1) is string l&&Regex.IsMatch(l,"^[A-Z]$")?l+":":null,boot=Flag(x,"IsBoot"),system=Flag(x,"IsSystem")}).Where(x=>x.partitionNumber!=null).Take(64).ToArray(),
            memory=(ram??[]).Select(x=>new{locator=Meta(Val(x,"DeviceLocator")),formFactor=Int(x,"FormFactor",255),nominalSpeed=Int(x,"Speed",100000),voltageMv=Int(x,"ConfiguredVoltage",100000),memoryType=Int(x,"SMBIOSMemoryType",255),capacityGiB=Num(x,"Capacity",8192,1073741824)}).Where(x=>x.capacityGiB>0).Take(32).ToArray(),memoryAvailable=ram!=null,
            processors=(cpus??[]).Select(x=>new{name=Meta(Val(x,"Name")),manufacturer=Meta(Val(x,"Manufacturer")),currentMHz=Int(x,"CurrentClockSpeed",100000),maxMHz=Int(x,"MaxClockSpeed",100000)}).Where(x=>x.name!=null).Take(16).ToArray(),processorsAvailable=cpus!=null,
            graphicsMemory=(gpus??[]).Select(x=>new{name=Meta(Val(x,"Name")),reportedMiB=Num(x,"AdapterRAM",65536,1048576)}).Where(x=>x.name!=null).Take(8).ToArray(),graphicsMemoryAvailable=gpus!=null,
            batteryHealthPercent=batteryHealth,
            firewallAvailable=firewall!=null,firewall=(firewall??[]).Select(x=>new{profile=Val(x,"Name")?.ToLowerInvariant(),enabled=Flag(x,"Enabled")}).Where(x=>x.profile is "domain" or "private" or "public").Distinct().Take(3).ToArray(),
            tpmSpecVersion=Meta(Val(tpm,"SpecVersion",64)),defenderSignatureVersion=Meta(Val(defender,"AntivirusSignatureVersion",64)),defenderSignatureAgeDays=Int(defender,"AntivirusSignatureAge",100000),defenderSignatureUpdated=Date(defender,"AntivirusSignatureLastUpdated"),
            rebootPending=source.RebootPending(),updatesAvailable=updates!=null,updates=(updates??[]).Select(x=>new{kb=Val(x,"HotFixID",16)?.ToUpperInvariant(),installedOn=Installed(Val(x,"InstalledOn",64))}).Where(x=>x.kb!=null&&Regex.IsMatch(x.kb,@"^KB\d{4,10}$")).Distinct().Take(128).ToArray(),
            printersAvailable=printers!=null,printers=(printers??[]).Select(x=>new{name=Meta(Val(x,"Name")),isDefault=Flag(x,"Default"),status=Int(x,"PrinterStatus",255),offline=Flag(x,"WorkOffline")}).Where(x=>x.name!=null).Take(32).ToArray(),
            monitorDimensionsAvailable=monitors!=null,monitorDimensions=(monitors??[]).Where(x=>Flag(x,"Active")==true).Select(x=>new{widthCm=Int(x,"MaxHorizontalImageSize",255),heightCm=Int(x,"MaxVerticalImageSize",255)}).Where(x=>x.widthCm>0&&x.heightCm>0).Take(16).ToArray(),
            dhcpAvailable=dhcp!=null,dhcp=(dhcp??[]).Select(x=>new{name=Meta(Val(x,"Description")),enabled=Flag(x,"DHCPEnabled"),leaseObtained=Date(x,"DHCPLeaseObtained"),leaseExpires=Date(x,"DHCPLeaseExpires")}).Where(x=>x.name!=null).Take(32).ToArray()
        };
    }
    static object AdvancedDiagnostics(IInventoryRead source) {
        const string storageNs=@"Microsoft\Windows\Storage";
        var thermal=source.Read("MSAcpi_ThermalZoneTemperature","InstanceName,CurrentTemperature,Active","wmi");
        var disks=source.Read("MSFT_PhysicalDisk","DeviceId,BusType",storageNs);
        var smart=source.Read("MSFT_StorageReliabilityCounter","DeviceId,ReadErrorsTotal,ReadErrorsCorrected,WriteErrorsTotal,WriteErrorsCorrected,StartStopCycleCount,StartStopCycleCountMax,LoadUnloadCycleCount,LoadUnloadCycleCountMax,ReadLatencyMax,WriteLatencyMax,FlushLatencyMax",storageNs);
        var bl=source.BitLockerConversion();
        string? DeviceId(Dictionary<string,string?> x)=>Val(x,"DeviceId",16) is string v&&Regex.IsMatch(v,@"^[0-9]{1,10}$")?v:null;
        var ids=(disks??[]).Where(x=>Int(x,"BusType",255) is int b&&b!=0&&b!=7&&DeviceId(x)!=null).GroupBy(x=>DeviceId(x)).Where(g=>g.Count()==1).Select(g=>g.Key).Take(16).ToHashSet();
        double? Temperature(Dictionary<string,string?> x)=>Num(x,"CurrentTemperature",5000) is double k&&k/10-273.15>=-40&&k/10-273.15<=150?Math.Round(k/10-273.15,1):null;
        return new {
            thermalZonesAvailable=thermal!=null,
            thermalZones=(thermal??[]).Where(x=>Flag(x,"Active")!=false&&Temperature(x)!=null).Select((x,i)=>new{zone=i+1,temperatureC=Temperature(x),source="acpi_thermal_zone"}).Take(16).ToArray(),
            smartAvailable=smart!=null&&disks!=null,
            smart=(smart??[]).Where(x=>ids.Contains(DeviceId(x))&&(smart??[]).Count(r=>DeviceId(r)==DeviceId(x))==1).Select(x=>new{deviceId=DeviceId(x),readErrorsTotal=Num(x,"ReadErrorsTotal",1e15),readErrorsCorrected=Num(x,"ReadErrorsCorrected",1e15),writeErrorsTotal=Num(x,"WriteErrorsTotal",1e15),writeErrorsCorrected=Num(x,"WriteErrorsCorrected",1e15),startStopCycles=Num(x,"StartStopCycleCount",1e10),startStopCyclesMax=Num(x,"StartStopCycleCountMax",1e10),loadUnloadCycles=Num(x,"LoadUnloadCycleCount",1e10),loadUnloadCyclesMax=Num(x,"LoadUnloadCycleCountMax",1e10),readLatencyMaxMs=Num(x,"ReadLatencyMax",1e12),writeLatencyMaxMs=Num(x,"WriteLatencyMax",1e12),flushLatencyMaxMs=Num(x,"FlushLatencyMax",1e12)}).Take(16).ToArray(),
            bitlockerConversionAvailable=bl!=null,
            bitlockerConversion=(bl??[]).Where(x=>Drive(Val(x,"DriveLetter"))!=null).Select(x=>new{drive=Drive(Val(x,"DriveLetter")),conversionStatus=Int(x,"ConversionStatus",5),encryptionPercent=Int(x,"EncryptionPercentage",100)}).Take(16).ToArray()
        };
    }
    static object Details(IInventoryRead source,double? batteryHealth)
    {
        var installed=source.Applications();
        var licenses=source.Read("SoftwareLicensingProduct WHERE PartialProductKey IS NOT NULL","Name,ApplicationID,LicenseStatus,PartialProductKey,Description,GracePeriodRemaining")??source.Read("SoftwareLicensingProduct WHERE PartialProductKey IS NOT NULL","Name,ApplicationID,LicenseStatus,PartialProductKey");
        if(!(licenses??[]).Any(x=>Val(x,"ApplicationID")?.Equals("55c92734-d682-4d71-983e-d6ec3f16059f",StringComparison.OrdinalIgnoreCase)==true)){
            var active=source.Read("SoftwareLicensingProduct WHERE ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND LicenseStatus=1","Name,ApplicationID,LicenseStatus,PartialProductKey,Description,GracePeriodRemaining");
            if(active!=null)licenses=(licenses??[]).Concat(active).ToArray();
        }
        var office=source.Read("OfficeSoftwareProtectionProduct WHERE PartialProductKey IS NOT NULL","Name,LicenseStatus,PartialProductKey,Description,GracePeriodRemaining")??source.Read("OfficeSoftwareProtectionProduct WHERE PartialProductKey IS NOT NULL","Name,LicenseStatus,PartialProductKey");
        var network=source.Read("Win32_NetworkAdapter WHERE PhysicalAdapter=True","Name,Manufacturer,NetEnabled,Speed");
        var monitors=source.Read("Win32_DesktopMonitor","Name,MonitorManufacturer,ScreenWidth,ScreenHeight");
        var printers=source.Read("Win32_Printer WHERE Local=True AND Network=False","Name,DriverName,Local,Network");
        var updates=source.Read("Win32_QuickFixEngineering","HotFixID");
        var licRows=(licenses??[]).Select(x=>(x,product:Val(x,"ApplicationID")?.ToLowerInvariant() switch {
            "55c92734-d682-4d71-983e-d6ec3f16059f"=>"Windows",
            "0ff1ce15-a989-479d-af46-f275c6370663"=>"Office",_=>null})).Concat((office??[]).Select(x=>(x,product:(string?)"Office")));
        var lic=licRows.Where(v=>v.product!=null).Select(v=>new {
            product=v.product,name=Safe(Val(v.x,"Name")),status=Int(v.x,"LicenseStatus",6),channel=Channel(Val(v.x,"Description",512)),graceMinutes=Int(v.x,"GracePeriodRemaining",5256000),
            keySuffix=Val(v.x,"PartialProductKey",5) is string k&&Regex.IsMatch(k,"^[A-Z0-9]{5}$",RegexOptions.IgnoreCase)?k.ToUpperInvariant():null
        }).Where(v=>v.name!=null&&(v.keySuffix!=null||v.status==1)).Distinct().Take(32).ToArray();
        return new {
            applicationsAvailable=installed.available,applicationsTruncated=installed.truncated,applications=installed.items,
            licensesAvailable=licenses!=null||office!=null,licenses=lic,
            equipmentProfile=EquipmentProfile(source),networkConfig=source.NetworkSettings(),windowsConfiguration=source.WindowsConfiguration(),localDeviceProfile=LocalDeviceProfile(source),maintenanceProfile=MaintenanceProfile(source,batteryHealth),advancedDiagnostics=AdvancedDiagnostics(source),
            networkAvailable=network!=null,networkAdapters=(network??[]).Select(x=>new {name=Safe(Val(x,"Name")),manufacturer=Safe(Val(x,"Manufacturer")),enabled=Flag(x,"NetEnabled"),speedMbps=Num(x,"Speed",10000000,1000000)}).Where(x=>x.name!=null).Distinct().Take(32),
            monitorsAvailable=monitors!=null,monitors=(monitors??[]).Select(x=>new {name=Safe(Val(x,"Name")),manufacturer=Safe(Val(x,"MonitorManufacturer")),width=Int(x,"ScreenWidth",32768),height=Int(x,"ScreenHeight",32768)}).Where(x=>x.name!=null).Distinct().Take(16),
            printersAvailable=printers!=null,printers=(printers??[]).Where(x=>Flag(x,"Local")==true&&Flag(x,"Network")==false&&!RemoteLabel(Val(x,"Name"))&&!RemoteLabel(Val(x,"DriverName"))).Select(x=>new {name=Safe(Val(x,"Name")),driver=Safe(Val(x,"DriverName"))}).Where(x=>x.name!=null&&!x.name.StartsWith(@"\\")).Distinct().Take(32),
            updatesAvailable=updates!=null,updates=(updates??[]).Select(x=>Val(x,"HotFixID",16)).OfType<string>().Where(x=>Regex.IsMatch(x,@"^KB\d{4,10}$",RegexOptions.IgnoreCase)).Distinct().Take(128)
        };
    }
    public static string Build(IInventoryRead source,string hostname,bool full,Guid id,DateTimeOffset capturedAt,string? oemEnvelope=null)
    {
        var pc=source.Read("Win32_ComputerSystem","Manufacturer,Model,Domain,PartOfDomain,TotalPhysicalMemory,PCSystemType")?.FirstOrDefault();
        var bios=source.Read("Win32_BIOS","SerialNumber,SMBIOSBIOSVersion,ReleaseDate")?.FirstOrDefault();
        var product=source.Read("Win32_ComputerSystemProduct","UUID,Version,IdentifyingNumber")?.FirstOrDefault();
        var board=source.Read("Win32_BaseBoard","Manufacturer,Product,SerialNumber")?.FirstOrDefault();
        var serial=Serial(Val(bios,"SerialNumber"));
        if(serial is null){
            var alternates=(source.Read("Win32_SystemEnclosure","SerialNumber")??[]).Select(x=>Serial(Val(x,"SerialNumber"))).Append(Serial(Val(product,"IdentifyingNumber"))).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            serial=alternates.Length==1?alternates[0]:null;
        }
        var uuid=Uuid(Val(product,"UUID")); var manufacturer=Val(pc,"Manufacturer");
        var os=source.Read("Win32_OperatingSystem","Caption,Version,BuildNumber,TotalVisibleMemorySize,FreePhysicalMemory,InstallDate,LastBootUpTime")?.FirstOrDefault();
        var cpu=source.Read("Win32_Processor","Name,NumberOfCores,NumberOfLogicalProcessors")?.FirstOrDefault();
        var ram=source.Read("Win32_PhysicalMemory","Capacity,Manufacturer,PartNumber,SerialNumber,DeviceLocator,SMBIOSMemoryType,ConfiguredClockSpeed")??[];
        var disks=source.Read("Win32_DiskDrive","Index,Model,Size,InterfaceType,SerialNumber,Manufacturer")??[];
        var physical=source.Read("MSFT_PhysicalDisk","FriendlyName,Size,MediaType,BusType,HealthStatus",@"Microsoft\Windows\Storage")??[];
        var diskBus=source.Read("MSFT_Disk","Number,BusType",@"Microsoft\Windows\Storage")??[];
        string[] buses=["","SCSI","ATAPI","ATA","IEEE 1394","","Fibre Channel","USB","RAID","iSCSI","SAS","SATA","SD","MMC","Virtual","File-backed virtual","Storage Spaces","NVMe","SCM","UFS"];
        string Normalize(string? a)=>Regex.Replace(a??"","[^A-Za-z0-9]","").ToUpperInvariant();
        var mappedDisks=disks.Select(x=>{
            var size=Num(x,"Size",1e16);var model=Normalize(Val(x,"Model"));var index=Int(x,"Index",10000);
            var bus=index.HasValue?Int(diskBus.FirstOrDefault(y=>Int(y,"Number",10000)==index),"BusType",19):null;
            var matches=physical.Where(y=>size is double n&&n>0&&model.Length>0&&Normalize(Val(y,"FriendlyName"))==model&&Num(y,"Size",1e16) is double m&&Math.Abs(m-n)<=Math.Max(1048576,n*.01)).ToArray();
            string? media=null;int? health=null;
            if(matches.Length==1){
                var pb=Int(matches[0],"BusType",19);if(bus is null or 0)bus=pb;
                if(pb is null or 0||bus==pb){
                    media=Int(matches[0],"MediaType",5) switch {3=>"HDD",4=>"SSD",5=>"SCM",_=>null};
                    health=Int(matches[0],"HealthStatus",5);if(health is not (0 or 1 or 2 or 5))health=null;
                }
            }
            return (Usb:bus==7||String.Equals(Val(x,"InterfaceType"),"USB",StringComparison.OrdinalIgnoreCase),
                Disk:new {model=Val(x,"Model"),capacityGiB=Num(x,"Size",1e7,1073741824),interfaceType=Val(x,"InterfaceType",32),mediaType=media,busType=bus is int b&&b>0&&b<buses.Length&&buses[b].Length>0?buses[b]:null,serialNumber=Serial(Val(x,"SerialNumber")),manufacturer=Val(x,"Manufacturer"),storageHealthStatus=health});
        }).Where(x=>!x.Usb).Take(4).Select(x=>x.Disk).ToArray();
        var gpu=source.Read("Win32_VideoController","Name")??[];
        var av=source.Read("AntiVirusProduct","displayName","SecurityCenter2");
        var def=source.Read("MSFT_MpComputerStatus","AntivirusEnabled,RealTimeProtectionEnabled",@"Microsoft\Windows\Defender")?.FirstOrDefault();
        var load=source.Read("Win32_PerfFormattedData_PerfOS_Processor","Name,PercentProcessorTime")?.FirstOrDefault(x=>Val(x,"Name")=="_Total");
        var battery=source.Read("Win32_Battery","EstimatedChargeRemaining")?.FirstOrDefault();
        var designRows=source.Read("BatteryStaticData","DesignedCapacity","wmi");var design=designRows?.FirstOrDefault();
        var chargeRows=source.Read("BatteryFullChargedCapacity","FullChargedCapacity","wmi");var charge=chargeRows?.FirstOrDefault();
        var batteryHealth=designRows?.Count==1&&chargeRows?.Count==1?Percent(Num(charge,"FullChargedCapacity",1000000),Num(design,"DesignedCapacity",1000000)):null;
        var cycles=source.Read("BatteryCycleCount","CycleCount","wmi")?.FirstOrDefault();
        var slots=source.Read("Win32_PhysicalMemoryArray","MemoryDevices")?.FirstOrDefault();
        var volumes=source.Read("Win32_LogicalDisk","DeviceID,DriveType,FileSystem,Size,FreeSpace");
        var localVolumes=(volumes??[]).Where(x=>Int(x,"DriveType",6)==3&&Drive(Val(x,"DeviceID"))!=null).Take(16).ToArray();
        var mainVolume=localVolumes.FirstOrDefault(x=>Val(x,"DeviceID")=="C:");
        var tpm=full?source.Read("Win32_Tpm","IsEnabled_InitialValue",@"CIMV2\Security\MicrosoftTpm")?.FirstOrDefault():null;
        var bl=full?source.Read("Win32_EncryptableVolume","DriveLetter,ProtectionStatus",@"CIMV2\Security\MicrosoftVolumeEncryption"):null;
        var sw=full?source.Software():(false,(IReadOnlyList<Software>)Array.Empty<Software>());
        var joined=Flag(pc,"PartOfDomain"); var account=source.CurrentAccount(joined==true);
        var warnings=new List<string>{"some_fields_may_be_unavailable"};
        if(serial is null)warnings.Add("serial_unavailable");if(uuid is null)warnings.Add("uuid_unavailable");if(manufacturer is null)warnings.Add("manufacturer_unavailable");
        var memTotal=Num(os,"TotalVisibleMemorySize",1e12);var memFree=Num(os,"FreePhysicalMemory",1e12);
        var payload=new {
            schema="arpynet.inventory.capture",schemaVersion=12,collectorVersion=Version,captureId=id,capturedAtUtc=capturedAt.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ",CultureInfo.InvariantCulture),mode=full?"full":"quick",
            oemLicense=new {status=oemEnvelope==null?"unavailable":"available",envelope=oemEnvelope},
            system=new {hostname=Clean(hostname)??throw new ArgumentException("hostname"),os=Val(os,"Caption")??"Windows",architecture="x64",manufacturer,model=Val(pc,"Model"),productName=Val(product,"Version"),serialNumber=serial,osBuild=Val(os,"BuildNumber"),osVersion=Val(os,"Version"),cpuModel=Val(cpu,"Name"),cpuCores=Int(cpu,"NumberOfCores",4096),cpuThreads=Int(cpu,"NumberOfLogicalProcessors",8192),ramInstalledGiB=Num(pc,"TotalPhysicalMemory",8192,1073741824),
                disks=mappedDisks,
                gpuModels=gpu.Select(x=>Val(x,"Name")).OfType<string>().Distinct().Take(2),
                ramModules=ram.Select(x=>new {capacityGiB=Num(x,"Capacity",8192,1073741824),manufacturer=Val(x,"Manufacturer"),partNumber=Val(x,"PartNumber"),serialNumber=Serial(Val(x,"SerialNumber")),deviceLocator=Val(x,"DeviceLocator"),smbiosMemoryType=Int(x,"SMBIOSMemoryType",255),configuredSpeed=Int(x,"ConfiguredClockSpeed",100000)}).Where(x=>x.capacityGiB>0).Take(32),
                security=new {securityCenterAvailable=av!=null,antivirusProducts=(av??[]).Select(x=>Val(x,"displayName")).OfType<string>().Distinct().Take(8),defenderAntivirusEnabled=Flag(def,"AntivirusEnabled"),defenderRealTimeProtectionEnabled=Flag(def,"RealTimeProtectionEnabled"),partOfDomain=joined}},
            health=new {cpuPercent=Num(load,"PercentProcessorTime",100),memoryUsedPercent=memTotal is double mt&&memFree is double mf?Percent(mt-mf,mt):null,diskFreePercent=Percent(Num(mainVolume,"FreeSpace",1e16),Num(mainVolume,"Size",1e16)),batteryPercent=Num(battery,"EstimatedChargeRemaining",100),batteryDesignMWh=Num(design,"DesignedCapacity",1000000),batteryFullMWh=Num(charge,"FullChargedCapacity",1000000),batteryCycleCount=Num(cycles,"CycleCount",100000)},
            identity=new {hardwareUuid=uuid,biosVersion=Val(bios,"SMBIOSBIOSVersion")},domainIdentity=account,
            extended=new {joinedDomain=joined==true?Val(pc,"Domain"):null,pcSystemType=Int(pc,"PCSystemType",255),deviceTypeHint=Int(pc,"PCSystemType",255) switch {1=>"desktop",2=>"laptop",3=>"workstation",4 or 5 or 7=>"server",_=>null},boardManufacturer=Val(board,"Manufacturer"),boardProduct=Val(board,"Product"),boardSerial=Serial(Val(board,"SerialNumber")),biosReleaseDate=Date(bios,"ReleaseDate"),osInstallDate=Date(os,"InstallDate"),lastBootDate=Date(os,"LastBootUpTime"),uptimeMinutes=source.UptimeMinutes,memorySlots=Int(slots,"MemoryDevices",128),
                volumes=localVolumes.Select(x=>new {drive=Drive(Val(x,"DeviceID")),fileSystem=Val(x,"FileSystem",32),capacityGiB=Num(x,"Size",1e7,1073741824),freeGiB=Num(x,"FreeSpace",1e7,1073741824) is double free && Num(x,"Size",1e7,1073741824) is double cap && free<=cap ? free : (double?)null,freePercent=Percent(Num(x,"FreeSpace",1e16),Num(x,"Size",1e16))}),volumeQueryAvailable=volumes!=null,secureBootEnabled=source.SecureBoot,tpmEnabled=Flag(tpm,"IsEnabled_InitialValue"),
                bitlocker=(bl??[]).Where(x=>Drive(Val(x,"DriveLetter"))!=null).Take(16).Select(x=>new {drive=Drive(Val(x,"DriveLetter")),protectionStatus=Int(x,"ProtectionStatus",2)}),bitlockerQueryAvailable=bl!=null,software=sw.Item2.Take(32),softwareQueryAvailable=sw.Item1,details=full?Details(source,batteryHealth):null},
            warnings
        };
        var json=JsonSerializer.Serialize(payload,new JsonSerializerOptions{WriteIndented=false});
        if(System.Text.Encoding.UTF8.GetByteCount(json)>524288)throw new InvalidOperationException("JSON exceeds allowed size");
        return json;
    }
}