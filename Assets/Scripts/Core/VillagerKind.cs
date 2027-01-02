using System.Collections.Generic;

namespace MinerBuilder
{
    /// <summary>Who lives in a village. All of a village look alike: people, gnomes, or the animals of their region.</summary>
    public enum Folk { People, Gnomes, Beasts }

    public enum Job { Trader, Farmer, Smith, Miner, Elder, Villager }

    /// <summary>
    /// What a kind of villager looks like. The parts work like those of an <see cref="AnimalKind"/>, and the 64x64 pictures
    /// are in Assets/Resources/Villagers.
    /// </summary>
    public sealed class VillagerKind : AnimalKind
    {
        /// <summary>Beards and skirts have their place on the picture of every person, also of those without.</summary>
        static AnimalPart[] Person(bool beard, bool dress, params AnimalPart[] more)
        {
            var parts = new List<AnimalPart>
            {
                Part(-4f, 22f, -4f, 8, 8, 8, 0, 0, PartMotion.Head, 22f, 0f),
                Part(-4f, 11f, -2.5f, 8, 11, 5, 32, 0),
                Part(-4f, 0f, -2f, 4, 11, 4, 30, 16, PartMotion.Leg, 11f, 0f),
                Part(-7f, 11f, -1.5f, 3, 11, 3, 46, 16, PartMotion.Arm, 21f, 0f),
                Part(0f, 0f, -2f, 4, 11, 4, 30, 16, PartMotion.OtherLeg, 11f, 0f),
                Part(4f, 11f, -1.5f, 3, 11, 3, 46, 16, PartMotion.OtherArm, 21f, 0f),
            };
            if (beard) parts.Add(Part(-3f, 19f, 3f, 6, 4, 1, 16, 0, PartMotion.Head, 22f, 0f));
            if (dress) parts.Add(Part(-4.5f, 5f, -3f, 9, 7, 6, 0, 16));
            parts.AddRange(more);
            return parts.ToArray();
        }

        static AnimalPart[] Gnome(params AnimalPart[] more)
        {
            var parts = new List<AnimalPart>
            {
                Part(-5f, 11f, -4f, 10, 7, 8, 0, 0, PartMotion.Head, 11f, 0f),
                Part(-1.5f, 13f, 4f, 3, 2, 2, 20, 0, PartMotion.Head, 11f, 0f),
                Part(-5f, 4f, -3f, 10, 7, 6, 0, 15),
                Part(-4.5f, 0f, -2f, 4, 4, 5, 36, 0, PartMotion.Leg, 4f, 0f),
                Part(-8f, 4f, -1.5f, 3, 7, 3, 36, 9, PartMotion.Arm, 10f, 0f),
                Part(0.5f, 0f, -2f, 4, 4, 5, 36, 0, PartMotion.OtherLeg, 4f, 0f),
                Part(5f, 4f, -1.5f, 3, 7, 3, 36, 9, PartMotion.OtherArm, 10f, 0f),
            };
            parts.AddRange(more);
            return parts.ToArray();
        }

        static AnimalPart[] Beast(int headWidth, params AnimalPart[] more)
        {
            // What lies to the right of the head on the picture moves with its width.
            int pictureX = headWidth * 2;
            var parts = new List<AnimalPart>
            {
                Part(-headWidth / 2f, 19f, -4f, headWidth, 7, 7, 0, 0, PartMotion.Head, 19f, 0f),
                Part(-4f, 9f, -2.5f, 8, 10, 5, pictureX + 14, 0),
                Part(-4f, 0f, -2f, 4, 9, 4, 0, 14, PartMotion.Leg, 9f, 0f),
                Part(-4f, 0f, 2f, 4, 2, 2, pictureX, 0, PartMotion.Leg, 9f, 0f),
                Part(-7f, 9f, -1.5f, 3, 10, 3, 16, 14, PartMotion.Arm, 18f, 0f),
                Part(0f, 0f, -2f, 4, 9, 4, 0, 14, PartMotion.OtherLeg, 9f, 0f),
                Part(0f, 0f, 2f, 4, 2, 2, pictureX, 0, PartMotion.OtherLeg, 9f, 0f),
                Part(4f, 9f, -1.5f, 3, 10, 3, 16, 14, PartMotion.OtherArm, 18f, 0f),
            };
            parts.AddRange(more);
            return parts.ToArray();
        }

        static string[] InEveryRegion(string name) =>
            new[] { $"{name}_meadow", $"{name}_blossom", $"{name}_autumn", $"{name}_peaks", $"{name}_canyon" };

        static string[] InEveryJob(string name) =>
            new[] { $"{name}_trader", $"{name}_farmer", $"{name}_smith", $"{name}_miner", $"{name}_elder", $"{name}_folk" };

        static readonly VillagerKind PersonTrader = new VillagerKind
        {
            Name = "Trader", Pictures = InEveryRegion("person_trader"),
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: false, dress: false,
                Part(-4.5f, 29f, -4.5f, 9, 2, 9, 0, 29, PartMotion.Head, 22f, 0f),
                Part(-3.5f, 31f, -4f, 8, 2, 7, 0, 40, PartMotion.Head, 22f, 0f),
                Part(4.6f, 30f, -2f, 1, 5, 2, 58, 0, PartMotion.Head, 22f, 0f),
                Part(-4.5f, 12f, -6.5f, 9, 9, 4, 36, 31)),
        };

        static readonly VillagerKind PersonFarmer = new VillagerKind
        {
            Name = "Farmer", Pictures = InEveryRegion("person_farmer"),
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: true, dress: false,
                Part(-7f, 28.8f, -7f, 14, 1, 14, 0, 29, PartMotion.Head, 22f, 0f),
                Part(-4.5f, 29.8f, -4.5f, 9, 3, 9, 28, 31, PartMotion.Head, 22f, 0f)),
        };

        static readonly VillagerKind PersonSmith = new VillagerKind
        {
            Name = "Smith", Pictures = InEveryRegion("person_smith"),
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: true, dress: false,
                Part(-6.2f, 6f, 1f, 1, 1, 9, 0, 29, PartMotion.Arm, 21f, 0f),
                Part(-7.5f, 4.5f, 8f, 4, 4, 3, 2, 29, PartMotion.Arm, 21f, 0f)),
        };

        static readonly VillagerKind PersonMiner = new VillagerKind
        {
            Name = "Miner", Pictures = InEveryRegion("person_miner"),
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: false, dress: false,
                Part(-4.5f, 28f, -4.5f, 9, 3, 9, 0, 29, PartMotion.Head, 22f, 0f),
                Part(-5f, 28f, 4.5f, 10, 1, 2, 18, 31, PartMotion.Head, 22f, 0f),
                Part(-1f, 29f, 4.5f, 2, 2, 1, 48, 0, PartMotion.Head, 22f, 0f, shines: true)),
        };

        static readonly VillagerKind PersonElder = new VillagerKind
        {
            Name = "Elder", Pictures = InEveryRegion("person_elder"),
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: true, dress: true,
                Part(-4.5f, 18f, -3.2f, 9, 3, 7, 0, 29),
                Part(-6f, 0f, 7f, 1, 24, 1, 58, 0)),
        };

        static readonly VillagerKind PersonMeadow = new VillagerKind
        {
            Name = "Villager", Pictures = new[] { "person_meadow_1", "person_meadow_2" },
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: false, dress: true),
        };

        static readonly VillagerKind PersonBlossom = new VillagerKind
        {
            Name = "Villager", Pictures = new[] { "person_blossom_1", "person_blossom_2" },
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: false, dress: true,
                Part(-7f, 29f, -7f, 14, 1, 14, 0, 29, PartMotion.Head, 22f, 0f),
                Part(-4.5f, 30f, -4.5f, 9, 2, 9, 28, 31, PartMotion.Head, 22f, 0f),
                Part(-2f, 32f, -2f, 4, 2, 4, 46, 30, PartMotion.Head, 22f, 0f)),
        };

        static readonly VillagerKind PersonAutumn = new VillagerKind
        {
            Name = "Villager", Pictures = new[] { "person_autumn_1", "person_autumn_2" },
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: false, dress: true,
                Part(-4.5f, 20f, -4.5f, 9, 2, 9, 0, 29),
                Part(-4.5f, 29f, -4.5f, 9, 2, 9, 0, 40, PartMotion.Head, 22f, 0f),
                Part(1f, 13f, 2.8f, 2, 7, 1, 58, 0)),
        };

        static readonly VillagerKind PersonPeaks = new VillagerKind
        {
            Name = "Villager", Pictures = new[] { "person_peaks_1", "person_peaks_2" },
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: false, dress: true,
                Part(-4.5f, 27f, -4.5f, 9, 4, 9, 0, 29, PartMotion.Head, 22f, 0f),
                Part(-4.5f, 20f, -3.2f, 9, 2, 7, 0, 42)),
        };

        static readonly VillagerKind PersonCanyon = new VillagerKind
        {
            Name = "Villager", Pictures = new[] { "person_canyon_1", "person_canyon_2" },
            Width = 0.6f, Height = 1.8f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.6f,
            Parts = Person(beard: false, dress: true,
                Part(-4.5f, 20f, -4.5f, 9, 2, 9, 0, 29),
                Part(-4.5f, 29f, -4.5f, 9, 2, 9, 0, 40, PartMotion.Head, 22f, 0f),
                Part(1f, 13f, 2.8f, 2, 7, 1, 58, 0)),
        };

        static readonly VillagerKind GnomeTrader = new VillagerKind
        {
            Name = "Trader", Pictures = new[] { "gnome_trader" },
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.1f, RunSpeed = 2.2f, Stride = 0.9f,
            Parts = Gnome(
                Part(-4.5f, 6f, 3.4f, 9, 7, 2, 32, 19, PartMotion.Head, 11f, 0f),
                Part(-2.5f, 3f, 3.4f, 5, 3, 2, 44, 0, PartMotion.Head, 11f, 0f),
                Part(-4.5f, 5f, -7f, 9, 8, 4, 0, 28),
                Part(-5.5f, 17f, -4.5f, 11, 2, 9, 0, 40, PartMotion.Head, 11f, 0f),
                Part(-4f, 19f, -3.5f, 8, 3, 7, 26, 28, PartMotion.Head, 11f, 0f),
                Part(-2.5f, 22f, -3f, 5, 3, 5, 26, 38, PartMotion.Head, 11f, 0f),
                Part(-1f, 25f, -3f, 2, 3, 2, 54, 5, PartMotion.Head, 11f, 0f)),
        };

        static readonly VillagerKind GnomeFarmer = new VillagerKind
        {
            Name = "Farmer", Pictures = new[] { "gnome_farmer" },
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.1f, RunSpeed = 2.2f, Stride = 0.9f,
            Parts = Gnome(
                Part(-5.5f, 17f, -4.5f, 11, 2, 9, 0, 28, PartMotion.Head, 11f, 0f),
                Part(-4f, 19f, -3.5f, 8, 3, 7, 32, 19, PartMotion.Head, 11f, 0f),
                Part(-2.5f, 22f, -3f, 5, 3, 5, 22, 28, PartMotion.Head, 11f, 0f),
                Part(-1f, 25f, -3f, 2, 3, 2, 44, 0, PartMotion.Head, 11f, 0f)),
        };

        static readonly VillagerKind GnomeMiner = new VillagerKind
        {
            Name = "Miner", Pictures = new[] { "gnome_miner" },
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.1f, RunSpeed = 2.2f, Stride = 0.9f,
            Parts = Gnome(
                Part(-4.5f, 6f, 3.4f, 9, 7, 2, 32, 19, PartMotion.Head, 11f, 0f),
                Part(-2.5f, 3f, 3.4f, 5, 3, 2, 44, 0, PartMotion.Head, 11f, 0f),
                Part(-5.5f, 17f, -4.5f, 11, 3, 9, 0, 28, PartMotion.Head, 11f, 0f),
                Part(-1f, 18f, 4.5f, 2, 2, 1, 30, 0, PartMotion.Head, 11f, 0f, shines: true)),
        };

        static readonly VillagerKind GnomeVillager = new VillagerKind
        {
            Name = "Villager", Pictures = new[] { "gnome_smith", "gnome_elder", "gnome_1", "gnome_2" },
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.1f, RunSpeed = 2.2f, Stride = 0.9f,
            Parts = Gnome(
                Part(-4.5f, 6f, 3.4f, 9, 7, 2, 32, 19, PartMotion.Head, 11f, 0f),
                Part(-2.5f, 3f, 3.4f, 5, 3, 2, 44, 0, PartMotion.Head, 11f, 0f),
                Part(-5.5f, 17f, -4.5f, 11, 2, 9, 0, 28, PartMotion.Head, 11f, 0f),
                Part(-4f, 19f, -3.5f, 8, 3, 7, 0, 39, PartMotion.Head, 11f, 0f),
                Part(-2.5f, 22f, -3f, 5, 3, 5, 22, 28, PartMotion.Head, 11f, 0f),
                Part(-1f, 25f, -3f, 2, 3, 2, 54, 5, PartMotion.Head, 11f, 0f)),
        };

        static readonly VillagerKind RabbitVillager = new VillagerKind
        {
            Name = "Rabbit", Pictures = InEveryJob("rabbit"),
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.4f,
            Parts = Beast(headWidth: 8,
                Part(-2f, 19.5f, 3f, 4, 3, 2, 46, 0, PartMotion.Head, 19f, 0f),
                Part(-3.5f, 26f, -2f, 2, 7, 1, 58, 0, PartMotion.Head, 19f, 0f),
                Part(1.5f, 26f, -2f, 2, 7, 1, 56, 8, PartMotion.Head, 19f, 0f),
                Part(-1.5f, 8f, -5f, 3, 3, 2, 28, 15)),
        };

        static readonly VillagerKind DuckVillager = new VillagerKind
        {
            Name = "Duck", Pictures = InEveryJob("duck"),
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.4f,
            Parts = Beast(headWidth: 8,
                Part(-2.5f, 20f, 3f, 5, 2, 4, 28, 15, PartMotion.Head, 19f, 0f),
                Part(-1f, 26f, -2f, 2, 1, 3, 46, 0, PartMotion.Head, 19f, 0f),
                Part(-2f, 8f, -5f, 4, 3, 3, 46, 15, PartMotion.Tail, 9f, -3f)),
        };

        static readonly VillagerKind FoxVillager = new VillagerKind
        {
            Name = "Fox", Pictures = InEveryJob("fox"),
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.4f,
            Parts = Beast(headWidth: 8,
                Part(-2f, 19.5f, 3f, 4, 3, 4, 28, 15, PartMotion.Head, 19f, 0f),
                Part(-4f, 26f, -2f, 3, 3, 2, 46, 0, PartMotion.Head, 19f, 0f),
                Part(1f, 26f, -2f, 3, 3, 2, 44, 15, PartMotion.Head, 19f, 0f),
                Part(-1.5f, 7f, -9f, 3, 3, 6, 44, 20, PartMotion.Tail, 9f, -3f),
                Part(-1.5f, 7f, -12f, 3, 3, 3, 50, 20, PartMotion.Tail, 9f, -3f)),
        };

        static readonly VillagerKind GoatVillager = new VillagerKind
        {
            Name = "Goat", Pictures = InEveryJob("goat"),
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.4f,
            Parts = Beast(headWidth: 8,
                Part(-2f, 19f, 3f, 4, 4, 4, 28, 15, PartMotion.Head, 19f, 0f),
                Part(-1f, 15f, 4f, 2, 4, 1, 46, 0, PartMotion.Head, 19f, 0f),
                Part(-3f, 26f, -2f, 2, 4, 2, 56, 0, PartMotion.Head, 19f, 0f),
                Part(-3f, 29f, -5f, 2, 2, 3, 44, 15, PartMotion.Head, 19f, 0f),
                Part(1f, 26f, -2f, 2, 4, 2, 56, 6, PartMotion.Head, 19f, 0f),
                Part(1f, 29f, -5f, 2, 2, 3, 54, 15, PartMotion.Head, 19f, 0f),
                Part(-6f, 23f, -1f, 2, 1, 2, 16, 4, PartMotion.Head, 19f, 0f),
                Part(4f, 23f, -1f, 2, 1, 2, 56, 12, PartMotion.Head, 19f, 0f)),
        };

        static readonly VillagerKind LizardVillager = new VillagerKind
        {
            Name = "Lizard", Pictures = InEveryJob("lizard"),
            Width = 0.6f, Height = 1.6f, WalkSpeed = 1.3f, RunSpeed = 2.6f, Stride = 1.4f,
            Parts = Beast(headWidth: 7,
                Part(-2.5f, 19.5f, 3f, 5, 3, 5, 28, 15, PartMotion.Head, 19f, 0f),
                Part(-0.5f, 26f, 0f, 1, 2, 2, 44, 0, PartMotion.Head, 19f, 0f),
                Part(-0.5f, 25.5f, -2f, 1, 2, 2, 50, 0, PartMotion.Head, 19f, 0f),
                Part(-0.5f, 25f, -4f, 1, 2, 2, 56, 0, PartMotion.Head, 19f, 0f),
                Part(-1.5f, 2f, -9f, 3, 3, 6, 28, 23, PartMotion.Tail, 5f, -3f),
                Part(-1f, 1f, -14f, 2, 2, 5, 48, 15, PartMotion.Tail, 5f, -3f)),
        };

        // By job.
        static readonly VillagerKind[] people = { PersonTrader, PersonFarmer, PersonSmith, PersonMiner, PersonElder };
        static readonly VillagerKind[] gnomes = { GnomeTrader, GnomeFarmer, GnomeVillager, GnomeMiner, GnomeVillager, GnomeVillager };
        // By region.
        static readonly VillagerKind[] villagers = { PersonMeadow, PersonBlossom, PersonAutumn, PersonPeaks, PersonCanyon };
        static readonly VillagerKind[] beasts = { RabbitVillager, DuckVillager, FoxVillager, GoatVillager, LizardVillager };

        public static readonly IReadOnlyList<VillagerKind> All = new[]
        {
            PersonTrader, PersonFarmer, PersonSmith, PersonMiner, PersonElder,
            PersonMeadow, PersonBlossom, PersonAutumn, PersonPeaks, PersonCanyon,
            GnomeTrader, GnomeFarmer, GnomeMiner, GnomeVillager,
            RabbitVillager, DuckVillager, FoxVillager, GoatVillager, LizardVillager,
        };

        /// <summary>The look of someone in a village. Those with the same job and region still differ by their number.</summary>
        public static VillagerKind For(Folk folk, Job job, Region region, int number, out int picture)
        {
            switch (folk)
            {
                case Folk.People when job == Job.Villager:
                    picture = number % 2;
                    return villagers[(int)region];
                case Folk.People:
                    picture = (int)region;
                    return people[(int)job];
                case Folk.Gnomes:
                    picture = job == Job.Elder ? 1 : job == Job.Villager ? 2 + number % 2 : 0;
                    return gnomes[(int)job];
                default:
                    picture = (int)job;
                    return beasts[(int)region];
            }
        }
    }
}
