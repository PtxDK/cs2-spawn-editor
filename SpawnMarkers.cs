using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Drawing;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Capabilities;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Menu;
using CounterStrikeSharp.API.Modules.Utils;
using CS2_SimpleAdminApi;

namespace Nvm.SpawnMarkers;
public sealed class SpawnMarkers : BasePlugin
{
    public override string ModuleName => "Spawn Markers";
    public override string ModuleVersion => "0.2.0";
    public override string ModuleAuthor => "PtxDK";
    private ICS2_SimpleAdminApi? api;
    private List<Spawn> points = new();
    private readonly Stack<List<Spawn>> undo = new();
    private readonly List<CBaseEntity> props = new();
    private bool visible;
    private bool backedUp;
    public sealed record Spawn(string team, string pos, string angle);
    public sealed record Layout(List<Spawn> spawnpoints);
    private string Draft => Path.Combine(ModuleDirectory,"drafts",Server.MapName+".json");
    private string Target => Path.GetFullPath(Path.Combine(ModuleDirectory,"..","Deathmatch","spawns",Server.MapName+".json"));
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public override void Load(bool hotReload)
    {
        AddCommand("css_addctspawn","Place a CT spawn at your feet",(player,command)=>{
            if(player!=null&&Allowed(player)) Edit(player,()=>Add(player,"ct"));
        });
        AddCommand("css_addtspawn","Place a T spawn at your feet",(player,command)=>{
            if(player!=null&&Allowed(player)) Edit(player,()=>Add(player,"t"));
        });
        AddCommand("css_removespawn","Remove the nearest spawn within 256 units",(player,command)=>{
            if(player!=null&&Allowed(player)) Edit(player,()=>RemoveNearest(player));
        });
        AddCommand("css_addspawn","Place a spawn for the team with fewer saved points",(player,command)=>{
            if(player==null||!Allowed(player))return;
            Edit(player,()=>{
                Add(player,points.Count(p=>p.team=="ct")<=points.Count(p=>p.team=="t")?"ct":"t");
            });
        });
        AddCommand("css_spawnmarkers","Open the admin spawn-marker menu",(player,command)=>{
            if(player==null) { command.ReplyToCommand($"[SpawnMarkers] map={Server.MapName}; CT={points.Count(p=>p.team=="ct")}; T={points.Count(p=>p.team=="t")}; visible={visible}; admin_api={api!=null}");return; }
            if(Allowed(player)&&api!=null) api.OpenMenu(Menu(player),player);
        });
        RegisterListener<Listeners.OnMapStart>(_=> {props.Clear();visible=false;backedUp=false;Read();});
        RegisterListener<Listeners.OnServerPrecacheResources>(manifest=> {
            manifest.AddResource("agents/models/ctm_sas/ctm_sas.vmdl");
            manifest.AddResource("agents/models/tm_leet/tm_leet_variantb.vmdl");
        });
        Read();
    }
    public override void OnAllPluginsLoaded(bool hotReload)
    {
        api=ICS2_SimpleAdminApi.PluginCapability.Get();
        if(api==null) throw new InvalidOperationException("CS2-SimpleAdmin API is required");
        api.RegisterMenuCategory("map_tools","Map tools","@css/root");
        api.RegisterMenu("map_tools","spawn_markers","Spawn markers",(Func<CCSPlayerController,object>)Menu,"@css/root","css_spawnmarkers");
        Console.WriteLine("[SpawnMarkers] Registered Admin > Map tools > Spawn markers.");
    }
    public override void Unload(bool hotReload)
    {
        ClearProps();api?.UnregisterMenu("map_tools","spawn_markers");
    }
    private bool Allowed(CCSPlayerController p)
    {
        if(!p.IsValid||!AdminManager.PlayerHasPermissions(p,"@css/root"))return false;
        return true;
    }
    private object Menu(CCSPlayerController player)
    {
        var menu=api!.CreateMenuWithBack($"Spawn markers: {Server.MapName} (CT {points.Count(p=>p.team=="ct")}, T {points.Count(p=>p.team=="t")})","map_tools",player);
        api.AddMenuOption(menu,"Place CT marker here",p=>Edit(p,()=>Add(p,"ct")));
        api.AddMenuOption(menu,"Place T marker here",p=>Edit(p,()=>Add(p,"t")));
        api.AddMenuOption(menu,"Remove nearest marker",p=>Edit(p,()=>RemoveNearest(p)),points.Count==0);
        api.AddMenuOption(menu,"Undo last edit",p=>Edit(p,()=>{points=undo.Pop();Persist();Rebuild();}),undo.Count==0);
        api.AddMenuOption(menu,visible?"Hide markers":"Show markers",p=>Edit(p,()=>{visible=!visible;Rebuild();}));
        api.AddMenuOption(menu,"Sync files / apply live spawns",p=>Edit(p,()=>Save(p)));
        return menu;
    }
    private void Edit(CCSPlayerController p,Action action)
    {
        if(!Allowed(p))return;
        try {RefreshFromDisk();action();}catch(Exception ex){Console.WriteLine($"[SpawnMarkers] {ex}");p.PrintToChat("[SpawnMarkers] Action failed; see server log.");}
    }
    private void Read()
    {
        points=new();undo.Clear();
        string? path=File.Exists(Target)?Target:File.Exists(Draft)?Draft:null;
        if(path==null)return;
        try {
            var loaded=JsonSerializer.Deserialize<Layout>(File.ReadAllText(path));
            if(loaded!=null) foreach(var point in loaded.spawnpoints) {if(point.team is not ("ct" or "t"))throw new InvalidDataException("Invalid team");Vector(point.pos);Vector(point.angle);points.Add(point);}
        }catch(Exception ex){points.Clear();Console.WriteLine($"[SpawnMarkers] Could not read {path}: {ex.Message}");}
    }
    private void RefreshFromDisk()
    {
        if(!File.Exists(Target))return;
        var saved=JsonSerializer.Deserialize<Layout>(File.ReadAllText(Target))??throw new InvalidDataException("Invalid spawn file");
        foreach(var point in saved.spawnpoints) {if(point.team is not ("ct" or "t"))throw new InvalidDataException("Invalid team");Vector(point.pos);Vector(point.angle);}
        if(!saved.spawnpoints.SequenceEqual(points)) {points=saved.spawnpoints;undo.Clear();}
    }
    private static float[] Vector(string value)
    {
        var values=value.Replace(",","").Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
        if(values.Length!=3||values.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Invalid XYZ/angle");return values;
    }
    private static string XYZ(float x,float y,float z)=>string.Format(CultureInfo.InvariantCulture,"{0:F2} {1:F2} {2:F2}",x,y,z);
    private void Add(CCSPlayerController player,string team)
    {
        var pawn=player.PlayerPawn.Value;
        if(!player.PawnIsAlive||pawn?.AbsOrigin==null) {player.PrintToChat("[SpawnMarkers] Join a team and be alive to place a point.");return;}
        var pos=pawn.AbsOrigin;
        if(points.Any(p=> {var v=Vector(p.pos);return Math.Pow(v[0]-pos.X,2)+Math.Pow(v[1]-pos.Y,2)+Math.Pow(v[2]-pos.Z,2)<16*16;})) {player.PrintToChat("[SpawnMarkers] A point is already within 16 units.");return;}
        undo.Push(new(points));
        points.Add(new(team,XYZ(pos.X,pos.Y,pos.Z),XYZ(0,pawn.EyeAngles.Y,0)));visible=true;Persist();Rebuild();
        player.PrintToChat($"[SpawnMarkers] Added {team.ToUpperInvariant()} point. Both files saved; CT {points.Count(p=>p.team=="ct")}, T {points.Count(p=>p.team=="t")}.");
    }
    private void RemoveNearest(CCSPlayerController player)
    {
        var pos=player.PlayerPawn.Value?.AbsOrigin;if(pos==null||points.Count==0)return;
        var nearest=points.Select((p,i)=>{var v=Vector(p.pos);return(i,d:Math.Pow(v[0]-pos.X,2)+Math.Pow(v[1]-pos.Y,2)+Math.Pow(v[2]-pos.Z,2));}).OrderBy(p=>p.d).First();
        if(nearest.d>256*256){player.PrintToChat("[SpawnMarkers] No marker within 256 units.");return;}
        undo.Push(new(points));points.RemoveAt(nearest.i);Persist();Rebuild();player.PrintToChat("[SpawnMarkers] Nearest point removed; draft saved.");
    }
    private void Persist()
    {
        if(!backedUp&&File.Exists(Target)) {
            string backup=Path.Combine(ModuleDirectory,"backups",Server.MapName+"-"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffffZ")+".json");
            Directory.CreateDirectory(Path.GetDirectoryName(backup)!);File.Copy(Target,backup);backedUp=true;
        }
        Write(Draft);Write(Target);
        ApplyLive();
    }
    private void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(new Layout(points),Json)+"\n");File.Move(temp,path,true);
    }
    private void Save(CCSPlayerController player)
    {
        Persist();player.PrintToChat("[SpawnMarkers] Both files synchronized. Live activation requires at least two CT and two T points; avoid map reloads while incomplete.");
    }
    private void ApplyLive()
    {
        if(points.Count(p=>p.team=="ct")<2||points.Count(p=>p.team=="t")<2) {
            Console.WriteLine("[SpawnMarkers] Files saved; incomplete layout not applied live (need two per team).");return;
        }
        // Optional integration: other CS2 roles can use the editor without Deathmatch installed.
        Type? apiType=null;
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()) {apiType=assembly.GetType("DeathmatchAPI.IDeathmatchAPI");if(apiType!=null)break;}
        if(apiType==null)return;
        Type capability=typeof(PluginCapability<>).MakeGenericType(apiType);
        object holder=Activator.CreateInstance(capability,new object[]{"deathmatch"})!;
        object? dm;
        try {dm=capability.GetMethod("Get")!.Invoke(holder,null);}catch(System.Reflection.TargetInvocationException ex) when(ex.InnerException is KeyNotFoundException){return;}
        if(dm==null)return;
        Type spawnType=apiType.Assembly.GetType("DeathmatchAPI.Helpers.SpawnData")!;
        var list=(System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(spawnType))!;
        foreach(var point in points) {
            var pos=Vector(point.pos);var angle=Vector(point.angle);object spawn=Activator.CreateInstance(spawnType)!;
            spawnType.GetProperty("Team")!.SetValue(spawn,point.team=="ct"?CsTeam.CounterTerrorist:CsTeam.Terrorist);
            spawnType.GetProperty("Position")!.SetValue(spawn,new CounterStrikeSharp.API.Modules.Utils.Vector(pos[0],pos[1],pos[2]));
            spawnType.GetProperty("Angle")!.SetValue(spawn,new QAngle(angle[0],angle[1],angle[2]));list.Add(spawn);
        }
        apiType.GetMethod("SetupCustomSpawns")!.Invoke(dm,new object[]{list,true});
        // Replace engine join/round-start entities too, not only the mod's teleport list.
        foreach(string name in new[]{"info_player_counterterrorist","info_player_terrorist","info_deathmatch_spawn"})
            foreach(var entity in Utilities.FindAllEntitiesByDesignerName<SpawnPoint>(name).ToList())if(entity.IsValid)entity.Remove();
        foreach(var point in points) {
            var pos=Vector(point.pos);var angle=Vector(point.angle);
            var entity=Utilities.CreateEntityByName<SpawnPoint>(point.team=="ct"?"info_player_counterterrorist":"info_player_terrorist");
            if(entity==null)throw new InvalidOperationException("Could not create engine spawn entity");
            entity.Teleport(new CounterStrikeSharp.API.Modules.Utils.Vector(pos[0],pos[1],pos[2]),new QAngle(angle[0],angle[1],angle[2]),null);entity.DispatchSpawn();
        }
        Type? evt=apiType.Assembly.GetTypes().FirstOrDefault(t=>t.Name=="OnSpawnPointsLoaded");
        if(evt!=null)apiType.GetMethod("TriggerEvent")!.Invoke(dm,new[]{Activator.CreateInstance(evt,new object[]{list})!});
        Console.WriteLine($"[SpawnMarkers] Applied {points.Count} live Deathmatch spawns and synchronized engine entities.");
    }
    private void ClearProps(){foreach(var prop in props)if(prop.IsValid)prop.Remove();props.Clear();}
    private void Rebuild()
    {
        ClearProps();if(!visible)return;
        int ct=0,t=0;
        foreach(var point in points)
        {
            var pos=Vector(point.pos);var angle=Vector(point.angle);bool isCt=point.team=="ct";string id=isCt?$"CT{++ct:00}":$"T{++t:00}";
            var model=Utilities.CreateEntityByName<CDynamicProp>("prop_dynamic");if(model==null)continue;
            model.DispatchSpawn();model.SetModel(isCt?"agents/models/ctm_sas/ctm_sas.vmdl":"agents/models/tm_leet/tm_leet_variantb.vmdl");model.UseAnimGraph=false;
            model.Render=isCt?Color.FromArgb(84,200,255):Color.FromArgb(255,189,89);model.Collision.SolidType=SolidType_t.SOLID_NONE;
            model.Teleport(new CounterStrikeSharp.API.Modules.Utils.Vector(pos[0],pos[1],pos[2]),new QAngle(angle[0],angle[1],angle[2]),new CounterStrikeSharp.API.Modules.Utils.Vector(0,0,0));props.Add(model);
            var label=Utilities.CreateEntityByName<CPointWorldText>("point_worldtext");if(label==null)continue;
            label.MessageText=id;label.FontSize=40;label.Color=model.Render;label.Fullbright=true;label.Enabled=true;label.WorldUnitsPerPx=0.2f;
            label.DispatchSpawn();label.Teleport(new CounterStrikeSharp.API.Modules.Utils.Vector(pos[0],pos[1],pos[2]+85),new QAngle(0,angle[1]+90,90),null);props.Add(label);
        }
    }
}
