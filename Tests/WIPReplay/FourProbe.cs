using BossMod;
using System.Text.Json;
static class FourProbe {
    public static void Go(string[] args) {
        Service.Config.Initialize();Service.LuminaGameData=new Lumina.GameData(args[2]);
        var replay=ReplayParserLog.ReadOperations(args[0]);var player=new ReplayPlayer(replay);var ws=player.WorldState;var rows=new List<object>();
        bool Near(Actor a)=>ws.CurrentCFCID switch {92=>a.Position.InCircle(new(440,280),65),111=>a.Position.InCircle(new(-145,300),65)||a.Position.InCircle(new(-300,-400),65),40=>a.Position.InCircle(new(-95.4f,-291.3f),60),_=>false};
        object A(Actor a)=>new{id=a.InstanceID,oid=a.OID,type=(int)a.Type,p=new[]{a.Position.X,a.Position.Z},prev=new[]{a.PrevPosition.X,a.PrevPosition.Z},rot=a.Rotation.Rad,radius=a.HitboxRadius,target=a.TargetID,hp=a.HPMP.CurHP,dead=a.IsDead,targetable=a.IsTargetable,model=a.ModelState.ModelState,anim1=a.ModelState.AnimState1,anim2=a.ModelState.AnimState2,eventState=a.EventState};
        object[] Players()=>ws.Actors.Where(a=>a.Type==ActorType.Player&&Near(a)).Select(A).ToArray();
        void Add(string kind,Actor a,object? value=null){if(Near(a))rows.Add(new{kind,at=ws.CurrentTime,a=A(a),value});}
        using var added=ws.Actors.Added.Subscribe(a=>{if(a.Type!=ActorType.Player)Add("spawn",a);});
        using var removed=ws.Actors.Removed.Subscribe(a=>{if(a.Type!=ActorType.Player)Add("despawn",a);});
        using var targetable=ws.Actors.IsTargetableChanged.Subscribe(a=>{if(a.Type!=ActorType.Player)Add("targetable",a);});
        using var combat=ws.Actors.InCombatChanged.Subscribe(a=>{if(a.Type!=ActorType.Player)Add("combat",a,a.InCombat);});
        using var model=ws.Actors.ModelStateChanged.Subscribe(a=>Add("model",a));
        using var state=ws.Actors.EventStateChanged.Subscribe(a=>Add("state",a));
        using var anim=ws.Actors.EventObjectAnimation.Subscribe((a,p1,p2)=>Add("eanim",a,new[]{p1,p2}));
        using var es=ws.Actors.EventObjectStateChange.Subscribe((a,s)=>Add("estate",a,s));
        using var timeline=ws.Actors.PlayActionTimelineEvent.Subscribe((a,t)=>Add("timeline",a,t));
        using var ts=ws.Actors.PlayActionTimelineSync.Subscribe((a,t)=>Add("timelinesync",a,t.Select(x=>new{id=x.Item1,timeline=x.Item2}).ToArray()));
        using var icon=ws.Actors.IconAppeared.Subscribe((a,i,t)=>Add("icon",a,new{icon=i,target=t}));
        using var tether=ws.Actors.Tethered.Subscribe(a=>Add("tether",a,new{id=a.Tether.ID,target=a.Tether.Target}));
        using var untether=ws.Actors.Untethered.Subscribe(a=>Add("untether",a,new{id=a.Tether.ID,target=a.Tether.Target}));
        using var status=ws.Actors.StatusGain.Subscribe((a,i)=>{var s=a.Statuses[i];if(s.ID is 398 or 636 or 637 or 210 or 280 or 443 or 152 or 153 or 621)Add("status",a,new{id=s.ID,extra=s.Extra,source=s.SourceID,expiry=s.ExpireAt});});
        using var death=ws.Actors.IsDeadChanged.Subscribe(a=>Add("death",a));
        using var map=ws.MapEffect.Subscribe(e=>{if(ws.CurrentCFCID is 92 or 111 or 40)rows.Add(new{kind="map",at=ws.CurrentTime,index=e.Index,state=e.State});});
        using var casts=ws.Actors.CastStarted.Subscribe(a=>{if(Near(a)&&a.Type!=ActorType.Player&&a.CastInfo is {} s)Add("cast",a,new{action=s.Action.ID,rot=s.Rotation.Rad,target=s.TargetID,location=new[]{s.LocXZ.X,s.LocXZ.Z},duration=s.NPCRemainingTime});});
        using var events=ws.Actors.CastEvent.Subscribe((a,s)=>{
            if(!Near(a)||a.Type==ActorType.Player||s.Action.ID is 872 or 1461 or 3306 or 3508)return;
            Add("event",a,new{action=s.Action.ID,target=s.MainTargetID,rot=s.Rotation.Rad,location=new[]{s.TargetXZ.X,s.TargetXZ.Z},players=Players(),hits=s.Targets.Select(t=>new{id=t.ID,effects=t.Effects.AsSpan().ToArray().Select(e=>new{type=(int)e.Type,value=e.Value,param0=e.Param0,param1=e.Param1,param2=e.Param2}).ToArray()}).ToArray()});
        });
        while(player.TickForward()){}
        File.WriteAllText(args[1],JsonSerializer.Serialize(rows));Console.WriteLine($"{rows.Count} focused events");
    }
}
