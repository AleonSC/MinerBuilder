using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Someone who lives in a village.</summary>
    public sealed class Villager : Animal
    {
        public Village Village;
        public Job Job;
        /// <summary>Which one of the village it is.</summary>
        public int Number;
        public IReadOnlyList<Trade> Trades;
        /// <summary>True while the player trades with it, so it stays.</summary>
        public bool Busy;

        /// <summary>Where it is or wants to go. The time it stays there starts when it arrives.</summary>
        internal Village.Spot Goal;
        internal bool Arrived;
        /// <summary>True while it goes to the square first, because there was no straight way.</summary>
        internal bool Detour;
        internal readonly List<Vector3Int> Steps = new List<Vector3Int>();
        internal int NextStep, Searches;
        /// <summary>Seconds it has been somewhere it can't get away from.</summary>
        internal float Lost;
    }

    /// <summary>
    /// The people of the villages near the player. Each has a job and walks between the places that go with it. They aren't
    /// saved, but the same ones are always there again.
    /// </summary>
    public sealed class Villagers : Creatures<Villager>
    {
        /// <summary>They are there when the player is this close to their village, and gone when farther away than that.</summary>
        public const float SeenDistance = 96f, GoneDistance = 128f;
        static readonly Job[] jobs = { Job.Trader, Job.Farmer, Job.Smith, Job.Miner, Job.Elder, Job.Villager, Job.Villager, Job.Villager };
        /// <summary>How many live in each village.</summary>
        public static int PerVillage => jobs.Length;

        const float SearchInterval = 2f, AppearInterval = 0.1f;
        // They notice a player who is this close, and look at them when they have time.
        const float NoticeDistance = 3.5f;
        const int MostSearches = 8;
        const float LostSeconds = 20f, LostDistance = 16f;

        readonly Villages settlements;
        readonly Action<Action> inBackground;
        readonly Paths paths;
        readonly List<Village> near = new List<Village>();
        // Belongs to the background while that is looking, and then comes back with what it found.
        volatile List<Village> found;
        bool looking;
        float nextSearch, nextAppear;
        // Finding a way can take a moment, so they take turns.
        bool foundWay;

        /// <param name="land">A generator of this world that nothing else uses.</param>
        /// <param name="inBackground">Runs something while the game goes on. Null does it with a task.</param>
        public Villagers(VoxelWorld world, LandGenerator land, System.Random random, Action<Action> inBackground = null) : base(world, random)
        {
            settlements = (land as Landscape)?.Settlements;
            this.inBackground = inBackground ?? (work => Task.Run(work));
            paths = new Paths(world);
        }

        /// <summary>The villages that are close right now.</summary>
        public IReadOnlyList<Village> Near => near;

        public void Tick(float seconds, Vector3 player)
        {
            if (settlements == null) return;
            LookForVillages(seconds, player);
            all.RemoveAll(villager => !villager.Busy && (!near.Contains(villager.Village) || villager.Lost > LostSeconds && Flat(villager.Position - player).magnitude > LostDistance));
            nextAppear -= seconds;
            if (nextAppear <= 0f)
            {
                nextAppear = AppearInterval;
                Appear();
            }
            foundWay = false;
            foreach (Villager villager in all) Live(villager, seconds, player);
        }

        /// <summary>Finding a village and building it takes too long to wait for it.</summary>
        void LookForVillages(float seconds, Vector3 player)
        {
            if (found != null)
            {
                foreach (Village village in found)
                    if (!near.Exists(known => known.Center == village.Center)) near.Add(village);
                found = null;
                looking = false;
            }
            near.RemoveAll(village => Flat(village.Center - player).magnitude > GoneDistance);
            nextSearch -= seconds;
            if (nextSearch > 0f || looking) return;
            nextSearch = SearchInterval;
            looking = true;
            int x = Mathf.FloorToInt(player.x), z = Mathf.FloorToInt(player.z);
            inBackground(() =>
            {
                var villages = new List<Village>();
                try
                {
                    settlements.Find(x, z, x, z, (int)SeenDistance - Village.Reach, villages);
                    foreach (Village village in villages) settlements.Prepare(village);
                }
                finally
                {
                    found = villages;
                }
            });
        }

        /// <summary>Lets one of those who are missing come out.</summary>
        void Appear()
        {
            foreach (Village village in near)
            {
                int start = random.Next(jobs.Length);
                for (int i = 0; i < jobs.Length; i++)
                {
                    int number = (start + i) % jobs.Length;
                    if (all.Exists(villager => villager.Village == village && villager.Number == number)) continue;
                    if (Add(village, number) != null) return;
                }
            }
        }

        /// <summary>Puts someone at a spot of their village. Returns null if there is no room, or the world isn't there yet.</summary>
        public Villager Add(Village village, int number)
        {
            Job job = jobs[number];
            var villager = new Villager { Village = village, Number = number, Job = job, Trades = Trade.For(job, village.Region) };
            villager.Kind = VillagerKind.For(village.Folk, job, village.Region, number, out int picture);
            villager.Goal = PickSpot(villager);
            Vector3Int place = villager.Goal.Place;
            if (!world.IsLoaded(VoxelWorld.ChunkOf(place.x, place.z)) || !IsSolid(place + Vector3Int.down)) return null;
            if (!Place(villager, StandingAt(place))) return null;
            villager.Picture = picture;
            Arrive(villager);
            villager.Yaw = villager.Heading;
            return villager;
        }

        static Vector3 StandingAt(Vector3Int place) => new Vector3(place.x + 0.5f, place.y + 0.01f, place.z + 0.5f);

        // Behaviour

        static SpotUse FavouriteOf(Job job) => job switch
        {
            Job.Trader => SpotUse.Stall,
            Job.Farmer => SpotUse.Field,
            Job.Smith => SpotUse.Forge,
            Job.Miner => SpotUse.Work,
            Job.Elder => SpotUse.Square,
            _ => SpotUse.Home,
        };

        /// <summary>A spot that nobody else is at, mostly one that goes with the job.</summary>
        Village.Spot PickSpot(Villager villager)
        {
            SpotUse favourite = FavouriteOf(villager.Job);
            bool works = random.NextDouble() < (villager.Job == Job.Trader ? 0.85 : villager.Job == Job.Villager ? 0.3 : 0.6);
            IReadOnlyList<Village.Spot> spots = villager.Village.Spots;
            Village.Spot picked = spots[random.Next(spots.Count)];
            for (int i = 0; i < 40; i++)
            {
                picked = spots[random.Next(spots.Count)];
                // Not every village has a place for every job. Only traders stand at stalls.
                if (works && i < 30 ? picked.Use != favourite : picked.Use == SpotUse.Stall && villager.Job != Job.Trader) continue;
                if (!all.Exists(other => other != villager && other.Village == villager.Village && other.Goal.Place == picked.Place)) break;
            }
            return picked;
        }

        void Live(Villager villager, float seconds, Vector3 player)
        {
            villager.Age += seconds;
            Vector3 toPlayer = Flat(player - villager.Position);
            bool noticed = toPlayer.magnitude < NoticeDistance && Mathf.Abs(player.y - villager.Position.y) < 3f;
            if (villager.Busy)
            {
                villager.Resting = true;
                villager.Heading = YawOf(toPlayer);
                Move(villager, seconds);
                return;
            }

            villager.Wait -= seconds;
            if (villager.Arrived)
            {
                villager.Resting = true;
                // Nobody walks off while the player comes up to them.
                if (noticed) villager.Heading = YawOf(toPlayer);
                else if (villager.Wait <= 0f) SetOff(villager);
            }
            else
            {
                if (villager.Wait <= 0f && !foundWay) FindWay(villager);
                if (!villager.Freeing && !villager.Arrived) Follow(villager);
            }
            bool sinks = world.IsLiquid(Vector3Int.FloorToInt(villager.Position + Vector3.up * 0.3f));
            villager.Lost = sinks || villager.Searches >= MostSearches ? villager.Lost + seconds : 0f;
            Move(villager, seconds);
        }

        void SetOff(Villager villager)
        {
            villager.Goal = PickSpot(villager);
            villager.Arrived = false;
            villager.Detour = false;
            villager.Searches = 0;
            villager.Wait = 0f;
        }

        void Arrive(Villager villager)
        {
            villager.Arrived = true;
            villager.Resting = true;
            villager.Freeing = false;
            villager.Searches = 0;
            villager.Wait = villager.Goal.Use == FavouriteOf(villager.Job) ? Between(20f, 60f) : Between(6f, 20f);
            villager.Heading = villager.Goal.Use == SpotUse.Stall ? YawOf(villager.Goal.Facing) : Between(0f, 360f);
        }

        /// <summary>Looks for the way again, since something may be built there by now. After a few times it goes somewhere else.</summary>
        void FindWay(Villager villager)
        {
            villager.Freeing = false;
            villager.Resting = false;
            villager.NextStep = 0;
            villager.Wait = Between(4f, 6f);
            if (++villager.Searches > MostSearches)
            {
                // It may be lost, so this goes on counting.
                villager.Goal = PickSpot(villager);
                villager.Detour = false;
                villager.Steps.Clear();
                Wander(villager, 8f);
                villager.Freeing = true;
                villager.Searches = villager.Lost > LostSeconds / 2f ? MostSearches : 1;
                return;
            }
            Vector3Int start = Vector3Int.FloorToInt(villager.Position + Vector3.up * 0.05f);
            Vector3Int goal = villager.Goal.Place;
            int height = Mathf.CeilToInt(villager.Kind.Height);
            foundWay = true;
            if (!villager.Detour)
            {
                paths.Find(start, goal, height, villager.Steps);
                if (start == goal || villager.Steps.Count > 0 && villager.Steps[villager.Steps.Count - 1] == goal) return;
                // There may be a river in between. The bridge is easier to find from the square.
                villager.Detour = true;
            }
            paths.Find(start, villager.Village.SquareNear(villager.Goal), height, villager.Steps);
        }

        void Follow(Villager villager)
        {
            while (villager.NextStep < villager.Steps.Count)
            {
                Vector3 step = villager.Steps[villager.NextStep] + new Vector3(0.5f, 0f, 0.5f);
                // Steps count in whole blocks, but a slab or a bridge can be up to one lower.
                if (Flat(step - villager.Position).magnitude > 0.25f || villager.Position.y < step.y - 1.05f)
                {
                    villager.Heading = YawOf(step - villager.Position);
                    villager.Resting = false;
                    return;
                }
                villager.NextStep++;
                // Every block it gets further is a reason to go on.
                if (villager.NextStep < villager.Steps.Count) villager.Wait = Mathf.Max(villager.Wait, 2f);
            }
            if (Flat(StandingAt(villager.Goal.Place) - villager.Position).magnitude < 0.6f) Arrive(villager);
            else
            {
                if (villager.Detour && Flat(StandingAt(villager.Village.SquareNear(villager.Goal)) - villager.Position).magnitude < 1.5f) villager.Detour = false;
                villager.Resting = true;
                villager.Wait = Mathf.Min(villager.Wait, 0.5f);
            }
        }
    }
}
