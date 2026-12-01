using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace Outlaws.WorldShift
{
    /// <summary>
    /// Mountain pursuit: a police drone squadron (four scouts and a command drone) flies ahead of the car.
    /// Ten optional Day-only rocket crates each fire an automatic roof rocket that downs one drone; the
    /// command drone falls last. While any drone flies they drop occasional single, warned bombs into one
    /// lane. Night freezes bombs and drones alike; a landed bomb leaves solid rubble.
    /// The difficulty is intentionally light so Mountain stays medium.
    /// </summary>
    public sealed partial class WorldShiftMountainDrones : MonoBehaviour
    {
        public const int MaximumHealth = 5;
        public const float RocketFlightSeconds = 1.35f;
        public const float LockAhead = 60f, BombLaunchSeconds = .3f, BombImpactSeconds = 1.8f;
        public const float BombHalfSize = .9f;
        private const float CarHalfWidth = .8f, CarHalfLength = 1.5f, FallSeconds = 1.6f;
        private const int MaximumBombs = 3;

        public int Hits => Mathf.Min(MaximumHealth, game.Collection.Count);
        public int Health => MaximumHealth - Hits;
        public bool Defeated => Health == 0;
        public int DisplayHealth => Mathf.Min(MaximumHealth, Health + (shotAge < RocketFlightSeconds ? 1 : 0));
        public string CollisionReason { get; private set; } = "";
        public int BombsDropped { get; private set; }
        public int LiveBombCount => bombs.Count;

        private sealed class Bomb
        {
            public float Distance, Lateral, Time, ImpactAge = 10f;
            public bool Launched, Landed;
            public Vector3 Origin;
            public int Drone;
        }
        private sealed class BombView { public Transform Root, Marker, Reticle, Shell, Blast, Rubble; }
        private sealed class Drone
        {
            public Transform Root, Body;
            public readonly List<Transform> Rotors = new List<Transform>();
            public Vector3 Offset; // lateral, height, forward
            public bool Command;
            public float DeathAge = -1f;
            public Vector3 DeathFrom, DeathTo;
            public Quaternion DeathRotation;
        }
        private sealed class Crate { public Transform Root, Box, Ring, Burst; public bool Taken; public float CollectedAt = -10f; }

        private WorldShiftCity game;
        private readonly List<Bomb> bombs = new List<Bomb>(MaximumBombs);
        private readonly BombView[] bombViews = new BombView[MaximumBombs];
        private readonly Drone[] drones = new Drone[MaximumHealth];
        private readonly List<Crate> crates = new List<Crate>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> materials = new List<Material>();
        private Material finish, warning, fire, dust, sparks, smokeFinish, redBeacon, blueBeacon, crateGlow;
        private Transform launcherMount, turret, barrel, muzzle, rocket, rocketFlame, killBurst;
        private readonly Transform[] rocketTrail = new Transform[12];
        private readonly Transform[] killFragments = new Transform[10];
        private AudioSource audioSource;
        private AudioClip launchClip, blastClip, lockClip, hitClip, chimeClip;
        private Camera viewCamera;
        private float motionTime, animationTime, shotAge = 10f, cooldown, resumeAt = 60f;
        private int shownHits, rocketTarget = -1;
        private Vector3 rocketOrigin;
        private bool arrivalPlayed = true;

        public void Bind(WorldShiftCity controller)
        {
            game = controller;
            finish = Mat("Police drone finish", Color.white, .15f);
            warning = Mat("Drone bomb warning", new Color(1f, .34f, .055f), .9f);
            fire = Mat("Drone blast fire", new Color(1f, .46f, .07f), 1f);
            dust = Mat("Boulder impact dust", new Color(.86f, .87f, .88f), .35f);
            sparks = Mat("Drone hit sparks", new Color(1f, .88f, .4f), 1f);
            smokeFinish = Mat("Drone smoke", new Color(.22f, .25f, .28f), .12f);
            redBeacon = Mat("Drone red beacon", new Color(1f, .035f, .025f), 1f);
            blueBeacon = Mat("Drone blue beacon", new Color(.04f, .24f, 1f), 1f);
            crateGlow = Mat("Mountain rocket crate", Color.white, .55f);
            BuildDrones();
            BuildLauncher();
            BuildRocket();
            BuildBombViews();
            BuildCrates();
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.spatialBlend = 0f;
            launchClip = Cue("Drone rocket launch", .3f, 0);
            blastClip = Cue("Drone bomb blast", .6f, 1);
            hitClip = Cue("Drone destroyed", .5f, 2);
            lockClip = Cue("Drone bomb lock", .2f, 3);
            chimeClip = Cue("Rocket crate pickup", .35f, 4);
            shownHits = Hits;
            Present();
        }

        // ---------------------------------------------------------------- simulation

        public bool Step(float dt, float from, float to, float fromX, float toX)
        {
            if (game.State != ShiftRunState.Running) return false;
            CollisionReason = "";
            shotAge += dt;
            foreach (var d in drones) if (d.DeathAge >= 0f) d.DeathAge += dt;
            if (Hits > shownHits)
            {
                // One rocket per pickup; crates are far apart so flights never overlap in practice.
                for (int i = shownHits; i < Hits - 1; i++) KillDrone(i);
                shownHits = Hits; rocketTarget = Hits - 1; shotAge = 0f; arrivalPlayed = false;
                rocketOrigin = muzzle.position;
                audioSource.PlayOneShot(launchClip, .25f * WorldShiftAudioSettings.Effects);
            }
            if (!arrivalPlayed && shotAge >= RocketFlightSeconds)
            {
                arrivalPlayed = true;
                KillDrone(rocketTarget);
                audioSource.PlayOneShot(hitClip, .4f * WorldShiftAudioSettings.Effects);
                game.Impact?.Kick(Defeated ? .3f : .16f, Defeated ? .5f : .3f);
            }
            if (Defeated && arrivalPlayed) { bombs.Clear(); return false; }

            bool day = game.World == ShiftWorld.Day;
            if (day) { motionTime += dt; cooldown = Mathf.Max(0f, cooldown - dt); }
            bombs.RemoveAll(b => from > b.Distance + BombHalfSize + CarHalfLength + 1f);
            if (day && !Defeated && from >= resumeAt && !game.IsRelayAirborne && cooldown <= 0f && bombs.Count < MaximumBombs)
            {
                float target = to + LockAhead;
                int aim = Mathf.Clamp(Mathf.RoundToInt(toX / LaneWidth), -1, 1);
                if (BombLane(target, aim, out float x))
                {
                    bombs.Add(new Bomb { Distance = target, Lateral = x, Drone = NearestDrone(x) });
                    BombsDropped++;
                    audioSource.PlayOneShot(lockClip, .12f * WorldShiftAudioSettings.Effects);
                    // Fewer drones, fewer bombs: shooting the squadron down visibly eases the pressure.
                    cooldown = 2.4f + Hits * .6f;
                }
                else cooldown = .2f; // Wait for a fair spot; never bank a burst.
            }
            bool collision = false;
            foreach (var bomb in bombs)
            {
                bomb.ImpactAge += dt;
                float previous = bomb.Time;
                if (day) bomb.Time += dt;
                if (!bomb.Launched && bomb.Time >= BombLaunchSeconds)
                {
                    bomb.Launched = true;
                    bomb.Origin = drones[bomb.Drone].Root.position;
                }
                if (!bomb.Landed && bomb.Time >= BombImpactSeconds)
                {
                    bomb.Landed = true; bomb.ImpactAge = 0f;
                    audioSource.PlayOneShot(blastClip, .28f * WorldShiftAudioSettings.Effects);
                }
                if (!bomb.Landed || game.IsRelayAirborne) continue;
                // Damage exists only once this bomb has landed; its rubble then stays solid in both worlds.
                float earliest = dt > 0f ? Mathf.Clamp01((BombImpactSeconds - previous) / dt) : 0f;
                float cFrom = Mathf.Lerp(from, to, earliest), cX = Mathf.Lerp(fromX, toX, earliest);
                float front = bomb.Distance - BombHalfSize - CarHalfLength, back = bomb.Distance + BombHalfSize + CarHalfLength;
                if (to < front || cFrom > back) continue;
                float span = Mathf.Max(.0001f, to - cFrom);
                float a = Mathf.Clamp01((front - cFrom) / span), b = Mathf.Clamp01((back - cFrom) / span);
                float x0 = Mathf.Lerp(cX, toX, a), x1 = Mathf.Lerp(cX, toX, b), half = BombHalfSize + CarHalfWidth;
                if (Mathf.Min(x0, x1) <= bomb.Lateral + half && Mathf.Max(x0, x1) >= bomb.Lateral - half) collision = true;
            }
            if (collision) CollisionReason = "DRONE BOMB";
            return collision;
        }

        private static float LaneWidth => WorldShiftLevel.RoadWidth / 3f;

        private void KillDrone(int index)
        {
            if (index < 0 || index >= drones.Length || drones[index].DeathAge >= 0f) return;
            var d = drones[index];
            d.DeathAge = 0f;
            d.DeathFrom = d.Root.position; d.DeathRotation = d.Root.rotation;
            var p = game.Route.Sample(Mathf.Min(game.RunLength, game.Distance + 60f));
            float side = d.Offset.x == 0f ? 1f : Mathf.Sign(d.Offset.x);
            d.DeathTo = p.Position + p.Right * (d.Offset.x + side * 12f) - p.Up * 30f;
            killBurst.position = d.DeathFrom;
            foreach (var f in killFragments) f.parent.position = d.DeathFrom;
        }

        private int NearestDrone(float lateral)
        {
            int best = drones.Length - 1; float bestGap = float.MaxValue;
            for (int i = 0; i < drones.Length; i++)
            {
                if (i < Hits) continue;
                float gap = Mathf.Abs(drones[i].Offset.x - lateral);
                if (gap < bestGap) { bestGap = gap; best = i; }
            }
            return best;
        }

        /// <summary>A bomb lane must leave another lane open and keep clear of jumps, saves, crates and movers.</summary>
        public bool BombLane(float at, int aim, out float x)
        {
            x = 0f;
            if (at > game.RunLength - 60f) return false;
            foreach (var jump in game.Course.Ramps)
                if (at >= jump.Ramp - 60f && at <= jump.End + 40f) return false;
            foreach (var save in game.Checkpoints) if (Mathf.Abs(at - save.Distance) < 40f) return false;
            foreach (var item in game.Collection.Items) if (Mathf.Abs(at - item.x) < 14f) return false;
            foreach (var gap in game.Course.EdgeGaps) if (at >= gap.x - 15f && at <= gap.y + 15f) return false;
            int occupied = 0;
            foreach (var h in game.Hazards)
            {
                if (h.LateralMotion)
                {
                    // Goats and crossing boulders already own the whole road near their path.
                    if (at >= h.Start - 22f && at <= h.End + 22f) return false;
                    continue;
                }
                float k = h.MotionSpeed / WorldShiftLevel.Speed;
                float first = (h.Start + (h.Start - 150f) * k) / (1f + k), last = (h.End + (h.Start - 150f) * k) / (1f + k);
                float margin = h.LaneMask == 7 ? 26f : 18f;
                if (at < first - margin || at > last + margin) continue;
                // Full walls require a clean world switch; never add a bomb to that decision.
                if (h.LaneMask == 7) return false;
                occupied |= h.LaneMask;
            }
            foreach (var bomb in bombs)
                if (Mathf.Abs(bomb.Distance - at) < 22f)
                    occupied |= 1 << (Mathf.Clamp(Mathf.RoundToInt(bomb.Lateral / LaneWidth), -1, 1) + 1);
            if (occupied == 7) return false;
            for (int t = 0; t < 3; t++)
            {
                int lane = t == 0 ? aim : (aim + 1 + t + 3) % 3 - 1;
                int bit = 1 << (lane + 1);
                if ((occupied & bit) != 0 || (occupied | bit) == 7) continue;
                x = lane * LaneWidth;
                return true;
            }
            return false;
        }

        public void SaveCheckpoint() { }

        public void Restore(float distance)
        {
            bombs.Clear(); cooldown = 0f; resumeAt = distance + 20f; motionTime = 0f;
            shownHits = Hits; shotAge = 10f; arrivalPlayed = true; rocketTarget = -1;
            for (int i = 0; i < drones.Length; i++) drones[i].DeathAge = i < Hits ? FallSeconds + 5f : -1f;
            for (int i = 0; i < crates.Count; i++) { crates[i].Taken = game.Collection.IsTaken(i); crates[i].CollectedAt = -10f; }
            audioSource.Stop();
            Present();
        }

        // ---------------------------------------------------------------- presentation

        private void Update()
        {
            if (game == null || Time.timeScale == 0f || game.State != ShiftRunState.Running) return;
            animationTime += Time.deltaTime;
        }

        private void LateUpdate() => Present();

        private void Present()
        {
            if (game == null || drones[0] == null) return;
            bool visible = game.State != ShiftRunState.Won && game.State != ShiftRunState.Lost;
            bool running = game.State == ShiftRunState.Running && !WorldShiftSceneLoading.Active;
            if (!running) audioSource.Pause(); else audioSource.UnPause();
            bool day = game.World == ShiftWorld.Day;
            if (viewCamera == null) viewCamera = Camera.main;
            var p = game.Route.Sample(Mathf.Min(game.RunLength, game.Distance + 34f));
            Quaternion facing = Quaternion.LookRotation(-p.Forward, p.Up);
            float sway = Mathf.Sin(motionTime * .5f) * 1.5f; // small drift; never over the road
            bool red = Mathf.Repeat(animationTime * 2.8f, 1f) < .5f;
            redBeacon.SetFloat("_Emission", red ? 1.9f : .15f);
            blueBeacon.SetFloat("_Emission", red ? .15f : 1.9f);
            for (int i = 0; i < drones.Length; i++)
            {
                var d = drones[i];
                bool dying = d.DeathAge >= 0f;
                bool show = visible && (!dying || d.DeathAge < FallSeconds);
                d.Root.gameObject.SetActive(show);
                if (!show) continue;
                if (dying)
                {
                    float t = Mathf.Clamp01(d.DeathAge / FallSeconds);
                    d.Root.position = Vector3.Lerp(d.DeathFrom, d.DeathTo, t * t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 2f;
                    d.Root.rotation = d.DeathRotation * Quaternion.Euler(t * 160f, t * 300f, t * 220f);
                    continue;
                }
                float bob = Mathf.Sin(motionTime * 2.1f + i * 1.3f) * .35f;
                // Mountain wind: each drone gets buffeted by its own gusts and fights back level.
                float gust = (Mathf.PerlinNoise(animationTime * .45f, i * 3.7f) - .5f) * 2f;
                d.Root.position = p.Position + p.Right * (d.Offset.x + sway + gust * .9f) + p.Up * (d.Offset.y + bob) + p.Forward * d.Offset.z;
                d.Root.rotation = facing * Quaternion.Euler(8f, 0f, Mathf.Cos(motionTime * .5f) * -6f + gust * 12f);
                float spin = (running && day) || game.StoryActive ? animationTime * 1500f : 0f;
                for (int r = 0; r < d.Rotors.Count; r++) d.Rotors[r].localRotation = Quaternion.Euler(0f, spin + r * 45f, 0f);
            }
            PresentLauncher(visible);
            PresentRocket(visible);
            PresentBombs(visible);
            PresentCrates(visible);
        }

        private void PresentLauncher(bool visible)
        {
            launcherMount.gameObject.SetActive(visible);
            int next = Mathf.Clamp(shotAge < RocketFlightSeconds ? rocketTarget : Hits, 0, drones.Length - 1);
            var target = drones[next].Root;
            if (target.gameObject.activeInHierarchy)
                turret.rotation = Quaternion.LookRotation(target.position - turret.position, game.Player.up);
            float recoil = Mathf.Clamp01(1f - shotAge / .22f);
            barrel.localPosition = new Vector3(0f, .23f, .04f) - Vector3.forward * (recoil * .22f);
        }

        private Vector3 RocketPoint(float t)
        {
            var target = drones[Mathf.Clamp(rocketTarget, 0, drones.Length - 1)].Root.position;
            float travel = t * .45f + t * t * .55f;
            return Vector3.Lerp(rocketOrigin, target, travel) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 5f);
        }

        private void PresentRocket(bool visible)
        {
            bool flying = visible && rocketTarget >= 0 && shotAge < RocketFlightSeconds;
            rocket.gameObject.SetActive(flying);
            if (flying)
            {
                float t = shotAge / RocketFlightSeconds;
                Vector3 pos = RocketPoint(t), tangent = RocketPoint(Mathf.Min(1f, t + .012f)) - RocketPoint(Mathf.Max(0f, t - .012f));
                rocket.SetPositionAndRotation(pos, Quaternion.LookRotation(tangent.sqrMagnitude > .00001f ? tangent : Vector3.forward));
                rocketFlame.localScale = new Vector3(.23f, .23f, .85f) * (1f + .12f * Mathf.Sin(shotAge * 45f));
            }
            for (int i = 0; i < rocketTrail.Length; i++)
            {
                float t = shotAge / RocketFlightSeconds - (i + 1) * .024f;
                bool smoke = flying && t >= 0f;
                rocketTrail[i].gameObject.SetActive(smoke);
                if (!smoke) continue;
                rocketTrail[i].position = RocketPoint(t);
                rocketTrail[i].localScale = Vector3.one * (.09f + i * .02f);
            }
            // Explosion where the drone was hit.
            float age = shotAge - RocketFlightSeconds;
            bool burst = visible && rocketTarget >= 0 && age >= 0f && age < .7f;
            killBurst.gameObject.SetActive(burst);
            bool command = rocketTarget >= 0 && drones[Mathf.Clamp(rocketTarget, 0, drones.Length - 1)].Command;
            if (burst) killBurst.localScale = Vector3.one * ((command ? 5f : 3f) * Mathf.Sin(Mathf.Clamp01(age / .7f) * Mathf.PI) + .05f);
            for (int i = 0; i < killFragments.Length; i++)
            {
                var f = killFragments[i];
                f.gameObject.SetActive(visible && rocketTarget >= 0 && age >= 0f && age < 1.2f);
                if (!f.gameObject.activeSelf) continue;
                float a = i * 2.39996f, speed = 4f + i % 4;
                f.position = f.parent.position + new Vector3(Mathf.Cos(a) * speed, 3f + i % 3, Mathf.Sin(a) * speed) * age + Vector3.down * (age * age * 6f);
                f.localRotation = Quaternion.Euler(age * 300f, age * i * 50f, age * 200f);
            }
        }

        private static Vector3 BombPoint(Vector3 origin, float t, Vector3 dest)
            => Vector3.Lerp(origin, dest, t * t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.5f);

        private void PresentBombs(bool visible)
        {
            bool night = game.World == ShiftWorld.Echo;
            warning.SetColor("_BaseColor", night ? new Color(.2f, .85f, 1f) : new Color(1f, .34f, .055f));
            for (int i = 0; i < bombViews.Length; i++)
            {
                var view = bombViews[i];
                bool show = visible && i < bombs.Count;
                view.Root.gameObject.SetActive(show);
                if (!show) continue;
                var bomb = bombs[i];
                var s = game.Route.Sample(bomb.Distance);
                Quaternion rot = Quaternion.LookRotation(s.Forward, s.Up);
                Vector3 dest = s.Position + s.Right * bomb.Lateral + s.Up * .1f;
                view.Marker.SetPositionAndRotation(dest, rot);
                view.Marker.gameObject.SetActive(!bomb.Landed);
                view.Reticle.gameObject.SetActive(!bomb.Landed);
                view.Reticle.SetPositionAndRotation(dest + s.Up * .02f, rot);
                view.Reticle.localScale = Vector3.one * Mathf.Lerp(.8f, .22f, Mathf.Clamp01(bomb.Time / BombImpactSeconds));
                bool falling = bomb.Launched && !bomb.Landed;
                view.Shell.gameObject.SetActive(falling);
                if (falling)
                {
                    float t = Mathf.InverseLerp(BombLaunchSeconds, BombImpactSeconds, bomb.Time);
                    Vector3 pos = BombPoint(bomb.Origin, t, dest) + s.Up * .5f;
                    view.Shell.SetPositionAndRotation(pos, Quaternion.Euler(bomb.Time * 260f, bomb.Time * 140f + i * 50f, bomb.Time * 90f));
                }
                view.Rubble.gameObject.SetActive(bomb.Landed);
                view.Rubble.SetPositionAndRotation(dest - s.Up * .03f, rot);
                float age = Mathf.Clamp01(bomb.ImpactAge / .55f);
                view.Blast.gameObject.SetActive(bomb.Landed && bomb.ImpactAge < .55f);
                view.Blast.position = dest;
                view.Blast.localScale = new Vector3(1.8f, 2.6f, 1.8f) * (Mathf.Sin(age * Mathf.PI) + .03f);
            }
        }

        private void PresentCrates(bool visible)
        {
            float distance = game.Distance;
            bool day = game.World == ShiftWorld.Day;
            for (int i = 0; i < crates.Count; i++)
            {
                var c = crates[i]; bool taken = game.Collection.IsTaken(i);
                if (taken && !c.Taken && Mathf.Abs(game.Collection.Items[i].x - distance) < 12f)
                {
                    c.CollectedAt = animationTime;
                    audioSource.PlayOneShot(chimeClip, .35f * WorldShiftAudioSettings.Effects);
                }
                if (!taken && c.Taken) c.CollectedAt = -10f;
                c.Taken = taken;
                float age = animationTime - c.CollectedAt;
                float x = game.Collection.Items[i].x;
                c.Root.gameObject.SetActive(visible && x > distance - 30f && x < distance + 260f && (!taken || age < .55f)
                    && (!Defeated || (taken && age < .55f)));
                c.Box.gameObject.SetActive(!taken && day);
                c.Ring.gameObject.SetActive(!taken);
                c.Burst.gameObject.SetActive(taken && age < .55f);
                c.Burst.localScale = Vector3.one * (1f + Mathf.Max(0f, age) * 6f);
                c.Box.localPosition = Vector3.up * (1.65f + Mathf.Sin(animationTime * 2.8f + i) * .16f);
                c.Box.localRotation = Quaternion.Euler(0f, animationTime * 55f, 0f);
            }
        }

        // ---------------------------------------------------------------- art

        private void BuildDrones()
        {
            // Kept high and off the road so they never hide obstacles: two scouts over the trees on the
            // left (uphill) side, two over the gorge on the right (valley) side, and the command drone
            // high above the middle. Scouts fall first (left outer, right outer, left inner, right inner).
            var offsets = new[] { new Vector3(-22f, 16f, 6f), new Vector3(22f, 16f, 6f), new Vector3(-15f, 14f, 0f), new Vector3(15f, 14f, 0f), new Vector3(0f, 24f, 10f) };
            for (int i = 0; i < drones.Length; i++)
                drones[i] = BuildDrone(i, offsets[i], i == drones.Length - 1);
        }

        /// <summary>Police drone airframe (body, arms, motors, legs, gimbal). Shared with the Mountain escape scene.</summary>
        internal static void AppendFrame(WorldShiftArtMesh body)
        {
            // Alpine mountain-patrol livery: signal orange shell, white band, charcoal canopy and arms,
            // and a white cross on the front and top like a mountain rescue craft.
            Color navy = new Color(.10f, .11f, .12f), white = new Color(.94f, .95f, .96f), metal = new Color(.25f, .3f, .35f);
            Color orange = new Color(.98f, .42f, .08f), red = new Color(.78f, .08f, .06f);
            body.ChamferBox(Vector3.zero, new Vector3(1.3f, .45f, 1.6f), .16f, orange);
            body.ChamferBox(new Vector3(0f, -.05f, 0f), new Vector3(1.36f, .14f, 1.66f), .05f, white);
            body.ChamferBox(new Vector3(0f, -.17f, 0f), new Vector3(1.32f, .06f, 1.62f), .02f, red);
            body.ChamferBox(new Vector3(0f, .28f, -.1f), new Vector3(.8f, .2f, .9f), .08f, navy);
            foreach (var face in new[] { new Vector3(0f, .1f, .81f), new Vector3(0f, .1f, -.81f) })
            {
                body.Box(face, new Vector3(.42f, .12f, .02f), white);
                body.Box(face, new Vector3(.12f, .42f, .02f), white);
            }
            body.Box(new Vector3(0f, .39f, -.1f), new Vector3(.4f, .02f, .11f), white);
            body.Box(new Vector3(0f, .39f, -.1f), new Vector3(.11f, .02f, .4f), white);
            body.Cylinder(new Vector3(0f, -.42f, .45f), .2f, .14f, .25f, metal, 10); // camera / searchlight gimbal
            body.Cylinder(new Vector3(0f, -.48f, .45f), .12f, .12f, .03f, new Color(1f, .95f, .7f), 10);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 tip = new Vector3(sx * 1.25f, .12f, sz * 1.25f);
                    body.Beam(new Vector3(sx * .4f, .05f, sz * .45f), tip, .12f, .1f, navy);
                    body.Cylinder(tip - Vector3.up * .05f, .16f, .16f, .2f, metal, 10);
                    body.Beam(new Vector3(sx * .35f, -.2f, sz * .5f), new Vector3(sx * .45f, -.55f, sz * .6f), .05f, .05f, metal); // landing legs
                }
        }

        /// <summary>Four still rotor discs, for scenes where rotors are not animated separately.</summary>
        internal static void AppendStillRotors(WorldShiftArtMesh a)
        {
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    a.Cylinder(new Vector3(sx * 1.25f, .18f, sz * 1.25f), .62f, .62f, .03f, new Color(.08f, .1f, .12f), 14);
        }

        private Drone BuildDrone(int index, Vector3 offset, bool command)
        {
            var d = new Drone { Offset = offset, Command = command };
            d.Root = new GameObject(command ? "Police command drone" : "Police scout drone " + (index + 1)).transform;
            d.Root.SetParent(transform, false);
            d.Root.localScale = Vector3.one * (command ? 1.6f : 1.05f);
            var body = new WorldShiftArtMesh();
            AppendFrame(body);
            d.Body = MeshObject(d.Root.name + " frame", body, d.Root, finish);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    var blades = new WorldShiftArtMesh();
                    blades.Box(Vector3.zero, new Vector3(1.25f, .03f, .12f), new Color(.08f, .1f, .12f));
                    blades.Box(Vector3.zero, new Vector3(.12f, .03f, 1.25f), new Color(.08f, .1f, .12f));
                    var rotor = MeshObject("Drone rotor", blades, d.Root, finish);
                    rotor.localPosition = new Vector3(sx * 1.25f, .2f, sz * 1.25f);
                    d.Rotors.Add(rotor);
                }
            Box("Red light bar", d.Root, new Vector3(.32f, .12f, .2f), redBeacon).localPosition = new Vector3(-.22f, .42f, -.1f);
            Box("Blue light bar", d.Root, new Vector3(.32f, .12f, .2f), blueBeacon).localPosition = new Vector3(.22f, .42f, -.1f);
            if (command)
            {
                // The command drone carries POLICE lettering facing the chasing camera.
                var label = new GameObject("Command drone POLICE lettering", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
                label.transform.SetParent(d.Root, false);
                label.transform.localPosition = new Vector3(0f, -.32f, .84f);
                label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                label.rectTransform.sizeDelta = new Vector2(1.2f, .16f); label.text = "POLICE";
                label.alignment = TextAlignmentOptions.Center;
                WorldShiftTypography.Apply(label, FontStyles.Bold, 2f);
                label.enableAutoSizing = true; label.fontSizeMin = .3f; label.fontSizeMax = 2f;
                label.textWrappingMode = TextWrappingModes.NoWrap; label.color = Color.white;
            }
            return d;
        }

        private void BuildLauncher()
        {
            Color steel = new Color(.30f, .37f, .43f), dark = new Color(.075f, .10f, .13f), white = new Color(.84f, .88f, .91f), brass = new Color(.92f, .53f, .13f);
            launcherMount = new GameObject("Mountain roof rocket launcher").transform;
            launcherMount.SetParent(game.Player, false);
            launcherMount.localPosition = new Vector3(0f, 1.38f, 0f);
            launcherMount.localScale = Vector3.one * .8f;
            var mount = new WorldShiftArtMesh();
            mount.ChamferBox(Vector3.zero, new Vector3(1.15f, .14f, 1.08f), .05f, dark);
            mount.Cylinder(new Vector3(0f, .06f, 0f), .46f, .46f, .12f, steel, 16);
            MeshObject("Launcher mounting plate", mount, launcherMount, finish);
            turret = new GameObject("Launcher turret").transform;
            turret.SetParent(launcherMount, false); turret.localPosition = Vector3.up * .29f;
            var cradle = new WorldShiftArtMesh();
            cradle.ChamferBox(new Vector3(0f, .12f, -.26f), new Vector3(.78f, .5f, .8f), .1f, steel);
            foreach (float x in new[] { -.36f, .36f }) cradle.Wheel(new Vector3(x, .2f, -.17f), .18f, .1f, dark);
            MeshObject("Launcher cradle", cradle, turret, finish);
            barrel = new GameObject("Launcher barrel").transform;
            barrel.SetParent(turret, false); barrel.localPosition = new Vector3(0f, .23f, .04f);
            var tube = new WorldShiftArtMesh();
            tube.Cylinder(Vector3.zero, .225f, .205f, 1.55f, white, 12);
            foreach (float y in new[] { .12f, .5f, 1.32f }) tube.Cylinder(Vector3.up * y, .247f, .247f, .09f, steel, 12);
            tube.Cylinder(Vector3.up * 1.61f, .235f, .235f, .022f, brass, 12);
            MeshObject("Launcher tube", tube, barrel, finish).localRotation = Quaternion.Euler(90f, 0f, 0f);
            muzzle = new GameObject("Launcher muzzle").transform;
            muzzle.SetParent(barrel, false); muzzle.localPosition = Vector3.forward * 1.65f;
        }

        private void BuildRocket()
        {
            var model = new WorldShiftArtMesh();
            Color shell = new Color(.91f, .94f, .93f), metal = new Color(.12f, .24f, .3f), accent = new Color(1f, .61f, .16f);
            model.ChamferBox(Vector3.zero, new Vector3(.42f, .42f, 1.6f), .12f, shell);
            model.Cylinder(new Vector3(0f, 0f, .8f), .21f, 0f, .5f, accent, 10);
            foreach (float sign in new[] { -1f, 1f })
            {
                model.Triangle(new Vector3(sign * .18f, 0f, -.35f), new Vector3(sign * .66f, 0f, -.9f), new Vector3(sign * .18f, 0f, -.78f), metal, true);
                model.Triangle(new Vector3(0f, sign * .18f, -.35f), new Vector3(0f, sign * .66f, -.9f), new Vector3(0f, sign * .18f, -.78f), metal, true);
            }
            rocket = MeshObject("Anti-drone rocket", model, transform, finish);
            rocketFlame = EffectRock("Rocket exhaust", rocket, fire);
            rocketFlame.localPosition = Vector3.back * 1.05f;
            for (int i = 0; i < rocketTrail.Length; i++) rocketTrail[i] = EffectRock("Rocket smoke " + i, transform, smokeFinish);
            killBurst = EffectRock("Drone explosion", transform, fire);
            var fragmentRoot = new GameObject("Drone fragments").transform; fragmentRoot.SetParent(transform, false);
            for (int i = 0; i < killFragments.Length; i++)
            {
                var art = new WorldShiftArtMesh();
                art.ChamferBox(Vector3.zero, new Vector3(.2f + i % 3 * .12f, .08f, .35f + i % 4 * .15f), .03f, i % 3 == 0 ? new Color(.9f, .93f, .95f) : new Color(.06f, .1f, .16f));
                killFragments[i] = MeshObject("Drone fragment " + i, art, fragmentRoot, i % 4 == 0 ? sparks : finish);
            }
            rocket.gameObject.SetActive(false); killBurst.gameObject.SetActive(false);
        }

        private void BuildBombViews()
        {
            var square = new WorldShiftArtMesh();
            foreach (float edge in new[] { -BombHalfSize, BombHalfSize })
            {
                square.Box(new Vector3(edge, 0f, 0f), new Vector3(.08f, .035f, BombHalfSize * 2f), Color.white);
                square.Box(new Vector3(0f, 0f, edge), new Vector3(BombHalfSize * 2f, .035f, .08f), Color.white);
            }
            square.Beam(new Vector3(-.5f, 0f, -.5f), new Vector3(.5f, 0f, .5f), .07f, .035f, Color.white);
            square.Beam(new Vector3(-.5f, 0f, .5f), new Vector3(.5f, 0f, -.5f), .07f, .035f, Color.white);
            for (int i = 0; i < bombViews.Length; i++)
            {
                var v = new BombView();
                v.Root = new GameObject("Drone bomb " + i).transform; v.Root.SetParent(transform, false);
                v.Marker = MeshObject("Drone bomb target square", square, v.Root, warning);
                var ring = new WorldShiftArtMesh(); ring.Ring(1f, .08f, Color.white);
                v.Reticle = MeshObject("Drone bomb countdown ring", ring, v.Root, warning);
                // Drones drop boulders onto the pass: grey granite with a snow cap.
                var shell = new WorldShiftArtMesh();
                shell.Rock(Vector3.zero, new Vector3(1.1f, .95f, 1.05f), new Color(.46f, .45f, .44f), 31 + i);
                shell.Rock(new Vector3(.05f, .32f, 0f), new Vector3(.75f, .35f, .7f), new Color(.93f, .95f, .98f), 41 + i);
                v.Shell = MeshObject("Falling boulder", shell, v.Root, finish);
                v.Blast = EffectRock("Boulder impact dust and snow", v.Root, dust);
                var rubble = new WorldShiftArtMesh();
                rubble.Box(Vector3.zero, new Vector3(1.8f, .035f, 1.8f), new Color(.07f, .08f, .09f));
                rubble.Rock(new Vector3(-.3f, .25f, .15f), new Vector3(.9f, .55f, 1f), new Color(.42f, .4f, .38f), 3 + i);
                rubble.Rock(new Vector3(.38f, .18f, -.3f), new Vector3(.7f, .4f, .7f), new Color(.33f, .31f, .3f), 9 + i);
                v.Rubble = MeshObject("Solid bomb rubble", rubble, v.Root, finish);
                v.Root.gameObject.SetActive(false);
                bombViews[i] = v;
            }
        }

        private void BuildCrates()
        {
            for (int i = 0; i < game.Collection.Items.Length; i++)
            {
                var item = game.Collection.Items[i]; var p = game.Route.Sample(item.x);
                var root = new GameObject("Mountain rocket crate " + (i + 1)).transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(p.Position + p.Right * item.y, Quaternion.LookRotation(p.Forward, p.Up));
                var geometry = new WorldShiftArtMesh();
                geometry.ChamferBox(Vector3.zero, new Vector3(1.35f, .6f, .95f), .1f, new Color(.27f, .22f, .16f));
                foreach (float x in new[] { -.35f, .35f })
                {
                    geometry.Cylinder(new Vector3(x, .3f, 0f), .16f, .16f, .7f, new Color(.92f, .78f, .28f), 10);
                    geometry.Cylinder(new Vector3(x, 1f, 0f), .16f, 0f, .3f, new Color(.95f, .35f, .12f), 10);
                }
                geometry.Box(new Vector3(0f, 0f, -.49f), new Vector3(.8f, .15f, .035f), new Color(1f, .8f, .25f));
                var box = MeshObject("Twin rocket ammo crate", geometry, root, crateGlow);
                var ringMesh = new WorldShiftArtMesh(); ringMesh.Ring(1.1f, .065f, new Color(.35f, .96f, .83f));
                var ring = MeshObject("Crate landing circle", ringMesh, root, crateGlow); ring.localPosition = Vector3.up * .08f;
                var burst = MeshObject("Crate pickup ripple", ringMesh, root, crateGlow); burst.localPosition = Vector3.up * 1.2f;
                burst.gameObject.SetActive(false);
                crates.Add(new Crate { Root = root, Box = box, Ring = ring, Burst = burst });
            }
        }

        private Material Mat(string name, Color colour, float emission)
        {
            var m = new Material(Resources.Load<Shader>("WorldShiftOceanSurface")) { name = name };
            m.SetColor("_BaseColor", colour); m.SetFloat("_Emission", emission); materials.Add(m); return m;
        }

        private Transform MeshObject(string name, WorldShiftArtMesh art, Transform parent, Material material)
        {
            var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(parent, false);
            var mesh = art.Mesh(name); meshes.Add(mesh); o.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = o.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return o.transform;
        }

        private Transform Box(string name, Transform parent, Vector3 size, Material material)
        {
            var a = new WorldShiftArtMesh(); a.Box(Vector3.zero, size, Color.white); return MeshObject(name, a, parent, material);
        }

        private Transform EffectRock(string name, Transform parent, Material material)
        {
            var mesh = new WorldShiftArtMesh(); mesh.Rock(Vector3.zero, Vector3.one, Color.white, 13);
            return MeshObject(name, mesh, parent, material);
        }

        internal static AudioClip Cue(string name, float duration, int kind)
        {
            const int rate = 22050; var samples = new float[Mathf.CeilToInt(duration * rate)]; uint random = 48611;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate, u = t / duration;
                random = 1664525 * random + 1013904223; float noise = (random >> 8) / 8388608f - 1f;
                float value;
                if (kind == 0) value = noise * .5f + Mathf.Sin(2f * Mathf.PI * (260f * t - 170f * t * t)) * .25f;      // launch whoosh
                else if (kind == 1) value = noise * .45f + Mathf.Sin(2f * Mathf.PI * 65f * t) * .4f;                       // ground blast
                else if (kind == 2) value = noise * .4f + Mathf.Sin(2f * Mathf.PI * (900f * t - 700f * t * t)) * .3f;      // drone pop and whine-down
                else if (kind == 3) value = Mathf.Sin(2f * Mathf.PI * 880f * t) * .35f * (Mathf.Sin(t * 90f) > 0f ? 1f : 0f); // lock beeps
                else value = Mathf.Sin(2f * Mathf.PI * 990f * t) * .3f + Mathf.Sin(2f * Mathf.PI * 1480f * t) * .2f;      // pickup chime
                samples[i] = value * Mathf.Min(1f, t * 200f) * Mathf.Pow(1f - u, kind == 1 ? 2f : 3f);
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false); clip.SetData(samples, 0); return clip;
        }

        private void OnDestroy()
        {
            if (launcherMount != null) Destroy(launcherMount.gameObject);
            foreach (var c in new[] { launchClip, blastClip, lockClip, hitClip, chimeClip }) if (c != null) Destroy(c);
            foreach (var m in meshes) if (m != null) Destroy(m);
            foreach (var m in materials) if (m != null) Destroy(m);
        }
    }
}
