using System.Text;
using System.Text.Json;
using System.Drawing;
using System.Windows.Forms;
namespace Arpynet.Portable;

internal static class Program {
    [STAThread] static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new InventoryForm()); }
}
internal sealed class InventoryForm:Form {
    static readonly Color Navy=Color.FromArgb(20,37,59), Blue=Color.FromArgb(0,107,180), Ink=Color.FromArgb(28,42,63), Muted=Color.FromArgb(93,109,128), Surface=Color.FromArgb(241,245,249);
    readonly ComboBox mode=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=155};
    readonly Button collect=new(){Text="Recopilar inventario",AutoSize=true};
    readonly Button save=new(){Text="Guardar JSON",AutoSize=true,Enabled=false};
    readonly Label status=new(){Text="Listo para recopilar un equipo autorizado.",AutoSize=true,ForeColor=Muted};
    readonly Label summaryLine=new(){Text="Sin captura",AutoSize=true,Font=new Font("Segoe UI",12,FontStyle.Bold),ForeColor=Ink};
    readonly ProgressBar progress=new(){Dock=DockStyle.Fill,Height=5,Style=ProgressBarStyle.Marquee,Visible=false};
    readonly TabControl tabs=new(){Dock=DockStyle.Fill,Padding=new Point(16,7)};
    readonly TextBox search=new(){PlaceholderText="Buscar por nombre, versión o editor…",Dock=DockStyle.Top};
    readonly TextBox raw=new(){Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,WordWrap=false,Font=new Font("Consolas",10)};
    readonly DataGridView overview=Grid("Campo","Valor"),hardware=Grid("Componente","Detalle"),software=Grid("Programa","Versión","Editor","Instalación","Ámbito"),licenses=Grid("Producto","Edición","Activación","Canal","Gracia (min)","Clave parcial"),diagnostic=Grid("Indicador","Valor"),peripherals=Grid("Tipo","Identificación","Detalle"),network=Grid("Adaptador","Propiedad","Valor"),storage=Grid("Dispositivo","Detalle"),battery=Grid("Indicador","Valor"),security=Grid("Indicador","Valor");
    readonly Label softwareCount=new(){AutoSize=true,ForeColor=Muted,Text="Ejecute una captura completa."};
    readonly Button showOem=new(){Text="Consultar clave OEM local",AutoSize=true,Anchor=AnchorStyles.Right};
    readonly Label licenseNote=new(){AutoSize=true,ForeColor=Muted,Text="Canal y gracia si Windows los informa. La clave parcial no es necesariamente la OEM."};

    JsonElement capture;string? json;bool busy;
    public InventoryForm() {
        Text="ARPYNET · Inventory Collector 1.1.3";ClientSize=new Size(1120,750);MinimumSize=new Size(760,540);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;
        Font=new Font("Segoe UI",10);BackColor=Surface;ForeColor=Ink;
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=new Padding(0)};
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,86));root.RowStyles.Add(new RowStyle(SizeType.Absolute,72));root.RowStyles.Add(new RowStyle(SizeType.Absolute,6));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
        var header=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Navy,Padding=new Padding(20,12,20,8),ColumnCount=2,RowCount=2};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(new Label{Text="ARPYNET  /  Inventario de equipos",ForeColor=Color.White,Font=new Font("Segoe UI",19,FontStyle.Bold),AutoSize=true},0,0);
        header.Controls.Add(new Label{Text="Portable 1.1.3 · Estable",ForeColor=Color.FromArgb(181,218,247),AutoSize=true,Anchor=AnchorStyles.Right},1,0);
        header.Controls.Add(new Label{Text="Captura local  •  Sin instalación  •  Exportación manual a TICKETZ",ForeColor=Color.FromArgb(200,214,228),AutoSize=true},0,1);
        root.Controls.Add(header,0,0);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,Padding=new Padding(16,12,16,6),BackColor=Color.White};
        mode.Items.AddRange(new object[]{"Rápido","Completo"});mode.SelectedIndex=1;
        foreach(var b in new[]{collect,save}){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=1;b.Padding=new Padding(12,6,12,6);b.Margin=new Padding(8,0,0,0);}
        collect.BackColor=Blue;collect.ForeColor=Color.White;collect.FlatAppearance.BorderColor=Blue;save.BackColor=Color.White;save.ForeColor=Blue;save.FlatAppearance.BorderColor=Blue;
        bar.Controls.Add(new Label{Text="Tipo de captura",AutoSize=true,Padding=new Padding(0,7,0,0)});bar.Controls.Add(mode);bar.Controls.Add(collect);bar.Controls.Add(save);root.Controls.Add(bar,0,1);root.Controls.Add(progress,0,2);
        var summary=PanelFor(overview,summaryLine);tabs.TabPages.Add(Page("Resumen",summary));tabs.TabPages.Add(Page("Hardware",hardware));tabs.TabPages.Add(Page("Discos",storage));
        var softwarePanel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(0,6,0,0)};softwarePanel.RowStyles.Add(new RowStyle(SizeType.Absolute,38));softwarePanel.RowStyles.Add(new RowStyle(SizeType.Absolute,28));softwarePanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));softwarePanel.Controls.Add(search,0,0);softwarePanel.Controls.Add(softwareCount,0,1);softwarePanel.Controls.Add(software,0,2);tabs.TabPages.Add(Page("Software",softwarePanel));
        var licensePanel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};licensePanel.RowStyles.Add(new RowStyle(SizeType.Absolute,42));licensePanel.RowStyles.Add(new RowStyle(SizeType.Absolute,44));licensePanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));licensePanel.Controls.Add(licenseNote,0,0);licensePanel.Controls.Add(showOem,0,1);licensePanel.Controls.Add(licenses,0,2);tabs.TabPages.Add(Page("Licencias",licensePanel));tabs.TabPages.Add(Page("Seguridad",security));tabs.TabPages.Add(Page("Batería",battery));tabs.TabPages.Add(Page("Diagnóstico",diagnostic));tabs.TabPages.Add(Page("Red",network));tabs.TabPages.Add(Page("Periféricos",peripherals));tabs.TabPages.Add(Page("JSON",raw));
        var content=new Panel{Dock=DockStyle.Fill,Padding=new Padding(12,10,12,8)};content.Controls.Add(tabs);root.Controls.Add(content,0,3);
        var footer=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(16,7,8,0)};footer.Controls.Add(status);root.Controls.Add(footer,0,4);Controls.Add(root);
        showOem.Click+=async (_,_)=>await ShowOem();
        collect.Click+=async (_,_)=>await Collect();save.Click+=(_,_)=>Save();search.TextChanged+=(_,_)=>PopulateSoftware();FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
    }
    async Task ShowOem(){
        if(busy)return;
        if(MessageBox.Show(this,"Consulta local de la clave OEM de fábrica de este equipo autorizado. ¿Mostrarla?","Licencia Windows OEM",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        busy=true;showOem.Enabled=collect.Enabled=false;
        try{
            var key=await Task.Run(()=>new WindowsInventory().ReadOemProductKey());
            if(key==null){MessageBox.Show(this,"El firmware no informa una clave OEM recuperable. La activación puede ser digital, por volumen o por otra modalidad.","Windows OEM");return;}
            using var dialog=new Form{Text="Windows · clave OEM original",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(540,150),MinimumSize=new Size(540,150),MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false};
            var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(15)};panel.Controls.Add(new Label{Text="Clave OEM de fábrica (no necesariamente la licencia activa)",AutoSize=true});
            panel.Controls.Add(new TextBox{Text=key,ReadOnly=true,Width=490,Font=new Font("Consolas",14)});
            var close=new Button{Text="Cerrar",AutoSize=true,DialogResult=DialogResult.OK};panel.Controls.Add(close);dialog.AcceptButton=close;dialog.Controls.Add(panel);dialog.ShowDialog(this);
        }catch(Exception){MessageBox.Show(this,"La consulta local no está disponible.","Windows OEM");}
        finally{busy=false;showOem.Enabled=collect.Enabled=true;}
    }
    static TabPage Page(string name,Control body){var p=new TabPage(name){BackColor=Color.White,Padding=new Padding(12)};body.Dock=DockStyle.Fill;p.Controls.Add(body);return p;}
    static Control PanelFor(Control main,Control head){var p=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};p.RowStyles.Add(new RowStyle(SizeType.Absolute,40));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.Controls.Add(head,0,0);p.Controls.Add(main,0,1);return p;}
    static DataGridView Grid(params string[] names){
        var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,GridColor=Color.FromArgb(225,232,239),SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells,EnableHeadersVisualStyles=false};
        g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Navy,ForeColor=Color.White,Font=new Font("Segoe UI",10,FontStyle.Bold),Padding=new Padding(7,4,7,4)};g.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize;g.DefaultCellStyle=new DataGridViewCellStyle{ForeColor=Ink,BackColor=Color.White,SelectionBackColor=Color.FromArgb(219,235,252),SelectionForeColor=Ink,Padding=new Padding(6,4,6,4),WrapMode=DataGridViewTriState.True};g.AlternatingRowsDefaultCellStyle.BackColor=Surface;
        foreach(var n in names)g.Columns.Add(new DataGridViewTextBoxColumn{Name=n,HeaderText=n});if(names.Length==2)g.Columns[0].FillWeight=30;return g;
    }
    static JsonElement Get(JsonElement j,string field)=>j.ValueKind==JsonValueKind.Object&&j.TryGetProperty(field,out var v)?v:default;
    static IEnumerable<JsonElement> List(JsonElement j)=>j.ValueKind==JsonValueKind.Array?j.EnumerateArray().ToArray():Array.Empty<JsonElement>();
    static string TextOf(JsonElement j)=>j.ValueKind switch {JsonValueKind.Null or JsonValueKind.Undefined=>"No disponible",JsonValueKind.True=>"Sí",JsonValueKind.False=>"No",JsonValueKind.Array=>string.Join(", ",List(j).Select(TextOf)),_=>j.ToString()};
    static string V(JsonElement j,string field)=>TextOf(Get(j,field));
    static string Mark(JsonElement j,string field,string suffix)=>Get(j,field).ValueKind is JsonValueKind.Null or JsonValueKind.Undefined?"No disponible":V(j,field)+suffix;
    static void Add(DataGridView g,params string[] values)=>g.Rows.Add(values.Cast<object>().ToArray());
    static string Activation(JsonElement j)=>Get(j,"status").ValueKind==JsonValueKind.Number?Get(j,"status").GetInt32() switch{0=>"Sin licencia",1=>"Activada",2=>"Periodo de gracia",3=>"Gracia adicional",4=>"Gracia no genuina",5=>"Notificación",6=>"Gracia extendida",_=>"No disponible"}:"No disponible";
    async Task Collect() {
        if(busy)return;if(MessageBox.Show(this,"Recopilación autorizada de este equipo. Cuando Windows informe una clave OEM, se incluirá protegida en el JSON para TICKETZ. ¿Continuar?","Inventario autorizado",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;busy=true;collect.Enabled=save.Enabled=mode.Enabled=showOem.Enabled=false;json=null;capture=default;foreach(var g in new[]{overview,hardware,software,licenses,diagnostic,peripherals,network,storage,battery,security})g.Rows.Clear();raw.Clear();progress.Visible=true;summaryLine.Text="Recopilando…";status.Text="Consultando información de Windows…";
        var full=mode.SelectedIndex==1;
        try{
            json=await Task.Run(()=>{var reader=new WindowsInventory();var id=Guid.NewGuid();var key=reader.ReadOemProductKey();return Arpynet.Portable.Capture.Build(reader,Environment.MachineName,full,id,DateTimeOffset.UtcNow,OemLicenseProtection.Seal(id,key));});
            using var doc=JsonDocument.Parse(json);capture=doc.RootElement.Clone();Populate();save.Enabled=true;status.Text="Captura completa. Revise las secciones y guarde el JSON.";
        }catch(Exception ex){summaryLine.Text="Captura no disponible";status.Text="No se pudo completar: "+ex.GetType().Name;json=null;}
        finally{busy=false;collect.Enabled=mode.Enabled=showOem.Enabled=true;progress.Visible=false;}
    }
    void Populate() {
        var sys=Get(capture,"system");var h=Get(capture,"health");var id=Get(capture,"identity");var e=Get(capture,"extended");var details=Get(e,"details");var acc=Get(capture,"domainIdentity");var sec=Get(sys,"security");
        summaryLine.Text=V(sys,"hostname")+"  ·  "+V(sys,"manufacturer")+" "+V(sys,"productName");
        foreach(var row in new[]{("Equipo",V(sys,"hostname")),("Fabricante",V(sys,"manufacturer")),("Modelo comercial",V(sys,"productName")),("Modelo",V(sys,"model")),("Serie",V(sys,"serialNumber")),("UUID",V(id,"hardwareUuid")),("Sistema operativo",V(sys,"os")),("Dominio del equipo",V(e,"joinedDomain")),("Cuenta Windows",V(acc,"username")),("Nombre completo",V(acc,"displayName")),("Procesador",V(sys,"cpuModel")),("Memoria instalada",Mark(sys,"ramInstalledGiB"," GiB")),("Programas encontrados",Get(details,"applications").ValueKind==JsonValueKind.Array?Get(details,"applications").GetArrayLength().ToString():"No disponible"),("Fecha de captura",V(capture,"capturedAtUtc"))})Add(overview,row.Item1,row.Item2);
        foreach(var row in new[]{("CPU",V(sys,"cpuModel")),("Núcleos / hilos",V(sys,"cpuCores")+" / "+V(sys,"cpuThreads")),("RAM instalada",Mark(sys,"ramInstalledGiB"," GiB")),("Ranuras RAM",V(e,"memorySlots")),("GPU",V(sys,"gpuModels")),("BIOS",V(id,"biosVersion")),("Placa base",V(e,"boardManufacturer")+" "+V(e,"boardProduct")),("Serie placa",V(e,"boardSerial"))})Add(hardware,row.Item1,row.Item2);
        foreach(var ram in List(Get(sys,"ramModules")))Add(hardware,"Módulo RAM "+V(ram,"deviceLocator"),Mark(ram,"capacityGiB"," GiB")+" · "+V(ram,"manufacturer")+" · "+V(ram,"partNumber")+" · "+Mark(ram,"configuredSpeed"," MHz"));
        foreach(var d in List(Get(sys,"disks")))Add(hardware,"Disco "+V(d,"model"),Mark(d,"capacityGiB"," GiB")+" · "+V(d,"mediaType")+" · "+V(d,"busType")+" · Serie "+V(d,"serialNumber"));
        foreach(var d in List(Get(e,"volumes")))Add(hardware,"Volumen "+V(d,"drive"),Mark(d,"freeGiB"," GiB")+" libres / "+Mark(d,"capacityGiB"," GiB"));
        var profile=Get(details,"equipmentProfile");
        if(profile.ValueKind==JsonValueKind.Object){
            foreach(var row in new[]{("Frecuencia máxima CPU",Mark(profile,"cpuMaxMHz"," MHz")),("Socket CPU",V(profile,"cpuSocket")),("Caché L2",Mark(profile,"cpuL2KiB"," KiB")),("Caché L3",Mark(profile,"cpuL3KiB"," KiB")),("Fabricante BIOS",V(profile,"biosVendor")),("SMBIOS",V(profile,"smbiosMajor")+"."+V(profile,"smbiosMinor")),("RAM máxima reportada",Mark(profile,"maximumRamGiB"," GiB")),("Ranuras memoria",V(profile,"memorySockets")),("Arquitectura Windows",V(profile,"osArchitecture")),("Idioma Windows (LCID)",V(profile,"osLanguage")),("Tipo Windows (1 PC / 2 DC / 3 servidor)",V(profile,"osProductType"))})Add(hardware,row.Item1,row.Item2);
            foreach(var g in List(Get(profile,"graphics")))Add(hardware,"Gráficos "+V(g,"name"),"Controlador "+V(g,"driverVersion")+" · "+V(g,"driverDate")+" · Chip "+V(g,"processor")+" · "+V(g,"width")+" × "+V(g,"height")+" · "+Mark(g,"refreshHz"," Hz"));
            foreach(var a in List(Get(profile,"audio")))Add(peripherals,"Audio",V(a,"name"),V(a,"manufacturer")+" · "+V(a,"status"));
            foreach(var b in List(Get(profile,"batteries")))Add(peripherals,"Batería",V(b,"name"),"Química "+V(b,"chemistry")+" · "+Mark(b,"designMilliVolts"," mV")+" · "+V(b,"status"));
            licenseNote.Text="ID de producto Windows (no es clave): "+V(profile,"windowsProductId")+" · Clave OEM protegida para TICKETZ; el estado de activación y los sufijos son independientes.";
        }else licenseNote.Text="Ejecute una captura completa para ver información de licencias.";
        var config=Get(details,"windowsConfiguration");
        foreach(var row in new[]{("Versión Windows (DisplayVersion)",V(config,"displayVersion")),("Edición Windows",V(config,"editionId")),("Tipo de instalación",V(config,"installationType")),("Revisión de compilación (UBR)",V(config,"updateBuildRevision")),("Zona horaria",V(config,"timeZone"))})Add(overview,row.Item1,row.Item2);
        var net=Get(details,"networkConfig");
        foreach(var n in List(Get(net,"interfaces"))){
            var name=V(n,"name");
            Add(network,name,"Adaptador / tipo",V(n,"description")+" · "+V(n,"type"));
            Add(network,name,"Estado / velocidad",V(n,"status")+" · "+Mark(n,"speedMbps"," Mbps"));
            Add(network,name,"Dirección MAC",V(n,"mac"));
            Add(network,name,"IP / prefijo",string.Join(", ",List(Get(n,"addresses")).Select(a=>V(a,"address")+"/"+V(a,"prefixLength"))) is string ips&&ips.Length>0?ips:"Sin IP reportada");
            Add(network,name,"Puerta de enlace",V(n,"gateways"));Add(network,name,"DNS",V(n,"dnsServers"));
            Add(network,name,"DHCP IPv4",V(n,"dhcpEnabled"));Add(network,name,"MTU IPv4",V(n,"mtu"));
        }
        if(network.Rows.Count==0)Add(network,"Red","Consulta",V(net,"available")=="Sí"?"Sin interfaces registradas":"No disponible; ejecute captura completa");
        if(Get(net,"truncated").ValueKind==JsonValueKind.True)Add(network,"Red","Cobertura","Se alcanzó el límite de interfaces o direcciones.");
        var dev=Get(details,"localDeviceProfile");
        foreach(var x in List(Get(dev,"devices")))Add(peripherals,V(x,"category"),V(x,"name"),V(x,"manufacturer")+" · "+V(x,"status")+" · Código "+V(x,"errorCode"));
        foreach(var x in List(Get(dev,"monitorIdentities")))Add(peripherals,"Monitor EDID",V(x,"name"),V(x,"manufacturer")+" · Modelo "+V(x,"modelCode")+" · Serie "+V(x,"serial")+" · Año "+V(x,"year"));
        foreach(var x in List(Get(dev,"drivers")))Add(peripherals,"Controlador "+V(x,"category"),V(x,"name"),V(x,"version")+" · "+V(x,"manufacturer")+" · Firmado: "+V(x,"signed"));
        if(Get(dev,"devicesTruncated").ValueKind==JsonValueKind.True||Get(dev,"driversTruncated").ValueKind==JsonValueKind.True)Add(peripherals,"Cobertura","Lista parcial","Se alcanzó el límite de dispositivos/controladores.");
        var m=Get(details,"maintenanceProfile");
        var adv=Get(details,"advancedDiagnostics");
        foreach(var z in List(Get(adv,"thermalZones")))Add(diagnostic,"Zona térmica ACPI "+V(z,"zone"),Mark(z,"temperatureC"," °C")+" · No identifica necesariamente el procesador");
        if(!List(Get(adv,"thermalZones")).Any())Add(diagnostic,"Temperatura CPU","No disponible mediante sensores nativos identificables");
        foreach(var d in List(Get(adv,"smart")))Add(storage,"Contadores ampliados · ID "+V(d,"deviceId"),"Lectura total/corregida "+V(d,"readErrorsTotal")+"/"+V(d,"readErrorsCorrected")+" · Escritura total/corregida "+V(d,"writeErrorsTotal")+"/"+V(d,"writeErrorsCorrected")+" · Ciclos "+V(d,"startStopCycles")+" · Carga/descarga "+V(d,"loadUnloadCycles")+" · Latencia máxima L/E "+V(d,"readLatencyMaxMs")+"/"+V(d,"writeLatencyMaxMs")+" ms");
        foreach(var d in List(Get(adv,"bitlockerConversion")))Add(security,"Cifrado BitLocker "+V(d,"drive"),Mark(d,"encryptionPercent"," %")+" · Estado de conversión "+V(d,"conversionStatus"));
        foreach(var d in List(Get(m,"storage")))Add(storage,"Disco "+V(d,"name"),"ID "+V(d,"deviceId")+" · Firmware "+V(d,"firmware")+" · "+Mark(d,"sizeGiB"," GiB")+" · Salud (código) "+V(d,"healthStatus"));
        foreach(var d in List(Get(m,"reliability")))Add(storage,"Fiabilidad · ID "+V(d,"deviceId"),"Temperatura "+Mark(d,"temperatureC"," °C")+" · Desgaste "+Mark(d,"wearPercent"," %")+" · "+Mark(d,"powerOnHours"," horas")+" · Errores lectura/escritura "+V(d,"readErrorsUncorrected")+"/"+V(d,"writeErrorsUncorrected"));
        foreach(var d in List(Get(m,"partitions")))Add(storage,"Partición "+V(d,"diskNumber")+"/"+V(d,"partitionNumber"),V(d,"drive")+" · "+Mark(d,"sizeGiB"," GiB")+" · Arranque "+V(d,"boot")+" · Sistema "+V(d,"system"));
        foreach(var d in List(Get(e,"volumes")))Add(storage,"Volumen "+V(d,"drive"),Mark(d,"freeGiB"," GiB")+" libres de "+Mark(d,"capacityGiB"," GiB")+" · "+Mark(d,"freePercent"," %"));
        if(Get(m,"reliabilityAvailable").ValueKind!=JsonValueKind.True||!List(Get(m,"reliability")).Any())Add(storage,"Contadores de fiabilidad","No disponibles o no asociados de forma inequívoca.");
        foreach(var d in List(Get(m,"memory")))Add(hardware,"Memoria "+V(d,"locator"),Mark(d,"capacityGiB"," GiB")+" · Factor "+V(d,"formFactor")+" · Tipo SMBIOS "+V(d,"memoryType")+" · Velocidad "+V(d,"nominalSpeed")+" · "+Mark(d,"voltageMv"," mV"));
        foreach(var d in List(Get(m,"processors")))Add(hardware,"CPU "+V(d,"name"),V(d,"manufacturer")+" · Actual "+Mark(d,"currentMHz"," MHz")+" · Máxima "+Mark(d,"maxMHz"," MHz"));
        foreach(var d in List(Get(m,"graphicsMemory")))Add(hardware,"Memoria gráfica "+V(d,"name"),Mark(d,"reportedMiB"," MiB")+" (Windows, no necesariamente VRAM dedicada)");
        foreach(var d in List(Get(m,"firewall")))Add(security,"Firewall "+V(d,"profile"),V(d,"enabled"));
        foreach(var row in new[]{("TPM versión",V(m,"tpmSpecVersion")),("Defender firmas",V(m,"defenderSignatureVersion")),("Antigüedad firmas",Mark(m,"defenderSignatureAgeDays"," días")),("Última actualización de firmas",V(m,"defenderSignatureUpdated")),("Secure Boot",V(e,"secureBootEnabled")),("TPM habilitado",V(e,"tpmEnabled")),("Reinicio pendiente (Windows)",V(m,"rebootPending"))})Add(security,row.Item1,row.Item2);
        foreach(var d in List(Get(e,"bitlocker")))Add(security,"BitLocker "+V(d,"drive"),V(d,"protectionStatus") switch{"1"=>"Protegido","0"=>"No protegido",_=>"No disponible"});
        foreach(var row in new[]{("Carga",Mark(h,"batteryPercent"," %")),("Capacidad diseño",Mark(h,"batteryDesignMWh"," mWh")),("Capacidad completa",Mark(h,"batteryFullMWh"," mWh")),("Ciclos",V(h,"batteryCycleCount")),("Salud estimada",Mark(m,"batteryHealthPercent"," %"))})Add(battery,row.Item1,row.Item2);
        foreach(var d in List(Get(m,"updates")))Add(diagnostic,"Actualización "+V(d,"kb"),V(d,"installedOn"));
        foreach(var d in List(Get(m,"printers")))Add(peripherals,"Impresora (estado)",V(d,"name"),"Predeterminada "+V(d,"isDefault")+" · Estado "+V(d,"status")+" · Sin conexión "+V(d,"offline"));
        foreach(var d in List(Get(m,"monitorDimensions")))Add(peripherals,"Monitor (tamaño)","Dimensiones",V(d,"widthCm")+" × "+V(d,"heightCm")+" cm");
        foreach(var d in List(Get(m,"dhcp")))Add(network,V(d,"name"),"Concesión DHCP",V(d,"leaseObtained")+" → "+V(d,"leaseExpires"));
        bool Below(JsonElement x,string field,double limit)=>Get(x,field).ValueKind==JsonValueKind.Number&&Get(x,field).GetDouble()<limit;
        bool Above(JsonElement x,string field,double limit)=>Get(x,field).ValueKind==JsonValueKind.Number&&Get(x,field).GetDouble()>=limit;
        if(Below(h,"diskFreePercent",10))Add(diagnostic,"Revisar almacenamiento","Menos del 10 % libre en C:.");
        if(Below(m,"batteryHealthPercent",70))Add(diagnostic,"Revisar batería","Capacidad estimada inferior al 70 % del diseño.");
        if(List(Get(m,"reliability")).Any(x=>Above(x,"wearPercent",80)))Add(diagnostic,"Revisar SSD","Desgaste reportado igual o superior al 80 %.");
        if(Get(m,"rebootPending").ValueKind==JsonValueKind.True)Add(diagnostic,"Reinicio pendiente","Windows informa una actualización o servicio pendiente de reinicio.");
        PopulateSoftware();
        foreach(var l in List(Get(details,"licenses")))Add(licenses,V(l,"product"),V(l,"name"),Activation(l),V(l,"channel"),V(l,"graceMinutes"),Get(l,"keySuffix").ValueKind==JsonValueKind.String?"•••••-"+V(l,"keySuffix"):"No disponible");
        if(licenses.Rows.Count==0)Add(licenses,"Windows / Office","No hay datos de activación expuestos","No disponible","No disponible","No disponible","No disponible");

        foreach(var row in new[]{("Uso CPU",Mark(h,"cpuPercent"," %")),("Uso memoria",Mark(h,"memoryUsedPercent"," %")),("Disco libre",Mark(h,"diskFreePercent"," %")),("Batería",Mark(h,"batteryPercent"," %")),("Capacidad de diseño",Mark(h,"batteryDesignMWh"," mWh")),("Capacidad completa",Mark(h,"batteryFullMWh"," mWh")),("Ciclos batería",V(h,"batteryCycleCount")),("Antivirus",V(sec,"antivirusProducts")),("Defender activo",V(sec,"defenderAntivirusEnabled")),("Protección en tiempo real",V(sec,"defenderRealTimeProtectionEnabled")),("Secure Boot",V(e,"secureBootEnabled")),("TPM",V(e,"tpmEnabled")),("Actividad",Mark(e,"uptimeMinutes"," min")),("Windows build",V(sys,"osBuild")),("Actualizaciones KB",V(details,"updates"))})Add(diagnostic,row.Item1,row.Item2);
        foreach(var b in List(Get(e,"bitlocker")))Add(diagnostic,"BitLocker "+V(b,"drive"),V(b,"protectionStatus") switch{"1"=>"Protegido","0"=>"No protegido",_=>"No disponible"});
        foreach(var x in List(Get(details,"networkAdapters")))Add(peripherals,"Adaptador de red",V(x,"name"),V(x,"manufacturer")+" · "+Mark(x,"speedMbps"," Mbps")+" · Activo: "+V(x,"enabled"));
        foreach(var x in List(Get(details,"monitors")))Add(peripherals,"Monitor",V(x,"name"),V(x,"manufacturer")+" · "+V(x,"width")+" × "+V(x,"height"));
        foreach(var x in List(Get(details,"printers")))Add(peripherals,"Impresora local",V(x,"name"),V(x,"driver"));
        raw.Text=JsonSerializer.Serialize(capture,new JsonSerializerOptions{WriteIndented=true});tabs.SelectedIndex=0;
    }
    void PopulateSoftware(){
        software.Rows.Clear();var d=Get(Get(capture,"extended"),"details");var apps=List(Get(d,"applications")).ToArray();var q=search.Text.Trim();
        foreach(var x in apps.Where(x=>q.Length==0||new[]{V(x,"name"),V(x,"version"),V(x,"publisher")}.Any(v=>v.Contains(q,StringComparison.OrdinalIgnoreCase))))Add(software,V(x,"name"),V(x,"version"),V(x,"publisher"),V(x,"installDate"),V(x,"scope")=="machine"?"Equipo":"Usuario actual");
        softwareCount.Text=Get(d,"applicationsAvailable").ValueKind==JsonValueKind.True?$"{software.Rows.Count} de {apps.Length} programas"+(Get(d,"applicationsTruncated").ValueKind==JsonValueKind.True?" · Se alcanzó el límite de captura.":""):"Inventario de programas no disponible en esta captura.";
    }
    void Save(){
        if(json==null)return;var id=capture.GetProperty("captureId").GetGuid().ToString("N")[..8];
        using var picker=new SaveFileDialog{Filter="Inventario JSON (*.json)|*.json",AddExtension=true,DefaultExt="json",FileName=$"ARPYNET_{Environment.MachineName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{id}.json",OverwritePrompt=true};
        if(picker.ShowDialog(this)!=DialogResult.OK)return;
        try{if(!picker.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase))throw new IOException();using var stream=new FileStream(picker.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None);using var writer=new StreamWriter(stream,new UTF8Encoding(false));writer.Write(json);status.Text="JSON guardado correctamente.";}
        catch(IOException){MessageBox.Show("Elija un archivo nuevo y una carpeta con permisos.");}catch(UnauthorizedAccessException){MessageBox.Show("No tiene permiso de escritura en esa carpeta.");}
    }
}