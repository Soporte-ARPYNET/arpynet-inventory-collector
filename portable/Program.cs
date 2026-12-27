using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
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
    readonly DataGridView overview=Grid("Campo","Valor"),hardware=Grid("Componente","Detalle"),software=Grid("Programa","Versión","Editor","Instalación","Ámbito"),licenses=Grid("Producto","Edición","Activación","Canal","Gracia (min)","Clave parcial"),diagnostic=Grid("Indicador","Valor"),peripherals=Grid("Tipo","Identificación","Detalle");
    readonly Label softwareCount=new(){AutoSize=true,ForeColor=Muted,Text="Ejecute una captura completa."};
    readonly Label licenseNote=new(){AutoSize=true,ForeColor=Muted,Text="Canal y gracia si Windows los informa. La clave parcial no es necesariamente la OEM."};
    readonly DataGridView remoteTools=Grid("Aplicación","Versión");
    readonly TextBox anyDesk=new(){MaxLength=18,Width=180},rustDesk=new(){MaxLength=18,Width=180},teamViewer=new(){MaxLength=18,Width=180};
    readonly CheckBox remoteConsent=new(){Text="Confirmo que tengo autorización y que los datos son solo IDs públicos de dispositivo.",AutoSize=true};
    readonly Button applyRemote=new(){Text="Confirmar IDs para exportación",AutoSize=true,Enabled=false};
    JsonElement capture;string? json;bool busy;
    public InventoryForm() {
        Text="ARPYNET · Inventory Collector 1.0.7 QA";ClientSize=new Size(1120,750);MinimumSize=new Size(760,540);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;
        Font=new Font("Segoe UI",10);BackColor=Surface;ForeColor=Ink;
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=new Padding(0)};
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,86));root.RowStyles.Add(new RowStyle(SizeType.Absolute,72));root.RowStyles.Add(new RowStyle(SizeType.Absolute,6));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
        var header=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Navy,Padding=new Padding(20,12,20,8),ColumnCount=2,RowCount=2};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(new Label{Text="ARPYNET  /  Inventario de equipos",ForeColor=Color.White,Font=new Font("Segoe UI",19,FontStyle.Bold),AutoSize=true},0,0);
        header.Controls.Add(new Label{Text="Portable 1.0.7 · QA",ForeColor=Color.FromArgb(181,218,247),AutoSize=true,Anchor=AnchorStyles.Right},1,0);
        header.Controls.Add(new Label{Text="Captura local  •  Sin instalación  •  Exportación manual a TICKETZ",ForeColor=Color.FromArgb(200,214,228),AutoSize=true},0,1);
        root.Controls.Add(header,0,0);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,Padding=new Padding(16,12,16,6),BackColor=Color.White};
        mode.Items.AddRange(new object[]{"Rápido","Completo"});mode.SelectedIndex=1;
        foreach(var b in new[]{collect,save}){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=1;b.Padding=new Padding(12,6,12,6);b.Margin=new Padding(8,0,0,0);}
        collect.BackColor=Blue;collect.ForeColor=Color.White;collect.FlatAppearance.BorderColor=Blue;save.BackColor=Color.White;save.ForeColor=Blue;save.FlatAppearance.BorderColor=Blue;
        bar.Controls.Add(new Label{Text="Tipo de captura",AutoSize=true,Padding=new Padding(0,7,0,0)});bar.Controls.Add(mode);bar.Controls.Add(collect);bar.Controls.Add(save);root.Controls.Add(bar,0,1);root.Controls.Add(progress,0,2);
        var summary=PanelFor(overview,summaryLine);tabs.TabPages.Add(Page("Resumen",summary));tabs.TabPages.Add(Page("Hardware",hardware));
        var softwarePanel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(0,6,0,0)};softwarePanel.RowStyles.Add(new RowStyle(SizeType.Absolute,38));softwarePanel.RowStyles.Add(new RowStyle(SizeType.Absolute,28));softwarePanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));softwarePanel.Controls.Add(search,0,0);softwarePanel.Controls.Add(softwareCount,0,1);softwarePanel.Controls.Add(software,0,2);tabs.TabPages.Add(Page("Software",softwarePanel));
        tabs.TabPages.Add(Page("Licencias",PanelFor(licenses,licenseNote)));tabs.TabPages.Add(Page("Acceso remoto",RemotePanel()));tabs.TabPages.Add(Page("Diagnóstico",diagnostic));tabs.TabPages.Add(Page("Periféricos",peripherals));tabs.TabPages.Add(Page("JSON",raw));
        var content=new Panel{Dock=DockStyle.Fill,Padding=new Padding(12,10,12,8)};content.Controls.Add(tabs);root.Controls.Add(content,0,3);
        var footer=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(16,7,8,0)};footer.Controls.Add(status);root.Controls.Add(footer,0,4);Controls.Add(root);
        collect.Click+=async (_,_)=>await Collect();save.Click+=(_,_)=>Save();search.TextChanged+=(_,_)=>PopulateSoftware();FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
    }
    Control RemotePanel(){
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4};
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,48));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,126));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        panel.Controls.Add(new Label{Text="Inventario de aplicaciones instaladas. No se consultan sus archivos de configuración ni se inicia conexión.\nIDs opcionales: copie el ID visible en la aplicación autorizada; no introduzca contraseñas.",AutoSize=true,ForeColor=Muted},0,0);
        panel.Controls.Add(remoteTools,0,1);
        var inputs=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,AutoScroll=true};inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(var (label,box,i) in new[]{("AnyDesk",anyDesk,0),("RustDesk",rustDesk,1),("TeamViewer",teamViewer,2)}){inputs.Controls.Add(new Label{Text=label,AutoSize=true},0,i);inputs.Controls.Add(box,1,i);}
        inputs.Controls.Add(remoteConsent,0,3);inputs.SetColumnSpan(remoteConsent,2);panel.Controls.Add(inputs,0,2);
        panel.Controls.Add(applyRemote,0,3);applyRemote.Click+=(_,_)=>ApplyRemote();return panel;
    }
    void ApplyRemote(){
        if(json==null||busy||Get(Get(capture,"extended"),"details").ValueKind!=JsonValueKind.Object)return;
        var ids=new List<object>();
        foreach(var (name,box) in new[]{("AnyDesk",anyDesk),("RustDesk",rustDesk),("TeamViewer",teamViewer)}){
            var value=box.Text.Trim().Replace(" ","");
            if(value.Length==0)continue;
            if(!Regex.IsMatch(value,@"^[0-9]{6,16}$")){MessageBox.Show("Introduzca únicamente el ID numérico visible de "+name+". No introduzca códigos de sesión.");return;}
            ids.Add(new{product=name,deviceId=value,source="manual_confirmed"});
        }
        if(ids.Count>0&&!remoteConsent.Checked){MessageBox.Show("Confirme la autorización antes de incluir identificadores.");return;}
        var node=JsonNode.Parse(json)!;node["extended"]!["details"]!["remoteIdentifiers"]=JsonSerializer.SerializeToNode(ids);
        var next=node.ToJsonString();if(Encoding.UTF8.GetByteCount(next)>262144){MessageBox.Show("La captura supera el límite de tamaño.");return;}
        json=next;using var doc=JsonDocument.Parse(json);capture=doc.RootElement.Clone();
        raw.Text=JsonSerializer.Serialize(capture,new JsonSerializerOptions{WriteIndented=true});status.Text=ids.Count==0?"IDs omitidos de la exportación.":"IDs confirmados para exportación.";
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
        if(busy)return;busy=true;collect.Enabled=save.Enabled=mode.Enabled=false;json=null;capture=default;foreach(var g in new[]{overview,hardware,software,licenses,diagnostic,peripherals,remoteTools})g.Rows.Clear();anyDesk.Clear();rustDesk.Clear();teamViewer.Clear();remoteConsent.Checked=false;applyRemote.Enabled=false;raw.Clear();progress.Visible=true;summaryLine.Text="Recopilando…";status.Text="Consultando información de Windows…";
        var full=mode.SelectedIndex==1;
        try{
            json=await Task.Run(()=>Arpynet.Portable.Capture.Build(new WindowsInventory(),Environment.MachineName,full,Guid.NewGuid(),DateTimeOffset.UtcNow));
            using var doc=JsonDocument.Parse(json);capture=doc.RootElement.Clone();Populate();applyRemote.Enabled=full;save.Enabled=true;status.Text="Captura completa. Revise las secciones y guarde el JSON.";
        }catch(Exception ex){summaryLine.Text="Captura no disponible";status.Text="No se pudo completar: "+ex.GetType().Name;json=null;}
        finally{busy=false;collect.Enabled=mode.Enabled=true;progress.Visible=false;}
    }
    void Populate() {
        var sys=Get(capture,"system");var h=Get(capture,"health");var id=Get(capture,"identity");var e=Get(capture,"extended");var details=Get(e,"details");var acc=Get(capture,"domainIdentity");var sec=Get(sys,"security");
        summaryLine.Text=V(sys,"hostname")+"  ·  "+V(sys,"manufacturer")+" "+V(sys,"productName");
        foreach(var row in new[]{("Equipo",V(sys,"hostname")),("Fabricante",V(sys,"manufacturer")),("Modelo comercial",V(sys,"productName")),("Modelo",V(sys,"model")),("Serie",V(sys,"serialNumber")),("UUID",V(id,"hardwareUuid")),("Sistema operativo",V(sys,"os")),("Dominio del equipo",V(e,"joinedDomain")),("Cuenta Windows",V(acc,"username")),("Nombre completo",V(acc,"displayName")),("Procesador",V(sys,"cpuModel")),("Memoria instalada",Mark(sys,"ramInstalledGiB"," GiB")),("Programas encontrados",Get(details,"applications").ValueKind==JsonValueKind.Array?Get(details,"applications").GetArrayLength().ToString():"No disponible"),("Fecha de captura",V(capture,"capturedAtUtc"))})Add(overview,row.Item1,row.Item2);
        foreach(var row in new[]{("CPU",V(sys,"cpuModel")),("Núcleos / hilos",V(sys,"cpuCores")+" / "+V(sys,"cpuThreads")),("RAM instalada",Mark(sys,"ramInstalledGiB"," GiB")),("Ranuras RAM",V(e,"memorySlots")),("GPU",V(sys,"gpuModels")),("BIOS",V(id,"biosVersion")),("Placa base",V(e,"boardManufacturer")+" "+V(e,"boardProduct")),("Serie placa",V(e,"boardSerial"))})Add(hardware,row.Item1,row.Item2);
        foreach(var ram in List(Get(sys,"ramModules")))Add(hardware,"Módulo RAM "+V(ram,"deviceLocator"),Mark(ram,"capacityGiB"," GiB")+" · "+V(ram,"manufacturer")+" · "+V(ram,"partNumber")+" · "+Mark(ram,"configuredSpeed"," MHz"));
        foreach(var d in List(Get(sys,"disks")))Add(hardware,"Disco "+V(d,"model"),Mark(d,"capacityGiB"," GiB")+" · "+V(d,"mediaType")+" · "+V(d,"busType")+" · Serie "+V(d,"serialNumber"));
        foreach(var d in List(Get(e,"volumes")))Add(hardware,"Volumen "+V(d,"drive"),Mark(d,"freeGiB"," GiB")+" libres / "+Mark(d,"capacityGiB"," GiB"));
        PopulateSoftware();
        foreach(var l in List(Get(details,"licenses")))Add(licenses,V(l,"product"),V(l,"name"),Activation(l),V(l,"channel"),V(l,"graceMinutes"),Get(l,"keySuffix").ValueKind==JsonValueKind.String?"•••••-"+V(l,"keySuffix"):"No disponible");
        if(licenses.Rows.Count==0)Add(licenses,"Windows / Office","No hay datos de activación expuestos","No disponible","No disponible","No disponible","No disponible");
        foreach(var tool in List(Get(details,"remoteTools")))Add(remoteTools,V(tool,"product"),V(tool,"version"));
        if(remoteTools.Rows.Count==0)Add(remoteTools,"No detectado / no disponible","Puede registrar un ID manual si corresponde.");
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