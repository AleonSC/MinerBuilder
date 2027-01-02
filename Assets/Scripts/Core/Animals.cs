using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// The animals around the player. They appear out of sight on the ground they live on, wander about, run away from the
    /// player and are gone once the player is far away. They are only there to look at, so they aren't saved.
    /// </summary>
    public sealed class Animals : Creatures<Animal>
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

        const float HomeRange = 12f, FlyingHomeRange = 30f;

        readonly List<AnimalKind> fitting = new List<AnimalKind>();
        float age, nextTry;

        public Animals(VoxelWorld world, System.Random random) : base(world, random) { }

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
            var animal = new Animal { Kind = kind };
            return Place(animal, position) ? animal : null;
        }

        // Behaviour

        void Live(Animal animal, float seconds, Vector3 player)
        {
            animal.Age += seconds;
            Vector3 away = animal.Position - player;
            bool afraid = away.magnitude < animal.Kind.Shy;
            if (afraid && !animal.Hurrying) animal.Wait = 0f;
            animal.Hurrying |= afraid;

            animal.Wait -= seconds;
            if (animal.Wait <= 0f) Decide(animal, away);
            Move(animal, seconds);

            bool eating = !animal.Flying && animal.Resting && animal.Grazing && animal.Speed == 0f;
            // The head comes up quickly when something scares it.
            animal.Bow = Mathf.MoveTowards(animal.Bow, eating ? 1f : 0f, (animal.Hurrying ? 5f : 1.5f) * seconds);
        }

        void Decide(Animal animal, Vector3 away)
        {
            if (animal.Hurrying)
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
                animal.Hurrying = false;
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
    }
}
