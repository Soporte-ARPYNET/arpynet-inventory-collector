HFONT titleFont,boldFont;
HWND panel;
bool failed=false;
const COLORREF navy=RGB(0,65,116),blue=RGB(0,65,116),muted=RGB(65,86,113),green=RGB(0,65,116),gold=RGB(234,154,15),white=RGB(255,255,255);
void paintItem(DRAWITEMSTRUCT &a){
 int width=a.rcItem.right,height=a.rcItem.bottom;
 HDC dc=CreateCompatibleDC(a.hDC);auto bm=CreateCompatibleBitmap(a.hDC,width,height);auto old=SelectObject(dc,bm);
 SetBkMode(dc,TRANSPARENT);
 auto box=[&](int x,int y,int r,int b,COLORREF color,int radius=0){
  auto brush=CreateSolidBrush(color);auto orig=SelectObject(dc,brush);auto pen=SelectObject(dc,GetStockObject(NULL_PEN));
  RoundRect(dc,x,y,r+1,b+1,radius,radius);SelectObject(dc,pen);SelectObject(dc,orig);DeleteObject(brush);
 };
 auto line=[&](wstring s,int y,HFONT face,COLORREF color,int align=DT_CENTER,int pad=0){
  RECT rc{pad,y,width-pad,height};SelectObject(dc,face);SetTextColor(dc,color);DrawTextW(dc,s.c_str(),-1,&rc,align|DT_SINGLELINE|DT_NOPREFIX|DT_END_ELLIPSIS);
 };
 box(0,0,width,height,white);
 if(a.CtlID==10){
  #include "brand.inc"
  for(int y=0;y<40;y++)for(int x=0;x<280;x++){
   int alpha=logoAlpha[y*280+x];if(!alpha)continue;
   auto mix=[&](int channel){return 255-((255-channel)*alpha+7)/15;};
   COLORREF col=y<27?navy:gold;
   SetPixelV(dc,22+x,11+y,RGB(mix(GetRValue(col)),mix(GetGValue(col)),mix(GetBValue(col))));
  }
  box(0,height-4,width,height,navy);box(0,height-4,180,height,gold);
  line(L"Inventario local",7,titleFont,navy,DT_RIGHT,22);
  line(L"NATIVO   /   1.0.4",35,boldFont,muted,DT_RIGHT,22);
 }else if(a.CtlID==12){
  box(0,0,width,height,RGB(240,246,250),10);
  bool full=modeFull&&SendMessageW(modeFull,BM_GETCHECK,0,0)==BST_CHECKED;
  box(0,0,4,height,gold);
  line(full?L"Inventario completo":L"Captura rápida · recomendada para atención diaria",5,boldFont,navy,DT_LEFT,15);
  line(full?L"Incluye la rápida + software corporativo, TPM y BitLocker disponibles.":L"Identidad, hardware, volúmenes, Windows y batería.",26,font,muted,DT_LEFT,15);
 }else if(a.CtlID==11){
  box(0,0,width,height,RGB(243,247,250),20);
  if(busy){
   int i=stage.load();auto elapsed=GetTickCount64()-startTime;
   const wchar_t* labels[]={L"Identificando el equipo",L"Consultando el procesador y la memoria",L"Revisando discos y gráficos",L"Verificando la seguridad de Windows",L"Leyendo rendimiento y batería",L"Consultando identidad de Windows",L"Preparando el resumen"};
   line(L"RECOPILANDO INVENTARIO",54,boldFont,blue);
   line(labels[i],96,titleFont,navy);
   box(72,158,width-72,167,RGB(207,221,231),9);
   int x=72+(int)((width-144-110)*(1-cos(elapsed*.004))/2);
   box(x,158,x+110,167,gold,9);
   wchar_t time[64];swprintf(time,64,L"Tiempo transcurrido   %02llu:%02llu",elapsed/60000,(elapsed/1000)%60);
   line(time,190,boldFont,muted);
   line(elapsed<15000?L"Los datos permanecen en este equipo.":L"Windows sigue respondiendo a las consultas.",240,font,muted);
  }else{
   box(width/2-26,78,width/2+26,81,gold,3);
   line(failed?L"REVISAR EQUIPO":L"CAPTURA LOCAL",48,boldFont,failed?RGB(170,65,20):green);
   line(failed?L"No se pudo completar la captura":L"Todo listo para empezar",92,titleFont,navy);
   line(failed?L"Compruebe el acceso a Windows y vuelva a intentarlo.":L"Los datos se recopilarán localmente.",142,font,muted);
   line(L"Podrá revisar el resultado antes de guardar el JSON.",171,font,muted);
   line(L"Sin envío automático  ·  Sin instalación de agentes",237,boldFont,blue);
  }
 }else{
  bool disabled=a.itemState&ODS_DISABLED,primary=a.CtlID==6||doc.is_null();
  box(0,0,width,height,disabled?RGB(232,237,244):(a.itemState&ODS_SELECTED)?navy:primary?blue:RGB(225,237,246),14);
  wchar_t label[128]={};GetWindowTextW(a.hwndItem,label,128);
  line(label,10,boldFont,disabled?muted:primary||(a.itemState&ODS_SELECTED)?white:navy);
  if(a.itemState&ODS_FOCUS){RECT r{5,5,width-5,height-5};DrawFocusRect(dc,&r);}
 }
 BitBlt(a.hDC,0,0,width,height,dc,0,0,SRCCOPY);SelectObject(dc,old);DeleteObject(bm);DeleteDC(dc);
}
