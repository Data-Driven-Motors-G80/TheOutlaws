using UnityEngine;

namespace Outlaws.WorldShift
{
    /// <summary>
    /// Mountain's two endings, layered over the shared tunnel escape.
    /// Clean getaway (every drone shot down): the burning command drone drops out of the sky and crashes on the
    /// meadow beside the portal before the car reaches the tunnel.
    /// Close call (any drone still flying): the surviving drones fly in over the road and hover at the closed
    /// avalanche gate with their beacons flashing, still hunting.
    /// </summary>
    public sealed partial class WorldShiftLevelEscape
    {
        private Transform[] escapeDrones;
        private Vector3[] droneHover;
        private Transform crashFire, crashSmoke, crashFlash;
        private readonly Transform[] crashSnow = new Transform[14];
        private Material droneRed, droneBlue;
        private AudioSource crashAudio;
        private AudioClip crashClip;
        private bool crashHeard;
        public bool MountainCleanGetaway { get; private set; }
        public bool MountainHasDroneEnding => escapeDrones != null;

        private static readonly Vector3 CrashFrom = new Vector3(-22f, 30f, 2f), CrashAt = new Vector3(-15f, .5f, 21f);
        private const float CrashStart = .2f, CrashEnd = 1.9f;

        private void BuildMountainDrones()
        {
            var squadron = game.MountainDrones;
            if (squadron == null) return;
            MountainCleanGetaway = squadron.Defeated;
            var finish = Finish("Escape drone finish", Color.white);
            droneRed = Finish("Escape drone red beacon", new Color(1f, .035f, .025f), 1.9f);
            droneBlue = Finish("Escape drone blue beacon", new Color(.04f, .24f, 1f), 1.9f);
            int count = MountainCleanGetaway ? 1 : squadron.Health;
            escapeDrones = new Transform[count];
            droneHover = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                // The command drone is the last to fall, so a lone survivor is drawn as the big one.
                bool command = MountainCleanGetaway || i == count - 1;
                var root = new GameObject(command ? "Escape command drone" : "Escape scout drone " + (i + 1)).transform;
                root.SetParent(stage, false);
                root.localScale = Vector3.one * (command ? 1.6f : 1.05f);
                var art = new WorldShiftArtMesh();
                WorldShiftMountainDrones.AppendFrame(art);
                WorldShiftMountainDrones.AppendStillRotors(art);
                Draw("Drone airframe", art, finish, root);
                var red = new WorldShiftArtMesh(); red.Box(new Vector3(-.22f, .42f, -.1f), new Vector3(.32f, .12f, .2f), Color.white);
                var blue = new WorldShiftArtMesh(); blue.Box(new Vector3(.22f, .42f, -.1f), new Vector3(.32f, .12f, .2f), Color.white);
                Draw("Drone red beacon", red, droneRed, root);
                Draw("Drone blue beacon", blue, droneBlue, root);
                escapeDrones[i] = root;
                // Hover line in front of the portal, spread across the arch, command drone in the middle and highest.
                float slot = count == 1 ? 0f : i / (float)(count - 1) * 2f - 1f;
                droneHover[i] = command && count > 1 ? new Vector3(0f, 10.2f, 12f)
                    : new Vector3(slot * 6.5f, 8.4f + (i % 2) * .8f, 11.5f + (i % 2) * 1.5f);
            }
            if (!MountainCleanGetaway) return;
            var fireMat = Finish("Drone crash fire", new Color(1f, .46f, .07f), 1f);
            var flashMat = Finish("Drone crash flash", new Color(1f, .88f, .4f), 1.4f);
            var smokeMat = Finish("Drone crash smoke", new Color(.2f, .22f, .24f), .1f);
            var ball = new WorldShiftArtMesh(); ball.Rock(Vector3.zero, Vector3.one, Color.white, 13);
            crashFire = Draw("Burning drone fire", ball, fireMat);
            crashFlash = Draw("Drone crash fireball", ball, flashMat);
            var puffs = new WorldShiftArtMesh();
            for (int i = 0; i < 8; i++) puffs.Rock(new Vector3(Mathf.Sin(i * 2.4f) * .8f, i * 1.5f, Mathf.Cos(i * 2.4f) * .8f), Vector3.one * (1f + i * .25f), Color.white, i + 3);
            crashSmoke = Draw("Drone crash smoke column", puffs, smokeMat);
            // The drone ploughs into the snowy meadow: a burst of snow sprays out around the fireball.
            var snowMat = Finish("Drone crash snow spray", new Color(.93f, .96f, 1f), .45f);
            for (int i = 0; i < crashSnow.Length; i++) crashSnow[i] = Draw("Snow spray " + i, ball, snowMat);
            crashAudio = new GameObject("Drone crash audio").AddComponent<AudioSource>();
            crashAudio.transform.SetParent(stage, false); crashAudio.playOnAwake = false; crashAudio.spatialBlend = 0f;
            crashClip = WorldShiftMountainDrones.Cue("Escape drone crash", .9f, 1);
        }

        private void PoseMountainDrones()
        {
            bool red = Mathf.Repeat(elapsed * 2.8f, 1f) < .5f;
            droneRed.SetFloat("_Emission", red ? 1.9f : .15f);
            droneBlue.SetFloat("_Emission", red ? .15f : 1.9f);
            if (MountainCleanGetaway) { PoseCrashingDrone(); return; }
            for (int i = 0; i < escapeDrones.Length; i++)
            {
                // Fly in from high behind the camera, arrive as the gate closes, then hover and scan the gate.
                float arrive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.2f + i * .15f, 4.2f + i * .15f, elapsed));
                Vector3 start = new Vector3(droneHover[i].x * 1.6f + (i % 2 == 0 ? -6f : 6f), 18f, -42f);
                Vector3 bob = new Vector3(Mathf.Sin(elapsed * .9f + i) * .5f, Mathf.Sin(elapsed * 2.1f + i * 1.3f) * .3f, 0f);
                escapeDrones[i].localPosition = Vector3.Lerp(start, droneHover[i], arrive) + bob * arrive;
                float scan = Mathf.Sin(elapsed * 1.3f + i * 1.7f) * 25f * arrive;
                float pitch = Mathf.Lerp(-12f, 10f, arrive);
                escapeDrones[i].localRotation = Quaternion.Euler(pitch, scan, Mathf.Sin(elapsed * 1.1f + i) * 5f);
            }
        }

        private void PoseCrashingDrone()
        {
            var drone = escapeDrones[0];
            float t = Mathf.InverseLerp(CrashStart, CrashEnd, elapsed);
            bool falling = elapsed < CrashEnd;
            drone.gameObject.SetActive(falling);
            drone.localPosition = Vector3.Lerp(CrashFrom, CrashAt, t * t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 2f;
            drone.localRotation = Quaternion.Euler(t * 140f, t * 320f, t * 200f);
            crashFire.gameObject.SetActive(falling);
            crashFire.localPosition = drone.localPosition + Vector3.up * .4f;
            crashFire.localScale = Vector3.one * (1.2f + .25f * Mathf.Sin(elapsed * 30f));
            float boom = elapsed - CrashEnd;
            crashFlash.gameObject.SetActive(boom >= 0f && boom < .8f);
            crashFlash.localPosition = CrashAt + Vector3.up * 1.5f;
            crashFlash.localScale = Vector3.one * (6f * Mathf.Sin(Mathf.Clamp01(boom / .8f) * Mathf.PI) + .05f);
            crashSmoke.gameObject.SetActive(boom >= 0f);
            crashSmoke.localPosition = CrashAt;
            crashSmoke.localScale = Vector3.one * Mathf.Lerp(.3f, 1.6f, Mathf.Clamp01(boom / 2.5f));
            for (int i = 0; i < crashSnow.Length; i++)
            {
                bool spray = boom >= 0f && boom < 1.4f;
                crashSnow[i].gameObject.SetActive(spray);
                if (!spray) continue;
                float a = i * 2.39996f, speed = 4f + i % 4;
                crashSnow[i].localPosition = CrashAt + new Vector3(Mathf.Cos(a) * speed, 6f + i % 3 * 2f, Mathf.Sin(a) * speed) * boom
                    + Vector3.down * (boom * boom * 7f);
                crashSnow[i].localScale = Vector3.one * (.6f + i % 3 * .25f) * Mathf.Clamp01((1.4f - boom) * 2f);
            }
            if (boom >= 0f && !crashHeard)
            {
                crashHeard = true;
                crashAudio.PlayOneShot(crashClip, .6f * WorldShiftAudioSettings.Effects);
            }
        }
    }
}
