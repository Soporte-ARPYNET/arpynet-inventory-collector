#include <nlohmann/json.hpp>
#include <iostream>
#include <set>
using namespace std;
using J=nlohmann::json;
string txt(J v){return v.is_string()?v.get<string>():"";}
J serial(J x){
 string raw=txt(x);auto start=raw.find_first_not_of(" \t\r\n");if(start==string::npos)return nullptr;
 raw=raw.substr(start,raw.find_last_not_of(" \t\r\n")-start+1);
 if(raw.size()>160)return nullptr;
 string s=raw;for(auto& c:s){if((unsigned char)c<32||(unsigned char)c==127)return nullptr;c=toupper((unsigned char)c);}
 static set<string> bad={"","DEFAULT STRING","SYSTEM SERIAL NUMBER","TO BE FILLED BY O.E.M.","TO BE FILLED BY OEM","NONE","UNKNOWN","NA","N/A","NOT APPLICABLE","NOT SPECIFIED","SIN SERIE","NO APLICA"};
 return bad.count(s)||s.find_first_not_of('0')==string::npos||s.find_first_not_of('F')==string::npos?J(nullptr):J(raw);
}
// BIOS is primary; only use unambiguous system/chassis alternatives.
J systemSerial(J bios,J product,J chassisRows){
 J primary=serial(bios);if(!primary.is_null())return primary;
 J candidate=serial(product);string canonical;
 auto accept=[&](J value){J v=serial(value);if(v.is_null())return true;string t=txt(v);for(auto& c:t)c=toupper((unsigned char)c);
 if(!canonical.empty()&&canonical!=t)return false;
 canonical=t;if(candidate.is_null())candidate=v;return true;};
 if(!accept(candidate))return nullptr;
 if(chassisRows.is_array())for(auto row:chassisRows)if(!accept(row["SerialNumber"]))return nullptr;
 return candidate;
}
double number(J x){try{if(x.is_number())return x.get<double>();return stod(txt(x));}catch(...){return -1;}}
J num(J x,double hi,double lo=0){double d=number(x);return d>=lo&&d<=hi?J(d):J(nullptr);}
J flag(J x){string s=txt(x);for(auto& c:s)c=tolower((unsigned char)c);if(s=="true"||s=="1")return true;if(s=="false"||s=="0")return false;return nullptr;}
J percentage(double a,double b){return b>0&&a>=0&&a<=b?J(round(a*10000/b)/100):J(nullptr);}
J report(J input,string host,string id,string utc){
 auto rows=[&](string key){return input[key].is_array()?input[key]:J::array();};
 auto first=[&](string key)->J{auto v=rows(key);return v.empty()?J::object():v[0];};
 auto os=first("os"),cpu=first("cpu"),pc=first("pc"),bios=first("bios"),product=first("product"),def=first("def");
 J modules=J::array(),disks=J::array(),gpu=J::array(),av=J::array();
 double ram=0;
 for(auto r:rows("ram")){
  double cap=number(r["Capacity"])/1073741824.;
  if(cap<=0||cap>8192)continue;
  ram+=cap;
  if(modules.size()<32)modules.push_back({{"capacityGiB",cap},{"manufacturer",r["Manufacturer"]},{"partNumber",r["PartNumber"]},{"serialNumber",serial(r["SerialNumber"])},{"deviceLocator",r["DeviceLocator"]},{"smbiosMemoryType",num(r["SMBIOSMemoryType"],255)},{"configuredSpeed",num(r["ConfiguredClockSpeed"],100000,1)}});
 }
 vector<string> buses={"","SCSI","ATAPI","ATA","IEEE 1394","","Fibre Channel","USB","RAID","iSCSI","SAS","SATA","SD","MMC","Virtual","File-backed virtual","Storage Spaces","NVMe","SCM","UFS"};
 for(auto r:rows("disk")){
  int bus=-1;
  for(auto b:rows("bus"))if(b["Number"]==r["Index"])bus=number(b["BusType"]);
  J media,health,match;int count=0;
  auto norm=[](string s){string a;for(unsigned char c:s)if(isalnum(c))a+=toupper(c);return a;};
  double size=number(r["Size"]);
  for(auto p:rows("physical"))if(size>0&&!norm(txt(r["Model"])).empty()&&norm(txt(p["FriendlyName"]))==norm(txt(r["Model"]))&&abs(number(p["Size"])-size)<=max(1048576.,size*.01)){match=p;count++;}
  if(count==1){
   int b=number(match["BusType"]);if(bus<1)bus=b;
   if(b<1||bus==b){
    int m=number(match["MediaType"]);if(m>=3&&m<=5)media=vector<string>{"HDD","SSD","SCM"}[m-3];
    int h=number(match["HealthStatus"]);if(h==0||h==1||h==2||h==5)health=h;
   }
  }
  if(bus==7||r["InterfaceType"]=="USB"||(size<=0&&r["Model"].is_null()))continue;
  J bt;if(bus>0&&bus<(int)buses.size()&&!buses[bus].empty())bt=buses[bus];
  disks.push_back({{"model",r["Model"]},{"capacityGiB",num(round(size/10737418.24)/100,1e7,.01)},{"interfaceType",r["InterfaceType"]},{"mediaType",media},{"busType",bt},{"manufacturer",r["Manufacturer"]},{"serialNumber",serial(r["SerialNumber"])},{"storageHealthStatus",health}});
  if(disks.size()==4)break;
 }
 auto names=[&](string k,string field,int limit,J& out){set<string> seen;for(auto r:rows(k)){auto s=txt(r[field]);if(!s.empty()&&seen.insert(s).second)out.push_back(s);if(out.size()==limit)break;}};
 names("gpu","Name",2,gpu);names("av","displayName",8,av);
 J security={{"securityCenterAvailable",input["av"].is_array()},{"antivirusProducts",av},{"defenderAntivirusEnabled",flag(def["AntivirusEnabled"])},{"defenderRealTimeProtectionEnabled",flag(def["RealTimeProtectionEnabled"])},{"partOfDomain",flag(pc["PartOfDomain"])}};
 auto sn=systemSerial(bios["SerialNumber"],product["IdentifyingNumber"],rows("chassis"));J uuid=product["UUID"];
 if(txt(uuid).size()!=36||txt(uuid).find_first_not_of("0-")==string::npos||txt(uuid).find_first_not_of("fF-")==string::npos)uuid=nullptr;
 J system={{"hostname",host},{"os",os["Caption"].is_null()?J("Windows"):os["Caption"]},{"architecture","x64"},{"manufacturer",pc["Manufacturer"]},{"model",pc["Model"]},{"productName",product["Version"]},{"serialNumber",sn},{"osBuild",os["BuildNumber"]},{"osVersion",os["Version"]},{"cpuModel",cpu["Name"]},{"cpuCores",num(cpu["NumberOfCores"],4096)},{"cpuThreads",num(cpu["NumberOfLogicalProcessors"],8192)},{"ramInstalledGiB",num(ram>0?ram:number(pc["TotalPhysicalMemory"])/1073741824.,8192,.01)},{"disks",disks},{"gpuModels",gpu},{"ramModules",modules},{"security",security}};
 double total=number(os["TotalVisibleMemorySize"]),free=number(os["FreePhysicalMemory"]);
 J health={{"cpuPercent",num(first("load")["PercentProcessorTime"],100)},{"memoryUsedPercent",percentage(total-free,total)},{"diskFreePercent",input["space"]},{"batteryPercent",num(first("battery")["EstimatedChargeRemaining"],100)},{"batteryDesignMWh",num(first("design")["DesignedCapacity"],1e6,1)},{"batteryFullMWh",num(first("full")["FullChargedCapacity"],1e6)},{"batteryCycleCount",num(first("cycles")["CycleCount"],1e5)}};
 J warnings=J::array({"some_fields_may_be_unavailable"});
 if(sn.is_null())warnings.push_back("serial_unavailable");if(uuid.is_null())warnings.push_back("uuid_unavailable");if(pc["Manufacturer"].is_null())warnings.push_back("manufacturer_unavailable");
 J doc={{"schema","arpynet.inventory.capture"},{"schemaVersion",5},{"collectorVersion","1.0.4-native"},{"captureId",id},{"capturedAtUtc",utc},{"mode","quick"},{"system",system},{"health",health},{"identity",{{"hardwareUuid",uuid},{"biosVersion",bios["SMBIOSBIOSVersion"]}}},{"warnings",warnings}};
 return doc;
}
