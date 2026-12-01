using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Outlaws.WorldShift
{
    /// <summary>
    /// One-time hints: the first time the car meets something new in a level (not at the start), a short card says
    /// how it works, for a few seconds. Each hint shows once per level per game session, so checkpoint retries and
    /// restarts do not repeat it. HUD text is allowed; the "no text on obstacles" rule covers the road and obstacles.
    /// Ice: first contact with ice. Goats: a goat crossing coming up. Gaps: a guardrail gap coming up.
    /// Drones (Mountain): right after the start, how to shoot the police drones down.
    /// </summary>
    public sealed partial class WorldShiftLevelHud
    {
        public const string IceHintText = "ICE: the car slides, steer early";
        public const string GoatHintText = "GOATS: they walk in Day, freeze them in Night";
        public const string GapHintText = "GAPS: no guardrail here, don't steer off the edge";
        public const string DroneHintText = "DRONES: grab rocket crates in Day to shoot them down";
        public const string OceanRocketHintText = "DAY: ROCKETS AUTO-FIRE\nNIGHT: FREEZE MISSILES";
        public const string OceanMissileHintText = "NIGHT: FREEZE INCOMING MISSILES\nLANDED DEBRIS STILL HURTS";
        public const string OceanDolphinHintText = "DOLPHINS MOVE IN DAY\nSWITCH TO NIGHT TO FREEZE";
        public const string OceanEscapeHintText = "HELICOPTER DOWN\nREACH THE FERRY";
        private const float HintSeconds = 2.8f, HintFade = .25f, HintLookAhead = 45f;
        private enum HintKind { Ice, Goat, Gap, Drone, OceanRocket, OceanMissile, OceanDolphin, OceanEscape }
        private static readonly HashSet<(int level, HintKind kind)> hintsShown = new HashSet<(int, HintKind)>();
        private readonly Queue<HintKind> pendingHints = new Queue<HintKind>();
        private CanvasGroup hintCard;
        private TMP_Text hintLabel;
        private float hintElapsed = -1f;
        private bool hasGoats, hasGaps, hasIce, hasDrones, hasOcean;

        /// <summary>True while a one-time hint card is on screen (for tests).</summary>
        public bool HintVisible => hintCard != null && hintCard.gameObject.activeSelf;
        public string HintText => HintVisible ? hintLabel.text : "";
        public bool IceHintVisible => HintVisible && hintLabel.text == IceHintText;

        private void BuildIceHint(Transform parent)
        {
            hasIce = game.Course.IceZones.Length > 0;
            hasGaps = game.Course.EdgeGaps.Length > 0;
            foreach (var hazard in game.Hazards) if (hazard.Rock != null && !hazard.Rock.Airborne && game.Environment == ShiftLevel.Mountain) { hasGoats = true; break; }
            hasDrones = game.MountainDrones != null;
            hasOcean = game.Environment == ShiftLevel.Ocean && game.OceanBoss != null;
            if (!hasIce && !hasGaps && !hasGoats && !hasDrones && !hasOcean) return;
            var card = WorldShiftMenu.Panel(parent, "One-time hint", new Vector2(hasOcean ? .22f : .27f, hasOcean ? .71f : .73f),
                new Vector2(hasOcean ? .78f : .73f, .83f), Color.clear);
            if (hasOcean)
            {
                card.anchorMin = new Vector2(.22f,.77f); card.anchorMax = new Vector2(.78f,.77f);
                card.sizeDelta = new Vector2(0f,92f); // Reserve two readable lines at any aspect ratio.
            }
            CardChrome(card, shadowSpread: 4f, shadowDrop: 9f);
            hintLabel = PauseLabel(card, "", .04f, .08f, .96f, .92f, 30f, Cream, FontStyles.Bold);
            hintLabel.alignment = TextAlignmentOptions.Center;
            hintLabel.textWrappingMode = TextWrappingModes.NoWrap;
            hintLabel.enableAutoSizing = true; hintLabel.fontSizeMin = hasOcean ? 26f : 16f; hintLabel.fontSizeMax = 30f;
            hintCard = card.gameObject.AddComponent<CanvasGroup>();
            hintCard.blocksRaycasts = false; hintCard.interactable = false; hintCard.alpha = 0f;
            card.gameObject.SetActive(false);
        }

        private void RefreshIceHint()
        {
            if (hintCard == null) return;
            if (hasOcean && game.OceanBoss.DisplayHealth != 0)
            {
                // A kill before the next save can be undone by a retry. Never claim it is still defeated.
                hintsShown.Remove((game.LevelIndex, HintKind.OceanEscape));
                if (hintElapsed >= 0f && hintLabel.text == OceanEscapeHintText)
                { hintCard.gameObject.SetActive(false); hintElapsed = -1f; }
            }
            bool running = game.State == ShiftRunState.Running;
            if (running)
            {
                // Shown once the car is rolling, well before the first crate at 78 m.
                if (hasDrones && game.Distance > 5f && game.Distance < 60f) Want(HintKind.Drone);
                if (hasOcean)
                {
                    if (game.OceanBoss.DisplayHealth == 0) Want(HintKind.OceanEscape);
                    else if (!game.OceanBoss.Defeated)
                    {
                        if (game.Distance > 5f && game.Distance < 60f) Want(HintKind.OceanRocket);
                        if (game.Distance >= 60f && game.OceanBoss.AttackActive) Want(HintKind.OceanMissile);
                    }
                    // Teach the swimmer before the first takeoff, not for the first time on a death screen.
                    var firstJump = game.Course.Ramps[0];
                    if (game.Distance >= firstJump.Ramp - 55f && game.Distance < firstJump.Takeoff)
                        Want(HintKind.OceanDolphin);
                }
                if (hasIce && game.OnIce) Want(HintKind.Ice);
                if (hasGoats)
                    foreach (var hazard in game.Hazards)
                        if (hazard.Rock != null && !hazard.Rock.Airborne && hazard.Start > game.Distance && hazard.Start < game.Distance + HintLookAhead) { Want(HintKind.Goat); break; }
                if (hasGaps)
                    foreach (var gap in game.Course.EdgeGaps)
                        if (gap.x > game.Distance && gap.x < game.Distance + HintLookAhead) { Want(HintKind.Gap); break; }
            }
            if (hintElapsed < 0f)
            {
                if (!running || pendingHints.Count == 0) return;
                var kind = pendingHints.Dequeue();
                if (kind == HintKind.OceanEscape && game.OceanBoss.DisplayHealth != 0) return;
                hintsShown.Add((game.LevelIndex, kind));
                hintLabel.text = kind == HintKind.Ice ? IceHintText : kind == HintKind.Goat ? GoatHintText
                    : kind == HintKind.Drone ? DroneHintText : kind == HintKind.OceanRocket ? OceanRocketHintText
                    : kind == HintKind.OceanMissile ? OceanMissileHintText : kind == HintKind.OceanDolphin ? OceanDolphinHintText
                    : kind == HintKind.OceanEscape ? OceanEscapeHintText : GapHintText;
                hintElapsed = 0f;
                hintCard.gameObject.SetActive(true);
            }
            // Counts only while driving, so a pause or crash during the hint does not eat it.
            if (running) hintElapsed += Time.unscaledDeltaTime;
            float duration = hasOcean ? 3.2f : HintSeconds;
            float fadeIn = Mathf.Clamp01(hintElapsed / HintFade), fadeOut = Mathf.Clamp01((duration - hintElapsed) / HintFade);
            hintCard.alpha = running ? Mathf.Min(fadeIn, fadeOut) : 0f;
            hintCard.transform.localScale = Vector3.one * Mathf.Lerp(.96f, 1f, fadeIn);
            if (hintElapsed > duration) { hintCard.gameObject.SetActive(false); hintElapsed = -1f; }
        }

        private void Want(HintKind kind)
        {
            // A queued hint lost on a retry has not been seen yet. Only mark it when displayed.
            if (!hintsShown.Contains((game.LevelIndex, kind)) && !pendingHints.Contains(kind)) pendingHints.Enqueue(kind);
        }
    }
}
