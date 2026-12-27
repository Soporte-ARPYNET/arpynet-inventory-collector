using Arpynet.Portable;
using System.Text.Json;
var mode=args.Contains("--full");
var json=Capture.Build(new Fixture(),"PC-TEST-07",mode,Guid.Parse("f264b0a0-6980-4a68-82d6-41128f25998f"),new DateTimeOffset(2026,12,27,13,40,0,TimeSpan.Zero));
using var doc=JsonDocument.Parse(json);
var r=doc.RootElement;
if(r.GetProperty("schemaVersion").GetInt32()!=5||r.GetProperty("system").GetProperty("serialNumber").ValueKind!=JsonValueKind.Null||r.GetProperty("identity").GetProperty("hardwareUuid").GetString()!="695d62cf-1234-4567-890a-112233445566"||r.GetProperty("extended").GetProperty("joinedDomain").GetString()!="qa.example"||r.GetProperty("domainIdentity").GetProperty("displayName").GetString()!="QA Person"||r.TryGetProperty("remoteAccess",out _)||r.TryGetProperty("remoteConsent",out _))throw new Exception("Capture contract failed");
if(args.Length>0&&args[0]!="--full")File.WriteAllText(args[0],json);else Console.WriteLine(json);
sealed class Fixture:IInventoryRead {
    static Dictionary<string,string?> Row(params string[] values)=>values.Chunk(2).ToDictionary(x=>x[0],x=>(string?)x[1]);
    public IReadOnlyList<Dictionary<string,string?>>? Read(string c,string f,string ns="CIMV2")=>c switch {
        "Win32_ComputerSystem"=>[Row("Manufacturer","QA Manufacturer","Model","QA Model","Domain","qa.example","PartOfDomain","true","TotalPhysicalMemory","17179869184","PCSystemType","1")],
        "Win32_BIOS"=>[Row("SerialNumber","DEFAULT STRING","SMBIOSBIOSVersion","QA BIOS")],
        "Win32_SystemEnclosure"=>[Row("SerialNumber","NONE")],
        "Win32_ComputerSystemProduct"=>[Row("UUID","695d62cf-1234-4567-890a-112233445566","IdentifyingNumber","UNKNOWN","Version","QA Workstation")],
        "Win32_BaseBoard"=>[Row("Manufacturer","QA Manufacturer","Product","BOARD-QA","SerialNumber","BOARD-1")],
        _=>null};
    public (bool,IReadOnlyList<Software>) Software()=>(true,[new("Microsoft Office","16.0")]);
    public Account? CurrentAccount(bool joined)=>new("QA","qa-user","QA Person",null,"active_directory");
    public long? UptimeMinutes=>null;public bool? SecureBoot=>null;
}