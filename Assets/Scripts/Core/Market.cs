using System;
using System.Collections.Generic;
using System.IO;

namespace MinerBuilder
{
    /// <summary>Remembers what villagers have run out of. They all get more after a while.</summary>
    public sealed class Market
    {
        /// <summary>How many seconds of playing it takes until everything is back.</summary>
        public const double RestockSeconds = 900;

        readonly struct Offer : IEquatable<Offer>
        {
            /// <summary>The middle of the village.</summary>
            public readonly int X, Z;
            /// <summary>Who in there, and which of their trades.</summary>
            public readonly byte Villager, Trade;

            public Offer(int x, int z, byte villager, byte trade)
            {
                X = x;
                Z = z;
                Villager = villager;
                Trade = trade;
            }

            public bool Equals(Offer other) => X == other.X && Z == other.Z && Villager == other.Villager && Trade == other.Trade;
            public override bool Equals(object other) => other is Offer offer && Equals(offer);
            public override int GetHashCode() => HashCode.Combine(X, Z, Villager, Trade);
        }

        readonly Dictionary<Offer, int> used = new Dictionary<Offer, int>();
        long round;

        /// <summary>The age at which everything is back.</summary>
        public static double NextRestock(double age) => (Math.Floor(age / RestockSeconds) + 1) * RestockSeconds;

        static Offer OfferOf(Villager villager, int trade) =>
            new Offer(villager.Village.Center.x, villager.Village.Center.z, (byte)villager.Number, (byte)trade);

        void Restock(double age)
        {
            long now = (long)Math.Floor(age / RestockSeconds);
            if (now == round) return;
            round = now;
            used.Clear();
        }

        /// <summary>How often a villager can still do one of their trades, at an age of the world.</summary>
        public int Left(Villager villager, int trade, double age)
        {
            Restock(age);
            used.TryGetValue(OfferOf(villager, trade), out int count);
            return Math.Max(villager.Trades[trade].Stock - count, 0);
        }

        /// <summary>Does a trade, and hands back what the player gets. Nothing happens if something is missing.</summary>
        public bool Do(Villager villager, int trade, double age, Inventory bag, out ItemStack gets)
        {
            gets = default;
            if (Left(villager, trade, age) == 0 || !villager.Trades[trade].Pay(bag)) return false;
            Offer offer = OfferOf(villager, trade);
            used.TryGetValue(offer, out int count);
            used[offer] = count + 1;
            gets = villager.Trades[trade].Gives;
            return true;
        }

        public void Write(BinaryWriter writer)
        {
            writer.Write(round);
            writer.Write(used.Count);
            foreach (KeyValuePair<Offer, int> entry in used)
            {
                writer.Write(entry.Key.X);
                writer.Write(entry.Key.Z);
                writer.Write(entry.Key.Villager);
                writer.Write(entry.Key.Trade);
                writer.Write(entry.Value);
            }
        }

        public static Market Read(BinaryReader reader)
        {
            var market = new Market { round = reader.ReadInt64() };
            int count = reader.ReadInt32();
            if (count < 0 || count > ushort.MaxValue) throw new InvalidDataException("The world file is damaged.");
            for (int i = 0; i < count; i++)
            {
                var offer = new Offer(reader.ReadInt32(), reader.ReadInt32(), reader.ReadByte(), reader.ReadByte());
                market.used[offer] = reader.ReadInt32();
            }
            return market;
        }
    }
}
