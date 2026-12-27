#pragma once
// Bounded, local, non-destructive fields. No keys, names of users, paths or network queries.
J extendedReport(J x,bool full){
 auto rows=[&](string k){return x[k].is_array()?x[k]:J::array();};
 auto first=[&](string k)->J{auto a=rows(k);return a.empty()?J::object():a[0];};
 auto date=[](J v)->J{auto s=txt(v);return regex_match(s,regex("[0-9]{14}\\.[0-9]{6}[+-][0-9]{3}"))?v:J(nullptr);};
 auto pc=first("pc"),board=first("board"),bios=first("bios"),os=first("os"),tpm=first("tpm");
 J type=num(pc["PCSystemType"],255), hint=nullptr;
 if(type==1)hint="desktop";else if(type==2)hint="laptop";else if(type==3)hint="workstation";else if(type==4||type==5||type==7)hint="server";
 int slots=0;bool known=false;for(auto r:rows("slots")){auto n=num(r["MemoryDevices"],128,1);if(!n.is_null()){slots+=n.get<double>();known=true;}}
 J volumes=J::array();
 for(auto r:rows("volumes")){
  if(!regex_match(txt(r["DeviceID"]),regex("[A-Z]:")))continue;
  double size=number(r["Size"]),free=number(r["FreeSpace"]);
  volumes.push_back({{"drive",r["DeviceID"]},{"fileSystem",r["FileSystem"]},{"capacityGiB",num(round(size/10737418.24)/100,1e7,.01)},{"freeGiB",free>=0&&size>0&&free<=size?num(round(free/10737418.24)/100,1e7):J(nullptr)},{"freePercent",percentage(free,size)}});
  if(volumes.size()==16)break;
 }
 J bitlocker=J::array();
 for(auto r:rows("bitlocker")){if(!regex_match(txt(r["DriveLetter"]),regex("[A-Z]:")))continue;bitlocker.push_back({{"drive",r["DriveLetter"]},{"protectionStatus",num(r["ProtectionStatus"],2)}});if(bitlocker.size()==16)break;}
 return {{"joinedDomain",flag(pc["PartOfDomain"])==true?pc["Domain"]:J(nullptr)},{"pcSystemType",type},{"deviceTypeHint",hint},{"boardManufacturer",board["Manufacturer"]},{"boardProduct",board["Product"]},{"boardSerial",serial(board["SerialNumber"])},{"biosReleaseDate",date(bios["ReleaseDate"])},{"osInstallDate",date(os["InstallDate"])},{"lastBootDate",date(os["LastBootUpTime"])},{"uptimeMinutes",num(x["uptimeMinutes"],1e8)},{"memorySlots",known&&slots<=128?J(slots):J(nullptr)},{"volumes",volumes},{"volumeQueryAvailable",x["volumes"].is_array()},{"secureBootEnabled",x["secureBootEnabled"]},{"tpmEnabled",flag(tpm["IsEnabled_InitialValue"])},{"bitlocker",bitlocker},{"bitlockerQueryAvailable",x["bitlocker"].is_array()},{"software",full&&x["software"].is_array()?x["software"]:J::array()},{"softwareQueryAvailable",full&&x["softwareAvailable"]==true}};
}
