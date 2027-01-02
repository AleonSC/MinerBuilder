using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>One animal in the world.</summary>
    public class Animal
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
        public bool Hurrying { get; internal set; }
        /// <summary>True for a bird in the air.</summary>
        public bool Flying;
        /// <summary>How fast it goes up.</summary>
        public float Rise;
        /// <summary>How far it leans to its right in a curve, in degrees.</summary>
        public float Lean;
        /// <summary>For what fights: how high it holds its arms and how far along a blow is, both from 0 to 1.</summary>
        public float Raise, Blow;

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
        /// <summary>Something pushed it this fast. Wears off quickly.</summary>
        internal Vector3 Pushed;
        /// <summary>True while it only tries to get away from something that holds it back.</summary>
        internal bool Freeing;
        /// <summary>It wanders around this place.</summary>
        internal Vector3 Home;

        public Bounds Box => new Bounds(Position + Vector3.up * (Kind.Height / 2f), new Vector3(Kind.Width, Kind.Height, Kind.Width));
    }

    /// <summary>Things that live in the world, and how they get around in it. What they want is up to each kind of list.</summary>
    public abstract class Creatures<T> where T : Animal
    {
        const float Gravity = 20f, JumpSpeed = 7f, StepHeight = 0.55f;
        const float TurnSpeed = 240f, Push = 12f;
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

        protected readonly VoxelWorld world;
        protected readonly System.Random random;
        protected readonly List<T> all = new List<T>();

        public IReadOnlyList<T> All => all;

        protected Creatures(VoxelWorld world, System.Random random)
        {
            this.world = world;
            this.random = random;
        }

        /// <summary>Puts something into the world, standing at a place. Returns false if there is no room for it.</summary>
        protected bool Place(T animal, Vector3 position)
        {
            AnimalKind kind = animal.Kind;
            animal.Picture = random.Next(kind.Pictures.Length);
            animal.Position = animal.Home = position;
            animal.Yaw = Between(0f, 360f);
            animal.Age = Between(0f, 10f);
            animal.Hover = Between(0.5f, 1.5f);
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
            if (!VoxelPhysics.IsFree(world, animal.Box)) return false;
            animal.Heading = animal.Yaw;
            all.Add(animal);
            return true;
        }

        /// <summary>Finds the open air above the highest ground or water of a column. Returns false where the world isn't there yet.</summary>
        protected bool FindGround(Vector3 near, out Vector3 spot, out ushort ground)
        {
            spot = near;
            ground = Blocks.Air;
            int x = Mathf.FloorToInt(near.x), z = Mathf.FloorToInt(near.z);
            if (!world.IsLoaded(VoxelWorld.ChunkOf(x, z))) return false;
            int y = world.SurfaceY(x, z);
            while (world.IsLiquid(new Vector3Int(x, y, z))) y++;
            ground = world.GetBlock(x, y - 1, z);
            spot.y = Blocks.Get(ground).IsLiquid ? y - 1 + world.LiquidHeight(new Vector3Int(x, y - 1, z)) : y + 0.01f;
            return true;
        }

        protected int CountOf(AnimalKind kind)
        {
            int count = 0;
            foreach (T animal in all)
                if (animal.Kind == kind) count++;
            return count;
        }

        /// <summary>Sets off in any direction, or back home from too far away.</summary>
        protected void Wander(Animal animal, float range)
        {
            Vector3 home = animal.Home - animal.Position;
            Head(animal, Flat(home).magnitude > range ? YawOf(home) + Between(-30f, 30f) : Between(0f, 360f));
        }

        protected void TakeOff(Animal animal)
        {
            animal.Landing = false;
            if (animal.Flying) return;
            animal.Flying = true;
            animal.Grounded = animal.Resting = false;
            animal.Hover = Between(animal.Kind.Altitude.x, animal.Kind.Altitude.y);
            animal.Rise = ClimbSpeed;
            animal.LookWait = animal.Circling = 0f;
        }

        /// <summary>Sets off in a direction, or the closest one that is open. Stays where it is if none is.</summary>
        protected void Head(Animal animal, float yaw)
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

        protected bool IsSolid(Vector3Int p) => world.IsSolid(p.x, p.y, p.z);

        // Movement

        protected void Move(Animal animal, float seconds)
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
            float wanted = animal.Resting ? 0f : animal.Hurrying ? kind.RunSpeed : kind.WalkSpeed;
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
            Vector3 motion = (Direction(animal.Yaw) * animal.Speed + animal.Pushed + Vector3.up * animal.Rise) * seconds;
            animal.Pushed = Vector3.MoveTowards(animal.Pushed, Vector3.zero, Push * 2f * seconds);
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
            animal.Freeing = true;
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
            float highest = top + world.LiquidHeight(new Vector3Int(cell.x, top, cell.z)) - animal.Kind.Height - 0.1f;
            return Mathf.Lerp(bottom + 0.1f, Mathf.Max(highest, bottom + 0.1f), animal.Hover);
        }

        float HeightAboveGround(Animal animal)
        {
            Vector3Int cell = Vector3Int.FloorToInt(animal.Position);
            for (int down = 0; down < 8; down++, cell.y--)
                if (IsSolid(cell) || world.IsLiquid(cell)) return animal.Position.y - cell.y - 1f;
            return 8f;
        }

        // Aiming

        /// <summary>The first one along a line, or null if there is none within reach.</summary>
        public T Find(Vector3 origin, Vector3 direction, float reach)
        {
            T nearest = null;
            foreach (T animal in all)
            {
                if (!CanBeAimedAt(animal) || !Crosses(animal.Box, origin, direction.normalized, reach, out float distance)) continue;
                nearest = animal;
                reach = distance;
            }
            return nearest;
        }

        protected virtual bool CanBeAimedAt(T animal) => true;

        static bool Crosses(Bounds box, Vector3 origin, Vector3 direction, float reach, out float distance)
        {
            distance = 0f;
            float end = reach;
            Vector3 min = box.min, max = box.max;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(direction[i]) < 1e-6f)
                {
                    if (origin[i] < min[i] || origin[i] > max[i]) return false;
                    continue;
                }
                float a = (min[i] - origin[i]) / direction[i], b = (max[i] - origin[i]) / direction[i];
                distance = Mathf.Max(distance, Mathf.Min(a, b));
                end = Mathf.Min(end, Mathf.Max(a, b));
            }
            return distance <= end;
        }

        // Numbers

        protected float Between(float from, float to) => from + (float)random.NextDouble() * (to - from);

        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        protected static Vector3 Direction(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        protected static float YawOf(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
    }
}
