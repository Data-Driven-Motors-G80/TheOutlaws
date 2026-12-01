using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed partial class WorldShiftLevelTests
{
    [UnityTest]
    public IEnumerator OceanMechanicCardsAreReadableAndShowBeforeTheFirstJump()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        ClearShownHints();StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();
        var hud=Find("WorldShiftLevelHud");hud.enabled=false;var boss=Get(game,"OceanBoss");
        Pose(game,10f,0f);Call(hud,"Refresh");
        Assert.That(Get(hud,"HintText"),Is.EqualTo("DAY: ROCKETS AUTO-FIRE\nNIGHT: FREEZE MISSILES"));
        Assert.That(GameObject.Find("Air pursuit hint"),Is.Null,"Replace the tiny permanent strip with readable cards.");
        hud.GetType().GetField("hintElapsed",Flags).SetValue(hud,.5f);Call(hud,"Refresh");
        Call(game,"UpdateCamera",true);Capture("ocean-readable-rocket-hint");
        Canvas.ForceUpdateCanvases();var label=(TMPro.TMP_Text)Field(hud,"hintLabel");label.ForceMeshUpdate();
        Assert.That(label.fontSize,Is.GreaterThanOrEqualTo(26f));Assert.That(label.isTextOverflowing,Is.False,"Card text bounds "+label.rectTransform.rect+", font "+label.fontSize);
        hud.GetType().GetField("hintElapsed",Flags).SetValue(hud,3.3f);Call(hud,"Refresh");
        Pose(game,70f,0f);Call(boss,"Step",.05f,59f,61f,0f,0f);Call(hud,"Refresh");
        Assert.That(Get(hud,"HintText"),Is.EqualTo("NIGHT: FREEZE INCOMING MISSILES\nLANDED DEBRIS STILL HURTS"));
        hud.GetType().GetField("hintElapsed",Flags).SetValue(hud,3.3f);Call(hud,"Refresh");
        var course=Get(game,"Course");var targets=(float[])Field(course,"AirStrikeTargets");var curtains=(bool[])Field(course,"AirStrikeCurtains");
        float curtain=targets[Array.IndexOf(curtains,true)];Call(boss,"Restore",0f);Call(game,"ApplyWorld",World("Day"));
        Call(boss,"Step",.05f,curtain-91f,curtain-89f,0f,0f);
        Assert.That(Get(boss,"Status"),Is.EqualTo("NIGHT: FREEZE"));
        Call(boss,"Step",4f,curtain-89f,curtain-88f,0f,0f);
        Assert.That(Get(boss,"Status"),Is.EqualTo("DEBRIS: SOLID"),"Landed obstacles cannot be made safe by freezing.");
        var first=((Array)Field(course,"Ramps")).GetValue(0);float approach=(float)Field(first,"Ramp")-40f;
        Pose(game,approach,0f);Call(game,"ApplyWorld",World("Echo"));Call(hud,"Refresh");
        Assert.That(Get(hud,"HintText"),Is.EqualTo("DOLPHINS MOVE IN DAY\nSWITCH TO NIGHT TO FREEZE"));
        Assert.That((float)Get(game,"Distance"),Is.LessThan((float)Field(first,"Takeoff")));
        hud.GetType().GetField("hintElapsed",Flags).SetValue(hud,.5f);Call(hud,"Refresh");
        Call(game,"UpdateCamera",true);Capture("ocean-dolphin-before-takeoff");
        hud.GetType().GetField("hintElapsed",Flags).SetValue(hud,3.3f);Call(hud,"Refresh");
        var collection=Get(game,"Collection");var items=(Vector2[])Field(collection,"Items");
        for(int i=0;i<6;i++)Call(collection,"Step",items[i].x-1f,items[i].x+1f,items[i].y,items[i].y,true);
        Call(boss,"Step",.01f,approach,approach+.01f,0f,0f); // Launch the final homing rocket.
        Call(boss,"Step",1.4f,approach+.01f,approach+.1f,0f,0f);Call(hud,"Refresh");
        Assert.That(Get(hud,"HintText"),Is.EqualTo("HELICOPTER DOWN\nREACH THE FERRY"));
        // Die before this kill is banked; the defeat hint must not survive a restored helicopter.
        Call(game,"ApplyWorld",World("Day"));Call(game,"Fail","AIR STRIKE");Call(hud,"Refresh");
        Assert.That(((GameObject)Field(hud,"oceanFailureHintCard")).activeInHierarchy,Is.True);
        Canvas.ForceUpdateCanvases();var retryHint=(TMPro.TMP_Text)Field(hud,"failureHint");retryHint.ForceMeshUpdate();
        Assert.That(retryHint.fontSize,Is.GreaterThanOrEqualTo(26f));Assert.That(retryHint.isTextOverflowing,Is.False);
        Call(game,"UpdateCamera",true);Capture("ocean-readable-retry-hint");
        Call(game,"RetryCheckpoint");Pose(game,10f,0f);Call(hud,"Refresh");
        Assert.That(Get(hud,"HintVisible"),Is.False,"Checkpoint retries do not repeat already displayed lessons.");
    }

    [UnityTest]
    public IEnumerator OceanNightProgressionHasReachableCentreAndTrafficExits()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();var boss=Get(game,"OceanBoss");
        var course=Get(game,"Course");var ramps=(Array)Field(course,"Ramps");
        int previousCount=0;float previousSpeed=0f;
        for(int section=0;section<ramps.Length;section++)
        {
            float start=section==0 ? 0f : (float)Field(ramps.GetValue(section-1),"End");
            float ramp=(float)Field(ramps.GetValue(section),"Ramp");
            int count=0,centreGates=0;float fastest=0f;
            foreach(var h in (IEnumerable)Get(game,"Hazards"))
            {
                if(!Field(h,"World").Equals(World("Echo")) || (bool)Field(h,"SharedAcrossWorlds")) continue;
                float speed=(float)Field(h,"MotionSpeed"),k=speed/28f;
                float at=(float)Field(h,"Start")-150f*k/(1f+k);
                if(at<start || at>=ramp) continue;
                count++;fastest=Mathf.Max(fastest,speed);
                if(Field(h,"Kind").ToString()=="Barrier" && (int)Field(h,"LaneMask")==5) centreGates++;
            }
            Assert.That(count,Is.GreaterThan(previousCount),"Each landing increases Night hazards.");
            Assert.That(fastest,Is.GreaterThan(previousSpeed),"Later checkpoint traffic closes faster.");
            previousCount=count;previousSpeed=fastest;
            TestContext.WriteLine("Ocean section "+(section+1)+": "+count+" Night hazards, traffic speed "+fastest);
            if(section<2) continue;
            Assert.That(centreGates,Is.GreaterThanOrEqualTo(section==2 ? 1 : 2));
            // Keyboard steering, not pose teleports, must fit through the later centre/side sequence.
            Call(boss,"Restore",start+355f);Call(game,"ApplyWorld",World("Echo"));Pose(game,start+355f,0f);
            var driver=Field(game,"driver");float finish=section==2 ? 477f : section==3 ? 505f : 545f;
            for(int frame=0;frame<190 && (float)Get(game,"Distance")<start+finish;frame++)
            {
                float d=(float)Get(game,"Distance")-start,goal=0f;
                if(d>381f && d<=408f) goal=section==3 ? 3.333f : -3.333f;
                else if(d>408f && d<=441f) goal=0f;
                else if(d>441f && d<=469f) goal=section==3 ? -3.333f : 3.333f;
                else if(d>501f) goal=-3.333f;
                if(section==4 && d>528f && Get(game,"World").ToString()=="Echo") Call(game,"TrySwitch");
                float command=goal-(float)Get(game,"Lateral")-(float)Field(driver,"lateralSpeed")*.18f;
                Step(game,.05f,Mathf.Abs(command)<.12f ? 0f : Mathf.Sign(command));
                Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running"),"Late Night section "+(section+1)+" at "+d);
                if(section==4 && frame==1) {Call(boss,"Present");Call(game,"UpdateCamera",true);Capture("ocean-late-night-centre-opening");}
            }
            Assert.That((float)Get(game,"Distance"),Is.GreaterThanOrEqualTo(start+finish));
            // Every routine missile proposal also leaves a real common lane through the local traffic.
            for(float at=start+365f;at<start+finish;at+=2f)
            {
                object[] args={at,0,0f};
                if(!(bool)Call(boss,"PressureLane",args)) continue;
                float missileX=(float)args[2];bool clear=false;
                foreach(float x in new[]{-3.333f,0f,3.333f})
                    clear|=Mathf.Abs(x-missileX)>1.7f
                        && Call(game,"FindCollision",World("Day"),at-2.5f,at+2.5f,x,x,false,float.NaN,float.NaN)==null
                        && Call(game,"FindCollision",World("Echo"),at-2.5f,at+2.5f,x,x,false,float.NaN,float.NaN)==null;
                Assert.That(clear,Is.True,"Routine shot must not seal the Night opening at "+at);
            }
        }
    }

    [UnityTest]
    public IEnumerator OceanNightPassagesAndFirstJumpRetryRemainPlayable()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();var boss=Get(game,"OceanBoss");
        var course=Get(game,"Course");var targets=(float[])Field(course,"AirStrikeTargets");
        var ends=(float[])Field(course,"AirStrikeEnds");
        var collection=Get(game,"Collection");var items=(Vector2[])Field(collection,"Items");
        // Exercise every corridor, both directions and all damage stages, including landed debris.
        foreach(int damage in new[]{0,3,5})
        {
            Call(collection,"Restore",0f);
            for(int shot=0;shot<damage;shot++) Call(collection,"Step",items[shot].x-1f,items[shot].x+1f,items[shot].y,items[shot].y,true);
            int section=0;
            for(int slot=0;slot<targets.Length;slot++)
            {
                if(ends[slot]<=targets[slot]+1f) continue;
                section++;float target=targets[slot],end=ends[slot];float safe=section%2==0 ? 3.333f : -3.333f;
                Call(boss,"Restore",0f);Call(game,"ApplyWorld",World("Day"));
                Pose(game,target-91,safe);Call(boss,"Present");Call(boss,"Step",.05f,target-91,target-89,safe,safe);
                Assert.That(Get(boss,"TargetDistance"),Is.EqualTo(target),"Night hazards must not silently suppress a strike.");
                var strike=Field(boss,"active");var points=((IEnumerable)Field(strike,"Points")).Cast<object>().ToArray();
                // Let all missiles land before switching: the exit must still exist, even in last stand.
                Call(boss,"Step",12f,target-89,target-88,safe,safe);Call(game,"ApplyWorld",World("Echo"));
                int passages=section==1 ? 1 : 2;
                for(int pass=0;pass<passages;pass++)
                {
                    float x=pass==0 ? safe : -safe;
                    float first=section==1 ? 24f : pass==0 ? 14f : 56f;
                    float last=section==1 ? 50f : pass==0 ? 30f : 89f;
                    for(float d=target+first;d<target+last;d+=1f)
                    {
                        Assert.That(Call(game,"FindCollision",World("Echo"),d,d+.5f,x,x,false,float.NaN,float.NaN),Is.Null);
                        Assert.That(Call(boss,"StepPoints",strike,0f,12f,d,d+.5f,x,x),Is.False,
                            "Landed missiles must preserve Night exit at "+d+", damage "+damage);
                    }
                }
                if(section>1)
                {
                    float gate=target+100f;
                    foreach(float x in new[]{-3.333f,0f,3.333f})
                    {
                        Assert.That(Call(game,"FindCollision",World("Echo"),gate,gate+1f,x,x,false,float.NaN,float.NaN),Is.Not.Null);
                        Assert.That(Call(game,"FindCollision",World("Day"),gate-12f,gate+9f,x,x,false,float.NaN,float.NaN),Is.Null);
                        Assert.That(Call(boss,"StepPoints",strike,0f,12f,gate-12f,gate+9f,x,x),Is.False,"A clear Day return window at every full Night gate.");
                    }
                    Assert.That(Call(boss,"PressureLane",gate,0,0f),Is.False,"Routine missiles cannot fill the mandatory return window.");
                }
                if(damage!=0) continue;
                // A real driver can traverse the Night field without teleporting between obstacles.
                Call(boss,"Restore",target-91f);Call(game,"ApplyWorld",World("Echo"));Pose(game,target-18f,0f);
                var driver=Field(game,"driver");
                for(int frame=0;frame<115 && (float)Get(game,"Distance")<end+4f;frame++)
                {
                    float at=(float)Get(game,"Distance");
                    float goal=section>1 && at>target+30f ? -safe : safe;
                    if(section>1 && at>target+88f && Get(game,"World").ToString()=="Echo") Call(game,"TrySwitch");
                    float command=goal-(float)Get(game,"Lateral")-(float)Field(driver,"lateralSpeed")*.18f;
                    Step(game,.05f,Mathf.Abs(command)<.12f ? 0f : Mathf.Sign(command));
                    Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running"),"Night corridor "+section+" at "+Get(game,"Distance"));
                    if(section==2 && frame==45) {Call(boss,"Present");Capture("ocean-night-passage");}
                }
                Assert.That((float)Get(game,"Distance"),Is.GreaterThan(end),"Complete the full corridor.");
                // Every section still has a mandatory Day return, before this spread field.
                float wall=target-39f;
                Assert.That(Call(game,"FindCollision",World("Echo"),wall,wall+1f,0f,0f,false,float.NaN,float.NaN),Is.Not.Null);
                Assert.That(Call(game,"FindCollision",World("Day"),wall,wall+1f,0f,0f,false,float.NaN,float.NaN),Is.Null);
            }
        }
        // New pre-ramp save uses ordinary checkpoint banking and the existing visible gantry.
        Call(game,"RestartRun");
        if(Get(game,"State").ToString()=="Ready") Call(game,"Start");
        var checkpoints=(Array)Get(game,"Checkpoints");float savedAt=(float)Field(checkpoints.GetValue(1),"Distance");
        var firstFlight=((Array)Field(course,"Ramps")).GetValue(0);
        Assert.That(savedAt,Is.EqualTo((float)Field(firstFlight,"Ramp")-28f));
        Call(collection,"Step",94f,96f,items[0].y,items[0].y,true);
        Pose(game,savedAt-1f,0f);Call(game,"ApplyWorld",World("Day"));Step(game,.1f);
        Assert.That(Get(game,"CheckpointIndex"),Is.EqualTo(1));
        Call(game,"Fail","DOLPHIN COLLISION");Call(game,"RetryCheckpoint");
        Assert.That(Get(game,"Distance"),Is.EqualTo(savedAt));
        Assert.That(Get(boss,"Health"),Is.EqualTo(5),"Actually collected ammo stays banked at the new save.");
        int firstFishCount=0;
        foreach(var fish in (IEnumerable)Field(boss,"dolphins"))
        {
            if(!ReferenceEquals(Field(fish,"Flight"),firstFlight)) continue;
            firstFishCount++;
            Assert.That((float)Field(fish,"At")-(float)Field(firstFlight,"Takeoff"),Is.GreaterThanOrEqualTo(60f));
        }
        Assert.That(firstFishCount,Is.EqualTo(1));
        Pose(game,savedAt-12f,0f);Call(boss,"Present");Capture("ocean-first-jump-checkpoint");
    }

    [UnityTest]
    public IEnumerator OceanRoutineMissilesStayVisibleFreezeAndStopWhenBossFalls()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();var boss=Get(game,"OceanBoss");
        var course=Get(game,"Course");var ramps=(Array)Field(course,"Ramps");
        float from=(float)Field(ramps.GetValue(0),"End"),until=(float)Field(ramps.GetValue(1),"Ramp")-56f;
        Call(boss,"Restore",from);Call(game,"ApplyWorld",World("Day"));
        int maximum=0;bool captured=false;
        for(float d=from;d<until;d+=1.26f)
        {
            Pose(game,d,0f);Call(boss,"Step",.05f,d,d+1.26f,0f,0f);
            int count=(int)Get(boss,"PressureStrikeCount");maximum=Mathf.Max(maximum,count);
            Assert.That(count,Is.LessThanOrEqualTo(3),"Bound the real collision and visual pools together.");
            if(count>0 && !captured)
            {
                Call(boss,"Present");Capture("ocean-routine-missile-warning");captured=true;
                var views=(Array)Field(boss,"pressureViews");
                Assert.That(((Transform)Field(views.GetValue(0),"Root")).gameObject.activeInHierarchy,Is.True);
                var shots=((IEnumerable)Field(boss,"pressureStrikes")).Cast<object>().ToArray();
                float before=(float)Field(shots[0],"Time");int fired=(int)Get(boss,"PressureShotsFired");
                Call(game,"ApplyWorld",World("Echo"));Call(boss,"Step",1f,d,d+.01f,0f,0f);
                Assert.That(Field(shots[0],"Time"),Is.EqualTo(before));Assert.That(Get(boss,"PressureShotsFired"),Is.EqualTo(fired));
                Call(game,"ApplyWorld",World("Day"));
            }
            foreach(var shot in (IEnumerable)Field(boss,"pressureStrikes"))
            {
                float at=(float)Field(shot,"Distance");bool route=false;
                foreach(float x in new[]{-3.333f,0f,3.333f})
                {
                    bool clear=Call(game,"FindCollision",World("Day"),at-2.5f,at+2.5f,x,x,false,float.NaN,float.NaN)==null
                        && Call(game,"FindCollision",World("Echo"),at-2.5f,at+2.5f,x,x,false,float.NaN,float.NaN)==null;
                    foreach(var list in new[]{(IEnumerable)Field(boss,"strikes"),(IEnumerable)Field(boss,"pressureStrikes")})
                        foreach(var strike in list)
                        {
                            var points=Field(strike,"Points") as IEnumerable;if(points==null) continue;
                            foreach(var point in points)
                                if(Mathf.Abs((float)Field(point,"Distance")-at)<6f && Mathf.Abs((float)Field(point,"Lateral")-x)<1.7f) clear=false;
                        }
                    route|=clear;
                }
                Assert.That(route,Is.True,"Even future impacts must leave a common route near routine shot "+at);
            }
        }
        Assert.That((int)Get(boss,"PressureShotsFired"),Is.GreaterThanOrEqualTo(5),"Single missiles recur throughout normal driving, not only one encounter.");
        Assert.That(maximum,Is.GreaterThanOrEqualTo(2));
        var collection=Get(game,"Collection");var items=(Vector2[])Field(collection,"Items");
        for(int i=0;i<6;i++) Call(collection,"Step",items[i].x-1,items[i].x+1,items[i].y,items[i].y,true);
        Call(boss,"Step",.01f,until,until+.1f,0f,0f);
        Assert.That(Get(boss,"PressureStrikeCount"),Is.Zero);Assert.That(Get(boss,"AttackActive"),Is.False);
        Call(game,"RestartRun");Assert.That(Get(boss,"PressureStrikeCount"),Is.Zero);
        Assert.That(Get(boss,"PressureShotsFired"),Is.Zero);
    }

    [UnityTest]
    public IEnumerator OceanFlyInHoldsPlayCanSkipAndDoesNotRepeatOnRetry()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        analytics.Clear();StartLevel(OceanLevel);yield return WaitForNavigation();
        var game=Find("WorldShiftCity");game.enabled=false;var hud=Find("WorldShiftLevelHud");hud.enabled=false;
        var boss=Get(game,"OceanBoss");
        Assert.That(Get(game,"StoryActive"),Is.True);Assert.That(Get(game,"State").ToString(),Is.EqualTo("Ready"));
        Step(game,2f);Assert.That((float)Get(game,"Distance"),Is.Zero);Assert.That((float)Get(game,"Duration"),Is.Zero);
        Assert.That(analytics.Count(a=>a.name=="wl_level_start"),Is.Zero);
        var audio=Find("WorldShiftLevelAudio");Call(audio,"Refresh",1f);Assert.That(Get(audio,"Suspended"),Is.True);
        Call(boss,"AdvanceIntro",1.8f);Call(boss,"Present");Call(game,"UpdateCamera",true);
        Call(hud,"RefreshOceanIntro");
        Assert.That(((TMPro.TMP_Text)Field(hud,"storyTitle")).text,Does.Contain("DAY ONLY"));
        Assert.That(((TMPro.TMP_Text)Field(hud,"storyLine")).text,Does.Contain("AUTO-FIRE"));
        Assert.That(((TMPro.TMP_Text)Field(hud,"oceanIntroDetail")).text,Does.Contain("STOP THE BOMBING"));
        var crate=GameObject.Find("Ocean rocket ammunition 1");var camera=(Camera)Field(game,"view");
        Assert.That(Vector3.Distance(camera.transform.position,crate.transform.position),Is.LessThan(11f));
        Assert.That(Get(Get(game,"Collection"),"Count"),Is.Zero);Assert.That(Get(boss,"Health"),Is.EqualTo(6));
        Capture("ocean-intro-rocket-instruction");WorldShiftTestCapture.Capture("ocean-intro-rocket-4x3",960,720);
        Call(boss,"AdvanceIntro",10f);Call(hud,"UpdateOceanIntro");
        Assert.That(Get(game,"StoryActive"),Is.False);Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running"));
        Assert.That((float)Get(game,"Distance"),Is.Zero);Assert.That((float)Get(game,"Duration"),Is.Zero);
        Assert.That(analytics.Count(a=>a.name=="wl_level_start"),Is.EqualTo(1));
        Assert.That(((GameObject)Field(hud,"storyRoot")).activeSelf,Is.False);
        Call(game,"RetryCheckpoint");Assert.That(Get(game,"StoryActive"),Is.False);
        Static(Levels,"Retry");yield return WaitForNavigation();
        game=Find("WorldShiftCity");game.enabled=false;Assert.That(Get(game,"StoryActive"),Is.False);
        StartLevel(OceanLevel);yield return WaitForNavigation();
        game=Find("WorldShiftCity");game.enabled=false;hud=Find("WorldShiftLevelHud");
        Assert.That(Get(game,"StoryActive"),Is.True);ClickButton(VisibleButton("Skip"));
        Assert.That(Get(game,"StoryActive"),Is.False);Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running"));
        Assert.That(Get(game,"World").ToString(),Is.EqualTo("Day"));
    }

    [UnityTest]
    public IEnumerator OceanTacticalAimClusterExitAndDistantDolphinsStayFair()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();var boss=Get(game,"OceanBoss");
        var dolphin=((IEnumerable)Field(boss,"dolphins")).Cast<object>().Last();
        Call(boss,"Restore",0f);Vector3 original=(Vector3)Field(dolphin,"Position");
        Call(boss,"Step",.3f,0f,1f,0f,0f);
        Assert.That(Vector3.Distance(original,(Vector3)Field(dolphin,"Position")),Is.GreaterThan(1f),"Even the final jump's dolphins move before approach.");
        Vector3 frozen=(Vector3)Field(dolphin,"Position");Call(game,"ApplyWorld",World("Echo"));Call(boss,"Step",1f,1f,2f,0f,0f);
        Assert.That(Vector3.Distance(frozen,(Vector3)Field(dolphin,"Position")),Is.LessThan(.001f));
        var slots=((IEnumerable)Get(boss,"AttackSlots")).Cast<float>().ToArray();
        var aim=new HashSet<float>();
        for(int seed=1;seed<=18;seed++)
        {
            boss.GetType().GetProperty("AttackSeed",Flags).SetValue(boss,seed);
            Call(boss,"Restore",0f);Call(game,"ApplyWorld",World("Day"));
            Call(boss,"Step",.05f,slots[1]-91,slots[1]-89,0f,.3f);
            aim.Add((float)Get(boss,"TargetLateral"));
        }
        Assert.That(aim.Count,Is.GreaterThan(1),"Variation includes current-lane and short movement prediction.");
        float locked=(float)Get(boss,"TargetLateral");
        Call(boss,"Step",.2f,slots[1]-89,slots[1]-80,-3f,-3f);
        Assert.That((float)Get(boss,"TargetLateral"),Is.EqualTo(locked),"The visible marker must never chase later steering.");
        var c=Get(game,"Collection");var items=(Vector2[])Field(c,"Items");
        for(int i=0;i<5;i++) Call(c,"Step",items[i].x-1,items[i].x+1,items[i].y,items[i].y,true);
        // At 1 HP the last stand repeats. Banking the first volley does not suppress later ones.
        foreach(int candidate in new[]{5,6})
        {
            Call(boss,"Restore",0f);float target=slots[candidate];
            Pose(game,target-91,-3f);Call(boss,"Present");
            Call(boss,"Step",.1f,target-91,target-89,-3f,-3f);
            Assert.That(Get(boss,"AttackKind").ToString(),Is.EqualTo("ClusterSalvo"));
            Assert.That(Get(boss,"ComboActive"),Is.False);
            float safe=-Mathf.Sign((float)Get(boss,"TargetLateral"))*3.333f;
            Call(boss,"Step",1.3f,target-89,target-60,safe,safe);Pose(game,target-60,safe);Call(boss,"Present");
            var view=((Array)Field(boss,"strikeViews")).GetValue(0);
            Assert.That(((Transform[])Field(view,"Missile")).Count(t=>t.gameObject.activeInHierarchy),Is.EqualTo(18));
            if(candidate==5) Capture("ocean-repeating-last-stand");
            float clock=(float)Get(boss,"AttackTime");Call(game,"ApplyWorld",World("Echo"));
            Call(boss,"Step",1f,target-60,target-50,safe,safe);
            Assert.That(Get(boss,"AttackTime"),Is.EqualTo(clock));
            Call(game,"ApplyWorld",World("Day"));Call(boss,"Step",1.7f,target-50,target-25,safe,safe);
            Assert.That(Call(boss,"Step",.01f,target-8,target+8,safe,safe),Is.False);
            Call(boss,"SaveCheckpoint");Call(boss,"Restore",target+10);
            Assert.That(Get(boss,"FinalSalvoSent"),Is.True);
        }
        // Test both attacks in one continuous boss simulation, rather than resetting between them.
        Call(boss,"Restore",0f);float first=slots[5],second=slots[6];
        Call(boss,"Step",.1f,first-91,first-89,-3f,-3f);
        var old=Field(boss,"active");
        Call(boss,"Step",.1f,second-91,second-89,3f,3f);
        Assert.That(Field(boss,"active"),Is.Not.SameAs(old));
        Assert.That(Get(boss,"AttackKind").ToString(),Is.EqualTo("ClusterSalvo"));
        Call(c,"Step",items[5].x-1,items[5].x+1,items[5].y,items[5].y,true);
        Assert.That(Call(boss,"Step",.01f,second-1,second+1,0f,0f),Is.False,"A kill cancels every pending barrage.");
        Assert.That(Get(boss,"AttackActive"),Is.False);
    }

    [UnityTest]
    public IEnumerator OceanSpreadBombingLeavesRoomForSteeringAndLivesThroughItsWholeCorridor()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();var boss=Get(game,"OceanBoss");
        var course=Get(game,"Course");var slots=(float[])Field(course,"AirStrikeTargets");
        var ends=(float[])Field(course,"AirStrikeEnds");
        // Avoid capturing method-scope locals across EnterPlayMode's domain reload.
        int longCount=0;for(int i=0;i<slots.Length;i++) if(ends[i]>slots[i]+1f) longCount++;
        Assert.That(longCount,Is.EqualTo(5));
        foreach(float playerLane in new[]{-3f,3f})
        {
            Call(game,"RetryCheckpoint");float target=slots[1];
            Call(boss,"Restore",target-60f);Call(game,"ApplyWorld",World("Day"));
            Pose(game,target-60,playerLane);Call(boss,"Present");
            Call(boss,"Step",.05f,target-91,target-89,playerLane,playerLane);
            var strike=Field(boss,"active");var points=((IEnumerable)Field(strike,"Points")).Cast<object>().ToArray();
            Assert.That(points.Length,Is.EqualTo(7));Assert.That(Get(strike,"Spread"),Is.True);
            Assert.That(points.Select(p=>(float)Field(p,"Lateral")).Min(),Is.LessThan(-2.8f));
            Assert.That(points.Select(p=>(float)Field(p,"Lateral")).Max(),Is.GreaterThan(2.8f));
            for(int i=1;i<points.Length;i++)
                Assert.That((float)Field(points[i],"Distance")-(float)Field(points[i-1],"Distance"),Is.EqualTo(18f).Within(.001f));
            float clock=(float)Get(boss,"AttackTime");Call(game,"ApplyWorld",World("Echo"));
            Call(boss,"Step",1f,target-89,target-70,0f,0f);
            Assert.That(Get(boss,"AttackTime"),Is.EqualTo(clock));
            Call(game,"ApplyWorld",World("Day"));
            // Keyboard-only steering through the live field in Day: no teleporting between points.
            var driver=Field(game,"driver");
            for(int frame=0;frame<180 && (float)Get(game,"Distance")<target+115;frame++)
            {
                float d=(float)Get(game,"Distance"),x=(float)Get(game,"Lateral");
                var next=points.FirstOrDefault(p=>(float)Field(p,"Distance")+3f>=d);
                float goal=0f;
                if(next!=null && Mathf.Abs((float)Field(next,"Lateral"))<1.8f)
                    goal=Array.IndexOf(points,next)%2==0 ? -3f : 3f;
                float command=goal-x-(float)Field(driver,"lateralSpeed")*.18f;
                Step(game,.05f,Mathf.Abs(command)<.18f?0f:Mathf.Sign(command));
                Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running"),"Steerable Day route at "+Get(game,"Distance"));
                if(frame==65) {Call(boss,"Present");Capture("ocean-spread-point-bombing");}
            }
            Assert.That((float)Get(game,"Distance"),Is.GreaterThan(target+108));
            Assert.That(points.All(p=>(bool)Field(p,"Landed")),Is.True,"The field must persist until its farthest point has passed.");
        }
        // The dense long last-stand variant has three alternating safe-side waves 54 m apart.
        var c=Get(game,"Collection");var items=(Vector2[])Field(c,"Items");
        for(int i=0;i<5;i++) Call(c,"Step",items[i].x-1,items[i].x+1,items[i].y,items[i].y,true);
        Call(boss,"Restore",0f);float t=slots[1];Call(boss,"Step",.05f,t-91,t-89,-3f,-3f);
        var dense=((IEnumerable)Field(Field(boss,"active"),"Points")).Cast<object>().ToArray();
        Assert.That(dense.Length,Is.EqualTo(18));
        for(int wave=0;wave<3;wave++)
        {
            var wavePoints=dense.Skip(wave*6).Take(6).ToArray();
            Assert.That(new[]{-3.333f,3.333f}.Any(safe=>wavePoints.All(point=>
                Mathf.Abs((float)Field(point,"Lateral")-safe)>1.7f)),Is.True,
                "Every dense wave retains an outside exit, including the Night passage adjustment.");
        }
    }

    [UnityTest]
    public IEnumerator OceanFiveSlowCurtainsGiveTimeToFreezeAndNeverShareANightClosure()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();var boss=Get(game,"OceanBoss");
        var course=Get(game,"Course");var slots=(float[])Field(course,"AirStrikeTargets");
        var flags=(bool[])Field(course,"AirStrikeCurtains");Assert.That(flags.Count(x=>x),Is.EqualTo(5));
        for(int index=0;index<slots.Length;index++)
        {
            if(!flags[index]) continue;
            float target=slots[index];Call(boss,"Restore",0f);Call(game,"ApplyWorld",World("Day"));
            Call(boss,"Step",.05f,target-91,target-89,0f,0f);
            Assert.That(Get(boss,"AttackKind").ToString(),Is.EqualTo("MissileCurtain"));
            var strike=Field(boss,"active");var points=((IEnumerable)Field(strike,"Points")).Cast<object>().ToArray();
            Assert.That(points.Length,Is.EqualTo(15));
            Assert.That(points.Min(p=>(float)Field(p,"ImpactSeconds")),Is.GreaterThanOrEqualTo(3f));
            Call(boss,"Step",1.3f,target-89,target-56,0f,0f);Pose(game,target-56,0f);Call(boss,"Present");
            if(index==2) Capture("ocean-slow-missile-curtain");
            float clock=(float)Field(strike,"Time");Call(game,"ApplyWorld",World("Echo"));
            Assert.That(Call(boss,"Step",3f,target-56,target+8,0f,0f),Is.False,"Freezing permits passage through the curtain.");
            Assert.That(Field(strike,"Time"),Is.EqualTo(clock),"A newly warned field may become active while the earlier curtain stays frozen.");
            Call(game,"ApplyWorld",World("Day"));Call(boss,"Step",3f,target-89,target-70,0f,0f);
            foreach(float x in new[]{-3.333f,0f,3.333f})
                Assert.That(Call(boss,"StepPoints",strike,0f,10f,target-8,target+8,x,x),Is.True,"Late landed curtain covers every lane.");
        }
    }

    [Test]
    public void OceanAmmoIsOptionalDayOnlyAndRestoresActualCheckpointPickups()
    {
        var course=Static(TypeFor("WorldShiftLevelCourse"),"For",OceanLevel);
        var items=(Vector2[])Field(course,"RequiredItems");Assert.That(items.Length,Is.EqualTo(12));
        var hazards=((IEnumerable)Field(course,"Hazards")).Cast<object>().ToArray();
        Assert.That(hazards.Count(h=>Field(h,"World").Equals(World("Echo")) && (int)Field(h,"LaneMask")==7),Is.GreaterThanOrEqualTo(10),"Every section must break permanent Night camping.");
        Assert.That(hazards.Count(h=>Field(h,"World").Equals(World("Echo")) && Field(h,"Kind").ToString()=="Oncoming"),Is.EqualTo(32));
        var c=Activator.CreateInstance(TypeFor("WorldShiftLevelCollection"),new object[]{items,true});
        Assert.That(Call(c,"Step",90f,110f,0f,0f,false),Is.True);
        Assert.That(Get(c,"Count"),Is.EqualTo(0),"Night cannot collect ammo.");
        Assert.That(Call(c,"Step",90f,110f,items[0].y,items[0].y,true),Is.True);
        Assert.That(Get(c,"Count"),Is.EqualTo(1));Call(c,"SaveCheckpoint");
        var checkpoints=(Array)Field(course,"Checkpoints");float at=(float)Field(checkpoints.GetValue(1),"Distance");
        var second=items[1];Call(c,"Step",second.x-1,second.x+1,second.y,second.y,true);
        Assert.That(Get(c,"Count"),Is.EqualTo(2));Call(c,"Restore",at);
        Assert.That(Get(c,"Count"),Is.EqualTo(1));Assert.That(Call(c,"IsTaken",1),Is.False);
        Assert.That(Call(c,"Step",second.x-1,second.x+10,-second.y,-second.y,true),Is.True,"Missing ammo never fails.");
        Call(c,"Restore",0f);Assert.That(Get(c,"Count"),Is.EqualTo(0));
        Call(c,"SaveCheckpoint");Call(c,"Restore",at);
        Assert.That(Get(c,"Count"),Is.EqualTo(0),"Passing a checkpoint must never grant missed ammo.");
    }

    [UnityTest]
    public IEnumerator OceanRestoresOriginalDayBarriersAndMovingPoliceSpikes()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();var boss=Get(game,"OceanBoss");
        var hazards=((IEnumerable)Get(game,"Hazards")).Cast<object>().ToArray();
        Assert.That(hazards.Count(h=>Field(h,"World").Equals(World("Day")) && !(bool)Field(h,"SharedAcrossWorlds")
            && Field(h,"Kind").ToString()=="Barrier"),Is.EqualTo(15),"Restore ordinary Day barriers independently of helicopter cargo.");
        var sliders=hazards.Where(h=>(bool)Field(h,"LateralMotion") && Field(h,"Rock")==null && Field(h,"Gate")==null).ToArray();
        Assert.That(sliders.Length,Is.EqualTo(10));
        var models=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(c=>c.GetType().Name=="WorldShiftSpikePlatform").ToArray();
        Assert.That(models.Length,Is.EqualTo(10),"Use the original shared spike model for every restored slider.");
        foreach(var model in models)
        {
            Assert.That(model.name,Is.EqualTo("Sliding police spikes"));
            Assert.That(model.GetComponent<MeshFilter>().sharedMesh.name,Is.EqualTo("Police spike cones"));
        }
        foreach(var slider in sliders)
        {
            float distance=(float)Field(slider,"Start")-400f;
            Assert.That(Field(slider,"MovesWheneverDay"),Is.True);
            Call(slider,"Advance",.6f,distance,World("Day"));
            float x=(float)Get(slider,"LateralOffset");Assert.That(Mathf.Abs(x),Is.GreaterThan(.5f));
            Call(slider,"Advance",1f,distance,World("Echo"));
            Assert.That(Get(slider,"LateralOffset"),Is.EqualTo(x),"Original spikes freeze but remain solid in Night.");
            Assert.That(Field(slider,"SharedAcrossWorlds"),Is.True);
        }
        foreach(float target in ((IEnumerable)Get(boss,"AttackSlots")).Cast<float>())
            Assert.That(Call(boss,"SafePocket",target),Is.True,"Restoring hazards must not suppress the authored helicopter attack at "+target);
        Pose(game,102f,3.333f);Call(game,"PresentWorldForCamera",World("Day"));
        Capture("ocean-restored-original-spikes-day");
        Call(game,"ApplyWorld",World("Echo"));Call(game,"PresentWorldForCamera",World("Echo"));
        Capture("ocean-restored-original-spikes-night");
    }

    [UnityTest]
    public IEnumerator OceanCheckpointGantriesMatchSavesAndConfirmOnlyOnCrossing()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity"); yield return new EnterPlayMode();
        StartLevel(OceanLevel); yield return WaitForNavigation();
        var game=Started();var coast=Find("WorldShiftCheckpointGantries");
        var checkpoints=(Array)Get(game,"Checkpoints");
        var gates=((IEnumerable)Field(coast,"checkpointGates")).Cast<object>().OrderBy(g=>(int)Field(g,"Index")).ToArray();
        Assert.That(gates.Length,Is.EqualTo(checkpoints.Length-1),"Every saved landing gets one gantry; the start and finish do not.");
        for(int i=0;i<gates.Length;i++)
        {
            var gate=gates[i];float at=(float)Field(gate,"At");
            Assert.That(at,Is.EqualTo((float)Field(checkpoints.GetValue(i+1),"Distance")).Within(.001f));
            var root=(Transform)Field(gate,"Root");
            Assert.That(root.GetComponentsInChildren<Collider>(true),Is.Empty);
            Assert.That(root.GetComponentsInChildren<TMPro.TMP_Text>().Single().text,Is.EqualTo("CHECKPOINT"));
            var structure=root.GetComponentsInChildren<MeshFilter>().Single(m=>m.name=="Checkpoint gantry structure");
            foreach(Vector3 vertex in structure.sharedMesh.vertices)
                if(vertex.y<5f) Assert.That(Mathf.Abs(vertex.x),Is.GreaterThan(5.5f),"All low supports must be outside the road.");
        }
        foreach(string mode in new[] {"Day","Echo"})
        {
            object matching=((IEnumerable)checkpoints).Cast<object>().Skip(1).First(c=>Field(c,"World").Equals(World(mode)));
            Pose(game,(float)Field(matching,"Distance")-28f,0f);Call(game,"ApplyWorld",World(mode));
            var nearby=gates.Single(g=>Mathf.Abs((float)Field(g,"At")-(float)Field(matching,"Distance"))<.01f);
            Assert.That(((Transform)Field(nearby,"Root")).gameObject.activeInHierarchy,Is.True);
            Assert.That(((Transform)Field(nearby,"Sweep")).gameObject.activeSelf,Is.False);
            Capture("ocean-checkpoint-gantry-"+(mode=="Day" ? "day" : "night"));
        }
        float first=(float)Field(gates[0],"At");
        Call(Get(game,"Collection"),"Restore",first-1f);
        Pose(game,first-1f,0f);Call(game,"ApplyWorld",Field(checkpoints.GetValue(1),"World"));
        Step(game,.1f);
        Assert.That(Get(game,"CheckpointIndex"),Is.EqualTo(1));
        float pulse=(float)Field(gates[0],"PulseAt");Assert.That(pulse,Is.GreaterThanOrEqualTo(0f));
        Assert.That(((Transform)Field(gates[0],"Saved")).gameObject.activeSelf,Is.True);
        coast.GetType().GetField("animationTime",Flags).SetValue(coast,pulse+.2f);
        Call(game,"PresentWorldForCamera",Get(game,"World"));
        Assert.That((float)Field(gates[0],"PulseAt"),Is.EqualTo(pulse),"Rendering or switching worlds must not replay confirmation.");
        Capture("ocean-checkpoint-gantry-saved");
        Call(game,"RetryCheckpoint");
        Assert.That(((Transform)Field(gates[0],"Sweep")).gameObject.activeSelf,Is.False,"Retrying a saved checkpoint does not replay the light sweep.");
        Assert.That(((Transform)Field(gates[0],"Saved")).gameObject.activeSelf,Is.True);
    }

    [Test]
    public void OceanOppositeWorldRowsLeaveSwitchingSpace()
    {
        var course=Static(TypeFor("WorldShiftLevelCourse"),"For",OceanLevel);
        var hazards=((IEnumerable)Field(course,"Hazards")).Cast<object>().Where(h=>!(bool)Field(h,"SharedAcrossWorlds")).ToArray();
        Vector2 Encounter(object h)
        {
            float start=(float)Field(h,"Start"),end=(float)Field(h,"End"),k=(float)Field(h,"MotionSpeed")/28f;
            return new Vector2((start+(start-150)*k)/(1+k),(end+(start-150)*k)/(1+k));
        }
        foreach(var day in hazards.Where(h=>Field(h,"World").Equals(World("Day"))))
            foreach(var night in hazards.Where(h=>Field(h,"World").Equals(World("Echo"))))
            {
                Vector2 a=Encounter(day),b=Encounter(night);
                Assert.That(Mathf.Max(b.x-a.y,a.x-b.y),Is.GreaterThanOrEqualTo(28f),"Day/Night encounter rows need a readable switch interval.");
            }
        var targets=(float[])Field(course,"AirStrikeTargets");var ends=(float[])Field(course,"AirStrikeEnds");
        for(int i=0;i<targets.Length;i++)
            foreach(var night in hazards.Where(h=>Field(h,"World").Equals(World("Echo"))))
            {
                Vector2 b=Encounter(night);
                bool insideSpread=ends[i]>targets[i]+1f && b.x>=targets[i]+12f && b.y<=ends[i];
                if(insideSpread)
                {
                    continue; // Runtime coverage checks the slalom exits and missile-free full-gate window.
                }
                Assert.That(Mathf.Max(b.x-(ends[i]+5),targets[i]-5-b.y),Is.GreaterThanOrEqualTo(28f),"Missile Day cargo must not border a Night wall.");
            }
    }

    [UnityTest]
    public IEnumerator OceanDolphinsFreezeAndLeaveAnAirborneSteeringRoute()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();var boss=Get(game,"OceanBoss");
        Assert.That(Get(boss,"DolphinCount"),Is.EqualTo(9));
        var dolphins=((IEnumerable)Field(boss,"dolphins")).Cast<object>().ToArray();
        var flights=((IEnumerable)Field(Get(game,"Course"),"Ramps")).Cast<object>().ToArray();
        for(int index=0;index<flights.Length;index++)
        {
            Call(game,"RetryCheckpoint");Call(boss,"Restore",0f);
            var flight=flights[index];float takeoff=(float)Field(flight,"Takeoff");
            Call(Field(game,"relay"),"Reset",0f);
            Pose(game,takeoff-.5f,-3.333f);Call(game,"ApplyWorld",Field(flight,"Source"));Step(game,.03f);
            Assert.That(Get(game,"IsRelayAirborne"),Is.True);
            // Release a blocked Night launch; move the first swimmer toward the right bank.
            Call(game,"ApplyWorld",World("Day"));Step(game,.65f);
            Call(game,"ApplyWorld",World("Echo"));
            var first=dolphins.First(d=>ReferenceEquals(Field(d,"Flight"),flight));Vector3 frozen=(Vector3)Field(first,"Position");
            if(index==0) {Call(boss,"Present");Capture("ocean-first-single-dolphin-frozen");}
            Step(game,.4f);
            Assert.That(Vector3.Distance(frozen,(Vector3)Field(first,"Position")),Is.LessThan(.001f));
            // After clearing the first fish, steer across its frozen opening to the second.
            if(index==0) Step(game,1.5f); // First jump teaches a single opening, without a second slalom.
            else {Step(game,.9f,1f);Step(game,.6f);}
            Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running"),"Two frozen swimmers have a steerable route, jump "+index);
            Call(game,"ApplyWorld",Get(flight,"Destination"));Step(game,.7f);
            Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running").Or.EqualTo("Won"));
            Assert.That(Get(game,"IsRelayAirborne"),Is.False);
            // Do not finish the level: leave final victory navigation to its own tests.
        }
        // Cold/frozen at centre really closes the full road; releasing it opens the side.
        Call(game,"RetryCheckpoint");Call(boss,"Restore",0f);
        var d=dolphins[0];var firstFlight=flights[0];float launch=(float)Field(firstFlight,"Takeoff"),at=(float)Field(d,"At");
        Pose(game,launch-.5f,0f);Call(game,"ApplyWorld",World("Day"));Call(Field(game,"relay"),"Reset",0f);Step(game,.03f);
        d.GetType().GetField("Clock",Flags).SetValue(d,0f);Call(game,"ApplyWorld",World("Echo"));
        foreach(float x in new[]{-3.333f,0f,3.333f})
        {
            Pose(game,at,x);
            Assert.That(Call(boss,"Step",0f,at-.05f,at+.05f,x,x),Is.True,"Centred giant fish spans all lanes.");
        }
        Call(game,"Fail","DOLPHIN COLLISION");Capture("ocean-dolphin-retry-hint");
        var hud=Find("WorldShiftLevelHud");
        Assert.That(((TMPro.TMP_Text)Field(hud,"failureHint")).text,Does.Contain("DAY: MOVE"));
    }

    [UnityTest]
    public IEnumerator OceanHelicopterFreezesWeakensRestoresAndAllowsPacifistFinish()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        StartLevel(OceanLevel);yield return WaitForNavigation();var game=Started();
        var boss=Get(game,"OceanBoss");var c=Get(game,"Collection");
        Assert.That(boss,Is.Not.Null);Assert.That(Get(boss,"Health"),Is.EqualTo(6));
        var slots=((IEnumerable)Get(boss,"AttackSlots")).Cast<float>().ToArray();
        Assert.That(slots.Length,Is.EqualTo(13));
        foreach(float at in slots) Assert.That(Call(boss,"SafePocket",at),Is.True,"Strike pocket "+at);
        Pose(game,70f,0);Call(boss,"Present");Capture("ocean-helicopter-day");
        var traffic=UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(c=>c.GetType().Name=="WorldShiftRoadVehicleArt").ToArray();
        Assert.That(traffic.Length,Is.EqualTo(36));
        foreach(var car in traffic) Assert.That(car.GetComponentsInChildren<Transform>(true).Any(t=>t.name.EndsWith("traffic sun-moon badge")),Is.True);
        Call(game,"ApplyWorld",World("Echo"));Pose(game,76f,3.333f);Capture("ocean-night-traffic-badge");
        Call(game,"ApplyWorld",World("Echo"));Pose(game,82f,3.333f);Step(game,.65f);
        Assert.That(Get(c,"Count"),Is.EqualTo(0));
        Call(game,"RetryCheckpoint");Pose(game,82f,3.333f);Step(game,.65f);
        Assert.That(Get(boss,"Health"),Is.EqualTo(5));
        Call(boss,"Step",.3f,0f,0f,0f,0f);Call(boss,"Present");Capture("ocean-player-homing-rocket");
        Assert.That(((Transform)Field(boss,"rocket")).gameObject.activeInHierarchy,Is.True);
        Call(game,"RetryCheckpoint");Assert.That(Get(boss,"Health"),Is.EqualTo(6));
        float target=slots[0];
        Call(game,"ApplyWorld",World("Echo"));
        Call(boss,"Step",.2f,target-91,target-89,0f,0f);
        Assert.That(Get(boss,"AttackActive"),Is.True,"Night must arm a frozen warning instead of skipping it.");
        Assert.That(Get(boss,"AttackTime"),Is.EqualTo(0f));
        Call(game,"ApplyWorld",World("Day"));Call(boss,"Step",1.3f,target-89,target-60,0f,0f);
        Pose(game,target-60,0);Call(boss,"Present");Capture("ocean-helicopter-missile");
        var views=(Array)Field(boss,"strikeViews");
        var missiles=(Transform[])Field(views.GetValue(0),"Missile");
        Assert.That(missiles[0].gameObject.activeInHierarchy,Is.True);
        Assert.That(missiles[1].gameObject.activeInHierarchy,Is.False);
        Vector3 missilePosition=missiles[0].position;float warning=(float)Get(boss,"AttackTime");
        Call(game,"ApplyWorld",World("Echo"));Call(boss,"Step",.4f,target-60,target-50,0f,0f);Call(boss,"Present");
        Assert.That(Get(boss,"AttackTime"),Is.EqualTo(warning));
        Assert.That(Vector3.Distance(missiles[0].position,missilePosition),Is.LessThan(.001f));
        Call(game,"ApplyWorld",World("Day"));Call(boss,"Step",1.2f,target-50,target-30,0f,0f);
        Pose(game,target-30,3.333f);Call(boss,"Present");Capture("ocean-helicopter-impact");
        float lane=(float)Get(boss,"TargetLateral");
        Assert.That(Call(boss,"Step",.05f,target-8,target+8,lane,lane),Is.True,"Large blast has swept collision.");
        Call(game,"ApplyWorld",World("Echo"));
        Assert.That(Call(boss,"Step",.05f,target-8,target+8,lane,lane),Is.True,"Landed debris stays dangerous in Night.");
        Assert.That(Call(boss,"Step",.05f,target-8,target+8,-3.333f,-3.333f),Is.False);
        Call(game,"Fail","AIR STRIKE");Capture("ocean-missile-retry-hint");
        Assert.That(((TMPro.TMP_Text)Field(Find("WorldShiftLevelHud"),"failureHint")).text,Does.Contain("ROCKETS: HIT HELI"));
        Call(game,"RetryCheckpoint");
        // The second section retains a two-lane salvo and Day cargo; Night opens the outside exit.
        Call(boss,"Restore",0f);target=slots[5];
        Call(game,"ApplyWorld",World("Day"));Call(boss,"Step",.1f,target-91,target-89,-3f,-3f);
        Assert.That(Get(boss,"AttackKind").ToString(),Is.EqualTo("TwinSalvo"));
        Assert.That(Get(boss,"ComboActive"),Is.True);
        Assert.That((float)Get(boss,"TargetHalfWidth")*2,Is.GreaterThan(6.6f));
        Call(boss,"Step",1.2f,target-89,target-62,-3f,-3f);
        Pose(game,target-62,3.333f);Call(boss,"Present");Capture("ocean-helicopter-twin-salvo");
        Assert.That(missiles.Take(2).All(t=>t.gameObject.activeInHierarchy),Is.True);
        Assert.That(missiles.Skip(2).All(t=>!t.gameObject.activeInHierarchy),Is.True);
        Call(boss,"Step",1f,target-62,target-40,-3f,-3f);
        Assert.That(Call(boss,"Step",.05f,target-8,target+8,0f,0f),Is.True);
        Assert.That(Call(boss,"Step",.05f,target-8,target+8,3.333f,3.333f),Is.True,"Day cargo closes the missile bypass.");
        Call(game,"ApplyWorld",World("Echo"));
        Assert.That(Call(boss,"Step",.05f,target-8,target+8,3.333f,3.333f),Is.False,"Night removes cargo and keeps a real outside exit.");
        Call(boss,"Present");Capture("ocean-helicopter-combo-night");
        Call(game,"ApplyWorld",World("Day"));
        Assert.That((int)Get(boss,"LiveStrikeCount"),Is.LessThanOrEqualTo(3));
        // Repeated pincer rows keep the middle open until the centre missile lands.
        Call(boss,"Restore",0f);target=slots[6];Call(game,"ApplyWorld",World("Day"));
        Call(boss,"Step",.1f,target-91,target-89,3.333f,3.333f);
        Assert.That(Get(boss,"TargetLateral"),Is.EqualTo(0f));
        Pose(game,target-28,3.333f);Call(boss,"Present");Capture("ocean-day-pincer-warnings");
        Call(boss,"Step",2.2f,target-89,target-40,3.333f,3.333f);
        Assert.That(Call(boss,"Step",.01f,target-8,target+8,-3.333f,-3.333f),Is.True);
        Assert.That(Call(boss,"Step",.01f,target-8,target+8,3.333f,3.333f),Is.True);
        Call(game,"ApplyWorld",World("Echo"));
        Assert.That(Call(boss,"Step",.01f,target-8,target+8,3.333f,3.333f),Is.False);
        Call(boss,"Present");
        var barriers=(Array)Field(views.GetValue(0),"DayBarriers");
        var panel=(Transform)Field(barriers.GetValue(0),"panels");
        Assert.That(panel.gameObject.activeSelf,Is.True,"Cargo visibly sinks instead of disappearing on the switch.");
        Call(boss,"StepCargoAnimations",.08f);
        Assert.That(panel.localScale.y,Is.InRange(.01f,.99f));
        Call(boss,"StepCargoAnimations",.3f);Assert.That(panel.gameObject.activeSelf,Is.False);
        Capture("ocean-day-pincer-lowered");Call(game,"ApplyWorld",World("Day"));
        var items=(Vector2[])Field(c,"Items");
        for(int i=0;i<6;i++)
        {
            Call(c,"Step",items[i].x-1,items[i].x+1,items[i].y,items[i].y,true);
            if(i==2)
            {
                Assert.That(Get(boss,"Stage"),Is.EqualTo(1));Call(boss,"Step",.01f,0f,0f,0f,0f);
                Call(boss,"Step",1.40f,0f,0f,0f,0f);Call(boss,"Present");
                Assert.That(((Transform)Field(boss,"hitBurst")).gameObject.activeSelf,Is.True);
                Capture("ocean-helicopter-damaged");
            }
            if(i==2 || i==4)
            {
                int attacks=0;
                for(int candidate=0;candidate<slots.Length;candidate++)
                    if((bool)Call(boss,"AttackAllowed",candidate)) attacks++;
                Assert.That(attacks,Is.EqualTo(slots.Length),"Both damaged stages retain the faster ordinary attack cadence.");
            }
        }
        Assert.That(Get(boss,"Defeated"),Is.True);
        Assert.That(Call(boss,"Step",.05f,target-6,target+6,lane,lane),Is.False);
        Call(boss,"Step",1.4f,0f,0f,0f,0f);Call(boss,"Present");
        Assert.That(Get(boss,"DefeatExplosionPlayed"),Is.True);
        Assert.That(((Vector3)Get(Get(game,"Impact"),"ShakeOffset")).sqrMagnitude,Is.GreaterThan(0f));
        Assert.That(((Transform)Field(boss,"defeatRoot")).gameObject.activeSelf,Is.True);
        Call(boss,"Step",.2f,0f,0f,0f,0f);Call(boss,"Present");Capture("ocean-helicopter-destruction");
        Call(boss,"Step",1.65f,0f,0f,0f,0f);Call(boss,"Present");
        Assert.That(Get(boss,"SeaImpactPlayed"),Is.True);
        Assert.That(((Transform)Field(boss,"seaImpactRoot")).gameObject.activeSelf,Is.True);
        Capture("ocean-helicopter-sea-crash");
        Call(game,"RetryCheckpoint");Assert.That(Get(boss,"Defeated"),Is.False);
        Assert.That(((Transform)Field(boss,"defeatRoot")).gameObject.activeSelf,Is.False);
        // A frozen target expires behind the player; it must not teleport forward on unfreeze.
        Call(game,"ApplyWorld",World("Echo"));Call(boss,"Step",.1f,target-91,target-89,0f,0f);
        Call(boss,"Step",.1f,target+12,target+13,0f,0f);
        Assert.That((float)Get(boss,"TargetDistance"),Is.Not.EqualTo(target));
        FinishForButtons(game);Assert.That(Get(game,"State").ToString(),Is.EqualTo("Won"));
        Assert.That(Get(c,"Count"),Is.EqualTo(0),"No ammo is required to complete Ocean.");
    }
}
