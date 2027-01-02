using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>The sounds that go with being in the world: footsteps, splashes, pickups, running machines, wind, birds, caves and lava.</summary>
    public sealed class WorldSounds : MonoBehaviour
    {
        const float StepLength = 2.1f;
        // A plain jump comes down at 8.5.
        const float SoftLanding = 5f, HardLanding = 20f;
        // How far below the surface the wind starts to fade, and where only the cave is left.
        const float CaveStart = 7f, CaveEnd = 14f;
        const float FadePerSecond = 1.5f;
        const float LavaDistance = 48f, LavaInterval = 0.25f;

        sealed class MachineLoop
        {
            public AudioSource Source;
            public Vector3 Spot;
            public float Distance;
        }

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;

        // One for each kind of machine. It sits at the nearest one that is running.
        readonly Dictionary<ushort, MachineLoop> machineLoops = new Dictionary<ushort, MachineLoop>();
        readonly WaterSounds water = new WaterSounds();
        AudioSource wind, cave, lava;
        Vector3 lastSpot;
        float walked;
        float nextBird, nextLook;
        bool nearLava;

        void Start()
        {
            wind = Sounds.AddLoop("wind_loop", transform, inWorld: false);
            cave = Sounds.AddLoop("cave_loop", transform, inWorld: false);
            lava = Sounds.AddLoop("lava_loop", transform, inWorld: true);
            for (ushort id = 0; id < Blocks.Count; id++)
            {
                if (!Blocks.Get(id).IsMachine) continue;
                AudioSource source = Sounds.AddLoop($"{Blocks.Get(id).Name.ToLowerInvariant()}_loop", transform, inWorld: true);
                if (source != null) machineLoops.Add(id, new MachineLoop { Source = source });
            }
            lastSpot = player.transform.position;
            nextBird = Random.Range(4f, 12f);
            player.Landed += OnLanded;
            player.Health.Hurt += OnHurt;
            player.Health.Died += OnHurt;
            worldView.World.Drops.PickedUp += OnPickedUp;
            worldView.World.Drops.Splashed += OnSplashed;
            worldView.World.Drops.Burned += OnBurned;
        }

        void OnDestroy()
        {
            player.Landed -= OnLanded;
            player.Health.Hurt -= OnHurt;
            player.Health.Died -= OnHurt;
            worldView.World.Drops.PickedUp -= OnPickedUp;
            worldView.World.Drops.Splashed -= OnSplashed;
            worldView.World.Drops.Burned -= OnBurned;
            AudioListener.pause = false;
        }

        void Update()
        {
            AudioListener.pause = player.Paused;
            if (player.Paused) return;
            Walk();
            RunMachines();
            Surround();
        }

        void Walk()
        {
            Vector3 moved = player.transform.position - lastSpot;
            lastSpot = player.transform.position;
            Bounds body = player.Body;
            float depth = VoxelPhysics.WaterDepth(worldView.World, body);
            string sound = water.Next(moved, depth, body.size.y, Time.deltaTime, out float volume, out float pitch);
            if (sound != null) Sounds.Play(sound, volume, pitch);

            moved.y = 0f;
            // In water the splashing takes the place of the steps.
            if (!player.Grounded || depth > 0f) return;
            // The first step comes soon after setting off.
            walked = moved == Vector3.zero ? StepLength * 0.6f : walked + moved.magnitude;
            if (walked < StepLength) return;
            walked = 0f;
            Step(0.8f, 1f);
        }

        void OnLanded(float speed)
        {
            if (speed < SoftLanding) return;
            walked = 0f;
            float force = Mathf.InverseLerp(SoftLanding, HardLanding, speed);
            Step(1f, Mathf.Lerp(0.95f, 0.75f, force));
            if (force > 0.4f) Play("place", force, 0.8f);
        }

        void Step(float volume, float pitch) => Play("step", volume, pitch);

        /// <summary>Plays a sound of whatever the player stands on.</summary>
        void Play(string what, float volume, float pitch)
        {
            ushort ground = VoxelPhysics.GroundBelow(worldView.World, player.Body);
            if (ground != Blocks.Air) Sounds.Play($"{Blocks.Get(ground).Sound}_{what}", volume, pitch);
        }

        void OnHurt() => Sounds.Play("player_hurt");

        void OnPickedUp() => Sounds.Play("pickup");

        void OnSplashed(Vector3 position) => Sounds.PlayAt("water_splash", position, 0.35f, 1.5f);

        void OnBurned(Vector3 position) => Sounds.PlayAt("lava_burn", position, 0.7f);

        void RunMachines()
        {
            foreach (MachineLoop loop in machineLoops.Values) loop.Distance = float.PositiveInfinity;
            foreach ((Vector3Int position, Machine machine) in worldView.World.Machines)
            {
                if (!machine.IsRunning || !machineLoops.TryGetValue(worldView.World.GetBlock(position), out MachineLoop loop)) continue;
                Vector3 spot = position + Vector3.one * 0.5f;
                float distance = (spot - player.transform.position).sqrMagnitude;
                if (distance >= loop.Distance) continue;
                loop.Distance = distance;
                loop.Spot = spot;
            }
            foreach (MachineLoop loop in machineLoops.Values)
            {
                loop.Source.transform.position = loop.Spot;
                Fade(loop.Source, float.IsInfinity(loop.Distance) ? 0f : 1f);
            }
        }

        void Surround()
        {
            Vector3 spot = player.transform.position;
            float depth = worldView.World.SurfaceY(Mathf.FloorToInt(spot.x), Mathf.FloorToInt(spot.z)) - spot.y;
            float under = Mathf.InverseLerp(CaveStart, CaveEnd, depth);
            Fade(wind, 1f - under);
            Fade(cave, under);
            Bubble(spot);

            nextBird -= Time.deltaTime;
            if (nextBird > 0f) return;
            nextBird = Random.Range(8f, 25f);
            Vector2 away = Random.insideUnitCircle.normalized * Random.Range(6f, 15f);
            if (under == 0f) Sounds.PlayAt("bird", spot + new Vector3(away.x, 6f, away.y));
        }

        /// <summary>Lets the nearest lava bubble.</summary>
        void Bubble(Vector3 spot)
        {
            if (lava == null) return;
            nextLook -= Time.deltaTime;
            if (nextLook <= 0f)
            {
                nextLook = LavaInterval;
                nearLava = worldView.TryFindLava(spot, LavaDistance, out Vector3 place);
                if (nearLava) lava.transform.position = place;
            }
            Fade(lava, nearLava ? 0.8f : 0f);
        }

        static void Fade(AudioSource source, float volume)
        {
            if (source != null) source.volume = Mathf.MoveTowards(source.volume, volume, FadePerSecond * Time.deltaTime);
        }
    }
}
