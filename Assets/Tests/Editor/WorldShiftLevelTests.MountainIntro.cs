using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class WorldShiftLevelTests
{
    [UnityTest]
    public IEnumerator MountainIntroFocusesRealRocketHoldsPlayAndSkipsRetries()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");yield return new EnterPlayMode();
        analytics.Clear();StartLevel(MountainLevel);yield return WaitForNavigation();
        var game=Find("WorldShiftCity");game.enabled=false;var hud=Find("WorldShiftLevelHud");hud.enabled=false;
        var boss=Get(game,"MountainDrones");var collection=Get(game,"Collection");
        var camera=(Camera)Field(game,"view");var crate=GameObject.Find("Mountain rocket crate 1");
        Assert.That(Get(game,"StoryActive"),Is.True);Assert.That(Get(game,"State").ToString(),Is.EqualTo("Ready"));
        Call(game,"UpdateCamera",true);
        float far=Vector3.Distance(camera.transform.position,crate.transform.position);
        Assert.That(far,Is.GreaterThan(25f));
        Step(game,2f);Call(game,"BeginRun");
        Assert.That((float)Get(game,"Distance"),Is.Zero);Assert.That((float)Get(game,"Duration"),Is.Zero);
        Assert.That((float)Field(boss,"motionTime"),Is.Zero);Assert.That(Get(boss,"BombsDropped"),Is.Zero);
        Assert.That(analytics.Count(e=>e.name=="wl_level_start"),Is.Zero);
        var audio=Find("WorldShiftLevelAudio");Call(audio,"Refresh",1f);Assert.That(Get(audio,"Suspended"),Is.True);
        Call(boss,"AdvanceIntro",1.8f);Call(game,"UpdateCamera",true);Call(hud,"RefreshMountainIntro");
        Assert.That(Vector3.Distance(camera.transform.position,crate.transform.position),Is.LessThan(11f));
        Assert.That(((TMP_Text)Field(hud,"storyLine")).text,Does.Contain("COLLECT ROCKETS"));
        Assert.That(((TMP_Text)Field(hud,"mountainIntroDetail")).text,Does.Contain("AUTO-FIRE AT DRONES"));
        Assert.That(Get(collection,"Count"),Is.Zero);Assert.That(Get(boss,"Health"),Is.EqualTo(5));
        Assert.That(Get(boss,"LiveBombCount"),Is.Zero);
        Capture("mountain-rocket-introduction");WorldShiftTestCapture.Capture("mountain-rocket-introduction-4x3",960,720);
        Call(boss,"AdvanceIntro",10f);Call(hud,"UpdateMountainIntro");
        Assert.That(Get(game,"StoryActive"),Is.False);Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running"));
        Assert.That((float)Get(game,"Distance"),Is.Zero);Assert.That((float)Get(game,"Duration"),Is.Zero);
        Assert.That(analytics.Count(e=>e.name=="wl_level_start"),Is.EqualTo(1));
        Assert.That(Vector3.Distance(camera.transform.position,((Transform)Get(game,"Player")).position),Is.LessThan(20f));
        Call(game,"RetryCheckpoint");Assert.That(Get(game,"StoryActive"),Is.False);
        Static(Levels,"Retry");yield return WaitForNavigation();
        game=Find("WorldShiftCity");game.enabled=false;Assert.That(Get(game,"StoryActive"),Is.False);
        StartLevel(MountainLevel);yield return WaitForNavigation();
        game=Find("WorldShiftCity");game.enabled=false;Assert.That(Get(game,"StoryActive"),Is.True);
        ClickButton(VisibleButton("Skip"));
        Assert.That(Get(game,"StoryActive"),Is.False);Assert.That(Get(game,"State").ToString(),Is.EqualTo("Running"));
        Assert.That(Get(Get(game,"Collection"),"Count"),Is.Zero);
    }
}
