using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>One monster in the world.</summary>
    public sealed class Monster : Animal
    {
        public int Health;
        /// <summary>Goes from 1 to 0 after it was hurt.</summary>
        public float Flash;
        public MonsterKind Breed => (MonsterKind)Kind;
        public bool IsAlive => Health > 0;
        /// <summary>True while it is after the player.</summary>
        public bool Hunting { get; internal set; }

        /// <summary>Seconds since it died, since it last saw the player, and until it can hit again.</summary>
        internal float Dead, Lost, Rest;
        /// <summary>Seconds it has stood close enough to hit the player.</summary>
        internal float Near;
        /// <summary>How much daylight or lava it has taken since that last cost it health.</summary>
        internal float Burnt;
        /// <summary>Where it last saw the player.</summary>
        internal Vector3 Target;
        /// <summary>The places it goes through to get there, and the next one of them.</summary>
        internal readonly List<Vector3Int> Steps = new List<Vector3Int>();
        internal int NextStep;
    }

    /// <summary>
    /// The monsters around the player. They appear out of sight wherever it is dark enough for them, go after the player
    /// when they see them, and can't stand daylight. They aren't saved.
    /// </summary>
    public sealed class Monsters : Creatures<Monster>
    {
        public const int Most = 10;
        /// <summary>They only appear this far from the player, and in plain view only beyond <see cref="SeenFrom"/>.</summary>
        public const float Nearest = 12f, SeenFrom = 32f, Farthest = 40f;
        /// <summary>Monsters farther away than this are taken out.</summary>
        public const float GoneDistance = 60f;
        /// <summary>Daylight of this level or more hurts them.</summary>
        public const int BurningLight = 12;

        // How far above or below the player they appear, and how far down the ground can be from there.
        const float HeightSpread = 14f;
        const int FloorSearch = 8;
        const float Interval = 0.5f;
        const int TriesEach = 6;
        // There are some seconds in between, so they come one after the other.
        const float ShortestPause = 3f, LongestPause = 9f;
        const float GroupSpread = 2f;

        const float HomeRange = 10f;
        const float LookInterval = 0.25f, PathInterval = 0.5f;
        /// <summary>How long they keep looking for a player they lost sight of.</summary>
        const float Patience = 6f;
        /// <summary>How far they hit, and how long they stand there before the first blow and between two.</summary>
        const float Reach = 0.7f, Windup = 0.3f, Recovery = 1.1f;
        const float FlashSeconds = 0.6f, DyingSeconds = 0.8f, FallingSeconds = 0.35f;
        /// <summary>Part of the flash after which something can be hurt again.</summary>
        const float Shielded = 0.45f;
        const float BurnInterval = 0.5f;
        const float Shove = 7f, Elbow = 1.5f, ElbowPush = 40f;

        readonly Paths paths;
        readonly List<MonsterKind> fitting = new List<MonsterKind>();
        float nextTry;

        /// <summary>Raised when one sees the player, hits them, is hurt or dies.</summary>
        public event Action<Monster> Noticed, Struck, Hurt, Died;

        public Monsters(VoxelWorld world, System.Random random) : base(world, random) => paths = new Paths(world);

        /// <summary>Moves all monsters, and adds and removes some.</summary>
        public void Tick(float seconds, Bounds player, Vector3 eyes)
        {
            all.RemoveAll(monster => monster.Dead >= DyingSeconds || (monster.Position - player.center).magnitude > GoneDistance);
            // A blow can end with the player somewhere else, so this must not mind changes.
            for (int i = all.Count - 1; i >= 0; i--) Live(all[i], seconds, player, eyes);

            nextTry -= seconds;
            if (nextTry > 0f) return;
            nextTry = Interval;
            for (int i = 0; i < TriesEach && all.Count < Most; i++)
            {
                if (!TryAppear(eyes)) continue;
                nextTry = Between(ShortestPause, LongestPause);
                return;
            }
        }

        // Appearing

        bool TryAppear(Vector3 eyes)
        {
            Vector3 middle = eyes + Direction(Between(0f, 360f)) * Between(Nearest, Farthest) + Vector3.up * Between(-HeightSpread, HeightSpread);
            if (!FindFloor(middle, out Vector3 spot) || !IsHidden(spot, eyes)) return false;
            fitting.Clear();
            foreach (MonsterKind kind in MonsterKind.All)
                if (CanAppear(kind, spot) && CountOf(kind) < kind.Most) fitting.Add(kind);
            if (fitting.Count == 0) return false;

            MonsterKind chosen = fitting[random.Next(fitting.Count)];
            int count = Mathf.Min(random.Next(chosen.Group.x, chosen.Group.y + 1), Mathf.Min(chosen.Most - CountOf(chosen), Most - all.Count));
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                Vector3 place = spot;
                if (i > 0 && !FindFloor(spot + new Vector3(Between(-GroupSpread, GroupSpread), 1f, Between(-GroupSpread, GroupSpread)), out place)) continue;
                if (CanAppear(chosen, place) && IsHidden(place, eyes)) any |= Add(chosen, place) != null;
            }
            return any;
        }

        /// <summary>True if it is dark enough at a place, and deep enough down.</summary>
        public bool CanAppear(MonsterKind kind, Vector3 spot)
        {
            Vector3Int cell = Vector3Int.FloorToInt(spot);
            return cell.y < kind.Highest && world.Light.IsReady(VoxelWorld.ChunkOf(cell.x, cell.z)) && world.Light.At(cell) <= kind.MostLight;
        }

        /// <summary>Finds solid ground with open air above it, at or below a point.</summary>
        bool FindFloor(Vector3 near, out Vector3 spot)
        {
            spot = near;
            Vector3Int cell = Vector3Int.FloorToInt(near);
            if (cell.y <= 0 || cell.y >= Chunk.Height || !world.IsLoaded(VoxelWorld.ChunkOf(cell.x, cell.z))) return false;
            for (int down = 0; down < FloorSearch && !IsSolid(cell) && !world.IsLiquid(cell); down++, cell.y--)
            {
                if (!Blocks.Get(world.GetBlock(cell + Vector3Int.down)).Opaque) continue;
                spot = new Vector3(cell.x + 0.5f, cell.y + 0.01f, cell.z + 0.5f);
                return true;
            }
            return false;
        }

        bool IsHidden(Vector3 spot, Vector3 eyes)
        {
            float distance = (spot - eyes).magnitude;
            return distance > Nearest && (distance > SeenFrom || !IsSeen(spot + Vector3.up, eyes));
        }

        bool IsSeen(Vector3 from, Vector3 to) => !VoxelPhysics.Raycast(world, from, to - from, (to - from).magnitude, out _);

        /// <summary>Puts a monster into the world, standing at a place. Returns null if there is no room for it.</summary>
        public Monster Add(MonsterKind kind, Vector3 position)
        {
            var monster = new Monster { Kind = kind, Health = kind.Health, LookWait = Between(0f, LookInterval) };
            return Place(monster, position) ? monster : null;
        }

        // Behaviour

        void Live(Monster monster, float seconds, Bounds player, Vector3 eyes)
        {
            monster.Age += seconds;
            monster.Flash = Mathf.MoveTowards(monster.Flash, 0f, seconds / FlashSeconds);
            monster.Blow = Mathf.MoveTowards(monster.Blow, 0f, seconds * 3f);
            if (!monster.IsAlive)
            {
                monster.Dead += seconds;
                monster.Resting = true;
                Move(monster, seconds);
                monster.Lean = Mathf.Min(monster.Dead / FallingSeconds, 1f) * 90f;
                return;
            }

            Burn(monster, seconds);
            LookFor(monster, seconds, eyes);
            monster.Hurrying = monster.Hunting;
            monster.Raise = Mathf.MoveTowards(monster.Raise, monster.Hunting ? 1f : 0f, seconds * 3f);
            bool close = monster.Hunting && IsClose(monster, player);
            monster.Wait -= seconds;
            if (close)
            {
                monster.Resting = true;
                monster.Heading = YawOf(player.center - monster.Position);
                monster.Wait = 0f;
            }
            else
            {
                if (monster.Wait <= 0f) Decide(monster);
                if (monster.Hunting && !monster.Freeing) Follow(monster);
            }

            KeepApart(monster, seconds);
            Move(monster, seconds);
            Fight(monster, seconds, close);
        }

        void LookFor(Monster monster, float seconds, Vector3 eyes)
        {
            monster.Lost += seconds;
            monster.LookWait -= seconds;
            if (monster.LookWait > 0f) return;
            monster.LookWait = LookInterval;
            Vector3 head = monster.Position + Vector3.up * (monster.Kind.Height * 0.9f);
            // Once it is after them they have to get farther away to lose it.
            float sight = monster.Breed.Sight * (monster.Hunting ? 1.5f : 1f);
            if ((eyes - head).magnitude < sight && IsSeen(head, eyes))
            {
                monster.Lost = 0f;
                monster.Target = eyes;
                if (!monster.Hunting) Noticed?.Invoke(monster);
                monster.Hunting = true;
                return;
            }
            if (monster.Hunting && (monster.Lost > Patience || Flat(monster.Target - monster.Position).magnitude < 0.6f))
            {
                monster.Hunting = false;
                monster.Home = monster.Position;
                monster.Wait = 0f;
            }
        }

        void Decide(Monster monster)
        {
            monster.Freeing = false;
            if (monster.Hunting)
            {
                monster.Resting = false;
                monster.Wait = PathInterval;
                monster.NextStep = 0;
                Vector3Int goal = Vector3Int.FloorToInt(monster.Target);
                for (int i = 0; i < FloorSearch && !IsSolid(goal + Vector3Int.down); i++) goal.y--;
                paths.Find(Vector3Int.FloorToInt(monster.Position + Vector3.up * 0.05f), goal, Mathf.CeilToInt(monster.Kind.Height), monster.Steps);
                return;
            }
            monster.Resting = !monster.Resting;
            monster.Wait = monster.Resting ? Between(1f, 5f) : Between(2f, 5f);
            if (!monster.Resting) Wander(monster, HomeRange);
        }

        /// <summary>Turns it to the next place on its way, or straight to the player at the end of it.</summary>
        static void Follow(Monster monster)
        {
            while (monster.NextStep < monster.Steps.Count)
            {
                Vector3 step = monster.Steps[monster.NextStep] + new Vector3(0.5f, 0f, 0.5f);
                if (Flat(step - monster.Position).magnitude > 0.3f || monster.Position.y < step.y - 0.1f)
                {
                    monster.Heading = YawOf(step - monster.Position);
                    return;
                }
                monster.NextStep++;
            }
            Vector3 rest = Flat(monster.Target - monster.Position);
            monster.Heading = YawOf(rest);
            // The player is somewhere it can't get to.
            monster.Resting = rest.magnitude < 1f;
        }

        static bool IsClose(Monster monster, Bounds player)
        {
            Vector3 away = player.center - monster.Box.center, room = player.extents + monster.Box.extents;
            return Mathf.Abs(away.x) < room.x + Reach && Mathf.Abs(away.z) < room.z + Reach && Mathf.Abs(away.y) < room.y + Reach / 2f;
        }

        void Fight(Monster monster, float seconds, bool close)
        {
            monster.Rest -= seconds;
            monster.Near = close ? monster.Near + seconds : 0f;
            if (monster.Near < Windup || monster.Rest > 0f) return;
            monster.Rest = Recovery;
            monster.Blow = 1f;
            Struck?.Invoke(monster);
        }

        /// <summary>Pushes it away from others that stand in the same place.</summary>
        void KeepApart(Monster monster, float seconds)
        {
            foreach (Monster other in all)
            {
                if (other == monster || !other.IsAlive) continue;
                Vector3 away = monster.Position - other.Position;
                if (Mathf.Abs(away.y) > 1f || Flat(away).magnitude > (monster.Kind.Width + other.Kind.Width) / 2f) continue;
                Vector3 way = Flat(away).magnitude < 0.01f ? Direction(Between(0f, 360f)) : Flat(away).normalized;
                monster.Pushed = Vector3.MoveTowards(monster.Pushed, way * Elbow, ElbowPush * seconds);
            }
        }

        // Getting hurt

        void Burn(Monster monster, float seconds)
        {
            Vector3Int cell = Vector3Int.FloorToInt(monster.Position + Vector3.up * 0.3f);
            bool burns = world.GetBlock(cell) == Blocks.Lava
                || world.Light.IsReady(VoxelWorld.ChunkOf(cell.x, cell.z)) && world.Light.SkyAt(cell) >= BurningLight;
            monster.Burnt = burns ? monster.Burnt + seconds : 0f;
            if (monster.Burnt < BurnInterval) return;
            monster.Burnt = 0f;
            Take(monster, 1);
        }

        /// <summary>Hits a monster from somewhere. Returns false if it was hit only a moment ago.</summary>
        public bool Hit(Monster monster, int damage, Vector3 from)
        {
            if (!monster.IsAlive || monster.Flash > Shielded) return false;
            monster.Pushed = Flat(monster.Position - from).normalized * Shove;
            if (monster.Grounded) monster.Rise = Shove / 2f;
            // Now it knows where the player is.
            monster.Hunting = true;
            monster.Target = from;
            monster.Lost = 0f;
            Take(monster, damage);
            return true;
        }

        void Take(Monster monster, int damage)
        {
            monster.Health -= damage;
            monster.Flash = 1f;
            (monster.IsAlive ? Hurt : Died)?.Invoke(monster);
        }

        /// <summary>The first living monster along a line, or null if there is none within reach.</summary>
        public Monster Find(Vector3 origin, Vector3 direction, float reach)
        {
            Monster nearest = null;
            foreach (Monster monster in all)
            {
                if (!monster.IsAlive || !Crosses(monster.Box, origin, direction.normalized, reach, out float distance)) continue;
                nearest = monster;
                reach = distance;
            }
            return nearest;
        }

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
    }
}
