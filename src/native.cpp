#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <algorithm>
#include <string>
#include <regex>
#include <cwctype>
#include <cmath>
#include <sstream>
#include <windows.h>
#include <wbemidl.h>
#include <commdlg.h>
#include <richedit.h>
#include <thread>
#include <regex>
#include <memory>
#include <wtsapi32.h>
#include <lm.h>
#include <future>
#include <chrono>
#include "inventory.hpp"
#include "extend.hpp"
string utf(wstring w){int n=WideCharToMultiByte(CP_UTF8,0,w.c_str(),-1,0,0,0,0);string s(n,0);if(n)WideCharToMultiByte(CP_UTF8,0,w.c_str(),-1,s.data(),n,0,0);if(n)s.pop_back();return s;}
wstring wide(string s){int n=MultiByteToWideChar(CP_UTF8,0,s.c_str(),-1,0,0);wstring w(n,0);if(n)MultiByteToWideChar(CP_UTF8,0,s.c_str(),-1,w.data(),n);if(n)w.pop_back();return w;}
struct B{BSTR p;B(wstring w):p(SysAllocString(w.c_str())){}~B(){SysFreeString(p);}operator BSTR(){return p;}};
template<class T>struct Obj{T* p=nullptr;~Obj(){if(p)p->Release();}T* operator->(){return p;}};
J query(IWbemLocator* loc,string cls,string fields,string ns="cimv2"){
 Obj<IWbemServices> srv;
 if(!loc||FAILED(loc->ConnectServer(B(wide("ROOT\\"+ns)),0,0,0,0,0,0,&srv.p)))return nullptr;
 if(FAILED(CoSetProxyBlanket(srv.p,RPC_C_AUTHN_WINNT,RPC_C_AUTHZ_NONE,nullptr,RPC_C_AUTHN_LEVEL_CALL,RPC_C_IMP_LEVEL_IMPERSONATE,nullptr,EOAC_NONE)))return nullptr;
 Obj<IEnumWbemClassObject> it;
 if(FAILED(srv->ExecQuery(B(L"WQL"),B(wide("SELECT "+fields+" FROM "+cls)),WBEM_FLAG_FORWARD_ONLY|WBEM_FLAG_RETURN_IMMEDIATELY,nullptr,&it.p)))return nullptr;
 J rows=J::array();
 for(int i=0;i<128;i++){
  Obj<IWbemClassObject> r;ULONG n=0;HRESULT hr=it->Next(3500,1,&r.p,&n);
  if(FAILED(hr)||hr==WBEM_S_TIMEDOUT)return nullptr;if(!n)break;
  J row=J::object();istringstream in(fields);string key;
  while(getline(in,key,',')){
   VARIANT v{},s{};row[key]=nullptr;
   if(SUCCEEDED(r->Get(wide(key).c_str(),0,&v,0,0))&&v.vt!=VT_NULL&&SUCCEEDED(VariantChangeType(&s,&v,VARIANT_ALPHABOOL,VT_BSTR))&&s.bstrVal){
    wstring w=s.bstrVal;auto first=w.find_first_not_of(L" \t\r\n");
    if(first!=wstring::npos){w=w.substr(first,w.find_last_not_of(L" \t\r\n")-first+1);if(w.size()<=160&&none_of(w.begin(),w.end(),[](wchar_t c){return iswcntrl(c);}))row[key]=utf(w);}
   }
   VariantClear(&v);VariantClear(&s);
  }
  rows.push_back(row);
 }
 return rows;
}
#include <atomic>
atomic<int> stage{0};
// Read only an explicit allowlist, never enumerate user profile applications or paths.
J softwareInventory(bool &available){
 J out=J::array();set<string> seen;available=false;
 vector<pair<string,string>> catalog={{"Microsoft 365 Apps","Microsoft 365 Apps"},{"Microsoft Office","Microsoft Office"},{"Microsoft OneDrive","OneDrive"},{"Microsoft Teams","Teams"},{"FortiClient","FortiClient"},{"CrowdStrike","CrowdStrike"},{"Foxit PDF Editor","Foxit PDF Editor"},{"SAP GUI","SAP GUI"},{"Microsoft Power BI Desktop","Power BI Desktop"}};
 for(REGSAM view:{KEY_WOW64_64KEY,KEY_WOW64_32KEY}){
  HKEY root=nullptr;if(RegOpenKeyExW(HKEY_LOCAL_MACHINE,L"SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall",0,KEY_READ|view,&root))continue;
  available=true;
  for(DWORD i=0;i<2048;i++){wchar_t key[256]={};DWORD kc=256;LONG rc=RegEnumKeyExW(root,i,key,&kc,0,0,0,0);if(rc==ERROR_NO_MORE_ITEMS)break;if(rc!=ERROR_SUCCESS)continue;
   wchar_t name[161]={},ver[65]={};DWORD n=sizeof name,v=sizeof ver;
   if(RegGetValueW(root,key,L"DisplayName",RRF_RT_REG_SZ,0,name,&n))continue;
   string a=utf(name);for(auto &item:catalog){if(a.rfind(item.first,0)!=0)continue;
    J version=nullptr;if(!RegGetValueW(root,key,L"DisplayVersion",RRF_RT_REG_SZ,0,ver,&v)){auto t=utf(ver);if(regex_match(t,regex("[A-Za-z0-9. _+-]{1,64}")))version=t;}
    if(seen.insert(item.second+"|"+version.dump()).second&&out.size()<32)out.push_back({{"product",item.second},{"version",version}});
    break;
   }
  }RegCloseKey(root);
 }return out;
}
J inventory(bool full){
 Obj<IWbemLocator> loc;CoCreateInstance(CLSID_WbemLocator,0,CLSCTX_INPROC_SERVER,IID_IWbemLocator,(void**)&loc.p);
 if(!loc.p)throw runtime_error("WMI");
 J x;
 auto q=[&](string key,string cls,string fields,string ns="cimv2"){if(key=="cpu")stage=1;if(key=="disk")stage=2;if(key=="av")stage=3;if(key=="load")stage=4;x[key]=query(loc.p,cls,fields,ns);};
 q("pc","Win32_ComputerSystem","Manufacturer,Model,Domain,PartOfDomain,TotalPhysicalMemory,PCSystemType");
 q("bios","Win32_BIOS","SerialNumber,SMBIOSBIOSVersion,ReleaseDate");
 q("product","Win32_ComputerSystemProduct","UUID,Version,IdentifyingNumber");
 if(!x["bios"].is_array()||x["bios"].empty()||serial(x["bios"][0]["SerialNumber"]).is_null())
   q("chassis","Win32_SystemEnclosure","SerialNumber");
 q("os","Win32_OperatingSystem","Caption,Version,BuildNumber,TotalVisibleMemorySize,FreePhysicalMemory,InstallDate,LastBootUpTime");
 q("cpu","Win32_Processor","Name,NumberOfCores,NumberOfLogicalProcessors");
 q("ram","Win32_PhysicalMemory","Capacity,Manufacturer,PartNumber,SerialNumber,DeviceLocator,SMBIOSMemoryType,ConfiguredClockSpeed");
 q("disk","Win32_DiskDrive","Index,Model,Size,InterfaceType,SerialNumber,Manufacturer");
 q("physical","MSFT_PhysicalDisk","FriendlyName,Size,MediaType,BusType,HealthStatus","Microsoft\\Windows\\Storage");
 q("bus","MSFT_Disk","Number,BusType","Microsoft\\Windows\\Storage");
 q("gpu","Win32_VideoController","Name");
 q("av","AntiVirusProduct","displayName","SecurityCenter2");
 q("def","MSFT_MpComputerStatus","AntivirusEnabled,RealTimeProtectionEnabled","Microsoft\\Windows\\Defender");
 q("load","Win32_PerfFormattedData_PerfOS_Processor WHERE Name='_Total'","PercentProcessorTime");
 q("battery","Win32_Battery","EstimatedChargeRemaining");
 q("design","BatteryStaticData","DesignedCapacity","wmi");q("full","BatteryFullChargedCapacity","FullChargedCapacity","wmi");q("cycles","BatteryCycleCount","CycleCount","wmi");
 wchar_t root[MAX_PATH]={};ULARGE_INTEGER f{},t{};GetSystemDirectoryW(root,MAX_PATH);root[3]=0;
 if(GetDiskFreeSpaceExW(root,&f,&t,0))x["space"]=percentage(f.QuadPart,t.QuadPart);
 if(!x["cpu"].is_array()||x["cpu"].empty())x["cpu"]=J::array({J::object()});
 auto& cpu=x["cpu"][0];wchar_t name[161]={};DWORD len=sizeof name;
 if(cpu["Name"].is_null()&&!RegGetValueW(HKEY_LOCAL_MACHINE,L"HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0",L"ProcessorNameString",RRF_RT_REG_SZ,0,name,&len))cpu["Name"]=utf(name);
 SYSTEM_INFO si{};GetNativeSystemInfo(&si);if(cpu["NumberOfLogicalProcessors"].is_null())cpu["NumberOfLogicalProcessors"]=si.dwNumberOfProcessors;
 if(!x["pc"].is_array()||x["pc"].empty())x["pc"]=J::array({J::object()});
 ULONGLONG kb=0;if(GetPhysicallyInstalledSystemMemory(&kb))x["pc"][0]["TotalPhysicalMemory"]=kb*1024;
 q("board","Win32_BaseBoard","Manufacturer,Product,SerialNumber");
 q("slots","Win32_PhysicalMemoryArray","MemoryDevices");
 q("volumes","Win32_LogicalDisk WHERE DriveType=3","DeviceID,FileSystem,Size,FreeSpace");
 x["uptimeMinutes"]=GetTickCount64()/60000;
 DWORD secure=0,len2=sizeof secure;x["secureBootEnabled"]=nullptr;
 if(!RegGetValueW(HKEY_LOCAL_MACHINE,L"SYSTEM\\CurrentControlSet\\Control\\SecureBoot\\State",L"UEFISecureBootEnabled",RRF_RT_REG_DWORD,0,&secure,&len2)&&secure<=1)x["secureBootEnabled"]=secure==1;
 if(full){
  q("tpm","Win32_Tpm","IsEnabled_InitialValue","CIMV2\\Security\\MicrosoftTpm");
  q("bitlocker","Win32_EncryptableVolume","DriveLetter,ProtectionStatus","CIMV2\\Security\\MicrosoftVolumeEncryption");
  bool available=false;x["software"]=softwareInventory(available);x["softwareAvailable"]=available;
 }return x;
}
struct Handle{HANDLE h=nullptr;~Handle(){if(h&&h!=INVALID_HANDLE_VALUE)CloseHandle(h);}};
HWND modeQuick,modeFull,modeDescription,go,saveBtn,details,statusBar;
bool richPreview=false; HMODULE richLibrary=nullptr;

J doc;bool busy=false;ULONGLONG startTime;HFONT font;
wstring preview(J x){
 string text="##IDENTIFICACIÓN DEL EQUIPO\r\n";
 auto add=[&](string label,J v,string unit=""){if(v.is_number_float()&&floor(v.get<double>())==v.get<double>())v=(long long)v.get<double>();

 text+=label+"\t"+(v.is_null()?"No disponible":v.is_boolean()?(v.get<bool>()?"Sí":"No"):v.is_string()?txt(v):v.dump())+(v.is_null()?"":unit)+"\r\n";};
 auto s=x["system"],h=x["health"],q=s["security"];
 auto domainUser=x["domainIdentity"];
 add("Dominio del equipo",x["extended"]["joinedDomain"]);
 text+="##USUARIO DE WINDOWS\r\n";
 if(domainUser.is_object()){
  add("Cuenta interactiva",txt(domainUser["domain"])+"\\"+txt(domainUser["username"]));
  add("Nombre completo (cuenta Windows)",domainUser["displayName"]);
  add("Identidad consultada",domainUser["source"]);
 }else add("Usuario de Windows","No disponible");
 add("Equipo",s["hostname"]);add("Serie",s["serialNumber"]);add("Fabricante",s["manufacturer"]);add("Modelo",s["model"]);add("Producto",s["productName"]);add("UUID",x["identity"]["hardwareUuid"]);add("BIOS",x["identity"]["biosVersion"]);
 auto xtra=x["extended"];add("Modo",x["mode"]=="full"?"Completo":"Rápido");{auto hint=txt(xtra["deviceTypeHint"]);add("Tipo sugerido",hint=="laptop"?J("Laptop"):hint=="desktop"?J("PC"):hint=="workstation"?J("Estación de trabajo"):hint=="server"?J("Servidor"):J(nullptr));}
 text+="##HARDWARE\r\n";
 add("Procesador",s["cpuModel"]);add("Núcleos",s["cpuCores"]);add("Hilos",s["cpuThreads"]);add("RAM",s["ramInstalledGiB"]," GiB");add("Módulos",s["ramModules"].size());
 for(auto g:s["gpuModels"])add("Gráficos",g);
 add("Placa base",xtra["boardProduct"]);add("Serie placa base",xtra["boardSerial"]);add("Ranuras RAM reportadas",xtra["memorySlots"]);
 text+="##ALMACENAMIENTO\r\n";
 for(auto d:s["disks"]){add("Disco",d["model"]);add("Capacidad",d["capacityGiB"]," GiB");add("Tecnología",d["mediaType"]);add("Bus",d["busType"]);add("Interfaz",d["interfaceType"]);add("Serie de disco",d["serialNumber"]);add("Estado",d["storageHealthStatus"]);}
 for(auto v:xtra["volumes"]){add("Unidad",v["drive"]);add("Espacio libre",v["freeGiB"]," GiB");add("Espacio libre",v["freePercent"]," %");}
 text+="##WINDOWS Y SEGURIDAD\r\n";add("Sistema",s["os"]);add("Compilación",s["osBuild"]);add("Arquitectura",s["architecture"]);
 for(auto v:q["antivirusProducts"])add("Antivirus",v);
 add("Protección en tiempo real",q["defenderRealTimeProtectionEnabled"]);add("Dominio",q["partOfDomain"]);
 add("Tiempo de actividad",xtra["uptimeMinutes"]," min");add("Secure Boot",xtra["secureBootEnabled"]);add("TPM habilitado",xtra["tpmEnabled"]);
 for(auto v:xtra["bitlocker"]){add("BitLocker unidad",v["drive"]);add("Protección",v["protectionStatus"]==1?J("Activa"):v["protectionStatus"]==0?J("Inactiva"):J("No disponible"));}
 if(x["mode"]=="full"){
  text+="##SOFTWARE CORPORATIVO\r\n";
  if(xtra["software"].empty())add("Aplicaciones",xtra["softwareQueryAvailable"]==true?"No detectadas en el catálogo":"No disponible");
  else for(auto v:xtra["software"])add(txt(v["product"]),v["version"]);
 }
 text+="##ESTADO DEL EQUIPO\r\n";
 add("Uso de CPU",h["cpuPercent"]," %");add("Uso de RAM",h["memoryUsedPercent"]," %");add("Disco libre",h["diskFreePercent"]," %");add("Carga",h["batteryPercent"]," %");add("Diseño",h["batteryDesignMWh"]," mWh");add("Carga completa",h["batteryFullMWh"]," mWh");add("Ciclos",h["batteryCycleCount"]);
 double f=number(h["batteryFullMWh"]),d=number(h["batteryDesignMWh"]);if(d>0&&f>=0){auto v=percentage(min(f,d),d);add("Salud estimada",v," %");add("Desgaste",round((100-number(v))*100)/100," %");}
 return wide(text);
}

string rtfEscape(const wstring &v){
 string out;for(wchar_t c:v){if(c==L'\\'||c==L'{'||c==L'}'){out+='\\';out+=(char)c;}
  else if(c==L'\t')out+="\\tab ";else if(c>=32&&c<127)out+=(char)c;
  else if(c>=32)out+="\\u"+to_string((int)(int16_t)c)+"?";}return out;
}
struct PreviewStream{const string* data;size_t pos;};
DWORD CALLBACK streamPreview(DWORD_PTR ck,LPBYTE buf,LONG cb,LONG* read){
 auto &v=*(PreviewStream*)ck;size_t n=min((size_t)cb,v.data->size()-v.pos);
 if(n)memcpy(buf,v.data->data()+v.pos,n);v.pos+=n;*read=(LONG)n;return 0;
}
void renderPreview(const wstring &plain){
 wstring fallback,line;wistringstream lines(plain);
 string rtf="{\\rtf1\\ansi\\deff0{\\fonttbl{\\f0 Segoe UI;}{\\f1 Segoe UI Symbol;}}"
 "{\\colortbl ;\\red0\\green65\\blue116;\\red75\\green92\\blue113;\\red24\\green46\\blue67;\\red238\\green245\\blue250;}\\uc1\\f0\\fs22 ";
 bool first=true;
 while(getline(lines,line)){
  if(!line.empty()&&line.back()==L'\r')line.pop_back();
  if(line.rfind(L"##",0)==0){
   auto heading=line.substr(2);wstring icon=heading==L"IDENTIFICACIÓN DEL EQUIPO"?L"\u25A3":heading==L"HARDWARE"?L"\u2699":heading==L"ALMACENAMIENTO"?L"\u25A4":heading==L"WINDOWS Y SEGURIDAD"?L"\u25C6":heading==L"SOFTWARE CORPORATIVO"?L"\u25A6":L"\u26A1";
   if(!first)fallback+=L"\r\n";fallback+=icon+L"  "+heading+L"\r\n";
   rtf+="\\pard\\sb"+string(first?"0":"200")+"\\sa90\\cf1\\b\\fs23 {\\f1 "+rtfEscape(icon)+"}  "+rtfEscape(heading)+"\\b0\\par ";first=false;
  }else if(!line.empty()){
   fallback+=line+L"\r\n";auto tab=line.find(L'\t');
   if(tab!=wstring::npos)rtf+="\\pard\\li3000\\fi-3000\\tx3000\\sa35\\cf2\\fs21 "+rtfEscape(line.substr(0,tab))+"\\tab \\cf3 "+rtfEscape(line.substr(tab+1))+"\\par ";
   else rtf+="\\pard\\sa45\\cf2\\fs20 "+rtfEscape(line)+"\\par ";
  }
 }
 rtf+="}";
 if(richPreview){PreviewStream data{&rtf,0};EDITSTREAM es{};es.dwCookie=(DWORD_PTR)&data;es.pfnCallback=streamPreview;
  SendMessageW(details,EM_SETREADONLY,FALSE,0);SendMessageW(details,EM_STREAMIN,SF_RTF,(LPARAM)&es);SendMessageW(details,EM_SETREADONLY,TRUE,0);
  if(es.dwError||GetWindowTextLengthW(details)==0)SetWindowTextW(details,fallback.c_str());
  SendMessageW(details,EM_SETSEL,0,0);SendMessageW(details,EM_SCROLLCARET,0,0);SendMessageW(details,WM_VSCROLL,SB_TOP,0);
 }else SetWindowTextW(details,fallback.c_str());
}
wstring chooseSave(HWND w){
 wchar_t path[MAX_PATH]={};
 {
  auto clean=[](string s){return regex_replace(s,regex("[^a-zA-Z0-9_-]"),"_").substr(0,50);};
  string t=txt(doc["capturedAtUtc"]);t=regex_replace(t,regex("[-:Z]"),"");replace(t.begin(),t.end(),'T','_');
  auto file=wide("ARPYNET_"+clean(txt(doc["system"]["hostname"]))+"_"+clean(txt(doc["system"]["serialNumber"]))+"_"+t+"_"+txt(doc["captureId"]).substr(0,8)+".json");wcscpy(path,file.c_str());
 }
 OPENFILENAMEW f{};f.lStructSize=sizeof f;f.hwndOwner=w;f.lpstrFile=path;f.nMaxFile=MAX_PATH;f.lpstrDefExt=L"json";f.lpstrFilter=L"Inventario JSON\0*.json\0";f.Flags=OFN_NOCHANGEDIR|OFN_PATHMUSTEXIST|OFN_OVERWRITEPROMPT;
 return GetSaveFileNameW(&f)?path:L"";
}

// Resolve the interactive Windows session user, not the elevated process account.
// Read only the current account full name, using the current Windows security context. No credential, SID, group enumeration, or configuration changes.
J domainIdentity(bool joined){
 DWORD sessionId=0;
 if(!ProcessIdToSessionId(GetCurrentProcessId(),&sessionId)||sessionId==0)return nullptr;
 LPWSTR userRaw=nullptr,domainRaw=nullptr;DWORD userBytes=0,domainBytes=0;
 if(!WTSQuerySessionInformationW(WTS_CURRENT_SERVER_HANDLE,sessionId,WTSUserName,&userRaw,&userBytes))return nullptr;
 if(!WTSQuerySessionInformationW(WTS_CURRENT_SERVER_HANDLE,sessionId,WTSDomainName,&domainRaw,&domainBytes)){
  WTSFreeMemory(userRaw);return nullptr;
 }
 wstring username=userRaw?userRaw:L"",domain=domainRaw?domainRaw:L"";
 WTSFreeMemory(userRaw);WTSFreeMemory(domainRaw);
 auto trim=[](wstring v){auto a=v.find_first_not_of(L" \t\r\n");if(a==wstring::npos)return wstring();auto b=v.find_last_not_of(L" \t\r\n");return v.substr(a,b-a+1);};
 username=trim(username);domain=trim(domain);
 if(username.empty()||domain.empty()||username.size()>64||domain.size()>64||
    any_of(username.begin(),username.end(),[](wchar_t c){return iswcntrl(c)||c==L'\\'||c==L'/';})||
    any_of(domain.begin(),domain.end(),[](wchar_t c){return iswcntrl(c)||c==L'\\'||c==L'/';}))return nullptr;
 auto low=username;for(auto &c:low)c=towlower(c);
 if(low==L"system"||low==L"local service"||low==L"network service"||
    low.rfind(L"dwm-",0)==0||low.rfind(L"umfd-",0)==0)return nullptr;
 J observed={{"domain",utf(domain)},{"username",utf(username)},
             {"displayName",nullptr},{"sid",nullptr},{"source","windows_session"}};
 wchar_t localHost[256]{};DWORD hostLen=256;
 bool local=!joined||(GetComputerNameW(localHost,&hostLen)&&_wcsicmp(domain.c_str(),localHost)==0);
 auto task=std::make_shared<std::packaged_task<J()>>([domain,username,observed,local]() mutable {
  J result=observed;LPBYTE dcBuffer=nullptr,infoBuffer=nullptr;
  NET_API_STATUS status=local?NERR_Success:NetGetDCName(nullptr,domain.c_str(),&dcBuffer);
  if(status==NERR_Success&&(local||dcBuffer)){
   const wchar_t* dc=local?nullptr:reinterpret_cast<const wchar_t*>(dcBuffer);
   status=NetUserGetInfo(dc,username.c_str(),10,&infoBuffer);
   if(status==NERR_Success&&infoBuffer){
    auto info=reinterpret_cast<USER_INFO_10*>(infoBuffer);
    if(info->usri10_full_name){
     wstring full=info->usri10_full_name;
     auto a=full.find_first_not_of(L" \t\r\n");
     if(a!=wstring::npos){
      full=full.substr(a,full.find_last_not_of(L" \t\r\n")-a+1);
      if(!full.empty()&&full.size()<=160&&none_of(full.begin(),full.end(),[](wchar_t c){return iswcntrl(c);})){
       result["displayName"]=utf(full);result["source"]=local?"local_account":"active_directory";
      }
     }
    }
   }
  }
  if(infoBuffer)NetApiBufferFree(infoBuffer);
  if(dcBuffer)NetApiBufferFree(dcBuffer);
  return result;
 });
 auto future=task->get_future();
 std::thread([task](){try{(*task)();}catch(...){}}).detach();
 if(future.wait_for(std::chrono::seconds(3))==std::future_status::ready){
  try{return future.get();}catch(...){return observed;}
 }
 return observed;
}

void collect(HWND w,bool full){
 HRESULT hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED);J result;
 try{
  GUID g{};wchar_t guid[40],host[256];DWORD n=256;SYSTEMTIME now;GetSystemTime(&now);char t[40];
  snprintf(t,sizeof t,"%04d-%02d-%02dT%02d:%02d:%02dZ",now.wYear,now.wMonth,now.wDay,now.wHour,now.wMinute,now.wSecond);
  if(FAILED(hr)||FAILED(CoCreateGuid(&g))||!StringFromGUID2(g,guid,40)||!GetComputerNameW(host,&n))throw runtime_error("identity");
  auto data=inventory(full);stage=5;
  result=report(data,utf(host),utf(guid).substr(1,36),t);
  bool joined=flag(data["pc"][0]["PartOfDomain"])==true;
  result["domainIdentity"]=domainIdentity(joined);stage=6;
  result["schemaVersion"]=5;result["collectorVersion"]="1.0.4-native";result["mode"]=full?"full":"quick";result["extended"]=extendedReport(data,full);
  if(result.dump().size()>65536)result=nullptr;
 }catch(...){result=nullptr;}
 if(SUCCEEDED(hr))CoUninitialize();PostMessageW(w,WM_APP+1,0,(LPARAM)new J(move(result)));
}
#include "ui.inc"
LRESULT CALLBACK wnd(HWND w,UINT msg,WPARAM wp,LPARAM lp){
 switch(msg){
 case WM_DRAWITEM:paintItem(*(DRAWITEMSTRUCT*)lp);return TRUE;
 case WM_CTLCOLORSTATIC:case WM_CTLCOLORBTN:{
  auto dc=(HDC)wp;SetBkColor(dc,white);SetTextColor(dc,(HWND)lp==statusBar&&!busy&&!doc.is_null()&&doc["warnings"].size()==1?green:navy);return (LRESULT)GetStockObject(WHITE_BRUSH);}
 case WM_CREATE:{
  auto control=[&](const wchar_t* type,const wchar_t* label,int id,int x,int y,int width,int height,DWORD flags=0){
   HWND c=CreateWindowW(type,label,WS_CHILD|WS_VISIBLE|flags,x,y,width,height,w,(HMENU)(INT_PTR)id,nullptr,nullptr);SendMessageW(c,WM_SETFONT,(WPARAM)font,TRUE);return c;};
  control(L"STATIC",L"",10,0,0,674,66,SS_OWNERDRAW);
  modeQuick=control(L"BUTTON",L"Captura rápida",1,22,78,290,29,BS_AUTORADIOBUTTON|WS_GROUP|WS_TABSTOP);
  modeFull=control(L"BUTTON",L"Inventario completo",13,340,78,312,29,BS_AUTORADIOBUTTON|WS_TABSTOP);
  SendMessageW(modeQuick,BM_SETCHECK,BST_UNCHECKED,0);SendMessageW(modeFull,BM_SETCHECK,BST_CHECKED,0);
  modeDescription=control(L"STATIC",L"",12,22,110,630,48,SS_OWNERDRAW|WS_GROUP);
  richLibrary=LoadLibraryExW(L"Msftedit.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32);
  if(richLibrary){details=control(L"RICHEDIT50W",L"",3,22,168,630,330,WS_VSCROLL|ES_MULTILINE|ES_AUTOVSCROLL|ES_READONLY|WS_TABSTOP);richPreview=details!=nullptr;}
  if(!richPreview){details=control(L"EDIT",L"",3,22,168,630,330,WS_VSCROLL|ES_MULTILINE|ES_READONLY|WS_TABSTOP);int tab=98;SendMessageW(details,EM_SETTABSTOPS,1,(LPARAM)&tab);}
  else {SendMessageW(details,EM_SETBKGNDCOLOR,0,RGB(255,255,255));RECT rc{8,6,606,324};SendMessageW(details,EM_SETRECT,0,(LPARAM)&rc);}
  ShowWindow(details,SW_HIDE);
  panel=control(L"STATIC",L"",11,22,168,630,330,SS_OWNERDRAW);
  statusBar=control(L"STATIC",L"Solo inventario local. Revise los datos antes de guardar.",4,22,507,630,40);
  go=control(L"BUTTON",L"Recopilar inventario",5,22,558,240,42,WS_TABSTOP|BS_OWNERDRAW);
  saveBtn=control(L"BUTTON",L"Guardar JSON",6,432,558,220,42,WS_TABSTOP|WS_DISABLED|BS_OWNERDRAW);return 0;}
 case WM_COMMAND:{
  if(HIWORD(wp)!=BN_CLICKED||busy)return 0;
  if(LOWORD(wp)==1||LOWORD(wp)==13){SendMessageW(modeQuick,BM_SETCHECK,LOWORD(wp)==1?BST_CHECKED:BST_UNCHECKED,0);SendMessageW(modeFull,BM_SETCHECK,LOWORD(wp)==13?BST_CHECKED:BST_UNCHECKED,0);InvalidateRect(modeDescription,nullptr,TRUE);return 0;}
  if(LOWORD(wp)==5){
   if(!doc.is_null()&&MessageBoxW(w,L"¿Iniciar otra captura? Guarde la anterior si la necesita.",L"Nueva captura",MB_YESNO)!=IDYES)return 0;
   bool full=IsDlgButtonChecked(w,13)==BST_CHECKED;
   doc=nullptr;busy=true;for(auto c:{modeQuick,modeFull,go,saveBtn})EnableWindow(c,FALSE);MoveWindow(statusBar,22,507,630,40,TRUE);stage=0;startTime=GetTickCount64();ShowWindow(details,SW_HIDE);ShowWindow(panel,SW_SHOW);SetWindowTextW(go,L"Recopilando…");SetWindowTextW(statusBar,L"Espere a que termine la recopilación.");SetTimer(w,1,33,nullptr);thread(collect,w,full).detach();
  }
  if(LOWORD(wp)==6&&!doc.is_null()){
   auto path=chooseSave(w);if(path.empty())return 0;string data=doc.dump();DWORD n=0;
   Handle h{CreateFileW(path.c_str(),GENERIC_WRITE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,0)};
   if(h.h==INVALID_HANDLE_VALUE||!WriteFile(h.h,data.data(),data.size(),&n,nullptr)||n!=data.size())MessageBoxW(w,L"No se guardó el archivo. Elija un nombre nuevo y una carpeta con permisos.",L"Inventario",MB_ICONERROR);
   else {SetWindowTextW(statusBar,L"JSON guardado. Revise la captura antes de importarla en TICKETZ.");}
  }return 0;}
 case WM_TIMER:if(busy)InvalidateRect(panel,nullptr,FALSE);return 0;
 case WM_APP+1:{
  unique_ptr<J> v((J*)lp);doc=move(*v);busy=false;KillTimer(w,1);EnableWindow(modeQuick,TRUE);EnableWindow(modeFull,TRUE);EnableWindow(go,TRUE);
  if(!doc.is_null())renderPreview(preview(doc));else SetWindowTextW(details,L"No se pudo recopilar.");
  EnableWindow(saveBtn,!doc.is_null());
  failed=doc.is_null();ShowWindow(panel,failed?SW_SHOW:SW_HIDE);ShowWindow(details,failed?SW_HIDE:SW_SHOW);InvalidateRect(panel,nullptr,FALSE);
  SetWindowTextW(go,failed?L"Reintentar":L"Nueva captura");InvalidateRect(go,nullptr,TRUE);
  auto seconds=(GetTickCount64()-startTime)/1000;
  wstring duration=seconds==0?L"menos de 1 segundo":to_wstring(seconds)+(seconds==1?L" segundo":L" segundos");
  wstring label=failed?L"Error de captura":L"Captura completada en "+duration+(doc["warnings"].size()>1?L"  ·  Revise la identidad del equipo.":L"  ·  Revise los datos antes de guardar.");
  SetWindowTextW(statusBar,label.c_str());return 0;}
 case WM_CLOSE:if(!busy)DestroyWindow(w);return 0;
 case WM_DESTROY:PostQuitMessage(0);return 0;
 }
 return DefWindowProcW(w,msg,wp,lp);
}
int WINAPI wWinMain(HINSTANCE h,HINSTANCE,LPWSTR,int show){
 font=CreateFontW(-16,0,0,0,FW_NORMAL,0,0,0,DEFAULT_CHARSET,0,0,0,0,L"Segoe UI");
 titleFont=CreateFontW(-23,0,0,0,600,0,0,0,DEFAULT_CHARSET,0,0,0,0,L"Segoe UI");boldFont=CreateFontW(-16,0,0,0,600,0,0,0,DEFAULT_CHARSET,0,0,0,0,L"Segoe UI");
 WNDCLASSW c{};c.lpfnWndProc=wnd;c.hInstance=h;c.hIcon=LoadIconW(h,MAKEINTRESOURCEW(101));c.hCursor=LoadCursor(nullptr,IDC_ARROW);c.hbrBackground=(HBRUSH)GetStockObject(WHITE_BRUSH);c.lpszClassName=L"ArpyQA";RegisterClassW(&c);
 auto w=CreateWindowW(c.lpszClassName,L"ARPYNET | Inventario nativo · 1.0.4",WS_OVERLAPPED|WS_CAPTION|WS_SYSMENU|WS_MINIMIZEBOX,CW_USEDEFAULT,CW_USEDEFAULT,690,650,nullptr,nullptr,h,nullptr);if(!w)return 1;
 for(int k:{ICON_SMALL,ICON_BIG}){int size=GetSystemMetrics(k==ICON_SMALL?SM_CXSMICON:SM_CXICON);auto icon=LoadImageW(h,MAKEINTRESOURCEW(101),IMAGE_ICON,size,size,LR_SHARED);if(icon)SendMessageW(w,WM_SETICON,k,(LPARAM)icon);}
 ShowWindow(w,show);MSG m;while(GetMessageW(&m,nullptr,0,0)>0)if(!IsDialogMessageW(w,&m)){TranslateMessage(&m);DispatchMessageW(&m);}DeleteObject(font);DeleteObject(titleFont);DeleteObject(boldFont);return 0;
}
