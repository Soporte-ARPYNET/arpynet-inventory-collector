#include "inventory.hpp"
#include <cassert>
int main(){
 assert(serial("  Default string ").is_null());
 assert(serial("FFFFFFFF").is_null());assert(serial("000000000").is_null());
 assert(serial("  A123  ")=="A123");
 assert(systemSerial("BIOS-123","OTHER",J::array())=="BIOS-123");
 assert(systemSerial(nullptr,"PROD-123",J::array({{{"SerialNumber","prod-123"}}}))=="PROD-123");
 assert(systemSerial(nullptr,nullptr,J::array({{{"SerialNumber","CHASSIS-987"}}}))=="CHASSIS-987");
 assert(systemSerial(nullptr,"PROD-123",J::array({{{"SerialNumber","CHASSIS-987"}}})).is_null());
 assert(systemSerial("Default string",nullptr,J::array({{{"SerialNumber","UNKNOWN"}}})).is_null());
 cout<<"PASS 9 serial fallback assertions; conflicting sources remain null"<<endl;
}
