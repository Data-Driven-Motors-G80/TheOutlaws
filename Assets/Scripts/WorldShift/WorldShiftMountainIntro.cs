using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Outlaws.WorldShift
{
    public sealed partial class WorldShiftLevelHud
    {
        private Image mountainIntroProgress;
        private TMP_Text mountainIntroDetail;

        private void BuildMountainIntro(Transform safe)
        {
            storyRoot = WorldShiftMenu.Panel(safe, "Mountain rocket introduction", Vector2.zero, Vector2.one, Color.clear).gameObject;
            storyRoot.GetComponent<Image>().raycastTarget = true;
            var top = WorldShiftMenu.Panel(storyRoot.transform, "Intro top letterbox", new Vector2(0f, .84f), Vector2.one, new Color(.012f, .025f, .04f, .96f));
            var bottom = WorldShiftMenu.Panel(storyRoot.transform, "Intro lower letterbox", Vector2.zero, new Vector2(1f, .19f), new Color(.012f, .025f, .04f, .96f));
            storyTitle = PauseLabel(top, "POLICE DRONES AHEAD", .045f, .18f, .77f, .82f, 36, Cream, FontStyles.Bold);
            storyTitle.enableAutoSizing = true; storyTitle.fontSizeMin = 22; storyTitle.fontSizeMax = 36;
            storyLine = PauseLabel(bottom, "DAY: COLLECT ROCKETS", .045f, .41f, .77f, .87f, 28, Cream, FontStyles.Bold);
            storyLine.enableAutoSizing = true; storyLine.fontSizeMin = 20; storyLine.fontSizeMax = 28;
            mountainIntroDetail = PauseLabel(bottom, "AUTO-FIRE AT DRONES", .045f, .13f, .77f, .42f, 21, PauseAccent, FontStyles.Bold);
            var skip = PauseAction(top, "Skip", new Vector2(.81f, .23f), new Vector2(.96f, .77f), ShiftIcon.Play, EndCityStory, true);
            PauseLabel(bottom, "ENTER / ESC TO SKIP", .78f, .14f, .96f, .5f, 13, PauseMuted).alignment = TextAlignmentOptions.Right;
            var track = WorldShiftMenu.Panel(bottom, "Intro duration", new Vector2(.045f, .05f), new Vector2(.955f, .07f), PauseMuted * .4f);
            mountainIntroProgress = WorldShiftMenu.Panel(track, "Elapsed", Vector2.zero, Vector2.one, PauseAccent).GetComponent<Image>();
            storyKeyboardReady = Time.unscaledTime + .25f;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(skip.gameObject);
        }

        private void UpdateMountainIntro()
        {
            if (WorldShiftSceneLoading.Active || game.MountainDrones == null) return;
            game.MountainDrones.AdvanceIntro(Time.unscaledDeltaTime);
            var keys = Keyboard.current;
            if (game.MountainDrones.IntroClock >= WorldShiftMountainDrones.IntroDuration
                || Time.unscaledTime >= storyKeyboardReady && keys != null
                && (keys.escapeKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
                EndCityStory();
        }

        private void RefreshMountainIntro()
        {
            if (storyRoot == null) return;
            storyRoot.SetActive(game.StoryActive);
            if (!game.StoryActive || game.MountainDrones == null) return;
            mountainIntroProgress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(game.MountainDrones.IntroClock / WorldShiftMountainDrones.IntroDuration), 1f);
        }
    }
}
