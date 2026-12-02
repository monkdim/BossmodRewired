using BossMod;
using System.Text.Json;
static class Probe {
    public static void Go(string[] args) {
        Service.Config.Initialize();
        Service.LuminaGameData = new Lumina.GameData(args[2]);
        var replay=ReplayParserLog.ReadOperations(args[0]);var player=new ReplayPlayer(replay);var ws=player.WorldState;var rows=new List<object>();
        uint[] actions=[2367,2361,3294,3287,3298,3299,5329,5331,762,2353,27742,26422,26423,25519,25518];
        uint[] statuses=[398,639,12,2763,2764];
        using var e=ws.Actors.CastEvent.Subscribe((c,s)=>{if(actions.Contains(s.Action.ID))rows.Add(new{kind="event",at=ws.CurrentTime,action=s.Action.ID,caster=c.InstanceID,oid=c.OID,position=new[]{c.Position.X,c.Position.Z},rotation=s.Rotation.Rad,target=s.MainTargetID,location=new[]{s.TargetXZ.X,s.TargetXZ.Z},hits=s.Targets.Select(t=>new{id=t.ID,p=ws.Actors.Find(t.ID) is {} a?new[]{a.Position.X,a.Position.Z}:null}).ToArray()});});
        using var i=ws.Actors.IconAppeared.Subscribe((a,id,t)=>{if(id is 317 or 318 or 197 or 79 or 80 or 81 or 82)rows.Add(new{kind="icon",at=ws.CurrentTime,icon=id,actor=a.InstanceID,oid=a.OID,position=new[]{a.Position.X,a.Position.Z}});});
        using var st=ws.Actors.StatusGain.Subscribe((a,index)=>{var s=a.Statuses[index];if(statuses.Contains(s.ID))rows.Add(new{kind="status",at=ws.CurrentTime,status=s.ID,actor=a.InstanceID,expires=s.ExpireAt});});
        using var cast=ws.Actors.CastStarted.Subscribe(a=>{if(a.CastInfo is {} s&&actions.Contains(s.Action.ID))rows.Add(new{kind="cast",at=ws.CurrentTime,action=s.Action.ID,caster=a.InstanceID,oid=a.OID,position=new[]{a.Position.X,a.Position.Z},rotation=s.Rotation.Rad,duration=s.NPCRemainingTime});});
        while(player.TickForward()){}
        File.WriteAllText(args[1],JsonSerializer.Serialize(rows));
    }
}
