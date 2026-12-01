using UnityEngine;

namespace Outlaws.WorldShift
{
    public sealed partial class WorldShiftMountainDrones
    {
        public const float IntroDuration = 5f;
        public float IntroClock { get; private set; }

        // Only the presentation clock advances: the StoryActive gate holds driving, pickups and bombs.
        public void AdvanceIntro(float dt)
        {
            if (!game.StoryActive || WorldShiftSceneLoading.Active) return;
            float step = Mathf.Min(Mathf.Max(0f, dt), IntroDuration - IntroClock);
            IntroClock += step;
            animationTime += step;
        }

        public bool PresentIntroCamera(Camera camera)
        {
            if (!game.StoryActive || camera == null || crates.Count == 0) return false;
            Present(); // Focus the real bobbing pickup, including on the first frame after scene loading.
            var item = game.Collection.Items[0];
            var road = game.Route.Sample(item.x);
            Vector3 focus = crates[0].Box.position + road.Up * .45f;
            Vector3 far = focus - road.Forward * 36f + road.Up * 18f + road.Right * 6f;
            Vector3 close = focus - road.Forward * 7f + road.Up * 3.5f - road.Right * 2f;
            float approach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.2f, 1.5f, IntroClock));
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, IntroDuration, IntroClock));
            var start = game.Route.SampleDriver(0f, game.Route.Sample(0f), 0f);
            var ahead = game.Route.SampleDriver(22f, game.Route.Sample(22f), 0f);
            Vector3 follow = start.Position - start.Forward * 12f + Vector3.up * 6.4f;
            camera.transform.position = Vector3.Lerp(Vector3.Lerp(far, close, approach), follow, back);
            Vector3 target = Vector3.Lerp(focus, ahead.Position + Vector3.up * .6f, back);
            camera.transform.rotation = Quaternion.LookRotation(target - camera.transform.position, Vector3.up);
            camera.fieldOfView = Mathf.Lerp(Mathf.Lerp(62f, 43f, approach), 70f, back);
            return true;
        }
    }
}
