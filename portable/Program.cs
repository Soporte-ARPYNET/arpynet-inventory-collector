using System.Text;
using System.Text.Json;
namespace Arpynet.Portable;
internal static class Program {
    [STAThread] static void Main() {ApplicationConfiguration.Initialize();Application.Run(new InventoryForm());}
}
internal sealed class InventoryForm:Form {
    readonly ComboBox mode=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=180};
    readonly Button collect=new(){Text="Recopilar inventario",AutoSize=true};
    readonly Button save=new(){Text="Guardar JSON",AutoSize=true,Enabled=false};
    readonly Label status=new(){Text="Solo equipos autorizados. Captura manual, sin envío automático.",AutoSize=true};
    readonly TextBox result=new(){Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,WordWrap=false,Font=new Font("Consolas",10)};
    string? json; bool busy;
    public InventoryForm() {
        Text="ARPYNET Inventory Collector · Portable 1.0.5 QA";Width=900;Height=650;MinimumSize=new Size(600,400);StartPosition=FormStartPosition.CenterScreen;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(12)};
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mode.Items.AddRange(new object[]{"Rápido","Completo"});mode.SelectedIndex=0;
        var top=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};top.Controls.Add(mode);top.Controls.Add(collect);top.Controls.Add(save);
        layout.Controls.Add(top,0,0);layout.Controls.Add(result,0,1);layout.Controls.Add(status,0,2);Controls.Add(layout);
        collect.Click+=async (_,_)=>await Collect();save.Click+=(_,_)=>Save();FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
    }
    async Task Collect() {
        if(busy)return;busy=true;collect.Enabled=save.Enabled=mode.Enabled=false;json=null;result.Clear();status.Text="Obteniendo información de Windows...";
        var full=mode.SelectedIndex==1;
        try {
            json=await Task.Run(()=>Arpynet.Portable.Capture.Build(new WindowsInventory(),Environment.MachineName,full,Guid.NewGuid(),DateTimeOffset.UtcNow));
            result.Text=json;save.Enabled=true;status.Text="Revise los datos y guarde el JSON en una ubicación autorizada.";
        } catch(Exception ex){status.Text="No se pudo completar la captura: "+ex.GetType().Name;}
        finally{busy=false;collect.Enabled=mode.Enabled=true;}
    }
    void Save() {
        if(json==null)return;
        using var parsed=JsonDocument.Parse(json);var id=parsed.RootElement.GetProperty("captureId").GetGuid().ToString("N")[..8];
        using var picker=new SaveFileDialog{Filter="Inventario JSON (*.json)|*.json",AddExtension=true,DefaultExt="json",FileName=$"ARPYNET_{Environment.MachineName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{id}.json",OverwritePrompt=true};
        if(picker.ShowDialog(this)!=DialogResult.OK)return;
        try{if(!picker.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase))throw new IOException();using var stream=new FileStream(picker.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None);using var writer=new StreamWriter(stream,new UTF8Encoding(false));writer.Write(json);status.Text="JSON guardado correctamente.";}
        catch(IOException){MessageBox.Show("Elija un archivo nuevo y una carpeta con permisos.");}catch(UnauthorizedAccessException){MessageBox.Show("No tiene permiso de escritura en esa carpeta.");}
    }
}