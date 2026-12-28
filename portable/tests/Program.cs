using Arpynet.Portable;
using System.Text.Json;
var mode=args.Contains("--full");
var json=Capture.Build(new Fixture(),"PC-TEST-07",mode,Guid.Parse("f264b0a0-6980-4a68-82d6-41128f25998f"),new DateTimeOffset(2026,12,27,13,40,0,TimeSpan.Zero));
using var doc=JsonDocument.Parse(json);
var r=doc.RootElement;
if(r.GetProperty("schemaVersion").GetInt32()!=12||r.GetProperty("system").GetProperty("serialNumber").ValueKind!=JsonValueKind.Null||r.GetProperty("identity").GetProperty("hardwareUuid").GetString()!="695d62cf-1234-4567-890a-112233445566"||r.GetProperty("extended").GetProperty("joinedDomain").GetString()!="qa.example"||r.GetProperty("domainIdentity").GetProperty("displayName").GetString()!="QA Person"||r.TryGetProperty("remoteAccess",out _)||r.TryGetProperty("remoteConsent",out _))throw new Exception("Capture contract failed");
if(r.GetProperty("oemLicense").GetProperty("status").GetString()!="unavailable"||r.GetProperty("oemLicense").GetProperty("envelope").ValueKind!=JsonValueKind.Null)throw new Exception("OEM observation contract failed");
var details=r.GetProperty("extended").GetProperty("details");
if(mode){if(details.GetProperty("applications").GetArrayLength()!=1||details.GetProperty("licenses")[0].GetProperty("keySuffix").GetString()!="ABCDE"||details.GetProperty("networkAdapters").GetArrayLength()!=1||details.GetProperty("updates").GetArrayLength()!=1||details.GetProperty("licenses")[0].GetProperty("channel").GetString()!="RETAIL"||details.TryGetProperty("remoteTools",out _)||details.TryGetProperty("remoteIdentifiers",out _)||details.GetProperty("equipmentProfile").GetProperty("cpuMaxMHz").GetInt32()!=3500||details.GetProperty("equipmentProfile").GetProperty("maximumRamGiB").GetDouble()!=32||details.GetProperty("networkConfig").GetProperty("interfaces")[0].GetProperty("mac").GetString()!="02:00:00:00:00:01"||details.GetProperty("networkConfig").GetProperty("interfaces")[0].GetProperty("addresses")[0].GetProperty("address").GetString()!="192.0.2.10"||details.GetProperty("windowsConfiguration").GetProperty("displayVersion").GetString()!="25H2"||details.GetProperty("maintenanceProfile").GetProperty("rebootPending").ValueKind!=JsonValueKind.True||details.GetProperty("maintenanceProfile").GetProperty("batteryHealthPercent").GetDouble()!=80||details.GetProperty("maintenanceProfile").GetProperty("reliability")[0].GetProperty("wearPercent").GetInt32()!=5)throw new Exception("Expanded inventory contract failed");}else if(details.ValueKind!=JsonValueKind.Null)throw new Exception("Quick capture must omit expanded details");
if(mode){if(details.GetProperty("printers").GetArrayLength()!=1||details.GetProperty("printers")[0].GetProperty("name").GetString()!="QA Printer")throw new Exception("Remote virtual printer exclusion failed");var a=details.GetProperty("advancedDiagnostics");if(a.GetProperty("thermalZones")[0].GetProperty("temperatureC").GetDouble()!=46.9||a.GetProperty("bitlockerConversion")[0].GetProperty("encryptionPercent").GetInt32()!=100||a.GetProperty("smart")[0].GetProperty("readErrorsTotal").GetDouble()!=10)throw new Exception("Advanced diagnostics contract failed");}
if(args.Length>0&&args[0]!="--full")File.WriteAllText(args[0],json);else Console.WriteLine(json);
sealed class Fixture:IInventoryRead {
    static Dictionary<string,string?> Row(params string[] values)=>values.Chunk(2).ToDictionary(x=>x[0],x=>(string?)x[1]);
    public IReadOnlyList<Dictionary<string,string?>>? Read(string c,string f,string ns="CIMV2")=>c switch {
        "Win32_ComputerSystem"=>[Row("Manufacturer","QA Manufacturer","Model","QA Model","Domain","qa.example","PartOfDomain","true","TotalPhysicalMemory","17179869184","PCSystemType","1")],
        "Win32_Processor"=>[Row("MaxClockSpeed","3500","SocketDesignation","QA Socket","L2CacheSize","512","L3CacheSize","4096")],
        "Win32_PhysicalMemoryArray"=>[Row("MaxCapacityEx","33554432","MemoryDevices","2")],
        "Win32_OperatingSystem"=>[Row("SerialNumber","12345-12345-12345-ABCDE","OSLanguage","3082","ProductType","1","OSArchitecture","64-bit")],
        "Win32_BIOS"=>[Row("SerialNumber","DEFAULT STRING","SMBIOSBIOSVersion","QA BIOS")],
        "Win32_SystemEnclosure"=>[Row("SerialNumber","NONE")],
        "Win32_ComputerSystemProduct"=>[Row("UUID","695d62cf-1234-4567-890a-112233445566","IdentifyingNumber","UNKNOWN","Version","QA Workstation")],
        "Win32_BaseBoard"=>[Row("Manufacturer","QA Manufacturer","Product","BOARD-QA","SerialNumber","BOARD-1")],
        "SoftwareLicensingProduct WHERE PartialProductKey IS NOT NULL"=>[Row("Name","Windows Professional","ApplicationID","55c92734-d682-4d71-983e-d6ec3f16059f","LicenseStatus","1","PartialProductKey","ABCDE","Description","Windows(R) Operating System, RETAIL channel","GracePeriodRemaining","0")],
        "Win32_NetworkAdapter WHERE PhysicalAdapter=True"=>[Row("Name","QA Ethernet","Manufacturer","QA","NetEnabled","True","Speed","1000000000")],
        "Win32_DesktopMonitor"=>[Row("Name","QA Display","MonitorManufacturer","QA","ScreenWidth","1920","ScreenHeight","1080")],
        "Win32_Printer WHERE Local=True AND Network=False"=>[Row("Name","QA Printer","DriverName","QA Driver","Local","True","Network","False"),Row("Name","AnyDesk Printer","DriverName","AnyDesk Print Driver","Local","True","Network","False"),Row("Name","Remote virtual printer","DriverName","TeamViewer Print Driver","Local","True","Network","False")],
        "Win32_QuickFixEngineering"=>[Row("HotFixID","KB1234567","InstalledOn","2026-12-01")],
        "BatteryStaticData"=>[Row("DesignedCapacity","50000")],
        "BatteryFullChargedCapacity"=>[Row("FullChargedCapacity","40000")],
        "MSFT_PhysicalDisk"=>[Row("DeviceId","0","FriendlyName","QA Disk","FirmwareVersion","1.0","BusType","17","HealthStatus","0","Size","107374182400")],
        "MSAcpi_ThermalZoneTemperature"=>[Row("CurrentTemperature","3200","Active","True")],
        "MSFT_StorageReliabilityCounter"=>[Row("DeviceId","0","Temperature","35","Wear","5","PowerOnHours","1000","ReadErrorsUncorrected","0","WriteErrorsUncorrected","0","ReadErrorsTotal","10","ReadErrorsCorrected","10","WriteErrorsTotal","5","WriteErrorsCorrected","5","StartStopCycleCount","100","ReadLatencyMax","3")],
        _=>null};
    public (bool,IReadOnlyList<Software>) Software()=>(true,[new("Microsoft Office","16.0")]);
    public ApplicationSet Applications()=>new(true,false,[new("QA Office","16.0","QA Software","20261227","machine")]);
    public LocalNetwork NetworkSettings()=>new(true,false,[new("QA Ethernet","QA adapter","Ethernet","Up","02:00:00:00:00:01",1000,true,true,1500,[new("192.0.2.10",24),new("2001:db8::1",64)],["192.0.2.1"],["192.0.2.53"])]);
    public WindowsSettings WindowsConfiguration()=>new("25H2","Professional","Client",1234,"QA Time");
    public bool? RebootPending()=>true;
    public IReadOnlyList<Dictionary<string,string?>>? BitLockerConversion()=>[Row("DriveLetter","C:","ConversionStatus","1","EncryptionPercentage","100")];
    public Account? CurrentAccount(bool joined)=>new("QA","qa-user","QA Person",null,"active_directory");
    public long? UptimeMinutes=>null;public bool? SecureBoot=>null;
}