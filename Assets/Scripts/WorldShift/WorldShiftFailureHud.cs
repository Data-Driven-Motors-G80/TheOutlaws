using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Outlaws.WorldShift
{
    public sealed partial class WorldShiftLevelHud
    {
        // A game moment, not a menu: one stamped word with an icon, a thin retry underline, and
        // police-light (or dark) vignette at the screen edges. Ocean mechanic hints get reading time.
        private GameObject failurePanel, oceanFailureHintCard;
        private TMP_Text failureTitle, failureHint;
        private Image failureIcon, retryFill, failureVignette;
        private RectTransform failureStamp;
        private float failureShownAt = -1f;

        private static readonly Color FailureAccent = WorldShiftUiStyle.Danger;
        private static readonly Color PoliceRed = new Color(.95f, .12f, .12f), PoliceBlue = new Color(.15f, .35f, 1f);

        private void BuildFailurePanel(Transform parent)
        {
            bool coast=game.Environment==ShiftLevel.Ocean;
            Color titleColour=coast ? new Color(.96f,.18f,.12f) : Cream;
            Color hintColour=Cream;
            var panel = WorldShiftMenu.Panel(parent, "Checkpoint retry notice", Vector2.zero, Vector2.one, Color.clear);
            failurePanel = panel.gameObject;
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;
            failureVignette = WorldShiftMenu.Panel(panel, "Crash vignette", Vector2.zero, Vector2.one, Color.clear).GetComponent<Image>();
            failureVignette.sprite = VignetteSprite(); failureVignette.raycastTarget = false;
            // High in the frame, clear of the car and the police pulling up behind it.
            failureStamp = WorldShiftMenu.Panel(panel, "Crash stamp", new Vector2(.5f, .74f), new Vector2(.5f, .74f), Color.clear);
            failureStamp.sizeDelta = new Vector2(760f, 120f);
            failureIcon = Icon(failureStamp, ShiftIcon.Siren, 72f);
            failureIcon.rectTransform.anchorMin = failureIcon.rectTransform.anchorMax = new Vector2(.5f, .5f);
            failureTitle = PauseLabel(failureStamp, "BUSTED", 0f, 0f, 1f, 1f, 76, titleColour, FontStyles.Bold);
            failureTitle.alignment = TextAlignmentOptions.Center;
            failureTitle.enableAutoSizing = true; failureTitle.fontSizeMin = 40; failureTitle.fontSizeMax = 76;
            failureTitle.textWrappingMode = TextWrappingModes.NoWrap;
            failureTitle.outlineWidth = coast ? .25f : .18f;
            failureTitle.outlineColor = new Color32(10, 14, 20, coast ? (byte)255 : (byte)230);
            var track = WorldShiftMenu.Panel(failureStamp, "Retry track", new Vector2(.32f, -.06f), new Vector2(.68f, -.02f),
                new Color(1f, 1f, 1f, .18f));
            Round(track, new Color(1f, 1f, 1f, .18f));
            retryFill = WorldShiftMenu.Panel(track, "Retry progress", Vector2.zero, Vector2.one, Cream).GetComponent<Image>();
            if (coast)
            {
                var hintCard = WorldShiftMenu.Panel(panel, "Ocean retry hint card", new Vector2(.22f,.575f), new Vector2(.78f,.575f), Color.clear);
                hintCard.sizeDelta = new Vector2(0f,110f);
                CardChrome(hintCard, shadowSpread:4f, shadowDrop:9f);
                oceanFailureHintCard = hintCard.gameObject;
                failureHint = PauseLabel(hintCard, "", .04f,.08f,.96f,.92f,30,Cream,FontStyles.Bold);
                failureHint.enableAutoSizing = true; failureHint.fontSizeMin = 26f; failureHint.fontSizeMax = 30f;
            }
            else failureHint = PauseLabel(panel, "", .15f, .51f, .85f, .65f, 27, hintColour, FontStyles.Bold);
            failureHint.alignment = TextAlignmentOptions.Center;
            failureHint.outlineWidth = coast ? .08f : .18f;
            failureHint.outlineColor = new Color32(10,14,20,coast ? (byte)255 : (byte)240);
            failurePanel.SetActive(false);
        }

        private void RefreshFailurePanel()
        {
            // A guardrail-gap fall is watched for a moment before the card appears.
            bool failed = game.State == ShiftRunState.Retrying && !game.WatchingGapFall;
            failurePanel.SetActive(failed);
            if (!failed) { failureShownAt = -1f; return; }
            if (failureShownAt < 0f) failureShownAt = Time.unscaledTime;
            failureHint.text = game.FailureReason == "DOLPHIN COLLISION"
                ? "DAY: MOVE\nNIGHT: FREEZE"
                : game.FailureReason == "AIR STRIKE"
                    ? "NIGHT: FREEZE MISSILES\nROCKETS: HIT HELI"
                : game.FailureReason == "DRONE BOMB"
                    ? "NIGHT: FREEZE FALLING ROCKS\nCRATES: SHOOT DRONES" : "";
            failureHint.gameObject.SetActive(failureHint.text.Length > 0);
            if (oceanFailureHintCard != null) oceanFailureHintCard.SetActive(failureHint.text.Length > 0);
            bool busted = game.Capturing && !game.MissedRequiredItem;
            failureTitle.text = game.MissedRequiredItem ? "MISSED DIAMOND" : game.Capturing ? "BUSTED"
                : game.FailureReason == "MISSED RELAY LANDING" ? "MISSED LANDING" : "OFF THE ROAD";
            failureIcon.sprite = WorldShiftIcons.Get(game.MissedRequiredItem ? ShiftIcon.Diamond : busted ? ShiftIcon.Siren : ShiftIcon.Fall);
            // Icon sits just left of the word, whatever its length.
            failureTitle.ForceMeshUpdate();
            float half = Mathf.Min(failureTitle.preferredWidth, failureStamp.sizeDelta.x) * .5f;
            failureIcon.rectTransform.anchoredPosition = new Vector2(-half - 52f, 2f);
            // Stamp on: a quick scale-in with a slight overshoot.
            float t = Mathf.Clamp01((Time.unscaledTime - failureShownAt) / .18f);
            float scale = t < 1f ? Mathf.Lerp(1.35f, 1f, 1f - (1f - t) * (1f - t)) : 1f;
            failureStamp.localScale = Vector3.one * scale;
            Color accent = game.MissedRequiredItem ? WorldShiftLevelProps.CollectionColour : busted ? Cream : FailureAccent;
            failureIcon.color = game.MissedRequiredItem ? WorldShiftLevelProps.CollectionColour
                : busted ? (Mathf.Repeat(Time.unscaledTime * 3f, 1f) < .5f ? PoliceRed : PoliceBlue) : Cream;
            retryFill.color = accent;
            retryFill.rectTransform.anchorMax = new Vector2(game.CheckpointRetryProgress, 1);
            // Police lights pulse red/blue at the edges; falls and misses use a soft dark edge.
            failureVignette.color = busted
                ? Color.Lerp(PoliceRed, PoliceBlue, Mathf.PingPong(Time.unscaledTime * 3f, 1f)) * new Color(1, 1, 1, .38f)
                : new Color(0f, 0f, 0f, .5f);
        }

        private static Sprite vignetteSprite;
        private static Sprite VignetteSprite()
        {
            if (vignetteSprite != null) return vignetteSprite;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Crash vignette", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + .5f) / size * 2f - 1f), dy = Mathf.Abs((y + .5f) / size * 2f - 1f);
                    float edge = Mathf.Max(dx, dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.74f, 1f, edge));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            texture.SetPixels32(pixels); texture.Apply(false, true);
            vignetteSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
            return vignetteSprite;
        }
    }
}
