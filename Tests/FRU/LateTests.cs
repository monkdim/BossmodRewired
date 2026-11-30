using BossMod;
using BossMod.Dawntrail.Ultimate.FRU;

static class LateTests
{
    static BossModule Module(bool reverse=false)
    {
        Service.Config.Current = new();
        var m = new BossModule();
        if (reverse) Array.Reverse(m.Raid.RoleBySlot);
        for (var s=0;s<8;s++) {var r=m.Raid.RoleBySlot[s];var a=m.Raid.Actors[s];a.Name=$"Role{r}";a.Role=r<2?Role.Tank:r<4?Role.Healer:r<6?Role.Melee:Role.Ranged;a.Class=new(r<4);}
        return m;
    }
    static void Status(BossComponent c,BossModule m,int slot,SID id,double duration=10)
    {var s=new ActorStatus((uint)id,m.WorldState.FutureTime(duration));c.OnStatusGain(m.Raid.Actors[slot],ref s);}
    static IEnumerable<int[]> Permutations(int[] values)
    {
        if (values.Length==0) {yield return [];yield break;}
        foreach(var v in values.Distinct()) {var list=values.ToList();list.Remove(v);foreach(var rest in Permutations(list.ToArray()))yield return new[]{v}.Concat(rest).ToArray();}
    }
    public static void Run(Action<bool,string> check)
    {
        using (var json=System.Text.Json.JsonDocument.Parse("{\"NaurP1P2\":true,\"P1FixedTethers\":true,\"P4NaurDarklit\":true}"))
        {
            var config=new FRUConfig();config.Deserialize(json.RootElement,new());
            check(config.NaurP3P5,"An existing complete NAUR preset gets the late-phase guidance");
        }
        using (var json=System.Text.Json.JsonDocument.Parse("{}"))
        {
            var config=new FRUConfig();config.Deserialize(json.RootElement,new());
            check(!config.NaurP3P5,"A legacy custom setup does not silently enable NAUR routes");
        }
        // Recorded timings are not asserted here: these are controlled source-event/geometry cases.
        foreach(var orders in Permutations([0,0,1,1,2,2,3,3])) foreach(var reverse in new[]{false,true})
        {
            var m=Module(reverse);var c=new P3ApocalypseDarkWater(m);
            for(var slot=0;slot<8;slot++) if(orders[m.Raid.RoleBySlot[slot]] is var order && order>0) {
                Status(c,m,slot,SID.SpellInWaitingDarkWater,order==1?10:order==2?29:38);
                Status(c,m,slot,SID.SpellInWaitingDarkWater,order==1?10:order==2?29:38);
            }
            check(c.NumStatuses==6,"Apocalypse duplicates do not count as new players");
            foreach(var group in new[]{1,2}) check(c.States.Take(8).Where(s=>s.AssignedGroup==group).Select(s=>s.Order).Order().SequenceEqual(new[]{0,1,2,3}),"Every Apocalypse group has exactly one of each timer, including none");
            for(var slot=0;slot<8;slot++) if(c.SwapPartners[slot] is var p && p>=0) check(c.SwapPartners[p]==slot&&c.States[p].InitialGroup!=c.States[slot].InitialGroup,"Named swap is reciprocal and crosses groups");
            c.ShowOrder(3);
            check(c.Stacks.Count==2&&c.Stacks.All(s=>s.ForbiddenPlayers.NumSetBits()==4),"Third-water targets restrict soaks to their assigned four players");
            for(var slot=0;slot<8;slot++) check(c.Stacks.Count(s=>!s.ForbiddenPlayers[slot])==1,"Every player has one water-stack destination");
        }

        // All support/DPS fire timer combinations, both possible ice roles, and all eight Y rotations.
        foreach(var supports in Permutations([1,2,3,3])) foreach(var dps in Permutations([1,1,2,3])) foreach(var iceSupport in new[]{false,true}) for(var rotation=0;rotation<8;rotation++)
        {
            var m=Module(rotation%2!=0);var c=new P3UltimateRelativity(m);var facing=(rotation*45f).Degrees();
            foreach(var degrees in new[]{-45f,45f,180f}) {
                var h=new Actor{InstanceID=(ulong)(1000+degrees+45),OID=(uint)OID.DelightsHourglass,Position=m.Center+9.5f*(facing+degrees.Degrees()).ToDirection()};
                var t=new ActorTetherInfo((uint)TetherID.UltimateRelativityQuicken,999);
                c.OnTethered(h,t);c.OnTethered(h,t);
            }
            check(c.States.Take(8).All(s=>s.AssignedDir==default),"UR waits for timers even when Y arrives first");
            for(var slot=0;slot<8;slot++) {
                var role=m.Raid.RoleBySlot[slot];var order=role<4?supports[role]:dps[role-4];
                var ice=role<4?iceSupport&&order==1:!iceSupport&&order==3;
                Status(c,m,slot,ice?SID.SpellInWaitingDarkBlizzard:SID.SpellInWaitingDarkFire,ice?20:order*10);
                Status(c,m,slot,SID.SpellInWaitingReturn,order==3?26:16);
            }
            check(c.States.Take(8).All(s=>s.AssignedDir.LengthSq()>0.99f),"All UR roles get a direction with complete evidence");
            for(var i=0;i<8;i++) for(var j=i+1;j<8;j++) check((c.States[i].AssignedDir-c.States[j].AssignedDir).LengthSq()>0.5f,"UR has eight distinct clock spots");
            var shortSupport=Array.FindIndex(supports,o=>o==1);var slotN=Array.IndexOf(m.Raid.RoleBySlot,shortSupport);
            check(c.States[slotN].AssignedDir.Dot(facing.ToDirection())>0.99f,"Short-fire or ice support uses Y-relative north");
            var slotS=Array.IndexOf(m.Raid.RoleBySlot,4+Array.FindIndex(dps,o=>o==3));
            check(c.States[slotS].AssignedDir.Dot(facing.ToDirection())<-.99f,"Long-fire or ice DPS uses Y-relative south");
        }

        // Darklit: every legal tether composition/cycle, every legal water pair; water may arrive last.
        for(var healer=2;healer<4;healer++) for(var tank=0;tank<2;tank++) for(var d1=4;d1<8;d1++) for(var d2=d1+1;d2<8;d2++)
        foreach(var tail in new[]{new[]{tank,d1,d2},new[]{d1,tank,d2},new[]{d1,d2,tank}})
        foreach(var reverse in new[]{false,true})
        {
            var chain=new[]{healer}.Concat(tail).ToArray();
            foreach(var wetT in chain) foreach(var wetU in Enumerable.Range(0,8).Except(chain))
            {
                var m=Module(reverse);var c=new P4DarklitDragonsong(m);
                foreach(var role in chain) {var slot=Array.IndexOf(m.Raid.RoleBySlot,role);var next=chain[(Array.IndexOf(chain,role)+1)%4];var t=new ActorTetherInfo((uint)TetherID.LightRampantChains,m.Raid.Actors[Array.IndexOf(m.Raid.RoleBySlot,next)].InstanceID);c.OnTethered(m.Raid.Actors[slot],t);c.OnTethered(m.Raid.Actors[slot],t);}
                check(!c.AssignmentsReady,"Darklit waits for both water statuses");
                Status(c,m,Array.IndexOf(m.Raid.RoleBySlot,wetT),SID.SpellInWaitingDarkWater);
                Status(c,m,Array.IndexOf(m.Raid.RoleBySlot,wetU),SID.SpellInWaitingDarkWater);
                check(c.AssignmentsReady&&(c.AssignS&c.Stacks).NumSetBits()==1,"Darklit always assigns one water north and one south");
                check((c.TowerSoakers&c.AssignS).NumSetBits()==2,"Darklit towers have two players each");
                var baits=Enumerable.Range(0,8).Where(s=>!c.TowerSoakers[s]).Select(s=>(c.AssignS[s],c.AssignE[s])).Distinct().Count();
                check(baits==4,"Darklit has exactly one bait per quadrant after vertical swaps");
                for(var s=0;s<8;s++) if(c.WaterSwapPartner[s] is var p && p>=0) check(c.WaterSwapPartner[p]==s&&!c.TowerSoakers[s]&&!c.TowerSoakers[p],"Only untethered vertical buddies swap water");
                var spots=Enumerable.Range(0,8).Select(s=>FRUNaurLate.DarklitSpread(c.TowerSoakers[s],c.AssignE[s],c.AssignS[s],m.Raid.RoleBySlot[s]<4)).ToArray();
                for(var s=0;s<8;s++) {check((spots[s]-new WDir(0,-14)).LengthSq()>9*9,"Darklit spread avoids fragment hitbox plus 5y jump");for(var p=s+1;p<8;p++)check((spots[s]-spots[p]).LengthSq()>6*6,"Darklit personal spreads have clearance");}
            }
        }

        // CT role sides must survive duplicated Wyrmclaw events and reordered ice/claw statuses.
        foreach(var claw in Permutations([0,0,1,1,2,3,4,5]).Take(300))
        {
            var m=Module();var c=new P4CrystallizeTime(m);
            for(var s=0;s<8;s++) if(claw[s]<2) {
                Status(c,m,s,claw[s]==0?SID.SpellInWaitingDarkAero:SID.SpellInWaitingDarkBlizzard);
                Status(c,m,s,SID.Wyrmclaw,claw[s]==0?40:17);Status(c,m,s,SID.Wyrmclaw,claw[s]==0?40:17);
            }
            foreach(var mech in new[]{P4CrystallizeTime.Mechanic.ClawAir,P4CrystallizeTime.Mechanic.ClawBlizzard}) check(Enumerable.Range(0,8).Where(s=>c.PlayerMechanics[s]==mech).Select(s=>c.ClawSides[s]).Order().SequenceEqual(new[]{-1,1}),"CT duplicates preserve one claw on each side");
        }
        foreach(var corner in new[]{new WDir(1,1),new WDir(1,-1),new WDir(-1,1),new WDir(-1,-1)}) {
            var spots=Enumerable.Range(0,8).Select(r=>FRUNaurLate.CTSpread(r,corner)!.Value).ToArray();
            for(var s=0;s<8;s++) {check(spots[s].LengthSq()<19*19,"CT spread inside arena");check((spots[s]-new WDir(0,-14)).LengthSq()>9*9,"CT spread clears north crystal");for(var p=s+1;p<8;p++)check((spots[s]-spots[p]).LengthSq()>6*6,$"CT separation corner={corner} roles={s}/{p} spots={spots[s]}/{spots[p]}");}
        }
        check(FRUNaurLate.CleanseLocation(new(-13,0))==0&&FRUNaurLate.CleanseLocation(new(13,0))==1&&FRUNaurLate.CleanseLocation(new(-8,11))==2&&FRUNaurLate.CleanseLocation(new(8,11))==3,"CT cleanses follow locations, independent of spawn order");
        foreach(var bad in new[]{new WDir(0,0),new WDir(0,13),new WDir(-10,-10),new WDir(30,0),new WDir(-10,4)})check(FRUNaurLate.CleanseLocation(bad)==-1,"Ambiguous/misplaced cleanse puddle is not assigned");

        foreach(var solo in new[]{false,true})foreach(var after in new[]{false,true})foreach(var otFirst in new[]{false,true}) {
            var m=Module(true);Service.Config.Current.NaurAkhMornSolo=solo;Service.Config.Current.NaurAkhMornFirstSoloOT=otFirst;var c=new P4AkhMorn(m){AfterCT=after};
            for(var role=0;role<2;role++)c.OnCastStarted(new(){TargetID=m.Raid.Actors[Array.IndexOf(m.Raid.RoleBySlot,role)].InstanceID},new(new((uint)(role==0?AID.AkhMornUsurper:AID.AkhMornOracle))));
            check(c.Stacks.Sum(s=>s.MinSize)==8&&c.Stacks.Sum(s=>s.MaxSize)==8,"Both Akh Morn variants require exactly eight assigned soakers");
            for(var s=0;s<8;s++)check(c.Stacks.Count(st=>!st.ForbiddenPlayers[s])==1,"Each player belongs to exactly one Akh Morn stack");
            check(c.Stacks.Select(s=>s.MinSize).Order().SequenceEqual(solo?new[]{1,7}:new[]{4,4}),"7/1 has no spurious four-player solo warning");
        }
        {
            var m=Module();Service.Config.Current.NaurAkhMornSolo=true;var c=new P4AkhMorn(m);
            c.OnCastStarted(new(){TargetID=m.Raid.Actors[0].InstanceID},new(new((uint)AID.AkhMornUsurper)));
            check(c.Stacks[0].MinSize==1,"First Akh Morn defaults to MT solo when 7/1 selected");
            c.AfterCT=true;
            check(c.Stacks[0].MinSize==7&&c.Stacks[0].ForbiddenPlayers[1]&&!c.Stacks[0].ForbiddenPlayers[0],"Post-CT initializer repairs a cast replayed during component activation");
        }

        foreach(var first in new byte[]{51,52,53})foreach(var reverse in new[]{false,true})foreach(var darkFirst in new[]{false,true}) {
            var m=Module(reverse);var c=new P5ParadiseRegainedTowers(m);
            check(c.PersonalSpot(0)==null,"Paradise has no destination without first tower");
            foreach(var index in new[]{first}.Concat(new byte[]{51,52,53}.Where(i=>i!=first))) {c.OnMapEffect(index,0x00020001);c.OnMapEffect(index,0x00020001);}
            check(c.Towers.Count==3&&c.Towers.All(t=>t.ForbiddenSoakers.NumSetBits()==6),"Each tower has exactly two assigned soakers despite duplicate map events");
            var south=c.Towers[0].Position-m.Center;var angle=Angle.FromDirection(south);
            check(c.PersonalSpot(Array.IndexOf(m.Raid.RoleBySlot,4))==null,"DPS wait until first wing is known");
            c.OnCastStarted(new(),new(new((uint)(darkFirst?AID.WingsDarkAndLightDL:AID.WingsDarkAndLightLD))));
            var firstTether=darkFirst?new WDir(0,2):10f*45f.Degrees().ToDirection();
            for(var slot=0;slot<8;slot++) if(m.Raid.RoleBySlot[slot]>=2) {
                var spot=c.PersonalSpot(slot)!.Value;
                check(!spot.InCircle(m.Center+FRUNaurLate.Rotate(firstTether,angle),4.7f),"First wing waiting spots clear closest/farthest tank tether plus marker radius");
                if(m.Raid.RoleBySlot[slot]>=4)check(!spot.InCircle(m.Center+south,3.7f),"DPS waiting spots do not steal the healer tower");
            }
            var firstCaster=new Actor{Position=c.Towers[0].Position};c.OnEventCast(firstCaster,new(new((uint)AID.WingsDarkAndLightExplosion)));c.OnEventCast(firstCaster,new(new((uint)AID.WingsDarkAndLightExplosion)));
            check(c.NumCasts==1&&c.FirstResolved,"Tower duplicates cannot skip stages");
            for(var slot=0;slot<8;slot++) {
                var role=m.Raid.RoleBySlot[slot];if(role<2){check(c.PersonalSpot(slot)==null,"Tower component does not override tank guidance");continue;}
                var spot=c.PersonalSpot(slot);check(spot!=null,"Every non-tank has a Paradise destination");
                var relative=spot!.Value-m.Center;var relAngle=(Angle.FromDirection(relative)-angle).Normalized().Deg;
                check(MathF.Abs(relAngle)>125,"Second-wing destination is beyond the 240-degree cleave boundary");
                check(relative.LengthSq()<9*9,"Party stays closer than the far-tether tank");
                check(!spot.Value.InCircle(m.Center+FRUNaurLate.Rotate(new(0,darkFirst?-10:-2),angle),4.7f),"Second wing positions clear both possible tank tethers plus marker radius");
                if(role>=4)check(c.Towers.Any(t=>!t.ForbiddenSoakers[slot]&&spot.Value.InCircle(t.Position,2.5f)),"DPS marker is inside assigned tower with margin");
            }
            while(c.Towers.Count>0)c.OnEventCast(new(){Position=c.Towers[^1].Position},new(new((uint)AID.WingsDarkAndLightExplosion)));
            check(c.NumCasts==3&&Enumerable.Range(0,8).All(s=>c.PersonalSpot(s)==null),"All Paradise guidance clears when towers resolve");
        }

        for(var rotation=0;rotation<8;rotation++) {
            var m=Module(rotation%2==1);var c=new P5PolarizingStrikes(m);var boss=new Actor{InstanceID=900,Position=m.Center,Rotation=(rotation*45f).Degrees()};
            check(c.PersonalSpot(0)==null,"Polarizing waits for boss facing");
            for(var wave=0;wave<4;wave++) {
                m.WorldState.CurrentTime=m.WorldState.FutureTime(5);
                c.OnCastStarted(boss,new(new((uint)(wave==0?AID.PolarizingStrikes:AID.PolarizingPaths))));
                var spots=Enumerable.Range(0,8).Select(s=>c.PersonalSpot(s)!.Value).ToArray();
                for(var s=0;s<8;s++){var order=FRUNaurLate.PolarizingOrder(m.Raid.RoleBySlot[s]);var d=(spots[s]-boss.Position).LengthSq();check(MathF.Abs(d-(order==wave?25:81))<.1,"Only the scheduled TMRH pair stands in front");}
                var baiters=Enumerable.Range(0,8).Where(s=>FRUNaurLate.PolarizingOrder(m.Raid.RoleBySlot[s])==wave).ToArray();
                var helpers=baiters.Select((s,i)=>new Actor{InstanceID=(ulong)(100+i),Position=boss.Position,Rotation=Angle.FromDirection(spots[s]-boss.Position)}).ToArray();
                for(var i=0;i<2;i++) {var action=(i==0?AID.CruelPathOfLightBait:AID.CruelPathOfDarknessBait);var ev=new ActorCastEvent(new((uint)action));c.OnEventCast(helpers[i],ev);c.OnEventCast(helpers[i],ev);}
                check(c.NumCasts==wave*4+2,"Duplicate polarizing hits cannot skip a bait wave");
                for(var s=0;s<8;s++){var spot=c.PersonalSpot(s);check(spot!=null&&!(c.ActiveAOEs(s,m.Raid.Actors[s]).ToArray().Any(a=>a.Check(spot.Value))),"Aftershock marker clears both live lines");}
                for(var i=0;i<2;i++) {var ev=new ActorCastEvent(new((uint)(i==0?AID.CruelPathOfLightAOE:AID.CruelPathOfDarknessAOE)));c.OnEventCast(helpers[i],ev);c.OnEventCast(helpers[i],ev);}
                check(c.NumCasts==wave*4+4,"Aftershocks advance exactly one wave");
            }
            check(c.PersonalSpot(0)==null,"Polarizing clears after fourth wave");
        }
        var unknown=Module();unknown.Raid.RoleBySlot[0]=-1;
        check(FRUNaurLate.Role(unknown,0)==-1&&FRUNaurLate.CTSpread(-1,new(1,1))==null&&FRUNaurLate.ParadiseSpot(-1,true,false)==null,"Unknown assignments never invent a personal spot");
    }
}
