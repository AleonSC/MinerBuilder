using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>One animal in the world.</summary>
    public sealed class Animal
    {
        public AnimalKind Kind;
        /// <summary>Which of the kind's pictures it has.</summary>
        public int Picture;
        /// <summary>The middle of its underside.</summary>
        public Vector3 Position;
        /// <summary>The way it looks, in degrees.</summary>
        public float Yaw;
        /// <summary>How fast it goes forward.</summary>
        public float Speed;
        /// <summary>Seconds since it appeared.</summary>
        public float Age;
        /// <summary>How far it has gone.</summary>
        public float Walked;
        /// <summary>How far its head is down to eat, from 0 to 1.</summary>
        public float Bow;
        public bool Fleeing { get; internal set; }
        /// <summary>True for a bird in the air.</summary>
        public bool Flying;
        /// <summary>How fast it goes up.</summary>
        public float Rise;
        /// <summary>How far it leans to its right in a curve, in degrees.</summary>
        public float Lean;

        internal bool Resting, Grazing, Grounded, Landing;
        internal float Heading;
        /// <summary>Seconds until it makes up its mind again.</summary>
        internal float Wait;
        /// <summary>Seconds it has been walking against something.</summary>
        internal float Stuck;
        /// <summary>How high above the ground it wants to be. For something under water, from 0 at the bottom to 1 at the top.</summary>
        internal float Hover;
        /// <summary>For a bird in the air: the height it is heading for, and the seconds until it looks again.</summary>
        internal float Goal, LookWait;
        /// <summary>How fast a bird turns while it circles, in degrees per second.</summary>
        internal float Circling;
        /// <summary>It wanders around this place.</summary>
        internal Vector3 Home;

        public Bounds Box => new Bounds(Position + Vector3.up * (Kind.Height / 2f), new Vector3(Kind.Width, Kind.Height, Kind.Width));
    }

    /// <summary>
    /// The animals around the player. They appear out of sight on the ground they live on, wander about, run away from the
    /// player and are gone once the player is far away. They are only there to look at, so they aren't saved.
    /// </summary>
    public sealed class Animals
    {
        public const int Most = 48;
        /// <summary>Animals only appear this far from the player, and in plain view only beyond <see cref="SeenFrom"/>.</summary>
        public const float Nearest = 24f, SeenFrom = 64f, Farthest = 80f;
        /// <summary>Animals farther away than this are taken out.</summary>
        public const float GoneDistance = 104f;
        // When a world opens there is nothing to see yet, so they can appear anywhere.
        const float OpeningSeconds = 5f, OpeningNearest = 10f;
        const float OpeningInterval = 0.05f, Interval = 0.3f;
        const float GroupSpread = 3f;

        const float Gravity = 20f, JumpSpeed = 7f, StepHeight = 0.55f;
        const float TurnSpeed = 240f, Push = 12f;
        const float HomeRange = 12f, FlyingHomeRange = 30f;
        // Birds turn more slowly, because they keep going forward.
        const float FlyingTurnSpeed = 140f, ClimbSpeed = 4f, SinkSpeed = 3f;
        /// <summary>How far ahead a bird looks for something it has to fly over.</summary>
        const float LookAhead = 9f;
        /// <summary>The deepest drop an animal walks down.</summary>
        const int MaxDrop = 3;
        /// <summary>How deep a swimmer sits in the water.</summary>
        const float Draft = 3f / 16f;
        // Other ways to go when one is blocked, the smallest turns first.
        static readonly float[] Detours = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };

        readonly VoxelWorld world;
        readonly System.Random random;
        readonly List<Animal> all = new List<Animal>();
        readonly List<AnimalKind> fitting = new List<AnimalKind>();
        float age, nextTry;

        public IReadOnlyList<Animal> All => all;

        public Animals(VoxelWorld world, System.Random random)
        {
            this.world = world;
            this.random = random;
        }

        /// <summary>Moves all animals, and adds and removes some. <paramref name="facing"/> is the way the player looks.</summary>
        public void Tick(float seconds, Vector3 player, Vector3 facing)
        {
            all.RemoveAll(animal => Flat(animal.Position - player).magnitude > GoneDistance);
            foreach (Animal animal in all) Live(animal, seconds, player);

            age += seconds;
            nextTry -= seconds;
            if (nextTry > 0f) return;
            bool opening = age < OpeningSeconds;
            nextTry = opening ? OpeningInterval : Interval;
            if (all.Count < Most) TryAppear(player, Flat(facing).normalized, opening);
        }

        // Appearing

        void TryAppear(Vector3 player, Vector3 facing, bool opening)
        {
            float distance = Between(opening ? OpeningNearest : Nearest, Farthest);
            Vector3 way = Direction(Between(0f, 360f));
            // Wide enough for the corners of a wide screen.
            bool inView = Vector3.Dot(way, facing) > 0.35f;
            if (inView && distance < SeenFrom && !opening) return;

            Vector3 middle = player + way * distance;
            if (!FindGround(middle, out _, out ushort ground)) return;
            fitting.Clear();
            foreach (AnimalKind kind in AnimalKind.All)
                if (System.Array.IndexOf(kind.LivesOn, ground) >= 0 && CountOf(kind) < kind.Most) fitting.Add(kind);
            if (fitting.Count == 0) return;

            AnimalKind chosen = fitting[random.Next(fitting.Count)];
            int count = Mathf.Min(random.Next(chosen.Group.x, chosen.Group.y + 1), Mathf.Min(chosen.Most - CountOf(chosen), Most - all.Count));
            for (int i = 0; i < count; i++)
            {
                Vector3 spot = i == 0 ? middle : middle + new Vector3(Between(-GroupSpread, GroupSpread), 0f, Between(-GroupSpread, GroupSpread));
                if (FindGround(spot, out spot, out ground) && System.Array.IndexOf(chosen.LivesOn, ground) >= 0) Add(chosen, spot);
            }
        }

        /// <summary>Puts an animal into the world, standing at a place. Returns null if there is no room for it.</summary>
        public Animal Add(AnimalKind kind, Vector3 position)
        {
            var animal = new Animal
            {
                Kind = kind, Picture = random.Next(kind.Pictures.Length), Position = position, Home = position,
                Yaw = Between(0f, 360f), Age = Between(0f, 10f), Hover = Between(0.5f, 1.5f),
            };
            if (kind.Way == AnimalWay.Swims) animal.Position.y -= Draft;
            if (kind.Way == AnimalWay.Dives) animal.Position.y -= kind.Height + 0.1f;
            if (kind.Way == AnimalWay.Flutters) animal.Position.y += animal.Hover;
            if (kind.Way == AnimalWay.Soars)
            {
                animal.Hover = Between(kind.Altitude.x, kind.Altitude.y);
                animal.Position.y += animal.Hover;
                animal.Flying = true;
                animal.Speed = kind.FlySpeed;
            }
            if (!VoxelPhysics.IsFree(world, animal.Box)) return null;
            animal.Heading = animal.Yaw;
            all.Add(animal);
            return animal;
        }

        /// <summary>Finds the open air above the highest ground or water of a column. Returns false where the world isn't there yet.</summary>
        bool FindGround(Vector3 near, out Vector3 spot, out ushort ground)
        {
            spot = near;
            ground = Blocks.Air;
            int x = Mathf.FloorToInt(near.x), z = Mathf.FloorToInt(near.z);
            if (!world.IsLoaded(VoxelWorld.ChunkOf(x, z))) return false;
            int y = world.SurfaceY(x, z);
            while (world.IsLiquid(new Vector3Int(x, y, z))) y++;
            ground = world.GetBlock(x, y - 1, z);
            spot.y = Blocks.Get(ground).IsLiquid ? y - 1 + ChunkMesher.WaterHeight : y + 0.01f;
            return true;
        }

        int CountOf(AnimalKind kind)
        {
            int count = 0;
            foreach (Animal animal in all)
                if (animal.Kind == kind) count++;
            return count;
        }

        // Behaviour

        void Live(Animal animal, float seconds, Vector3 player)
        {
            animal.Age += seconds;
            Vector3 away = animal.Position - player;
            bool afraid = away.magnitude < animal.Kind.Shy;
            if (afraid && !animal.Fleeing) animal.Wait = 0f;
            animal.Fleeing |= afraid;

            animal.Wait -= seconds;
            if (animal.Wait <= 0f) Decide(animal, away);
            Move(animal, seconds);

            bool eating = !animal.Flying && animal.Resting && animal.Grazing && animal.Speed == 0f;
            // The head comes up quickly when something scares it.
            animal.Bow = Mathf.MoveTowards(animal.Bow, eating ? 1f : 0f, (animal.Fleeing ? 5f : 1.5f) * seconds);
        }

        void Decide(Animal animal, Vector3 away)
        {
            if (animal.Fleeing)
            {
                // It keeps going until the player is well behind it, and then stays there.
                if (Flat(away).magnitude < animal.Kind.Shy * 1.7f)
                {
                    if (animal.Kind.Way == AnimalWay.Perches) TakeOff(animal);
                    animal.Resting = false;
                    animal.Wait = Between(0.4f, 0.8f);
                    Head(animal, YawOf(away) + Between(-25f, 25f));
                    return;
                }
                animal.Fleeing = false;
                animal.Home = animal.Position;
            }

            bool wasFlying = animal.Flying;
            if (animal.Kind.Way == AnimalWay.Perches && animal.Resting && random.NextDouble() < 0.35) TakeOff(animal);
            if (animal.Flying)
            {
                DecideInTheAir(animal, wasFlying);
                return;
            }

            bool flutters = animal.Kind.Way == AnimalWay.Flutters;
            animal.Resting = !animal.Resting && !flutters;
            animal.Wait = animal.Resting ? Between(2f, 8f) : flutters ? Between(0.5f, 2f) : Between(2f, 5f);
            animal.Grazing = animal.Kind.Graze > 0f && random.NextDouble() < 0.6;
            animal.Hover = animal.Kind.Way == AnimalWay.Dives ? Between(0f, 1f) : Between(0.4f, 2.2f);
            if (!animal.Resting) Wander(animal, HomeRange);
        }

        /// <summary>Sets off in any direction, or back home from too far away.</summary>
        void Wander(Animal animal, float range)
        {
            Vector3 home = animal.Home - animal.Position;
            Head(animal, Flat(home).magnitude > range ? YawOf(home) + Between(-30f, 30f) : Between(0f, 360f));
        }

        void TakeOff(Animal animal)
        {
            animal.Landing = false;
            if (animal.Flying) return;
            animal.Flying = true;
            animal.Grounded = animal.Resting = false;
            animal.Hover = Between(animal.Kind.Altitude.x, animal.Kind.Altitude.y);
            animal.Rise = ClimbSpeed;
            animal.LookWait = animal.Circling = 0f;
        }

        void DecideInTheAir(Animal animal, bool mayLand)
        {
            AnimalKind kind = animal.Kind;
            animal.Hover = Between(kind.Altitude.x, kind.Altitude.y);
            animal.Circling = 0f;
            if (kind.Way == AnimalWay.Perches)
            {
                // Coming down can fail, over water for example. Then it goes on for a while.
                animal.Landing = mayLand && !animal.Landing && random.NextDouble() < 0.5;
                animal.Wait = animal.Landing ? 15f : Between(2f, 4f);
                if (!animal.Landing) Wander(animal, FlyingHomeRange);
                return;
            }
            animal.Wait = Between(6f, 14f);
            if (Flat(animal.Home - animal.Position).magnitude > FlyingHomeRange) Wander(animal, FlyingHomeRange);
            else animal.Circling = Between(16f, 30f) * (random.Next(2) * 2 - 1);
        }

        /// <summary>Sets off in a direction, or the closest one that is open. Stays where it is if none is.</summary>
        void Head(Animal animal, float yaw)
        {
            foreach (float detour in Detours)
            {
                if (!CanGo(animal, yaw + detour)) continue;
                animal.Heading = yaw + detour;
                return;
            }
            // A bird in the air climbs over whatever is in its way.
            if (!animal.Flying) animal.Resting = true;
        }

        /// <summary>True if the next step that way doesn't lead into a wall, off a cliff or out of where it belongs.</summary>
        bool CanGo(Animal animal, float yaw)
        {
            AnimalKind kind = animal.Kind;
            Vector3 next = animal.Position + Direction(yaw) * (kind.Width / 2f + 0.4f);
            // Standing on something leaves a hair of space, and slopes made of bits end between blocks.
            Vector3Int cell = Vector3Int.FloorToInt(next + Vector3.up * 0.05f);
            if (cell == Vector3Int.FloorToInt(animal.Position + Vector3.up * 0.05f)) return true;
            if (animal.Flying || kind.Way == AnimalWay.Flutters) return !IsSolid(cell);

            bool swims = world.IsWater(Vector3Int.FloorToInt(animal.Position));
            if (kind.Way == AnimalWay.Dives) return swims && world.IsWater(cell);
            if (swims && kind.Way == AnimalWay.Swims) return world.IsWater(cell);

            int top = Mathf.CeilToInt(kind.Height);
            bool climbs = IsSolid(cell);
            // Up onto a block it needs room there, and above its own head.
            for (int up = 1; up < top + (climbs ? 1 : 0); up++)
                if (IsSolid(cell + Vector3Int.up * up)) return false;
            if (climbs) return !IsSolid(Vector3Int.FloorToInt(animal.Position + Vector3.up * (kind.Height + 1f)));
            // Something that fell into water takes any way out.
            if (swims) return true;
            for (int down = 0; down <= MaxDrop; down++)
            {
                Vector3Int below = cell + Vector3Int.down * down;
                if (world.IsLiquid(below)) return kind.Way == AnimalWay.Swims && world.IsWater(below);
                if (IsSolid(below)) return true;
            }
            return false;
        }

        bool IsSolid(Vector3Int p) => world.IsSolid(p.x, p.y, p.z);

        // Movement

        void Move(Animal animal, float seconds)
        {
            AnimalKind kind = animal.Kind;
            Bounds box = animal.Box;
            if (!VoxelPhysics.IsFree(world, box))
            {
                // Something was placed on it, so it works its way up.
                animal.Rise = animal.Speed = 0f;
                animal.Position.y += 4f * seconds;
                return;
            }

            if (animal.Flying)
            {
                Fly(animal, seconds);
                return;
            }

            animal.Lean = Mathf.MoveTowards(animal.Lean, 0f, 90f * seconds);
            animal.Yaw = Mathf.MoveTowardsAngle(animal.Yaw, animal.Heading, TurnSpeed * seconds);
            float wanted = animal.Resting ? 0f : animal.Fleeing ? kind.RunSpeed : kind.WalkSpeed;
            // It turns first and then goes, so it doesn't swing out over an edge.
            wanted *= Mathf.Clamp01(Mathf.Cos((animal.Heading - animal.Yaw) * Mathf.Deg2Rad));
            animal.Speed = Mathf.MoveTowards(animal.Speed, wanted, Push * seconds);
            bool open = CanGo(animal, animal.Yaw);
            if (!open && (animal.Grounded || kind.Way != AnimalWay.Walks))
            {
                animal.Speed = 0f;
                if (!animal.Resting && Mathf.Abs(Mathf.DeltaAngle(animal.Yaw, animal.Heading)) < 1f) Head(animal, animal.Heading);
            }

            float depth = VoxelPhysics.WaterDepth(world, box);
            if (kind.Way == AnimalWay.Perches && depth > 0f) TakeOff(animal);
            // Out of the water a fish can only lie there.
            if (kind.Way == AnimalWay.Dives && depth <= 0f) animal.Speed = 0f;
            if (kind.Way == AnimalWay.Dives && depth > 0f) animal.Rise = Mathf.Clamp((DepthGoal(animal) - animal.Position.y) * 1.5f, -1f, 1f);
            else if (kind.Way == AnimalWay.Flutters) animal.Rise = Mathf.Clamp((animal.Hover - HeightAboveGround(animal)) * 2f, -1f, 1f) + Mathf.Sin(animal.Age * 7f) * 0.5f;
            else if (depth > 0f)
            {
                float floating = kind.Way == AnimalWay.Swims ? Draft : kind.Height * 0.6f;
                animal.Rise = Mathf.MoveTowards(animal.Rise, Mathf.Clamp((depth - floating) * 6f, -2f, 2f), Gravity * 2f * seconds);
            }
            else animal.Rise -= Gravity * seconds;

            bool blocked = Advance(animal, seconds);
            // Swimmers stay in the water, but something that fell in jumps out against the shore.
            bool jumps = depth > 0f ? kind.Way == AnimalWay.Walks : animal.Grounded;
            if (blocked && open && jumps) animal.Rise = JumpSpeed;
            FreeIfStuck(animal, blocked, seconds);
        }

        /// <summary>Moves it as far as it can go. Returns true if something is in front of it.</summary>
        bool Advance(Animal animal, float seconds)
        {
            Vector3 motion = (Direction(animal.Yaw) * animal.Speed + Vector3.up * animal.Rise) * seconds;
            Vector3 asked = motion;
            Bounds moved = VoxelPhysics.MoveWithSteps(world, animal.Box, ref motion, animal.Grounded ? StepHeight : 0f);
            animal.Position = moved.center - Vector3.up * (animal.Kind.Height / 2f);
            animal.Walked += Flat(motion).magnitude;

            bool stopped = motion.y != asked.y;
            animal.Grounded = stopped && asked.y < 0f;
            if (stopped) animal.Rise = 0f;
            return motion.x != asked.x || motion.z != asked.z;
        }

        /// <summary>Turns it around when it can't get on. A corner can hold it back even where the middle has room.</summary>
        void FreeIfStuck(Animal animal, bool blocked, float seconds)
        {
            animal.Stuck = blocked ? animal.Stuck + seconds : Mathf.Max(0f, animal.Stuck - seconds * 0.5f);
            if (animal.Stuck < 0.7f) return;
            animal.Stuck = 0f;
            animal.Wait = Between(0.5f, 1f);
            Head(animal, animal.Heading + Between(90f, 270f));
        }

        void Fly(Animal animal, float seconds)
        {
            AnimalKind kind = animal.Kind;
            animal.Heading += animal.Circling * seconds;
            float before = animal.Yaw;
            animal.Yaw = Mathf.MoveTowardsAngle(animal.Yaw, animal.Heading, FlyingTurnSpeed * seconds);
            float turning = seconds > 0f ? Mathf.DeltaAngle(before, animal.Yaw) / seconds : 0f;
            animal.Lean = Mathf.MoveTowards(animal.Lean, Mathf.Clamp(turning * 0.8f, -35f, 35f), 90f * seconds);

            animal.LookWait -= seconds;
            if (animal.LookWait <= 0f)
            {
                animal.LookWait = 0.2f;
                LookDown(animal);
            }
            bool low = animal.Landing && HeightAboveGround(animal) < 2.5f;
            animal.Speed = Mathf.MoveTowards(animal.Speed, kind.FlySpeed * (low ? 0.4f : 1f), Push * seconds);
            float rise = animal.Landing ? low ? -SinkSpeed / 2f : -SinkSpeed : Mathf.Clamp(animal.Goal - animal.Position.y, -SinkSpeed, ClimbSpeed);
            animal.Rise = Mathf.MoveTowards(animal.Rise, rise, Push * seconds);

            bool blocked = Advance(animal, seconds);
            if (blocked && !animal.Landing) animal.Rise = ClimbSpeed;
            FreeIfStuck(animal, blocked, seconds);
            if (!animal.Landing || !animal.Grounded) return;
            animal.Flying = animal.Landing = false;
            animal.Resting = true;
            animal.Speed = 0f;
            animal.Wait = Between(2f, 6f);
        }

        /// <summary>Finds out how high a bird has to fly to get over what is ahead, and if it can come down here.</summary>
        void LookDown(Animal animal)
        {
            Vector3 ahead = animal.Position + Direction(animal.Yaw) * LookAhead;
            bool known = FindGround(animal.Position, out Vector3 here, out ushort below) & FindGround(ahead, out Vector3 next, out _);
            if (!known)
            {
                // The world ends here for now.
                animal.Heading = YawOf(animal.Home - animal.Position);
                animal.Circling = 0f;
            }
            animal.Goal = Mathf.Max(here.y, known ? next.y : here.y) + animal.Hover;
            if (!Blocks.Get(below).IsLiquid || !animal.Landing) return;
            animal.Landing = false;
            animal.Wait = Mathf.Min(animal.Wait, 2f);
        }

        /// <summary>The height something under water wants to be at, between the ground and the surface.</summary>
        float DepthGoal(Animal animal)
        {
            Vector3Int cell = Vector3Int.FloorToInt(animal.Position);
            int bottom = cell.y, top = cell.y;
            while (world.IsWater(new Vector3Int(cell.x, bottom - 1, cell.z))) bottom--;
            while (world.IsWater(new Vector3Int(cell.x, top + 1, cell.z))) top++;
            return Mathf.Lerp(bottom + 0.1f, top + ChunkMesher.WaterHeight - animal.Kind.Height - 0.1f, animal.Hover);
        }

        float HeightAboveGround(Animal animal)
        {
            Vector3Int cell = Vector3Int.FloorToInt(animal.Position);
            for (int down = 0; down < 8; down++, cell.y--)
                if (IsSolid(cell) || world.IsLiquid(cell)) return animal.Position.y - cell.y - 1f;
            return 8f;
        }

        // Numbers

        float Between(float from, float to) => from + (float)random.NextDouble() * (to - from);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static Vector3 Direction(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        static float YawOf(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
    }
}
