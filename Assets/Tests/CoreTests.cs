using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MinerBuilder.Tests
{
    public class CoreTests
    {
        /// <summary>Stone up to and including y = 9, air above.</summary>
        static VoxelWorld FlatWorld() => new VoxelWorld((chunk, coord) =>
        {
            for (int y = 0; y < 10; y++)
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
                chunk[x, y, z] = Blocks.Stone;
        });

        static Bounds BodyAt(float x, float y, float z) =>
            new Bounds(new Vector3(x, y + 0.9f, z), new Vector3(0.6f, 1.8f, 0.6f));

        [Test]
        public void Fog_EndsBeforeTheLoadedLandDoes()
        {
            Assert.AreEqual(9, FogSetting.ChunksFor(FogSetting.Default));
            for (float end = FogSetting.Nearest; end <= FogSetting.Furthest; end++)
            {
                int land = FogSetting.ChunksFor(end) * Chunk.Size;
                Assert.Greater(land, end);
                Assert.LessOrEqual(land, end + 2 * Chunk.Size);
            }
        }

        [Test]
        public void Shadows_CostLessAtEachLowerLevel()
        {
            var best = new ShadowSetting.Detail { Distance = 70f, Steps = 4, Resolution = 2048 };
            Assert.AreEqual(best, ShadowSetting.DetailOf(ShadowSetting.Best, best));
            Assert.AreEqual(0f, ShadowSetting.DetailOf(0, best).Distance);
            // Also when the project's own shadows are simple already.
            var simple = new ShadowSetting.Detail { Distance = 40f, Steps = 1, Resolution = 1024 };
            for (int level = 1; level <= ShadowSetting.Best; level++)
            {
                Assert.Greater(ShadowSetting.DetailOf(level, best).Distance, ShadowSetting.DetailOf(level - 1, best).Distance);
                foreach (ShadowSetting.Detail own in new[] { best, simple })
                {
                    ShadowSetting.Detail detail = ShadowSetting.DetailOf(level, own), lower = ShadowSetting.DetailOf(level - 1, own);
                    Assert.LessOrEqual(lower.Distance, detail.Distance);
                    Assert.LessOrEqual(lower.Steps, detail.Steps);
                    Assert.LessOrEqual(lower.Resolution, detail.Resolution);
                    Assert.LessOrEqual(detail.Distance, own.Distance);
                }
            }
        }

        [Test]
        public void SetBlock_WorksAtNegativePositions()
        {
            VoxelWorld world = FlatWorld();
            var spot = new Vector3Int(-1, 20, -17);
            Assert.IsTrue(world.SetBlock(spot, Blocks.Log));
            Assert.AreEqual(Blocks.Log, world.GetBlock(spot));
            Assert.AreEqual(Blocks.Air, world.GetBlock(15, 20, -17));
            Assert.IsFalse(world.SetBlock(new Vector3Int(0, Chunk.Height, 0), Blocks.Log));
        }

        [Test]
        public void Terrain_IsTheSameForTheSameSeedInAnyOrder([Values(LandGenerator.Biomes, LandGenerator.Regions, LandGenerator.HollowRegions, LandGenerator.SprawlingMines, LandGenerator.TallGrass, LandGenerator.SplitGround, LandGenerator.Villages, LandGenerator.ChiselledMines)] byte land)
        {
            var a = new VoxelWorld(LandGenerator.Create(land, 5, Biome.All).Generate);
            var b = new VoxelWorld(LandGenerator.Create(land, 5, Biome.All).Generate);
            b.GetChunk(new Vector2Int(1, 0));
            b.GetChunk(new Vector2Int(30, -12));
            for (int x = -20; x < 20; x++)
            for (int y = 0; y < Chunk.Height; y++)
                Assert.AreEqual(a.GetBlock(x, y, 3), b.GetBlock(x, y, 3));
        }

        [Test]
        public void LandWorkers_MakeTheSameLandAsTheGame()
        {
            LandGenerator Create() => LandGenerator.Create(LandGenerator.Latest, 5, Biome.All);
            var world = new VoxelWorld(Create().Generate);
            var made = new Dictionary<Vector2Int, Chunk>();
            using (var workers = new LandWorkers(Create, 3))
            {
                for (int x = -3; x < 3; x++)
                {
                    workers.Request(new Vector2Int(x, 2));
                    // Asking twice changes nothing.
                    workers.Request(new Vector2Int(x, 2));
                }
                Assert.IsTrue(workers.IsMaking(new Vector2Int(0, 2)));
                var ready = new List<(Vector2Int Coord, Chunk Chunk)>();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (made.Count < 6 && clock.Elapsed.TotalSeconds < 30)
                {
                    workers.Collect(ready);
                    foreach ((Vector2Int coord, Chunk chunk) in ready) made.Add(coord, chunk);
                    System.Threading.Thread.Sleep(1);
                }
                Assert.IsFalse(workers.IsMaking(new Vector2Int(0, 2)));
            }

            Assert.AreEqual(6, made.Count);
            foreach (KeyValuePair<Vector2Int, Chunk> chunk in made)
            {
                Chunk own = world.GetChunk(chunk.Key);
                int different = 0;
                for (int i = 0; i < Chunk.Size * Chunk.Size * Chunk.Height; i++)
                    if (own[i & 15, i >> 8, (i >> 4) & 15] != chunk.Value[i & 15, i >> 8, (i >> 4) & 15]) different++;
                Assert.AreEqual(0, different, $"Chunk {chunk.Key}");
            }
        }

        [Test]
        public void Supply_NeverReplacesAChunkThatIsInUse()
        {
            VoxelWorld world = FlatWorld();
            var spot = new Vector3Int(3, 9, 3);
            world.SetBlock(spot, Blocks.Log);
            world.Supply(Vector2Int.zero, new Chunk());
            Assert.AreEqual(Blocks.Log, world.GetBlock(spot));

            // Anywhere else it is used as it is, and changes to it are saved.
            var chunk = new Chunk();
            chunk[1, 5, 1] = Blocks.Chest;
            world.Supply(new Vector2Int(1, 0), chunk);
            Assert.AreEqual(Blocks.Chest, world.GetBlock(17, 5, 1));
            Assert.AreEqual(Blocks.Air, world.GetBlock(18, 5, 1));
            world.GetContainer(new Vector3Int(17, 5, 1)).Set(0, new ItemStack(Blocks.Dirt, 1));
            CollectionAssert.Contains(world.Unsaved, new Vector2Int(1, 0));
        }

        /// <summary>Worlds only save the chunks a player changed, so the ground around those must never change.</summary>
        [Test]
        public void Terrain_OfWoodedHills_StaysAsItWas()
        {
            var world = new VoxelWorld(new TerrainGenerator(9, new[] { Biome.WoodedHills }).Generate);
            uint sum = 2166136261;
            for (int x = -64; x < 64; x++)
            for (int z = -64; z < 64; z++)
            for (int y = 0; y < Chunk.Height; y++)
                sum = unchecked((sum ^ world.GetBlock(x, y, z)) * 16777619);
            Assert.AreEqual(2698083688u, sum);
        }

        [Test]
        public void Biomes_GetTheirOwnGroundAndMeetWithoutCliffs()
        {
            var low = new Biome { Name = "Low", Relief = new Relief(5f, 0f, 0f), Surface = Blocks.Sand, Soil = Blocks.Sand };
            var high = new Biome
            {
                Name = "High", Relief = new Relief(25f, 0f, 0f), Surface = Blocks.Grass, Soil = Blocks.Dirt,
                TreeChance = 1f, Trunk = Blocks.Log, Leaves = Blocks.Leaves,
            };
            var terrain = new TerrainGenerator(3, new[] { low, high });
            var world = new VoxelWorld(terrain.Generate);
            int lows = 0, highs = 0;
            for (int x = -400; x < 400; x += 3)
            for (int z = -400; z < 400; z += 3)
            {
                int ground = terrain.GroundHeight(x, z, out Biome biome);
                if (ground == 5 && biome == low) lows++;
                if (ground == 25 && biome == high) highs++;
                Assert.LessOrEqual(Mathf.Abs(ground - terrain.GroundHeight(x + 1, z, out _)), 3, $"at {x}, {z}");
                Assert.LessOrEqual(Mathf.Abs(ground - terrain.GroundHeight(x, z + 1, out _)), 3, $"at {x}, {z}");
                // The top block is the biome's own, unless a tree stands on it.
                Assert.AreEqual(biome.Surface, world.GetBlock(x, ground, z));
                if (biome == low) Assert.AreNotEqual(Blocks.Log, world.GetBlock(x, ground + 1, z));
            }
            Assert.Greater(lows, 5000);
            Assert.Greater(highs, 5000);
        }

        [Test]
        public void Landscape_StartsInAnOpenMeadowWithEveryRegionAround()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var terrain = new Landscape(seed);
                var world = new VoxelWorld(terrain.Generate);
                Assert.AreEqual(Region.Meadow, terrain.RegionAt(0, 0));
                Assert.Contains(world.GetBlock(new Vector3Int(0, world.SurfaceY(0, 0) - 1, 0)), new[] { Blocks.Grass, Blocks.DaisyGrass, Blocks.LavenderGrass });

                var found = new HashSet<Region>();
                for (int z = -480; z <= 480; z += 32)
                for (int x = -480; x <= 480; x += 32)
                    found.Add(terrain.RegionAt(x, z));
                Assert.AreEqual(5, found.Count, $"seed {seed}");
            }
        }

        [Test]
        public void PlaceInfo_TellsWhereThePlayerIs()
        {
            VoxelWorld world = FlatWorld();
            var land = new Landscape(1);
            var feet = new Vector3(-0.5f, 10.001f, 17.25f);
            StringAssert.Contains("Light: not known yet", PlaceInfo.Describe(world, land, feet, 0f, null));

            world.SetBlock(new Vector3Int(-1, 10, 19), Blocks.Torch);
            world.Light.Prepare(new Vector2Int(-1, 1));
            var hit = new VoxelHit { Block = new Vector3Int(-1, 9, 18), Id = Blocks.Stone };
            CollectionAssert.AreEqual(new[]
            {
                "Position: -0.50, 10.00, 17.25",
                "Block: -1, 10, 17",
                "Chunk: -1, 1",
                "Facing: West (-X)",
                "Biome: Meadow",
                "Light: 15 (sky 15, blocks 12)",
                "Looking at: Stone (-1, 9, 18)",
            }, PlaceInfo.Describe(world, land, feet, 270f, hit).Split('\n'));
            StringAssert.EndsWith("Looking at: nothing in reach", PlaceInfo.Describe(world, land, feet, 0f, null));

            // The way it says is the way the player walks.
            foreach ((float yaw, string way) in new[] { (0f, "+Z"), (-44f, "+Z"), (359f, "+Z"), (90f, "+X"), (180f, "-Z"), (-90f, "-X"), (630f, "-X") })
                StringAssert.Contains(way, PlaceInfo.Facing(yaw), $"{yaw}");
            Assert.AreEqual(Biome.WoodedHills.Name, LandGenerator.Create(LandGenerator.Biomes, 1, Biome.All).PlaceName(5, 5));
        }

        [Test]
        public void Landscape_WaterNeverStandsNextToAir()
        {
            var terrain = new Landscape(4);
            var world = new VoxelWorld(terrain.Generate);
            var wet = new HashSet<Region>();
            for (int z = -320; z < 320; z += 2)
            for (int x = -320; x < 320; x++)
            for (int y = TerrainGenerator.AddedDepth + 4; y < TerrainGenerator.AddedDepth + 40; y++)
            {
                var spot = new Vector3Int(x, y, z);
                if (!world.IsWater(spot)) continue;
                wet.Add(terrain.RegionAt(x, z));
                foreach (Vector3Int side in ChunkMesher.Directions)
                    if (side != Vector3Int.up) Assert.AreNotEqual(Blocks.Air, world.GetBlock(spot + side), $"{spot} {side}");
            }
            Assert.AreEqual(5, wet.Count, "every region has water");
        }

        /// <summary>Calls back with every block underground in a square of land around the start.</summary>
        static void ForEachUnderground(VoxelWorld world, int reach, System.Action<Vector3Int, ushort> visit)
        {
            for (int z = -reach; z < reach; z++)
            for (int x = -reach; x < reach; x++)
            for (int y = 1; y < TerrainGenerator.AddedDepth; y++)
                visit(new Vector3Int(x, y, z), world.GetBlock(x, y, z));
        }

        [Test]
        public void Caves_AreHollowWithLavaThatNeverStandsNextToAir([Values(4, 11)] int seed)
        {
            var world = new VoxelWorld(new Landscape(seed).Generate);
            int open = 0, all = 0, lava = 0, lakes = 0;
            ForEachUnderground(world, 96, (spot, block) =>
            {
                all++;
                if (block == Blocks.Air) open++;
                Assert.AreNotEqual(Blocks.Water, block);
                if (block != Blocks.Lava) return;
                lava++;
                if (spot.y > Caves.LavaLevel) lakes++;
                Assert.LessOrEqual(spot.y, Caves.HighestLake);
                foreach (Vector3Int side in ChunkMesher.Directions)
                    if (side != Vector3Int.up) Assert.AreNotEqual(Blocks.Air, world.GetBlock(spot + side), $"{spot} {side}");
            });
            Assert.Greater(open, all * 0.03f);
            Assert.Less(open, all * 0.15f);
            Assert.Greater(lakes, 1000);
            Assert.Greater(lava, lakes, "there is more at the bottom of the world");
            for (int x = -50; x < 50; x++) Assert.AreEqual(Blocks.Bedrock, world.GetBlock(x, 0, x));
        }

        [Test]
        public void Caves_LeaveWorldsFromBeforeAlone()
        {
            var world = new VoxelWorld(LandGenerator.Create(LandGenerator.Regions, 4, Biome.All).Generate);
            ForEachUnderground(world, 48, (spot, block) => Assert.IsTrue(Blocks.Get(block).Solid, $"{spot}"));
        }

        [Test]
        public void Caves_OpenInPlacesButNotAtTheStart()
        {
            int openings = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var hollow = new VoxelWorld(new Landscape(seed).Generate);
                var solid = new VoxelWorld(new Landscape(seed, LandGenerator.Regions).Generate);
                for (int z = -150; z < 150; z += 2)
                for (int x = -150; x < 150; x += 2)
                {
                    bool same = hollow.SurfaceY(x, z) >= solid.SurfaceY(x, z) - 3;
                    if (x * x + z * z < 28 * 28) Assert.IsTrue(same, $"seed {seed} {x} {z}");
                    if (!same) openings++;
                }
            }
            Assert.Greater(openings, 100);
        }

        [Test]
        public void Trees_NeverFloatOverACave()
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var world = new VoxelWorld(new Landscape(seed).Generate);
                int trunks = 0;
                for (int z = -200; z < 200; z++)
                for (int x = -200; x < 200; x++)
                for (int y = TerrainGenerator.AddedDepth + 15; y < TerrainGenerator.AddedDepth + 90; y++)
                {
                    if (world.GetBlock(x, y, z) != Blocks.Log || world.GetBlock(x, y - 1, z) == Blocks.Log) continue;
                    trunks++;
                    Assert.AreNotEqual(Blocks.Air, world.GetBlock(x, y - 1, z), $"seed {seed} {x} {y} {z}");
                }
                Assert.Greater(trunks, 100);
            }
        }

        [Test]
        public void Mineshafts_SprawlAndCanBeWalkedFromTheSurface()
        {
            for (int seed = 1; seed <= 8; seed++)
            {
                // Without villages, which have chests of their own.
                var land = new Landscape(seed, LandGenerator.TallGrass);
                var world = new VoxelWorld(land.Generate);
                Vector3Int? found = land.Mines.EntranceOf(Vector2Int.zero);
                Assert.IsNotNull(found, $"seed {seed} has no mine near the start");
                Vector3Int entrance = found.Value;
                Assert.IsFalse(world.IsSolid(entrance.x, entrance.y, entrance.z));
                Assert.Less(world.SurfaceY(entrance.x, entrance.z) - entrance.y, 7, "only the roof over the stairs is above it");

                // Goes wherever a player can: one up with a jump, or down by falling a little.
                bool Fits(Vector3Int feet) => !world.IsSolid(feet.x, feet.y, feet.z) && !world.IsSolid(feet.x, feet.y + 1, feet.z);
                var seen = new HashSet<Vector3Int> { entrance };
                var next = new Queue<Vector3Int>(seen);
                var chests = new HashSet<Vector3Int>();
                Vector3Int low = entrance, high = entrance;
                while (next.Count > 0)
                {
                    Vector3Int feet = next.Dequeue();
                    low = Vector3Int.Min(low, feet);
                    high = Vector3Int.Max(high, feet);
                    for (int side = 2; side < 6; side++)
                    {
                        Vector3Int to = feet + ChunkMesher.Directions[side];
                        if (Mathf.Abs(to.x - 104) > 104 || Mathf.Abs(to.z - 104) > 104) continue;
                        // Caves can lead on to a deep mine, which has chests of its own.
                        if (to.y >= Caves.HighestLake && world.GetBlock(to) == Blocks.Chest) chests.Add(to);
                        if (!Fits(to) && Fits(feet + Vector3Int.up)) to += Vector3Int.up;
                        if (!Fits(to)) continue;
                        int fall = 0;
                        while (fall < 4 && Fits(to + Vector3Int.down)) { to += Vector3Int.down; fall++; }
                        // Stays below ground.
                        if (to.y > entrance.y || fall == 4 || world.IsLiquid(to) || !seen.Add(to)) continue;
                        next.Enqueue(to);
                    }
                }
                Assert.Less(low.y, entrance.y - 15, $"seed {seed}");
                Assert.Greater(high.x - low.x, 120, $"seed {seed}");
                Assert.Greater(high.z - low.z, 120, $"seed {seed}");

                int all = 0;
                for (int z = 0; z < 208; z++)
                for (int x = 0; x < 208; x++)
                for (int y = Caves.HighestLake; y < entrance.y + 20; y++)
                    if (world.GetBlock(x, y, z) == Blocks.Chest) all++;
                Assert.GreaterOrEqual(all, 5, $"seed {seed}");
                Assert.AreEqual(all, chests.Count, $"seed {seed}: every chest can be reached");
            }
        }

        [Test]
        public void Mineshafts_FarBelowHaveNoStairsAndRunIntoCavesButNotLava()
        {
            int crossed = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var land = new Landscape(seed);
                var world = new VoxelWorld(land.Generate);
                Vector3Int? room = land.Mines.DeepRoomOf(Vector2Int.zero);
                Assert.IsNotNull(room, $"seed {seed} has none near the start");

                // Everything open that is joined to it, caves too, below the other mines.
                const int top = Caves.HighestLake + 4;
                var seen = new HashSet<Vector3Int> { room.Value };
                var next = new Queue<Vector3Int>(seen);
                var chests = new HashSet<Vector3Int>();
                int bridges = 0;
                while (next.Count > 0)
                {
                    Vector3Int spot = next.Dequeue();
                    if (world.GetBlock(spot + Vector3Int.down) == Blocks.Planks && world.GetBlock(spot + Vector3Int.down * 2) == Blocks.Air) bridges++;
                    foreach (Vector3Int side in ChunkMesher.Directions)
                    {
                        Vector3Int to = spot + side;
                        if (to.x < 0 || to.z < 0 || to.x >= 208 || to.z >= 208 || to.y > top) continue;
                        ushort block = world.GetBlock(to);
                        if (side != Vector3Int.down) Assert.AreNotEqual(Blocks.Lava, block, $"seed {seed} {to}");
                        if (block == Blocks.Chest) chests.Add(to);
                        if (block == Blocks.Air && seen.Add(to)) next.Enqueue(to);
                    }
                }
                if (bridges > 0) crossed++;

                int all = 0;
                for (int z = 0; z < 208; z++)
                for (int x = 0; x < 208; x++)
                for (int y = Caves.LavaLevel; y <= top; y++)
                    if (world.GetBlock(x, y, z) == Blocks.Chest) all++;
                Assert.GreaterOrEqual(all, 3, $"seed {seed}");
                Assert.AreEqual(all, chests.Count, $"seed {seed}: every chest can be reached");
            }
            Assert.GreaterOrEqual(crossed, 3, "caves run into most of them");
            Assert.IsNull(new Landscape(1, LandGenerator.HollowRegions).Mines.DeepRoomOf(Vector2Int.zero), "worlds from before stay as they are");
        }

        [Test]
        public void Mineshafts_ChestsHoldTheSameThingsEveryTime()
        {
            var a = new VoxelWorld(new Landscape(3).Generate);
            var b = new VoxelWorld(new Landscape(3).Generate);
            int chests = 0;
            for (int z = 0; z < 208; z++)
            for (int x = 0; x < 208; x++)
            for (int y = Caves.LavaLevel; y < TerrainGenerator.AddedDepth + 90; y++)
            {
                var spot = new Vector3Int(x, y, z);
                if (a.GetBlock(spot) != Blocks.Chest) continue;
                chests++;
                Assert.IsTrue(a.IsSolid(x, y - 1, z), "it stands on something");
                Inventory one = a.GetContainer(spot), two = b.GetContainer(spot);
                int items = 0;
                for (int i = 0; i < one.Size; i++)
                {
                    Assert.AreEqual(one[i], two[i]);
                    if (!one[i].IsEmpty) items++;
                }
                Assert.Greater(items, 0);
            }
            Assert.Greater(chests, 3);
            Assert.AreEqual(0, a.Unsaved.Count, "looking at them changes nothing");
        }

        [Test]
        public void MineSupports_AreChiselledOnlyInNewWorlds()
        {
            var kinds = new Dictionary<ushort, int>();
            int[] carved = { 0, 0 };
            for (int i = 0; i < 2; i++)
            {
                var world = new VoxelWorld(new Landscape(3, i == 0 ? LandGenerator.SplitGround : LandGenerator.ChiselledMines).Generate);
                for (int z = 0; z < 208; z++)
                for (int x = 0; x < 208; x++)
                for (int y = Caves.LavaLevel; y < TerrainGenerator.AddedDepth + 90; y++)
                {
                    var spot = new Vector3Int(x, y, z);
                    if (world.GetCarved(spot) == null) continue;
                    carved[i]++;
                    world.CountVoxels(spot, kinds);
                }
            }
            Assert.AreEqual(0, carved[0], "worlds from before stay as they are");
            Assert.Greater(carved[1], 1000);
            foreach (ushort kind in new[] { Blocks.Log, Blocks.Planks, Blocks.Iron, Blocks.Stone }) Assert.IsTrue(kinds.ContainsKey(kind), Blocks.Get(kind).Name);
        }

        [Test]
        public void MineSupports_LeaveRoomToWalk([Values(0, 1, 2, 3)] int turn)
        {
            Vector3Int forward = ChunkMesher.Directions[2 + turn], right = new Vector3Int(forward.z, 0, -forward.x);
            var supports = new MineSupports();

            // Walks the whole length of a passage with nothing in it but this.
            bool CanPass(MineSupports.Piece piece, int side, int height)
            {
                var world = new VoxelWorld((chunk, coord) => { });
                foreach (KeyValuePair<Vector3Int, CarvedBlock> cell in piece.Cells)
                {
                    Vector3Int spot = cell.Key + Vector3Int.up * 20;
                    Vector3Int across = Vector3Int.Scale(cell.Key, right);
                    Assert.LessOrEqual(Mathf.Abs(across.x + across.z), 1, "stays inside");
                    Assert.That(cell.Key.y, Is.InRange(0, height - 1), "stays inside");
                    world.GetChunk(VoxelWorld.ChunkOf(spot.x, spot.z)).SetCarved(spot.x & Chunk.Mask, spot.y, spot.z & Chunk.Mask, cell.Value);
                }
                for (float step = -2f; step < 4f; step += 0.05f)
                {
                    Vector3 feet = new Vector3(0.5f, 20.01f, 0.5f) + (Vector3)forward * step + (Vector3)right * side;
                    if (!VoxelPhysics.IsFree(world, BodyAt(feet.x, feet.y, feet.z))) return false;
                }
                return true;
            }

            for (int i = 0; i < MineSupports.Variants; i++) Assert.IsTrue(CanPass(supports.Frame(forward, i), 0, 3));
            Assert.IsTrue(CanPass(supports.StairsFrame(forward), 0, 4));
            for (int i = 0; i < 2; i++)
            {
                MineSupports.Piece fallen = supports.Fallen(forward, i);
                int free = i == 0 ? -1 : 1;
                Assert.IsTrue(CanPass(fallen, free, 3));
                Assert.IsFalse(CanPass(fallen, -free, 3), "the post there still stands");
                // Monsters go around every block with something in it.
                foreach (Vector3Int cell in fallen.Cells.Keys) Assert.AreNotEqual(right * free, Vector3Int.Scale(cell, new Vector3Int(Mathf.Abs(right.x), 0, Mathf.Abs(right.z))));
            }
        }

        [Test]
        public void MineSupports_CuttingOneLeavesTheOthersWhole()
        {
            var world = new VoxelWorld(new Landscape(3).Generate);
            // Places that share the very same voxels.
            var places = new Dictionary<CarvedBlock, List<Vector3Int>>();
            for (int z = 0; z < 208; z++)
            for (int x = 0; x < 208; x++)
            for (int y = Caves.LavaLevel; y < TerrainGenerator.AddedDepth + 90; y++)
            {
                var spot = new Vector3Int(x, y, z);
                CarvedBlock carved = world.GetCarved(spot);
                if (carved == null) continue;
                if (!places.TryGetValue(carved, out List<Vector3Int> same)) places.Add(carved, same = new List<Vector3Int>());
                same.Add(spot);
            }
            Assert.Less(places.Count, 1000, "made once, used everywhere");
            List<Vector3Int> most = places.Values.OrderByDescending(same => same.Count).First();
            Assert.Greater(most.Count, 20);

            Dictionary<ushort, int> Count(Vector3Int spot)
            {
                var counts = new Dictionary<ushort, int>();
                world.CountVoxels(spot, counts);
                return counts;
            }
            Dictionary<ushort, int> before = Count(most[1]);
            ushort kind = before.Keys.First();
            world.SetLook(most[0], kind, 3);
            world.RemoveCube(most[0] * CarvedBlock.Size, CarvedBlock.Size);
            Assert.AreEqual(Blocks.Air, world.GetBlock(most[0]));
            CollectionAssert.AreEquivalent(before, Count(most[1]));
            CarvedBlock other = world.GetCarved(most[1]);
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++) Assert.AreEqual(BlockLooks.Follow, other.GetLook(x, y, z));
        }

        [Test]
        public void Ravines_SplitTheGroundNearTheStart()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var land = new Landscape(seed);
                IReadOnlyList<Vector3Int> line = land.Ravines.LineOf(Vector2Int.zero, buried: false);
                Assert.IsNotNull(line, $"seed {seed} has none near the start");
                var world = new VoxelWorld(land.Generate);
                var before = new VoxelWorld(new Landscape(seed, LandGenerator.TallGrass).Generate);
                Vector3Int middle = line[line.Count / 2];
                int top = world.SurfaceY(middle.x, middle.z);
                // Only a mine's bridge can be in the way, or what stands on it.
                int above = top - 1;
                while (world.GetBlock(middle.x, above, middle.z) is Blocks.Carved or Blocks.Air) above--;
                if (world.GetBlock(middle.x, above, middle.z) != Blocks.Planks) Assert.Less(top, middle.y + 3, $"seed {seed}: nothing is above the floor");
                Assert.Greater(before.SurfaceY(middle.x, middle.z), middle.y + 30, $"seed {seed}: it is deep");

                int open = 0;
                foreach (Vector3Int spot in line)
                    if (world.SurfaceY(spot.x, spot.z) < before.SurfaceY(spot.x, spot.z) - 10) open++;
                Assert.GreaterOrEqual(open, line.Count * 3 / 4, $"seed {seed}: it is open along most of its length");
                Assert.Greater(Vector3Int.Distance(line[0], line[line.Count - 1]), 35f, $"seed {seed}: it is long");

                // The same again from the other end.
                var again = new VoxelWorld(new Landscape(seed).Generate);
                for (int i = line.Count - 1; i >= 0; i--)
                for (int y = 1; y < Chunk.Height; y++)
                    Assert.AreEqual(world.GetBlock(line[i].x, y, line[i].z), again.GetBlock(line[i].x, y, line[i].z));
            }
            Assert.IsNull(new Landscape(1, LandGenerator.TallGrass).Ravines, "worlds from before stay as they are");
        }

        [Test]
        public void Ravines_AreCrossedByMineshafts()
        {
            int crossedOpen = 0, crossedBuried = 0;
            const int seeds = 10;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var land = new Landscape(seed);
                var world = new VoxelWorld(land.Generate);
                // Planks high above the floor of the ravine, with room to walk on them.
                int Bridges(bool buried)
                {
                    int planks = 0;
                    foreach (Vector3Int spot in land.Ravines.LineOf(Vector2Int.zero, buried))
                        for (int y = Mathf.Max(spot.y, Caves.LavaLevel) + 4; y < spot.y + 60; y++)
                            if (world.GetBlock(spot.x, y, spot.z) == Blocks.Planks && world.GetBlock(spot.x, y + 1, spot.z) == Blocks.Air
                                && world.GetBlock(spot.x, y - 1, spot.z) == Blocks.Air && world.GetBlock(spot.x, y - 3, spot.z) == Blocks.Air) planks++;
                    return planks;
                }
                if (Bridges(buried: false) > 0) crossedOpen++;
                if (Bridges(buried: true) > 0) crossedBuried++;
            }
            Assert.GreaterOrEqual(crossedOpen, seeds / 2);
            Assert.GreaterOrEqual(crossedBuried, seeds / 3);
        }

        /// <summary>Stone with a pool of lava three deep next to one of water, with a wall one block thick between them.</summary>
        static VoxelWorld LavaWorld()
        {
            VoxelWorld world = PoolWorld();
            for (int y = 7; y < 10; y++)
            for (int z = 2; z < 8; z++)
            for (int x = 9; x < 14; x++)
                world.SetBlock(new Vector3Int(x, y, z), Blocks.Lava);
            return world;
        }

        [Test]
        public void Lava_RunsLikeWaterAndTurnsToStoneWhereTheyMeet()
        {
            VoxelWorld world = LavaWorld();
            var behind = new Vector3Int(14, 8, 4);
            world.SetBlock(behind + Vector3Int.down, Blocks.Air);
            world.SetBlock(behind, Blocks.Air);
            Assert.AreEqual(Blocks.Lava, world.GetBlock(behind));
            Assert.AreEqual(Blocks.Lava, world.GetBlock(behind + Vector3Int.down));
            Assert.IsFalse(world.IsWater(behind));

            var wall = new Vector3Int(8, 8, 4);
            world.SetBlock(wall, Blocks.Air);
            Assert.AreEqual(Blocks.Stone, world.GetBlock(wall), "between the two");

            // Water that runs down onto lava.
            world.SetBlock(new Vector3Int(8, 9, 2), Blocks.Stone);
            for (int y = 3; y < 7; y++) world.SetBlock(new Vector3Int(4, y, 1), y == 3 ? Blocks.Lava : Blocks.Air);
            world.SetBlock(new Vector3Int(4, 7, 1), Blocks.Air);
            Settle(world);
            Assert.AreEqual(Blocks.Water, world.GetBlock(new Vector3Int(4, 5, 1)));
            Assert.AreEqual(Blocks.Stone, world.GetBlock(new Vector3Int(4, 4, 1)));
            Assert.AreEqual(Blocks.Lava, world.GetBlock(new Vector3Int(4, 3, 1)));
        }

        [Test]
        public void Lava_BurnsDropsAndHoldsThePlayer()
        {
            VoxelWorld world = LavaWorld();
            Assert.AreEqual(1.8f, VoxelPhysics.LavaDepth(world, BodyAt(11.5f, 7f, 4.5f)), 0.001f);
            Assert.AreEqual(0f, VoxelPhysics.WaterDepth(world, BodyAt(11.5f, 7f, 4.5f)));
            Assert.AreEqual(0f, VoxelPhysics.LavaDepth(world, BodyAt(4.5f, 7f, 4.5f)));
            Assert.AreEqual(Blocks.Lava, VoxelPhysics.LiquidAt(world, new Vector3(11.5f, 8.5f, 4.5f)));
            Assert.AreEqual(Blocks.Air, VoxelPhysics.LiquidAt(world, new Vector3(11.5f, 9.95f, 4.5f)));

            int burned = 0;
            world.Drops.Burned += _ => burned++;
            world.Drops.Add(new ItemStack(Blocks.Sand, 1), new Vector3(11.5f, 12f, 4.5f), Vector3.zero);
            world.Drops.Add(new ItemStack(Blocks.Sand, 1), new Vector3(4.5f, 12f, 4.5f), Vector3.zero);
            var far = new Bounds(new Vector3(20f, 12f, 4f), Vector3.one);
            for (int i = 0; i < 200; i++) world.Drops.Tick(0.02f, far, new Inventory(1));
            Assert.AreEqual(1, burned);
            Assert.AreEqual(1, world.Drops.All.Count);
            Assert.Less(world.Drops.All[0].Position.x, 8f);
        }

        [Test]
        public void Lava_HasAMeshOfItsOwnAndGlows()
        {
            VoxelWorld world = LavaWorld();
            MeshData mesh = new MeshData(), water = new MeshData(), lava = new MeshData(), deep = new MeshData(), whole = new MeshData();
            ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, mesh, water, lava, deep);
            ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, whole);
            Assert.AreEqual(30 * 4, lava.Vertices.Count, "only the surface shows");
            Assert.AreEqual(36 * 4, water.Vertices.Count);
            Assert.AreEqual(0, mesh.Vertices.Count, "all of this is far below");
            Assert.AreEqual(whole.Vertices.Count, deep.Vertices.Count);

            var glow = new List<Vector3>();
            Underground.FindGlow(lava, glow);
            Assert.Greater(glow.Count, 0);
            Assert.LessOrEqual(glow.Count, 4);
            foreach (Vector3 spot in glow) Assert.AreEqual(Blocks.Air, world.GetBlock(Vector3Int.FloorToInt(spot)));
        }

        [Test]
        public void Underground_IsDarkOnlyUnderEnoughGround()
        {
            var world = new VoxelWorld((chunk, coord) =>
            {
                for (int y = 0; y < 60; y++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                    chunk[x, y, z] = Blocks.Stone;
            });
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                world.GetChunk(new Vector2Int(x, z));
            Assert.AreEqual(0f, Underground.Darkness(world, new Vector3(0.5f, 61.6f, 0.5f)));
            Assert.AreEqual(1f, Underground.Darkness(world, new Vector3(0.5f, 20f, 0.5f)));
            // An open pit next to it lets light in.
            for (int y = 15; y < 60; y++) world.SetBlock(new Vector3Int(10, y, 0), Blocks.Air);
            Assert.AreEqual(0f, Underground.Darkness(world, new Vector3(0.5f, 20f, 0.5f)));
        }

        /// <summary>Stone with a pool of water three deep, its top layer at y = 9.</summary>
        static VoxelWorld PoolWorld()
        {
            VoxelWorld world = FlatWorld();
            for (int y = 7; y < 10; y++)
            for (int z = 2; z < 8; z++)
            for (int x = 2; x < 8; x++)
                world.SetBlock(new Vector3Int(x, y, z), Blocks.Water);
            return world;
        }

        /// <summary>A box full of stone up to y = 20 with nothing around it, and a room cut out of it for each pair of corners.</summary>
        static VoxelWorld Rooms(params (Vector3Int From, Vector3Int To)[] rooms)
        {
            var world = new VoxelWorld((chunk, coord) =>
            {
                for (int y = 0; y <= 20; y++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                    chunk[x, y, z] = Blocks.Stone;
            });
            foreach ((Vector3Int from, Vector3Int to) in rooms) FillWith(world, from, to, Blocks.Air);
            return world;
        }

        static void FillWith(VoxelWorld world, Vector3Int from, Vector3Int to, ushort id)
        {
            for (int y = from.y; y <= to.y; y++)
            for (int z = from.z; z <= to.z; z++)
            for (int x = from.x; x <= to.x; x++)
                world.SetBlock(new Vector3Int(x, y, z), id);
        }

        /// <summary>Lets water flow until it is at rest. Returns how many seconds that took.</summary>
        static float Settle(VoxelWorld world, float most = 600f)
        {
            float time = 0f;
            for (; world.Water.IsMoving && time < most; time += 0.1f) world.Water.Tick(0.1f);
            Assert.IsFalse(world.Water.IsMoving, $"still moving after {most} seconds");
            // Lets the light catch up.
            for (int i = 0; i < 200; i++) world.Water.Tick(0.1f);
            return time;
        }

        /// <summary>All the water from one corner to another, in blocks.</summary>
        static float WaterIn(VoxelWorld world, Vector3Int from, Vector3Int to)
        {
            int sum = 0;
            for (int y = from.y; y <= to.y; y++)
            for (int z = from.z; z <= to.z; z++)
            for (int x = from.x; x <= to.x; x++)
                sum += world.Water.AmountAt(new Vector3Int(x, y, z));
            return sum / (float)Water.Full;
        }

        /// <summary>How high the water stands in a column, counted from the lowest place given.</summary>
        static float LevelAt(VoxelWorld world, Vector3Int p)
        {
            while (world.Water.AmountAt(p) == Water.Full) p.y++;
            return p.y + world.Water.AmountAt(p) / (float)Water.Full;
        }

        static Vector3Int At(int x, int y, int z) => new Vector3Int(x, y, z);

        [Test]
        public void Water_RunsIntoWhatIsDugNextToIt()
        {
            VoxelWorld world = PoolWorld();
            float before = WaterIn(world, At(0, 0, 0), At(15, 15, 15));
            world.SetBlock(At(8, 6, 4), Blocks.Air);
            Settle(world);
            Assert.AreEqual(Blocks.Air, world.GetBlock(At(8, 6, 4)), "below the edge, so nothing touches it");
            Assert.IsFalse(world.Water.RunsInto(At(8, 6, 4)));
            Assert.IsTrue(world.Water.RunsInto(At(8, 7, 4)));
            world.SetBlock(At(8, 7, 4), Blocks.Air);
            Settle(world);
            Assert.AreEqual(1f, WaterIn(world, At(8, 6, 4), At(8, 6, 4)), "it runs down and fills that first");
            Assert.AreEqual(1f, WaterIn(world, At(8, 7, 4), At(8, 7, 4)));
            Assert.AreEqual(before, WaterIn(world, At(0, 0, 0), At(15, 15, 15)), 0.001f, "nothing is made or lost");
            Assert.AreEqual(9.875f - 2f / 36f, LevelAt(world, At(5, 7, 5)), 0.01f, "the pool is that much lower");

            world.SetBlock(At(4, 10, 4), Blocks.Stone);
            world.SetBlock(At(4, 10, 4), Blocks.Air);
            Settle(world);
            Assert.AreEqual(Blocks.Air, world.GetBlock(At(4, 10, 4)), "water doesn't climb");

            Vector3Int wall = At(8, 8, 5);
            world.RemoveCube(wall * CarvedBlock.Size, CarvedBlock.Size);
            Settle(world);
            Assert.IsTrue(world.IsWater(wall), "chiselling a block away counts too");
        }

        [Test]
        public void Water_ABigLakeDropsLessThanAPond()
        {
            // The same empty room of 5 by 5, and 3 deep, next to a pond of 5 by 5 and a lake of 40 by 40.
            float Drop(int size)
            {
                VoxelWorld world = Rooms((At(0, 5, 0), At(size - 1, 12, size - 1)), (At(size + 1, 5, 0), At(size + 5, 12, 4)));
                FillWith(world, At(0, 5, 0), At(size - 1, 7, size - 1), Blocks.Water);
                Settle(world);
                float before = WaterIn(world, At(0, 0, 0), At(size + 6, 20, size)), level = LevelAt(world, At(0, 5, 0));
                world.SetBlock(At(size, 5, 2), Blocks.Air);
                Settle(world);
                Assert.AreEqual(before, WaterIn(world, At(0, 0, 0), At(size + 6, 20, size)), 0.001f);
                Assert.AreEqual(LevelAt(world, At(0, 5, 0)), LevelAt(world, At(size + 5, 5, 4)), 0.01f, "both sides end up level");
                return level - LevelAt(world, At(0, 5, 0));
            }
            Assert.AreEqual(2.875f * 26f / 51f, Drop(5), 0.05f, "a pond shares half of what it has");
            Assert.AreEqual(2.875f * 26f / 1626f, Drop(40), 0.01f, "a lake hardly notices");
        }

        [Test]
        public void Water_AHugeLakeEndsUpLevelEverywhere()
        {
            VoxelWorld world = Rooms((At(0, 5, 0), At(119, 9, 89)), (At(121, 2, 0), At(140, 9, 89)));
            FillWith(world, At(0, 5, 0), At(119, 7, 89), Blocks.Water);
            Settle(world);
            float before = WaterIn(world, At(0, 0, 0), At(140, 20, 89));
            FillWith(world, At(120, 5, 0), At(120, 7, 9), Blocks.Air);
            Settle(world);
            Assert.AreEqual(before, WaterIn(world, At(0, 0, 0), At(140, 20, 89)), 0.01f);
            float level = LevelAt(world, At(118, 5, 2));
            Assert.Less(level, 7.1f);
            foreach (Vector3Int place in new[] { At(0, 5, 0), At(0, 5, 89), At(118, 5, 89), At(140, 2, 89) })
                Assert.AreEqual(level, LevelAt(world, place), 0.06f, $"{place}");
        }

        [Test]
        public void Water_StopsAtTheEdgeOfTheHole()
        {
            // A lake four deep, opened at its top layer only, next to a pit that is far too big for what runs out.
            VoxelWorld world = Rooms((At(0, 8, 0), At(9, 12, 9)), (At(11, 2, 0), At(30, 12, 19)));
            FillWith(world, At(0, 8, 0), At(9, 11, 9), Blocks.Water);
            world.SetBlock(At(10, 11, 5), Blocks.Air);
            Settle(world);
            Assert.AreEqual(11f, LevelAt(world, At(0, 8, 0)), 0.06f, "down to the sill, but no further");
            Assert.AreEqual(0f, WaterIn(world, At(11, 3, 0), At(30, 12, 19)), "nothing stays in the air");
        }

        [Test]
        public void Water_RisesOnTheOtherSideOfATunnel()
        {
            VoxelWorld world = Rooms((At(0, 5, 0), At(9, 15, 9)), (At(10, 5, 4), At(14, 5, 4)), (At(15, 5, 4), At(15, 15, 4)));
            world.SetBlock(At(12, 5, 4), Blocks.Stone);
            FillWith(world, At(0, 5, 0), At(9, 12, 9), Blocks.Water);
            Settle(world);
            world.SetBlock(At(12, 5, 4), Blocks.Air);
            Settle(world);
            Assert.AreEqual(LevelAt(world, At(0, 5, 0)), LevelAt(world, At(15, 5, 4)), 0.01f);
            Assert.Greater(LevelAt(world, At(15, 5, 4)), 12.5f);
        }

        [Test]
        public void Water_FallsThroughAHoleInTheGround()
        {
            VoxelWorld world = Rooms((At(0, 12, 0), At(9, 16, 9)), (At(0, 2, 0), At(9, 8, 9)));
            FillWith(world, At(0, 12, 0), At(9, 13, 9), Blocks.Water);
            float before = WaterIn(world, At(0, 0, 0), At(9, 20, 9));
            FillWith(world, At(4, 9, 4), At(4, 11, 4), Blocks.Air);
            world.Water.Tick(0.1f);
            world.Water.Tick(0.1f);
            Assert.Greater(WaterIn(world, At(4, 2, 4), At(4, 11, 4)), 0.5f, "on its way down");
            Assert.AreEqual(before, WaterIn(world, At(0, 0, 0), At(9, 20, 9)), 0.001f);
            Settle(world);
            Assert.AreEqual(before, WaterIn(world, At(0, 2, 0), At(9, 8, 9)), 8f, "nearly all of it is below. The last film dries up.");
            Assert.AreEqual(0f, WaterIn(world, At(0, 9, 0), At(9, 20, 9)));
        }

        [Test]
        public void Water_ThinPuddlesDryUp()
        {
            VoxelWorld world = Rooms((At(0, 5, 0), At(30, 9, 30)));
            world.SetBlock(At(15, 5, 15), Blocks.Water);
            for (int i = 0; i < 20; i++) world.Water.Tick(0.1f);
            Assert.Greater(WaterIn(world, At(0, 5, 0), At(30, 5, 30)), 0.3f);
            Assert.Less(WaterIn(world, At(15, 5, 15), At(15, 5, 15)), 0.3f, "it ran apart");
            Assert.Less(Settle(world), 30f);
            Assert.AreEqual(0f, WaterIn(world, At(0, 5, 0), At(30, 5, 30)));
        }

        [Test]
        public void Water_ComesToRestAfterAnyDigging()
        {
            // Stone full of holes with lakes on top, and someone who digs and builds all over it while the water runs.
            var random = new System.Random(4);
            VoxelWorld world = Rooms((At(0, 16, 0), At(31, 20, 31)));
            for (int i = 0; i < 2500; i++) world.SetBlock(At(random.Next(32), random.Next(2, 16), random.Next(32)), Blocks.Air);
            FillWith(world, At(0, 16, 0), At(31, 17, 31), Blocks.Water);
            for (int i = 0; i < 1500; i++)
            {
                world.SetBlock(At(random.Next(32), random.Next(2, 19), random.Next(32)), i % 3 == 0 ? Blocks.Stone : Blocks.Air);
                if (i % 5 == 0) world.Water.Tick(0.1f);
            }
            float before = WaterIn(world, At(0, 0, 0), At(31, 30, 31));
            Settle(world);
            float after = WaterIn(world, At(0, 0, 0), At(31, 30, 31));
            Assert.LessOrEqual(after, before + 0.001f);
            Assert.Greater(after, before * 0.9f, "only puddles are gone");
            for (int y = 1; y < 30; y++)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++)
                if (world.IsWater(At(x, y, z)))
                    Assert.IsTrue(world.IsSolid(x, y - 1, z) || world.Water.AmountAt(At(x, y - 1, z)) == Water.Full, $"{x},{y},{z} hangs in the air");
        }

        [Test]
        public void Water_MakesRoomForBlocks()
        {
            VoxelWorld world = PoolWorld();
            float before = WaterIn(world, At(0, 0, 0), At(15, 15, 15)), level = LevelAt(world, At(2, 7, 2));
            world.SetBlock(At(4, 7, 4), Blocks.Stone);
            Settle(world);
            Assert.AreEqual(before, WaterIn(world, At(0, 0, 0), At(15, 15, 15)), 0.001f);
            Assert.AreEqual(level + 1f / 36f, LevelAt(world, At(2, 7, 2)), 0.01f, "it rises by what was pushed away");
            world.SetBlock(At(4, 7, 4), Blocks.Air);
            Settle(world);
            Assert.AreEqual(level, LevelAt(world, At(2, 7, 2)), 0.01f);
        }

        [Test]
        public void Water_WashesTorchesAwayAndTurnsLavaToStone()
        {
            VoxelWorld world = Rooms((At(0, 5, 0), At(4, 9, 4)), (At(6, 5, 0), At(9, 9, 4)));
            FillWith(world, At(0, 5, 0), At(4, 8, 4), Blocks.Water);
            world.SetBlock(At(8, 5, 2), Blocks.Torch);
            world.SetBlock(At(9, 4, 4), Blocks.Lava);
            world.SetBlock(At(5, 5, 2), Blocks.Air);
            Settle(world);
            Assert.IsTrue(world.IsWater(At(8, 5, 2)));
            Assert.AreEqual(1, world.Drops.All.Count);
            Assert.AreEqual(Blocks.Torch, world.Drops.All[0].Stack.Id);
            Assert.AreEqual(Blocks.Stone, world.GetBlock(At(9, 5, 4)), "on top of the lava");
            Assert.AreEqual(Blocks.Lava, world.GetBlock(At(9, 4, 4)));
        }

        [Test]
        public void Water_IsSavedWhileItFlows()
        {
            VoxelWorld world = Rooms((At(0, 5, 0), At(4, 9, 4)), (At(6, 2, 0), At(9, 9, 4)));
            FillWith(world, At(0, 5, 0), At(4, 8, 4), Blocks.Water);
            world.SetBlock(At(5, 6, 2), Blocks.Air);
            for (int i = 0; i < 12; i++) world.Water.Tick(0.1f);
            Assert.IsTrue(world.Water.IsMoving);
            float before = WaterIn(world, At(0, 0, 0), At(15, 20, 15));

            var looks = new BlockLooks();
            var file = new MemoryStream();
            ChunkCodec.Write(file, world.GetChunk(Vector2Int.zero), looks);
            file.Position = 0;
            var loaded = new VoxelWorld((chunk, coord) =>
            {
                if (coord == Vector2Int.zero) ChunkCodec.Read(file, chunk, looks);
            });
            loaded.GetChunk(Vector2Int.zero);
            for (int y = 0; y < 21; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                Assert.AreEqual(world.Water.AmountAt(At(x, y, z)), loaded.Water.AmountAt(At(x, y, z)));
            Assert.IsTrue(loaded.Water.IsMoving, "and it goes on from there");
            Settle(loaded);
            Settle(world);
            Assert.AreEqual(before, WaterIn(loaded, At(0, 0, 0), At(15, 20, 15)), 0.001f);
            Assert.AreEqual(LevelAt(world, At(0, 5, 0)), LevelAt(loaded, At(0, 5, 0)), 0.01f);
        }

        [Test]
        public void Water_FromOldSavesStartsToFlowAcrossChunks()
        {
            // Saves from before water could flow have no amounts, and lakes that stand open.
            var world = new VoxelWorld((chunk, coord) =>
            {
                for (int y = 0; y < 8; y++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                    chunk[x, y, z] = y < 4 || z == 0 || z == Chunk.Mask || coord.x < 0 || coord.x > 1 ? Blocks.Stone : coord.x == 0 ? Blocks.Water : Blocks.Air;
            });
            world.GetChunk(Vector2Int.zero);
            Assert.IsFalse(world.Water.IsMoving, "there is nothing next to it yet");
            foreach (int x in new[] { -1, 1, 2 }) world.GetChunk(new Vector2Int(x, 0));
            Assert.IsTrue(world.Water.IsMoving);
            Settle(world);
            Assert.AreEqual(4f + 3.875f / 2f, LevelAt(world, At(0, 4, 5)), 0.01f);
            Assert.AreEqual(4f + 3.875f / 2f, LevelAt(world, At(31, 4, 5)), 0.01f);
        }

        [Test]
        public void Water_LightFollowsIt()
        {
            VoxelWorld world = Rooms((At(0, 5, 0), At(9, 20, 9)), (At(11, 5, 0), At(20, 20, 9)));
            FillWith(world, At(0, 5, 0), At(9, 14, 9), Blocks.Water);
            world.Light.Prepare(Vector2Int.zero);
            world.Light.Prepare(Vector2Int.right);
            FillWith(world, At(10, 5, 3), At(10, 9, 5), Blocks.Air);
            Settle(world);
            var fresh = new Lighting(world);
            fresh.Prepare(Vector2Int.zero);
            fresh.Prepare(Vector2Int.right);
            for (int y = 0; y < 24; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 32; x++)
                Assert.AreEqual(fresh.At(At(x, y, z)), world.Light.At(At(x, y, z)), $"{x},{y},{z}");
        }

        [Test]
        public void Water_LakesInNewLandStayAtRest()
        {
            var world = new VoxelWorld(new Landscape(3).Generate);
            for (int z = -6; z <= 6; z++)
            for (int x = -6; x <= 6; x++) world.GetChunk(new Vector2Int(x, z));
            Assert.IsFalse(world.Water.IsMoving);
        }

        [Test]
        public void Water_CanBeBuiltInAndLookedThrough()
        {
            VoxelWorld world = PoolWorld();
            var spot = new Vector3Int(4, 7, 4);
            Assert.AreEqual(5, world.AddCube(spot * CarvedBlock.Size, 2, Blocks.Brick, BlockLooks.Follow, 5));
            Assert.AreEqual(Blocks.Carved, world.GetBlock(spot));
            Assert.AreEqual(5, Total(world, spot, Blocks.Brick));
            Assert.AreEqual(0, Total(world, spot, Blocks.Water), "water never turns into bits");

            Assert.IsTrue(VoxelPhysics.Raycast(world, new Vector3(3.5f, 14f, 3.5f), Vector3.down, 20f, out VoxelHit hit));
            Assert.AreEqual(new Vector3Int(3, 6, 3), hit.Block, "the bottom of the pool");
        }

        [Test]
        public void Water_DepthAndFloating()
        {
            VoxelWorld world = PoolWorld();
            float surface = 9f + ChunkMesher.WaterHeight;
            Assert.AreEqual(1.8f, VoxelPhysics.WaterDepth(world, BodyAt(4.5f, 7f, 4.5f)), 0.001f);
            Assert.AreEqual(0.875f, VoxelPhysics.WaterDepth(world, BodyAt(4.5f, 9f, 4.5f)), 0.001f);
            Assert.AreEqual(0f, VoxelPhysics.WaterDepth(world, BodyAt(4.5f, 10f, 4.5f)));
            Assert.AreEqual(0f, VoxelPhysics.WaterDepth(world, BodyAt(12.5f, 10f, 4.5f)));
            Assert.IsTrue(VoxelPhysics.IsUnderwater(world, new Vector3(4.5f, surface - 0.01f, 4.5f)));
            Assert.IsFalse(VoxelPhysics.IsUnderwater(world, new Vector3(4.5f, surface + 0.01f, 4.5f)));

            world.Drops.Add(new ItemStack(Blocks.Sand, 1), new Vector3(4.5f, 7.2f, 4.5f), Vector3.zero);
            var far = new Bounds(new Vector3(20f, 12f, 4f), Vector3.one);
            for (int i = 0; i < 400; i++) world.Drops.Tick(0.02f, far, new Inventory(1));
            Assert.AreEqual(surface, world.Drops.All[0].Position.y + ItemDrops.Size / 2f, 0.05f, "drops come up and float");
        }

        /// <summary>Moves a body the way the player does, always holding forward (+x). Returns where it ends up.</summary>
        static Bounds Swim(VoxelWorld world, Bounds body, bool up, float forward, float seconds)
        {
            const float gravity = 28f, dt = 0.02f;
            float speed = 0f;
            bool grounded = false, pushing = false;
            for (float time = 0f; time < seconds; time += dt)
            {
                float depth = VoxelPhysics.WaterDepth(world, body);
                bool jumping = up && Swimming.CanJump(depth, grounded, pushing);
                if (jumping) speed = 8.5f;
                if (!Swimming.IsSwimming(depth)) speed -= gravity * dt;
                else if (!jumping) speed = Swimming.Rise(speed, depth, up, false, gravity, dt);
                Vector3 wanted = new Vector3(forward, speed, 0f) * dt, motion = wanted;
                body = VoxelPhysics.MoveWithSteps(world, body, ref motion, grounded ? 0.55f : 0f);
                pushing = motion.x != wanted.x;
                grounded = motion.y != wanted.y && wanted.y < 0f;
                if (motion.y != wanted.y) speed = 0f;
            }
            return body;
        }

        [Test]
        public void Swimming_FloatsSinksAndClimbsOut([Values(0, 1)] int bank)
        {
            VoxelWorld world = PoolWorld();
            for (int z = 2; z < 8 && bank > 0; z++) world.SetBlock(new Vector3Int(8, 10, z), Blocks.Stone);
            Bounds start = BodyAt(4.5f, 7.1f, 4.5f);
            Assert.AreEqual(7f, Swim(world, start, false, 0f, 3f).min.y, 0.01f, "sinks to the bottom");
            float floating = Swim(world, start, true, 0f, 5f).min.y;
            Assert.AreEqual(9f + ChunkMesher.WaterHeight - 0.9f, floating, 0.1f, "floats with the head out");
            Bounds ashore = Swim(world, start, true, 3f, 6f);
            Assert.Greater(ashore.min.x, 8f, "gets over the edge");
            Assert.GreaterOrEqual(ashore.min.y, 10f);
        }

        [Test]
        public void Water_SoundsWhenFallenIntoSwumInAndLeft()
        {
            const float dt = 0.02f, body = 1.8f;
            var sounds = new WaterSounds();
            string Move(float x, float y, float depth, out float volume) => sounds.Next(new Vector3(x, y, 0f) * dt, depth, body, dt, out volume, out _);

            Assert.IsNull(Move(0f, 0f, 1.8f, out _), "no splash for a world that opens under water");
            Assert.AreEqual("water_out", Move(0f, 8f, 0f, out _));
            Assert.IsNull(Move(4f, 0f, 0f, out _));
            Assert.AreEqual("water_splash", Move(0f, -5f, 0.1f, out float small));
            Assert.IsNull(Move(0f, -5f, 0.2f, out _), "only once");
            Assert.IsNull(Move(0f, 5f, 0f, out _), "only the feet were wet");
            Assert.AreEqual("water_splash", Move(0f, -20f, 0.4f, out float big));
            Assert.Greater(big, small);

            int strokes = 0;
            for (int i = 0; i < 250; i++) if (Move(3f, 0f, 0.9f, out _) == "water_swim") strokes++;
            Assert.That(strokes, Is.InRange(6, 7), "15 blocks");
            for (int i = 0; i < 250; i++) Assert.IsNull(Move(0f, i % 2 * 2f - 1f, 0.9f, out _), "floating is silent");

            Move(0f, 8f, 0f, out _);
            Assert.IsNull(Move(4f, -1f, 0.1f, out _), "walking in from a beach");
        }

        [Test]
        public void Drops_SplashOnceWhenTheyFallIn()
        {
            VoxelWorld world = PoolWorld();
            int splashes = 0;
            world.Drops.Splashed += position => splashes++;
            var far = new Bounds(new Vector3(20f, 12f, 4f), Vector3.one);
            world.Drops.Add(new ItemStack(Blocks.Sand, 1), new Vector3(4.5f, 12f, 4.5f), Vector3.zero);
            world.Drops.Add(new ItemStack(Blocks.Log, 1), new Vector3(12.5f, 12f, 4.5f), Vector3.zero);
            for (int i = 0; i < 400; i++) world.Drops.Tick(0.02f, far, new Inventory(1));
            Assert.AreEqual(1, splashes);
        }

        [Test]
        public void Mesher_DrawsWaterOnlyWhereItIsOpen()
        {
            VoxelWorld world = PoolWorld();
            MeshData land = new MeshData(), water = new MeshData();
            ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, land, water);
            Assert.AreEqual(6 * 6 * 4, water.Vertices.Count, "just the surface");
            Assert.IsTrue(water.Vertices.All(vertex => vertex.y == 9f + ChunkMesher.WaterHeight));
            Assert.AreEqual((16 * 16 + 4 * 6 * 3) * 4, land.Vertices.Count(vertex => vertex.y > 0f), "the pool's walls and bottom show");
        }

        [Test]
        public void Terrain_IsDeepWithOneLayerOfBedrock()
        {
            var terrain = new TerrainGenerator(5, new[] { Biome.WoodedHills });
            var world = new VoxelWorld(terrain.Generate);
            for (int x = -40; x < 40; x++)
            {
                int ground = terrain.GroundHeight(x, 7, out _);
                Assert.That(ground, Is.InRange(128, 150));
                Assert.AreEqual(Blocks.Bedrock, world.GetBlock(x, 0, 7));
                for (int y = 1; y <= ground; y++)
                {
                    Assert.IsTrue(world.IsSolid(x, y, 7));
                    Assert.AreNotEqual(Blocks.Bedrock, world.GetBlock(x, y, 7));
                }
            }
            Assert.IsTrue(world.SetBlock(new Vector3Int(3, 383, 7), Blocks.Log));
            Assert.AreEqual(384, world.SurfaceY(3, 7));
            Assert.AreEqual(Blocks.Air, world.GetBlock(4, 383, 7));
        }

        [Test]
        public void Mesher_ShowsHolesInPackedGround()
        {
            var world = new VoxelWorld(new TerrainGenerator(5, Biome.All).Generate);
            var mesh = new MeshData();
            int Faces()
            {
                ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, mesh);
                return mesh.Vertices.Count / 4;
            }

            int before = Faces();
            world.SetBlock(new Vector3Int(7, 50, 7), Blocks.Air);
            Assert.AreEqual(before + 6, Faces(), "inside");
            world.SetBlock(new Vector3Int(-1, 60, 7), Blocks.Air);
            Assert.AreEqual(before + 7, Faces(), "next door");
            world.SetBlock(new Vector3Int(7, 50, 7), Blocks.Stone);
            world.SetBlock(new Vector3Int(-1, 60, 7), Blocks.Stone);
            Assert.AreEqual(before, Faces(), "filled again");
        }

        [Test]
        public void Mesher_LoneBlock_HasSixOutwardFaces()
        {
            var world = new VoxelWorld((chunk, coord) => { });
            world.SetBlock(new Vector3Int(0, 5, 0), Blocks.Grass);
            var mesh = new MeshData();
            ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, mesh);

            Assert.AreEqual(24, mesh.Vertices.Count);
            Assert.AreEqual(36, mesh.Triangles.Count);
            var center = new Vector3(0.5f, 5.5f, 0.5f);
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[i]];
                Vector3 b = mesh.Vertices[mesh.Triangles[i + 1]];
                Vector3 c = mesh.Vertices[mesh.Triangles[i + 2]];
                Vector3 normal = mesh.Normals[mesh.Triangles[i]];
                Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a), normal), 0f);
                Assert.Greater(Vector3.Dot(a - center, normal), 0f);
            }
        }

        [Test]
        public void Mesher_HidesFacesBetweenChunks()
        {
            var world = new VoxelWorld((chunk, coord) => { });
            world.SetBlock(new Vector3Int(15, 5, 0), Blocks.Stone);
            world.SetBlock(new Vector3Int(16, 5, 0), Blocks.Stone);
            var mesh = new MeshData();
            ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, mesh);
            Assert.AreEqual(5 * 4, mesh.Vertices.Count);
        }

        [Test]
        public void Raycast_ReportsBlockAndFace()
        {
            VoxelWorld world = FlatWorld();
            Assert.IsTrue(VoxelPhysics.Raycast(world, new Vector3(-3.5f, 12f, 2.5f), Vector3.down, 5f, out VoxelHit hit));
            Assert.AreEqual(new Vector3Int(-4, 9, 2), hit.Block);
            Assert.AreEqual(Vector3Int.up, hit.Normal);
            Assert.AreEqual(2f, hit.Distance, 1e-4f);

            Assert.IsFalse(VoxelPhysics.Raycast(world, new Vector3(0f, 16f, 0f), Vector3.down, 5f, out _));

            world.SetBlock(new Vector3Int(3, 11, 0), Blocks.Log);
            Assert.IsTrue(VoxelPhysics.Raycast(world, new Vector3(0.5f, 11.5f, 0.5f), Vector3.right, 5f, out hit));
            Assert.AreEqual(new Vector3Int(-1, 0, 0), hit.Normal);
        }

        [Test]
        public void Move_LandsAndStaysOnGround()
        {
            VoxelWorld world = FlatWorld();
            Bounds body = BodyAt(0.5f, 12f, 0.5f);
            for (int i = 0; i < 100; i++)
            {
                var motion = new Vector3(0.05f, -0.4f, 0.03f);
                body = VoxelPhysics.Move(world, body, ref motion);
                Assert.AreEqual(0.05f, motion.x, 1e-6f, "sliding along the ground must not catch");
            }
            Assert.AreEqual(10f, body.min.y, 0.01f);
        }

        [Test]
        public void Move_StopsAtWallsEvenWhenFast()
        {
            VoxelWorld world = FlatWorld();
            world.SetBlock(new Vector3Int(3, 11, 0), Blocks.Stone);
            var motion = new Vector3(8f, 0f, 0f);
            Bounds body = VoxelPhysics.Move(world, BodyAt(0.5f, 10.001f, 0.5f), ref motion);
            Assert.AreEqual(3f, body.max.x, 0.01f);
            Assert.Less(body.max.x, 3f);
        }

        [Test]
        public void Inventory_StacksOverflowsAndEmpties()
        {
            var inventory = new Inventory(2);
            Assert.AreEqual(0, inventory.AddVoxels(Blocks.Dirt, Inventory.MaxStack * CarvedBlock.Volume));
            Assert.AreEqual(0, inventory.AddVoxels(Blocks.Dirt, CarvedBlock.Volume));
            Assert.AreEqual(1, inventory[1].Count);
            var stone = new Dictionary<ushort, int> { { Blocks.Stone, 1 } };
            Assert.IsFalse(inventory.HasRoomFor(stone));
            Assert.AreEqual(4, inventory.AddVoxels(Blocks.Stone, 4));
            Assert.IsTrue(inventory.TakeVoxels(1, CarvedBlock.Volume));
            Assert.IsTrue(inventory[1].IsEmpty);
            Assert.IsFalse(inventory.TakeVoxels(1, 1));
            Assert.IsTrue(inventory.HasRoomFor(stone));
            stone.Add(Blocks.Sand, 1);
            Assert.IsFalse(inventory.HasRoomFor(stone), "two kinds can't share the last slot");
        }

        [Test]
        public void Looks_OneBlockCanDifferFromItsKind()
        {
            VoxelWorld world = FlatWorld();
            var looks = new BlockLooks();
            var spot = new Vector3Int(-5, 12, 3);
            world.SetBlock(spot, Blocks.Stone, BlockLooks.Fixed(2));
            looks.SetCurrent(Blocks.Stone, 5);

            Assert.AreEqual("Cartoon", looks.Resolve(Blocks.Stone, world.GetLook(spot)).Name);
            Assert.AreEqual("Neon", looks.Resolve(Blocks.Stone, world.GetLook(new Vector3Int(0, 9, 0))).Name);

            world.SetBlock(spot, Blocks.Air);
            world.SetBlock(spot, Blocks.Stone);
            Assert.AreEqual(BlockLooks.Follow, world.GetLook(spot), "mining a block must clear its look");
        }

        [Test]
        public void Looks_CustomTilesNeverOverlapAndRunOutSafely()
        {
            var looks = new BlockLooks();
            var used = new HashSet<int>();
            for (int tile = 0; tile < BlockLooks.ItemTile(Blocks.ItemTextures.Count); tile++) used.Add(tile);

            int added = 0;
            for (ushort block = 1; block < Blocks.Count; block++)
            {
                int index;
                while ((index = looks.AddCustom(block, "Mine")) >= 0)
                {
                    BlockLook look = looks.For(block)[index];
                    Assert.IsTrue(used.Add(look.Top) && used.Add(look.Side) && used.Add(look.Bottom));
                    Assert.Less(look.Bottom, ChunkMesher.AtlasTiles * ChunkMesher.AtlasTiles);
                    Assert.AreSame(look, looks.Resolve(block, BlockLooks.Fixed(index)));
                    added++;
                }
            }
            Assert.Greater(added, 150);
        }

        [Test]
        public void Mesher_UsesTheLookOfEachBlock()
        {
            var world = new VoxelWorld((chunk, coord) => { });
            var looks = new BlockLooks();
            world.SetBlock(new Vector3Int(0, 5, 0), Blocks.Grass, BlockLooks.Fixed(3));
            var mesh = new MeshData();
            ChunkMesher.Build(world, looks, Vector2Int.zero, mesh);
            Rect top = ChunkMesher.TileRect(looks.For(Blocks.Grass)[3].Top);
            Assert.AreEqual(top.min, mesh.Uvs[0]);
        }

        static Color32[] Solid(byte value)
        {
            var pixels = new Color32[LookDraft.Size * LookDraft.Size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(value, value, value, 255);
            return pixels;
        }

        [Test]
        public void Draft_LineFillAndUndo()
        {
            var draft = new LookDraft(Solid(1), Solid(2), Solid(3));
            var red = new Color32(255, 0, 0, 255);
            Assert.IsFalse(draft.SameOnAllFaces);

            draft.Remember();
            draft.DrawLine(1, new Vector2Int(5, 0), new Vector2Int(5, 15), red);
            for (int y = 0; y < 16; y++) Assert.AreEqual(red, draft[1, 5, y]);
            Assert.AreEqual(1, draft[0, 5, 5].r, "the other faces stay as they were");

            draft.Remember();
            draft.Fill(1, new Vector2Int(0, 0), red);
            Assert.AreEqual(red, draft[1, 4, 15]);
            Assert.AreEqual(2, draft[1, 6, 0].r, "the line stops the fill");

            draft.Undo();
            Assert.AreEqual(2, draft[1, 0, 0].r);
            draft.Undo();
            Assert.AreEqual(2, draft[1, 5, 5].r);
            draft.Undo();
        }

        [Test]
        public void Draft_SameOnAllFaces()
        {
            var draft = new LookDraft(Solid(7), Solid(7), Solid(7));
            Assert.IsTrue(draft.SameOnAllFaces);
            var blue = new Color32(0, 0, 255, 255);
            draft.DrawLine(0, new Vector2Int(2, 2), new Vector2Int(2, 2), blue);
            Assert.AreEqual(blue, draft[2, 2, 2]);

            draft.SetSameOnAllFaces(false, 0);
            draft.DrawLine(1, new Vector2Int(9, 9), new Vector2Int(9, 9), blue);
            Assert.AreEqual(7, draft[0, 9, 9].r);
            draft.SetSameOnAllFaces(true, 1);
            Assert.AreEqual(blue, draft[0, 9, 9]);
        }

        /// <summary>A world that keeps its changed chunks in memory as if they were files.</summary>
        static VoxelWorld SavedWorld(System.Action<Chunk, Vector2Int> generate, Dictionary<Vector2Int, byte[]> files, BlockLooks looks) => new VoxelWorld((chunk, coord) =>
        {
            if (files.TryGetValue(coord, out byte[] file)) ChunkCodec.Read(new MemoryStream(file), chunk, looks);
            else generate(chunk, coord);
        }, 7);

        static void SaveAll(VoxelWorld world, Dictionary<Vector2Int, byte[]> files, BlockLooks looks)
        {
            foreach (Vector2Int coord in new List<Vector2Int>(world.Unsaved))
            {
                var file = new MemoryStream();
                ChunkCodec.Write(file, world.GetChunk(coord), looks);
                files[coord] = file.ToArray();
                world.MarkSaved(coord);
            }
        }

        static readonly Vector2Int FarAway = new Vector2Int(1000, 0);

        [Test]
        public void Forget_LandComesBackAsItWasLeft()
        {
            var files = new Dictionary<Vector2Int, byte[]>();
            var looks = new BlockLooks();
            LandGenerator land = LandGenerator.Create(LandGenerator.Latest, 7, Biome.All);
            VoxelWorld left = SavedWorld(land.Generate, files, looks), stayed = new VoxelWorld(land.Generate, 7);
            var chest = new Vector3Int(3, 300, 3);
            var chunks = new List<Vector2Int>();
            for (int z = -3; z <= 3; z++)
            for (int x = -3; x <= 3; x++) chunks.Add(new Vector2Int(x, z));
            foreach (VoxelWorld world in new[] { left, stayed })
            {
                foreach (Vector2Int coord in chunks) world.Light.Prepare(coord);
                for (int i = 0; i < 12; i++)
                {
                    // Holes with torches on both sides of borders between chunks, and water that runs off.
                    int x = i * 5 - 30, z = i % 3 * 16 - 17, ground = world.SurfaceY(x, z) - 1;
                    for (int down = 0; down < 6; down++) world.SetBlock(new Vector3Int(x, ground - down, z), Blocks.Air);
                    world.SetBlock(new Vector3Int(x, ground - 5, z), Blocks.Torch);
                    world.SetBlock(new Vector3Int(x + 1, ground + 4, z + 1), i % 2 == 0 ? Blocks.Water : Blocks.Planks, looks.Find(Blocks.Planks, looks.NameOf(Blocks.Planks, 2)));
                }
                world.SetBlock(chest, Blocks.Chest);
                world.GetContainer(chest).Set(4, new ItemStack(Blocks.Iron, 6));
                RunAll(world, 60f);
                Settle(world);
            }

            left.Forget(FarAway, 5, coord => false);
            Assert.IsTrue(left.IsLoaded(Vector2Int.zero), "its changes aren't saved yet");
            Assert.IsFalse(left.IsLoaded(new Vector2Int(-4, -4)));
            SaveAll(left, files, looks);
            foreach (Vector2Int coord in chunks) left.GetChunk(coord);
            left.Forget(Vector2Int.zero, 1, coord => coord == new Vector2Int(2, 2));
            Assert.IsTrue(left.IsLoaded(Vector2Int.zero) && left.IsLoaded(Vector2Int.right), "close enough");
            Assert.IsFalse(left.IsLoaded(new Vector2Int(2, 0)));
            Assert.IsTrue(left.IsLoaded(new Vector2Int(2, 2)), "somebody needs it");

            // Grass goes on growing while nobody is there.
            RunAll(left, 300f);
            RunAll(stayed, 300f);
            foreach (Vector2Int coord in chunks) left.Light.Prepare(coord);
            RunAll(left, 60f);
            RunAll(stayed, 60f);
            Settle(left);
            Settle(stayed);
            var grass = new GrassPatches(7);
            foreach (Vector2Int coord in chunks)
            {
                Chunk a = left.GetChunk(coord), b = stayed.GetChunk(coord);
                // Chunks take turns to grow, and those turns come at other times now.
                grass.Grow(a, coord, left.Growth.Age + 1);
                grass.Grow(b, coord, left.Growth.Age + 1);
                int blocks = 0, others = 0, lights = 0;
                for (int i = 0; i < Chunk.Size * Chunk.Size * Chunk.Height; i++)
                {
                    int x = i & 15, y = i >> 8, z = (i >> 4) & 15;
                    var p = new Vector3Int(coord.x * Chunk.Size + x, y, coord.y * Chunk.Size + z);
                    if (a[x, y, z] != b[x, y, z]) blocks++;
                    if (a.GetLook(x, y, z) != b.GetLook(x, y, z) || a.GetStage(x, y, z) != b.GetStage(x, y, z) || left.Water.AmountAt(p) != stayed.Water.AmountAt(p)) others++;
                    if (left.Light.SkyAt(p) != stayed.Light.SkyAt(p) || left.Light.GlowAt(p) != stayed.Light.GlowAt(p)) lights++;
                }
                Assert.AreEqual((0, 0, 0), (blocks, others, lights), $"Chunk {coord}");
            }
            Assert.AreEqual(6, left.GetContainer(chest)[4].Count);
        }

        [Test]
        public void Forget_KeepsWhatWorksWhileThePlayerIsAway()
        {
            var files = new Dictionary<Vector2Int, byte[]>();
            var looks = new BlockLooks();
            VoxelWorld world = SavedWorld((chunk, coord) => { }, files, looks);
            // The chest at the end is in the next chunk.
            for (int x = 10; x < 16; x++) world.SetBlock(At(x, 12, 5), Blocks.Pipe);
            world.SetBlock(At(9, 12, 5), Blocks.Chest);
            world.SetBlock(At(16, 12, 5), Blocks.Chest);
            world.GetPipe(At(10, 12, 5)).Pulls = 1 << SideToward(Vector3Int.left);
            world.GetContainer(At(9, 12, 5)).Set(0, new ItemStack(Blocks.Sand, 5));
            var alone = At(100, 12, 5);
            Machine furnace = PlaceMachine(world, alone, Blocks.Furnace);
            furnace.Items.Set(Machine.Input, new ItemStack(Blocks.IronOre, 2));
            furnace.Items.Set(Machine.Fuel, new ItemStack(Blocks.Coal, 1));

            for (float time = 0f; time < 20f; time += 0.05f)
            {
                world.Tick(0.05f);
                SaveAll(world, files, looks);
                world.Forget(FarAway, 5, coord => false);
                Assert.IsTrue(world.IsLoaded(Vector2Int.zero) && world.IsLoaded(Vector2Int.right), "pipes and the chests next to them");
                if (time < 7f) Assert.IsTrue(world.IsLoaded(VoxelWorld.ChunkOf(alone.x, alone.z)), "it isn't done yet");
            }
            Assert.AreEqual(5, world.GetContainer(At(16, 12, 5))[0].Count);
            Assert.IsFalse(world.IsLoaded(VoxelWorld.ChunkOf(alone.x, alone.z)), "nothing left to do");
            Assert.AreEqual(2, world.GetMachine(alone).Items[Machine.Output].Count, "as it was saved");
        }

        static string TemporaryFolder() => Path.Combine(Path.GetTempPath(), "MinerBuilderTests", System.Guid.NewGuid().ToString("N"));

        [Test]
        public void Save_EditedWorldComesBackTheSame()
        {
            string path = TemporaryFolder();
            try
            {
                LandGenerator terrain = LandGenerator.Create(LandGenerator.Latest, 9, Biome.All);
                var looks = new BlockLooks();
                looks.AddCustom(Blocks.Log, "Mine");
                var folder = new WorldFolder(path, looks);
                var world = new VoxelWorld(terrain.Generate);
                world.SetBlock(new Vector3Int(-1, 40, -1), Blocks.Log, looks.Find(Blocks.Log, "Mine"));
                world.SetBlock(new Vector3Int(20, 5, 3), Blocks.Air);
                Assert.AreEqual(2, world.Unsaved.Count, "reading neighbours must not mark them");
                foreach (Vector2Int coord in new List<Vector2Int>(world.Unsaved))
                {
                    folder.SaveChunk(coord, world.GetChunk(coord));
                    folder.SaveChunk(coord, world.GetChunk(coord));
                    world.MarkSaved(coord);
                }
                Assert.AreEqual(0, world.Unsaved.Count);

                // Another run, where the player has drawn more looks and "Mine" sits elsewhere in the list.
                var laterLooks = new BlockLooks();
                laterLooks.AddCustom(Blocks.Log, "Earlier in the alphabet");
                laterLooks.AddCustom(Blocks.Log, "Mine");
                var laterFolder = new WorldFolder(path, laterLooks);
                var later = new VoxelWorld((chunk, coord) =>
                {
                    if (!laterFolder.TryLoadChunk(coord, chunk, terrain.Generate)) terrain.Generate(chunk, coord);
                });

                for (int x = -20; x < 36; x++)
                for (int y = 0; y < Chunk.Height; y++)
                for (int z = -4; z < 6; z++)
                    Assert.AreEqual(world.GetBlock(x, y, z), later.GetBlock(x, y, z));
                byte look = later.GetLook(new Vector3Int(-1, 40, -1));
                Assert.AreEqual("Mine", laterLooks.Resolve(Blocks.Log, look).Name);

                // And one where that look was deleted.
                var fewerLooks = new BlockLooks();
                var chunkWithout = new Chunk();
                Assert.IsTrue(new WorldFolder(path, fewerLooks).TryLoadChunk(new Vector2Int(-1, -1), chunkWithout, terrain.Generate));
                Assert.AreEqual(Blocks.Log, chunkWithout[15, 40, 15]);
                Assert.AreEqual(BlockLooks.Follow, chunkWithout.GetLook(15, 40, 15));
            }
            finally
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
        }

        [Test]
        public void Save_FromA64BlockTallWorldMovesUp()
        {
            // A version 6 chunk: bedrock, stone up to y = 9 and a chest with 7 logs on top at (2, 10, 3).
            const int chest = 10 * 256 + 3 * 16 + 2;
            var stream = new MemoryStream();
            stream.WriteByte(6);
            using (var packed = new System.IO.Compression.DeflateStream(stream, System.IO.Compression.CompressionMode.Compress, true))
            using (var writer = new BinaryWriter(packed))
            {
                var names = new[] { "Air", "Bedrock", "Stone", "Chest" };
                writer.Write((ushort)names.Length);
                foreach (string name in names)
                {
                    writer.Write(name);
                    writer.Write("");
                }
                for (int i = 0; i < 64 * 256; i++) writer.Write((ushort)(i < 256 ? 1 : i < 2560 ? 2 : i == chest ? 3 : 0));
                writer.Write(0);
                writer.Write(1);
                writer.Write(chest);
                writer.Write((byte)27);
                for (int i = 0; i < 27; i++) (i == 5 ? new ItemStack(Blocks.Log, 7) : default).Write(writer);
                writer.Write(0);
                writer.Write(0);
            }

            const int up = TerrainGenerator.AddedDepth;
            var looks = new BlockLooks();
            var chunk = new Chunk();
            stream.Position = 0;
            ChunkCodec.Read(stream, chunk, looks, fresh => new TerrainGenerator(5, Biome.All).Generate(fresh, Vector2Int.zero));

            void Check(Chunk c)
            {
                Assert.AreEqual(Blocks.Bedrock, c[2, 0, 3]);
                for (int y = 1; y <= up; y++) Assert.That(c[2, y, 3], Is.EqualTo(Blocks.Stone).Or.EqualTo(Blocks.CoalOre).Or.EqualTo(Blocks.IronOre));
                for (int y = 1; y < 10; y++) Assert.AreEqual(Blocks.Stone, c[2, y + up, 3]);
                Assert.AreEqual(Blocks.Chest, c[2, 10 + up, 3]);
                Assert.AreEqual(7, c.GetContainer(2, 10 + up, 3)[5].Count);
                for (int y = 11 + up; y < Chunk.Height; y++) Assert.AreEqual(Blocks.Air, c[2, y, 3], "the saved air wins over generated ground");
            }

            Check(chunk);
            var saved = new MemoryStream();
            ChunkCodec.Write(saved, chunk, looks);
            saved.Position = 0;
            var again = new Chunk();
            ChunkCodec.Read(saved, again, looks);
            Check(again);
        }

        [Test]
        public void Save_StateComesBackAndSurvivesDamage()
        {
            string path = TemporaryFolder();
            try
            {
                var looks = new BlockLooks();
                var folder = new WorldFolder(path, looks);
                Assert.IsNull(folder.LoadState(), "a new world has no state");

                var state = new WorldState
                {
                    Seed = -77, HasPlayer = true, Position = new Vector3(1.5f, 20f, -3f), Yaw = 90f, Pitch = -10f, Health = 13, Age = 1234.5, SelectedSlot = 4,
                    Items = new[] { default, new ItemStack { Id = Blocks.IronOre, Voxels = 12 * CarvedBlock.Volume + 7 } },
                };
                state.PlacingLooks[Blocks.Sand] = BlockLooks.Fixed(5);
                state.Drops.Add((new ItemStack { Id = Blocks.IronAxe, Voxels = 160 }, new Vector3(-2.5f, 9f, 40f)));
                folder.SaveState(state);
                folder.SaveState(state);

                WorldState loaded = folder.LoadState();
                Assert.AreEqual(-77, loaded.Seed);
                Assert.IsTrue(loaded.HasPlayer);
                Assert.AreEqual(state.Position, loaded.Position);
                Assert.AreEqual(90f, loaded.Yaw);
                Assert.AreEqual(-10f, loaded.Pitch);
                Assert.AreEqual(13, loaded.Health);
                Assert.AreEqual(1234.5, loaded.Age);
                Assert.AreEqual(4, loaded.SelectedSlot);
                Assert.IsTrue(loaded.Items[0].IsEmpty);
                Assert.AreEqual(Blocks.IronOre, loaded.Items[1].Id);
                Assert.AreEqual(12, loaded.Items[1].Count);
                Assert.AreEqual(3, loaded.Items.Length, "an old pile with part of a block comes back as blocks and bits");
                Assert.AreEqual(Blocks.Get(Blocks.IronOre).Bits, loaded.Items[2].Id);
                Assert.AreEqual(7, loaded.Items[2].Count);
                Assert.AreEqual(BlockLooks.Fixed(5), loaded.PlacingLooks[Blocks.Sand]);
                Assert.AreEqual(1, loaded.Drops.Count);
                Assert.AreEqual(10, loaded.Drops[0].Stack.UsesLeft);
                Assert.AreEqual(state.Drops[0].Position, loaded.Drops[0].Position);

                Assert.AreEqual(LandGenerator.Latest, loaded.Land);

                string file = Path.Combine(path, "world.dat");
                byte[] whole = File.ReadAllBytes(file);

                byte[] old = (byte[])whole.Clone();
                old[0] = 5;
                WorldState before = WorldState.Read(new BinaryReader(new MemoryStream(old)), looks);
                Assert.AreEqual(LandGenerator.Biomes, before.Land, "worlds from before regions keep their land");
                Assert.AreEqual(state.Position, before.Position);
                Assert.AreEqual(Health.Most, before.Health);
                old[0] = 3;
                WorldState moved = WorldState.Read(new BinaryReader(new MemoryStream(old)), looks);
                Vector3 up = Vector3.up * TerrainGenerator.AddedDepth;
                Assert.AreEqual(state.Position + up, moved.Position, "worlds from before they got taller move up");
                Assert.AreEqual(state.Drops[0].Position + up, moved.Drops[0].Position);

                System.Array.Resize(ref whole, 20);
                File.WriteAllBytes(file, whole);
                Assert.AreEqual(-77, folder.LoadState().Seed, "a damaged file falls back to the backup");

                File.WriteAllBytes(file + ".bak", new byte[] { 200 });
                AssertFileProblem(() => folder.LoadState());
            }
            finally
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
        }

        [Test]
        public void Save_WorldKeepsTheBiomesItStartedWith()
        {
            var looks = new BlockLooks();
            var stream = new MemoryStream();
            var gone = new Biome { Name = "No longer in the game" };
            new WorldState { Biomes = new[] { gone, Biome.WoodedHills } }.Write(new BinaryWriter(stream), looks);
            byte[] saved = stream.ToArray();
            WorldState loaded = WorldState.Read(new BinaryReader(new MemoryStream(saved)), looks);
            CollectionAssert.AreEqual(new[] { Biome.WoodedHills }, loaded.Biomes);

            // One kind of version 4 had biomes but wasn't moved up yet.
            saved[0] = 4;
            loaded = WorldState.Read(new BinaryReader(new MemoryStream(saved)), looks);
            CollectionAssert.AreEqual(new[] { Biome.WoodedHills }, loaded.Biomes);
            Assert.AreEqual(Vector3.up * TerrainGenerator.AddedDepth, loaded.Position);

            // The other kind was moved up and ended before the biomes.
            // With the land, the age and what villagers have run out of after them.
            int biomeBytes = 4 + 1 + 1 + gone.Name.Length + 1 + Biome.WoodedHills.Name.Length + 1 + 8 + 12;
            System.Array.Resize(ref saved, saved.Length - biomeBytes);
            loaded = WorldState.Read(new BinaryReader(new MemoryStream(saved)), looks);
            CollectionAssert.AreEqual(new[] { Biome.WoodedHills }, loaded.Biomes);
            Assert.AreEqual(Vector3.zero, loaded.Position);
        }

        [Test]
        public void Save_DamagedChunkIsReportedAndKept()
        {
            string path = TemporaryFolder();
            try
            {
                var folder = new WorldFolder(path, new BlockLooks());
                var chunk = new Chunk();
                chunk[1, 2, 3] = Blocks.Stone;
                folder.SaveChunk(Vector2Int.zero, chunk);
                string file = Directory.GetFiles(path, "*.chunk", SearchOption.AllDirectories)[0];
                byte[] whole = File.ReadAllBytes(file);

                foreach (int length in new[] { 0, 1, 5, whole.Length / 2 })
                {
                    var part = (byte[])whole.Clone();
                    System.Array.Resize(ref part, length);
                    File.WriteAllBytes(file, part);
                    var target = new Chunk();
                    AssertFileProblem(() => folder.TryLoadChunk(Vector2Int.zero, target, (fresh, coord) => { }));
                    Assert.AreEqual(Blocks.Air, target[1, 2, 3], "a failed read must not leave half a chunk");
                }

                folder.SetAsideChunk(Vector2Int.zero);
                Assert.IsTrue(File.Exists(file + ".damaged"));
                AssertFileProblem(() => folder.LoadState());
            }
            finally
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
        }

        [Test]
        public void WorldNames_OnlyAllowWhatEverySystemCanStore()
        {
            var taken = new[] { "World 1", "world 2", "Base" };
            foreach (string good in new[] { "World 4", "My  base!", "Ünï", "v1.2", "Console", new string('a', WorldNames.MaxLength) })
                Assert.AreEqual("", WorldNames.Problem(WorldNames.Clean(good), taken), good);
            foreach (string bad in new[] { "", "   ", " .. ", "base", " Base ", "a/b", "a\\b", "a:b", "a\nb", "con", "NUL.txt", "..\\up", new string('a', WorldNames.MaxLength + 1) })
                Assert.AreNotEqual("", WorldNames.Problem(WorldNames.Clean(bad), taken), bad);

            Assert.AreEqual("a b", WorldNames.Clean(" .a b. . "));
            Assert.AreEqual("World 3", WorldNames.Free(taken));
            Assert.AreEqual("World 1", WorldNames.Free(new string[0]));
        }

        static void AssertFileProblem(System.Action action)
        {
            try
            {
                action();
            }
            catch (System.Exception e)
            {
                Assert.IsTrue(WorldFolder.IsFileProblem(e), e.ToString());
                return;
            }
            Assert.Fail("Expected an error.");
        }

        static int Total(VoxelWorld world, Vector3Int block, ushort id)
        {
            var counts = new Dictionary<ushort, int>();
            world.CountVoxels(block, counts);
            return counts.TryGetValue(id, out int total) ? total : 0;
        }

        static List<Vector3Int> Select(VoxelWorld world, ChiselShape shape, int size, Vector3Int target, Vector3Int inward, Vector3Int end = default)
        {
            var found = new List<Vector3Int>();
            ChiselMode.Find(shape, size).Select(world, target, inward, end, found);
            CollectionAssert.AllItemsAreUnique(found);
            return found;
        }

        // A stone block in open air, with its lowest voxel at the corner.
        static VoxelWorld StoneInAir(out Vector3Int block, out Vector3Int corner)
        {
            VoxelWorld world = FlatWorld();
            block = new Vector3Int(-2, 30, 5);
            corner = block * CarvedBlock.Size;
            world.SetBlock(block, Blocks.Stone);
            return world;
        }

        [Test]
        public void Modes_HaveTheRightSizes()
        {
            VoxelWorld world = StoneInAir(out _, out Vector3Int corner);
            Vector3Int top = corner + new Vector3Int(7, 15, 9), above = top + Vector3Int.up;
            void Check(ChiselShape shape, int size, int cut, int filled)
            {
                Assert.AreEqual(cut, Select(world, shape, size, top, Vector3Int.down).Count, $"cut {shape} {size}");
                Assert.AreEqual(filled, Select(world, shape, size, above, Vector3Int.up).Count, $"fill {shape} {size}");
            }
            foreach (int n in new[] { 1, 2, 4, 8 })
            {
                Check(ChiselShape.Cube, n, n * n * n, n * n * n);
                Check(ChiselShape.Line, n, n * n * 16, n * n * 16);
                Check(ChiselShape.Plane, n, 256 * n, 256 * n);
                Check(ChiselShape.ConnectedPlane, n, 256 * n, 256 * n);
                Check(ChiselShape.Extrude, n, 256 * n, 256 * n);
            }
            foreach (int n in new[] { 2, 4, 8, 16 }) Check(ChiselShape.AlignedCube, n, n * n * n, n * n * n);
            Check(ChiselShape.Sphere, 4, 32, 32);
            Assert.AreEqual(ChiselMode.All.Count, ChiselMode.All.Select(mode => mode.Name).Distinct().Count());
            Assert.IsNotNull(ChiselMode.Default);
        }

        [Test]
        public void Modes_StartAtTheFaceThatWasHit()
        {
            VoxelWorld world = StoneInAir(out _, out Vector3Int corner);
            Vector3Int side = corner + new Vector3Int(0, 8, 8);
            foreach (ChiselShape shape in new[] { ChiselShape.Cube, ChiselShape.Line, ChiselShape.Plane })
            {
                List<Vector3Int> cut = Select(world, shape, 4, side, Vector3Int.right);
                Assert.AreEqual(corner.x, cut.Min(voxel => voxel.x), $"{shape}");
                Assert.IsTrue(cut.All(voxel => world.GetVoxel(voxel) == Blocks.Stone), $"{shape} cuts only stone");
                List<Vector3Int> filled = Select(world, shape, 4, side + Vector3Int.left, Vector3Int.left);
                Assert.AreEqual(corner.x - 1, filled.Max(voxel => voxel.x), $"{shape}");
            }
            List<Vector3Int> ball = Select(world, ChiselShape.Sphere, 8, side, Vector3Int.right);
            Assert.AreEqual(ball.Count / 2, ball.Count(voxel => world.GetVoxel(voxel) == Blocks.Stone), "half of a ball is inside");
        }

        [Test]
        public void Modes_StopAtWhatIsInTheWay()
        {
            VoxelWorld world = StoneInAir(out Vector3Int block, out Vector3Int corner);
            world.RemoveCube(corner, 16);
            world.AddCube(corner, 1, Blocks.Stone, 0, 1);
            world.AddCube(corner + new Vector3Int(0, 10, 0), 1, Blocks.Sand, 0, 1);
            Assert.AreEqual(9, Select(world, ChiselShape.Line, 1, corner + Vector3Int.up, Vector3Int.up).Count, "a line stops at the sand");
            Assert.AreEqual(16, Select(world, ChiselShape.Line, 1, corner, Vector3Int.up).Count, "a cut goes on to the edge");

            // Planes stay in their block, even close to its far side.
            Assert.AreEqual(256 * 3, Select(world, ChiselShape.Plane, 8, corner + new Vector3Int(5, 13, 5), Vector3Int.up).Count);
        }

        [Test]
        public void Modes_TellConnectedPartsApart()
        {
            VoxelWorld world = StoneInAir(out Vector3Int block, out Vector3Int corner);
            // A sand wall two voxels thick splits the top layer, and a stone stub stands on one half.
            world.RemoveVoxels(Select(world, ChiselShape.DrawnBox, 0, corner + new Vector3Int(6, 15, 0), Vector3Int.down, corner + new Vector3Int(7, 15, 15)), new Dictionary<ushort, int>());
            world.AddCube(corner, 16, Blocks.Sand, 0, 9999);
            world.AddCube(corner + new Vector3Int(0, 16, 0), 4, Blocks.Stone, 0, 9999);

            Vector3Int left = corner + new Vector3Int(5, 15, 8);
            Assert.AreEqual(6 * 16, Select(world, ChiselShape.ConnectedPlane, 1, left, Vector3Int.down).Count, "up to the sand, under the stub too");
            Assert.AreEqual(6 * 16 - 16, Select(world, ChiselShape.Extrude, 1, left, Vector3Int.down).Count, "only the open surface");
            Assert.AreEqual(2 * (6 * 16 - 16), Select(world, ChiselShape.Extrude, 2, left + Vector3Int.up, Vector3Int.up).Count, "builds on that surface");
            Assert.AreEqual(256 - 16, Select(world, ChiselShape.ConnectedPlane, 1, left + Vector3Int.up, Vector3Int.up).Count, "fills all the open space around the stub");
            Assert.AreEqual(2 * 16, Select(world, ChiselShape.ConnectedPlane, 8, corner + new Vector3Int(6, 15, 3), Vector3Int.down).Count, "sand is only one deep");
            Assert.AreEqual(2 * 16, Select(world, ChiselShape.Replace, 0, corner + new Vector3Int(6, 15, 3), Vector3Int.down).Count);
        }

        [Test]
        public void Modes_DrawBetweenTwoPoints()
        {
            VoxelWorld world = FlatWorld();
            Vector3Int from = new Vector3Int(-5, 500, 3), to = from + new Vector3Int(-9, 4, 2);
            Assert.AreEqual(10 * 5 * 3, Select(world, ChiselShape.DrawnBox, 0, from, Vector3Int.up, to).Count);

            List<Vector3Int> line = Select(world, ChiselShape.DrawnLine, 0, from, Vector3Int.up, to);
            Assert.AreEqual(10, line.Count);
            Assert.AreEqual(from, line[0]);
            Assert.AreEqual(to, line[9]);
            for (int i = 1; i < line.Count; i++) Assert.LessOrEqual((line[i] - line[i - 1]).sqrMagnitude, 3, "no gaps");
            Assert.AreEqual(1, Select(world, ChiselShape.DrawnLine, 0, from, Vector3Int.up, from).Count);

            // Starting on the ground makes an upright wall, on the side of something a flat one.
            Assert.AreEqual(12 * 3 * 5, Select(world, ChiselShape.DrawnWall, 3, from, Vector3Int.up, from + new Vector3Int(9, 4, 0)).Count);
            Assert.AreEqual(12 * 3 * 2, Select(world, ChiselShape.DrawnWall, 3, from, Vector3Int.forward, from + new Vector3Int(9, 0, 1)).Count);
            Assert.AreEqual(ChiselMode.MaxDrawn, Select(world, ChiselShape.DrawnLine, 0, from, Vector3Int.up, from + Vector3Int.right * 999).Count, "a longest length");
        }

        [Test]
        public void Chiselling_CrossesBlocksButLeavesChestsAlone()
        {
            VoxelWorld world = StoneInAir(out Vector3Int block, out Vector3Int corner);
            world.SetBlock(block + Vector3Int.right, Blocks.Dirt);
            world.SetBlock(block + Vector3Int.up, Blocks.Chest);
            List<Vector3Int> ball = Select(world, ChiselShape.Sphere, 16, corner + new Vector3Int(15, 15, 0), Vector3Int.forward);
            var counts = new Dictionary<ushort, int>();
            Assert.AreEqual(2, world.RemoveVoxels(ball, counts), "two blocks were cut");
            Assert.AreEqual(Blocks.Chest, world.GetBlock(block + Vector3Int.up));
            CollectionAssert.AreEquivalent(new[] { Blocks.Stone, Blocks.Dirt }, counts.Keys);
            Assert.AreEqual(CarvedBlock.Volume - counts[Blocks.Stone], Total(world, block, Blocks.Stone));

            world.SetBlock(Vector3Int.zero, Blocks.Bedrock);
            Assert.AreEqual(0, world.RemoveVoxels(new[] { new Vector3Int(0, -5, 0), new Vector3Int(0, 0, 0) }, counts), "bedrock and below");
            Assert.AreEqual(0, world.AddVoxels(new[] { new Vector3Int(0, Chunk.Height * 16, 0) }, Blocks.Stone, 0, 9), "above the world");
        }

        [Test]
        public void Outline_FollowsTheShape()
        {
            int Bars(params Vector3Int[] voxels)
            {
                var mesh = new MeshData();
                VoxelOutline.Add(mesh, voxels.ToList(), Vector3Int.zero, 0.01f);
                return mesh.Vertices.Count / 24;
            }
            Assert.AreEqual(0, Bars());
            Assert.AreEqual(12, Bars(Vector3Int.zero));
            Assert.AreEqual(12, Bars(Vector3Int.zero, Vector3Int.right), "one box");
            Assert.AreEqual(18, Bars(Vector3Int.zero, Vector3Int.right, Vector3Int.up), "an L has 18 edges");
            Assert.AreEqual(24, Bars(Vector3Int.zero, Vector3Int.right * 2), "two cubes");

            var box = new MeshData();
            VoxelOutline.Add(box, new List<Vector3Int> { new Vector3Int(16, 32, -16) }, new Vector3Int(1, 2, 0), 0f);
            Assert.AreEqual(new Vector3(0f, 0f, -1f), box.Vertices.Aggregate(Vector3.Min));
            Assert.AreEqual(new Vector3(0.0625f, 0.0625f, -0.9375f), box.Vertices.Aggregate(Vector3.Max));
        }

        [Test]
        public void Carve_RemoveAndRefillGivesTheSameBlockBack()
        {
            VoxelWorld world = FlatWorld();
            var spot = new Vector3Int(-3, 12, -20);
            world.SetBlock(spot, Blocks.Log, 4);
            Vector3Int corner = spot * CarvedBlock.Size;

            world.RemoveCube(corner + new Vector3Int(8, 8, 0), 8);
            Assert.AreEqual(Blocks.Carved, world.GetBlock(spot));
            Assert.AreEqual(CarvedBlock.Volume - 512, Total(world, spot, Blocks.Log));

            Assert.AreEqual(100, world.AddCube(corner, 16, Blocks.Log, 4, 100), "no more than it was given");
            Assert.AreEqual(412, world.AddCube(corner, 16, Blocks.Log, 4, 9999), "only the holes");
            Assert.AreEqual(Blocks.Log, world.GetBlock(spot), "a full block is a plain block again");
            Assert.AreEqual(4, world.GetLook(spot));
            Assert.IsNull(world.GetCarved(spot));

            world.RemoveCube(corner, 16);
            Assert.AreEqual(Blocks.Air, world.GetBlock(spot));
            Assert.AreEqual(1, world.AddCube(corner, 1, Blocks.Sand, BlockLooks.Follow, 1), "voxels can start in open space");
            world.SetBlock(spot, Blocks.Air);
            Assert.IsNull(world.GetCarved(spot));
        }

        [Test]
        public void Carve_LookChangesOneKindAndMergesIt()
        {
            VoxelWorld world = FlatWorld();
            var spot = new Vector3Int(2, 12, 2);
            Vector3Int corner = spot * CarvedBlock.Size;
            world.AddCube(corner, 8, Blocks.Stone, 1, 9999);
            world.AddCube(corner + new Vector3Int(8, 0, 0), 8, Blocks.Stone, 2, 9999);
            world.AddCube(corner + new Vector3Int(0, 0, 8), 8, Blocks.Sand, 2, 9999);
            world.SetLook(spot, Blocks.Stone, 5);
            CarvedBlock carved = world.GetCarved(spot);
            Assert.AreEqual(5, carved.GetLook(0, 0, 0));
            Assert.AreEqual(5, carved.GetLook(15, 0, 0));
            Assert.AreEqual(2, carved.GetLook(0, 0, 15));

            world.SetLook(spot, Blocks.Sand, 5);
            world.RemoveCube(corner + new Vector3Int(0, 0, 8), 8);
            world.AddCube(corner, 16, Blocks.Stone, 5, 9999);
            Assert.AreEqual(Blocks.Stone, world.GetBlock(spot));
        }

        [Test]
        public void Carve_RaycastGoesThroughHoles()
        {
            VoxelWorld world = FlatWorld();
            var spot = new Vector3Int(-3, 12, 0);
            world.SetBlock(spot, Blocks.Stone);
            Vector3Int corner = spot * CarvedBlock.Size;
            var from = new Vector3(-5f, 12.28f, 0.53f);

            Assert.IsTrue(VoxelPhysics.Raycast(world, from, Vector3.right, 9f, out VoxelHit hit));
            Assert.AreEqual(corner + new Vector3Int(0, 4, 8), hit.Voxel);
            Assert.AreEqual(2f, hit.Distance, 1e-4f);

            for (int x = 0; x < 16; x++)
            {
                world.RemoveCube(hit.Voxel, 1);
                bool found = VoxelPhysics.Raycast(world, from, Vector3.right, 9f, out hit);
                Assert.AreEqual(x < 15, found, "the last cut opens a hole right through");
                if (!found) break;
                Assert.AreEqual(corner + new Vector3Int(x + 1, 4, 8), hit.Voxel);
                Assert.AreEqual(Vector3Int.left, hit.Normal);
                Assert.AreEqual(2f + (x + 1) / 16f, hit.Distance, 1e-4f);
                Assert.AreEqual(Blocks.Stone, hit.Id);
            }
        }

        [Test]
        public void Carve_RaycastMatchesSmallSteps()
        {
            VoxelWorld world = FlatWorld();
            var random = new System.Random(5);
            var spot = new Vector3Int(0, 12, 0);
            world.SetBlock(spot, Blocks.Stone);
            for (int i = 0; i < 300; i++) world.RemoveCube(new Vector3Int(random.Next(8) * 2, 192 + random.Next(8) * 2, random.Next(8) * 2), 2);
            CarvedBlock carved = world.GetCarved(spot);

            for (int i = 0; i < 400; i++)
            {
                Vector3 Point(float size) => new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * size;
                Vector3 from = new Vector3(0.5f, 12.5f, 0.5f) + Point(1f).normalized * 1.4f;
                Vector3 direction = (new Vector3(0.5f, 12.5f, 0.5f) + Point(0.8f) - from).normalized;
                bool found = VoxelPhysics.Raycast(world, from, direction, 1.9f, out VoxelHit hit);

                // Walk the same line in tiny steps. It may clip past a corner, but can't hit anything sooner.
                float limit = found ? hit.Distance : 1.9f;
                for (float t = 0f; t < limit - 0.001f; t += 0.002f)
                {
                    Vector3 p = (from + direction * t - spot) * 16f;
                    Vector3Int cell = Vector3Int.FloorToInt(p);
                    if (((cell.x | cell.y | cell.z) & ~15) == 0) Assert.IsFalse(carved.IsSolid(cell.x, cell.y, cell.z));
                }
                if (!found || hit.Block != spot) continue;
                Vector3Int local = hit.Voxel - spot * 16;
                Assert.IsTrue(carved.IsSolid(local.x, local.y, local.z));
                Vector3 inside = (from + direction * hit.Distance - spot) * 16f - (Vector3)hit.Normal * 0.5f;
                for (int axis = 0; axis < 3; axis++) Assert.AreEqual(local[axis] + 0.5f, inside[axis], 0.51f);
            }
        }

        [Test]
        public void Carve_WalkUpLowStepsButNotWholeBlocks()
        {
            VoxelWorld world = FlatWorld();
            for (int z = 0; z < 2; z++)
            {
                // Half a block, then a whole one, then a wall two higher.
                Vector3Int low = new Vector3Int(3, 10, z) * 16;
                for (int part = 0; part < 4; part++) world.AddCube(low + new Vector3Int(part % 2 * 8, 0, part / 2 * 8), 8, Blocks.Stone, 0, 9999);
                world.SetBlock(new Vector3Int(4, 10, z), Blocks.Stone);
                for (int y = 10; y < 13; y++) world.SetBlock(new Vector3Int(5, y, z), Blocks.Stone);
            }

            Bounds body = BodyAt(1.5f, 10.001f, 0.8f);
            for (int i = 0; i < 200; i++)
            {
                var motion = new Vector3(0.05f, -0.01f, 0f);
                body = VoxelPhysics.MoveWithSteps(world, body, ref motion, 0.55f);
                Assert.IsTrue(VoxelPhysics.IsFree(world, body));
            }
            Assert.AreEqual(11f, body.min.y, 0.02f);
            Assert.AreEqual(5f, body.max.x, 0.02f);

            body = BodyAt(3.5f, 11f, 0.8f);
            var drop = new Vector3(0f, -3f, 0f);
            body = VoxelPhysics.Move(world, body, ref drop);
            Assert.AreEqual(10.5f, body.min.y, 0.01f, "stands on the half block");
        }

        [Test]
        public void Carve_MeshCoversExactlyTheOpenFaces()
        {
            var world = new VoxelWorld((chunk, coord) => { });
            var random = new System.Random(3);
            var spot = new Vector3Int(4, 7, 4);
            ushort[] kinds = { Blocks.Air, Blocks.Stone, Blocks.Sand };
            for (int y = 0; y < 16; y += 2)
            for (int z = 0; z < 16; z += 2)
            for (int x = 0; x < 16; x += 2)
            {
                ushort kind = kinds[random.Next(3)];
                if (kind != Blocks.Air) world.AddCube(spot * 16 + new Vector3Int(x, y, z), 2, kind, BlockLooks.Follow, 8);
            }

            CarvedBlock carved = world.GetCarved(spot);
            var directions = new[] { Vector3Int.up, Vector3Int.down, Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
            int open = 0;
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
            {
                if (!carved.IsSolid(x, y, z)) continue;
                foreach (Vector3Int d in directions)
                {
                    int nx = x + d.x, ny = y + d.y, nz = z + d.z;
                    if (((nx | ny | nz) & ~15) != 0 || !carved.IsSolid(nx, ny, nz)) open++;
                }
            }

            var looks = new BlockLooks();
            var mesh = new MeshData();
            ChunkMesher.Build(world, looks, Vector2Int.zero, mesh);
            float area = 0f;
            for (int i = 0; i < mesh.Vertices.Count; i += 4)
            {
                Vector3 a = mesh.Vertices[i], up = mesh.Vertices[i + 1] - a, right = mesh.Vertices[i + 3] - a, normal = mesh.Normals[i];
                area += up.magnitude * right.magnitude * 256f;
                Assert.AreEqual(1f, Vector3.Dot(Vector3.Cross(up.normalized, right.normalized), normal), 1e-4f, "faces point out");

                // Just inside the face is a voxel of the kind whose texture it shows. Just outside is open.
                Vector3 middle = (a + (up + right).normalized * 0.01f - spot) * 16f;
                Vector3Int inside = Vector3Int.FloorToInt(middle - normal * 0.5f), outside = Vector3Int.FloorToInt(middle + normal * 0.5f);
                Assert.IsTrue(carved.IsSolid(inside.x, inside.y, inside.z));
                if (((outside.x | outside.y | outside.z) & ~15) == 0) Assert.IsFalse(carved.IsSolid(outside.x, outside.y, outside.z));
                BlockLook look = looks.Resolve(carved.GetBlock(inside.x, inside.y, inside.z), BlockLooks.Follow);
                Rect tile = ChunkMesher.TileRect(normal.y > 0f ? look.Top : normal.y < 0f ? look.Bottom : look.Side);
                Assert.IsTrue(tile.Contains((mesh.Uvs[i] + mesh.Uvs[i + 2]) / 2f));
            }
            Assert.AreEqual(open, area, open * 1e-3f);
        }

        [Test]
        public void Carve_MeshHidesFacesOnlyBehindFullSides()
        {
            var world = new VoxelWorld((chunk, coord) => { });
            var mesh = new MeshData();
            world.SetBlock(new Vector3Int(15, 5, 0), Blocks.Stone);
            world.SetBlock(new Vector3Int(16, 5, 0), Blocks.Stone);
            // Cut a notch in the far top edge. The side that touches the other block stays whole.
            world.RemoveCube(new Vector3Int(16 * 16 + 8, 5 * 16 + 8, 0), 8);
            ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, mesh);
            Assert.AreEqual(5 * 4, mesh.Vertices.Count);

            world.RemoveCube(new Vector3Int(16 * 16, 5 * 16, 0), 1);
            ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, mesh);
            Assert.AreEqual(6 * 4, mesh.Vertices.Count, "a hole shows the block behind it");
        }

        [Test]
        public void Carve_SurvivesSavingAndLostLooks()
        {
            var looks = new BlockLooks();
            looks.AddCustom(Blocks.Sand, "Mine");
            var chunk = new Chunk();
            var carved = new CarvedBlock(Blocks.Stone, 3);
            carved.Set(1, 2, 3, Blocks.Air);
            carved.Set(4, 5, 6, Blocks.Sand, looks.Find(Blocks.Sand, "Mine"));
            carved.Set(4, 5, 7, Blocks.Sand);
            chunk.SetCarved(7, 60, 9, carved);
            chunk[0, 0, 0] = Blocks.Bedrock;

            var stream = new MemoryStream();
            ChunkCodec.Write(stream, chunk, looks);
            stream.Position = 0;
            var loaded = new Chunk();
            ChunkCodec.Read(stream, loaded, looks);
            Assert.AreEqual(Blocks.Bedrock, loaded[0, 0, 0]);
            Assert.AreEqual(Blocks.Carved, loaded[7, 60, 9]);
            CarvedBlock back = loaded.GetCarved(7, 60, 9);
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
            {
                Assert.AreEqual(carved.GetBlock(x, y, z), back.GetBlock(x, y, z));
                Assert.AreEqual(carved.GetLook(x, y, z), back.GetLook(x, y, z));
            }

            stream.Position = 0;
            var without = new Chunk();
            ChunkCodec.Read(stream, without, new BlockLooks());
            Assert.AreEqual(Blocks.Sand, without.GetCarved(7, 60, 9).GetBlock(4, 5, 6));
            Assert.AreEqual(BlockLooks.Follow, without.GetCarved(7, 60, 9).GetLook(4, 5, 6));
        }

        [Test]
        public void Inventory_MovesAndRearrangesWithoutLosingAnything()
        {
            var a = new Inventory(3);
            var b = new Inventory(2);
            a.Set(0, new ItemStack(Blocks.Stone, 990));
            a.Set(1, new ItemStack(Blocks.Sand, 5));
            b.Set(0, new ItemStack(Blocks.Stone, 20));
            b.Set(1, new ItemStack(Blocks.Log, 1));

            a.MoveTo(0, b);
            Assert.AreEqual(11, a[0].Count, "what doesn't fit stays behind");
            Assert.AreEqual(Inventory.MaxStack, b[0].Count);
            Assert.AreEqual(0, a.MovePart(1, b, 1, CarvedBlock.Volume));
            Assert.AreEqual(5, a[1].Count, "no room at all");

            a.DropOnto(1, b, 1);
            Assert.AreEqual(Blocks.Log, a[1].Id, "different kinds swap");
            Assert.AreEqual(5, b[1].Count);
            b.DropOnto(0, a, 0);
            Assert.AreEqual(Inventory.MaxStack, a[0].Count, "the same kind joins up");
            Assert.AreEqual(11, b[0].Count);
            a.DropOnto(1, a, 2);
            Assert.IsTrue(a[1].IsEmpty);
            Assert.AreEqual(Blocks.Log, a[2].Id);
            a.DropOnto(2, a, 2);
            Assert.AreEqual(1, a[2].Count);
        }

        [Test]
        public void Inventory_MovesPartsAndWithinItself()
        {
            var a = new Inventory(4);
            a.Set(0, new ItemStack(Blocks.Stone, 5));
            Assert.AreEqual(2 * CarvedBlock.Volume, a.MovePart(0, a, 3, 2 * CarvedBlock.Volume));
            Assert.AreEqual(3, a[0].Count);
            Assert.AreEqual(2, a[3].Count);
            Assert.AreEqual(0, a.MovePart(0, a, 0, 1), "onto itself");
            a.Set(1, new ItemStack(Blocks.Sand, 1));
            Assert.AreEqual(0, a.MovePart(1, a, 0, 1), "other kinds don't mix");

            a.MoveTo(0, a, 2, 4);
            Assert.IsTrue(a[0].IsEmpty);
            Assert.AreEqual(5, a[3].Count);
            Assert.AreEqual(5, a.CountOf(Blocks.Stone));
            a.MoveTo(3, a, 2, 4);
            Assert.AreEqual(5, a[3].Count, "already there");
        }

        [Test]
        public void Bits_AreAnItemForEverythingThatCanBeChiselled()
        {
            var looks = new BlockLooks();
            looks.SetStyle(3);
            for (ushort id = 1; id < Blocks.Count; id++)
            {
                BlockType block = Blocks.Get(id);
                Assert.AreEqual(block.CanChisel && block.Mineable, block.Bits != Blocks.Air, block.Name);
                if (block.Bits == Blocks.Air) continue;
                BlockType bits = Blocks.Get(block.Bits);
                Assert.IsTrue(bits.IsBits && bits.IsItem && !bits.CanChisel && !bits.Solid);
                Assert.AreEqual(id, bits.Material);
                Assert.AreSame(looks.Resolve(id, BlockLooks.Follow), looks.Resolve(block.Bits, BlockLooks.Follow), "bits follow the block's look");
            }

            ushort stoneBits = Blocks.Get(Blocks.Stone).Bits;
            var bag = new Inventory(2);
            Assert.AreEqual(0, bag.AddVoxels(stoneBits, 300));
            Assert.AreEqual(300, bag[0].Count, "counted one by one");
            Assert.AreEqual(0, bag.AddVoxels(Blocks.Stone, CarvedBlock.Volume));
            Assert.AreEqual(Blocks.Stone, bag[1].Id, "blocks don't mix with their bits");
            Assert.AreEqual(5, bag.AddVoxels(stoneBits, Inventory.MaxBits - 300 + 5), "a full pile");
            Assert.AreEqual(2, new ItemStack(stoneBits, 2).Voxels);
        }

        [Test]
        public void Bits_FromOldPilesKeepTheirAmount()
        {
            var chest = new Inventory(3);
            ushort bits = Blocks.Get(Blocks.Stone).Bits;
            chest.Set(0, new ItemStack { Id = Blocks.Stone, Voxels = 2 * CarvedBlock.Volume + 9 });
            chest.Set(1, new ItemStack { Id = Blocks.Stone, Voxels = 20 });
            chest.Set(2, new ItemStack { Id = Blocks.WoodenAxe, Voxels = 100 });
            chest.SplitLooseBits();
            Assert.AreEqual(2 * CarvedBlock.Volume + 9, chest[0].Voxels, "no room, so it stays");
            Assert.AreEqual(bits, chest[1].Id);
            Assert.AreEqual(20, chest[1].Count);
            Assert.AreEqual(100, chest[2].Voxels, "a worn tool isn't bits");
            chest.SplitLooseBits();
            Assert.AreEqual(2 * CarvedBlock.Volume, chest[0].Voxels);
            Assert.AreEqual(29, chest[1].Count);
        }

        [Test]
        public void Bits_StartACarvedBlockInOpenAirAndCanFillIt()
        {
            VoxelWorld world = FlatWorld();
            var spot = new Vector3Int(3, 12, 3);
            Vector3Int corner = spot * CarvedBlock.Size;
            Assert.AreEqual(1, world.AddCube(corner + new Vector3Int(4, 5, 6), 1, Blocks.Brick, BlockLooks.Follow, 50));
            Assert.AreEqual(Blocks.Carved, world.GetBlock(spot));
            Assert.AreEqual(CarvedBlock.Volume - 1, world.AddCube(corner, CarvedBlock.Size, Blocks.Brick, BlockLooks.Follow, CarvedBlock.Volume));
            Assert.AreEqual(Blocks.Brick, world.GetBlock(spot), "a full one is a normal block again");
            world.RemoveCube(corner, CarvedBlock.Size);
            Assert.AreEqual(Blocks.Air, world.GetBlock(spot));
        }

        [Test]
        public void Tools_WearOutAndNeverShareASlot()
        {
            var bag = new Inventory(3);
            bag.Set(0, new ItemStack(Blocks.WoodenAxe, 1));
            bag.Wear(0);
            Assert.AreEqual(63, bag[0].UsesLeft);
            Assert.AreEqual(0, bag.AddVoxels(Blocks.WoodenAxe, CarvedBlock.Volume));
            Assert.AreEqual(63, bag[0].UsesLeft, "a new tool doesn't mend a worn one");
            Assert.AreEqual(64, bag[1].UsesLeft);
            Assert.AreEqual(CarvedBlock.Volume, bag.RoomFor(Blocks.WoodenAxe));
            bag.DropOnto(0, bag, 1);
            Assert.AreEqual(64, bag[0].UsesLeft, "they swap instead");

            for (int i = 0; i < 63; i++) bag.Wear(0);
            Assert.AreEqual(1, bag[0].UsesLeft);
            bag.Wear(0);
            Assert.IsTrue(bag[0].IsEmpty);
            bag.Wear(0);
            bag.Set(0, new ItemStack(Blocks.Stone, 1));
            bag.Wear(0);
            Assert.AreEqual(1, bag[0].Count, "only tools wear out");
        }

        [Test]
        public void Tools_DecideSpeedAndDrops()
        {
            BlockType hand = Blocks.Get(Blocks.Air), stone = Blocks.Get(Blocks.Stone), ore = Blocks.Get(Blocks.IronOre), log = Blocks.Get(Blocks.Log);
            BlockType wooden = Blocks.Get(Blocks.WoodenPickaxe), better = Blocks.Get(Blocks.StonePickaxe), axe = Blocks.Get(Blocks.IronAxe);
            Assert.IsTrue(log.DropsFor(hand));
            Assert.IsFalse(stone.DropsFor(hand));
            Assert.IsFalse(stone.DropsFor(axe));
            Assert.IsTrue(stone.DropsFor(wooden));
            Assert.IsFalse(ore.DropsFor(wooden));
            Assert.IsTrue(ore.DropsFor(better));
            Assert.Less(log.SecondsToMine(axe), log.SecondsToMine(hand));
            Assert.AreEqual(ore.SecondsToMine(hand), ore.SecondsToMine(wooden));
            Assert.Less(ore.SecondsToMine(better), ore.SecondsToMine(wooden));
        }

        static void Lay(Crafting crafting, string shape, ushort p, ushort s = Blocks.Stick)
        {
            string[] rows = shape.Split('/');
            for (int i = 0; i < 9; i++)
            {
                char letter = i / 3 < rows.Length && i % 3 < rows[i / 3].Length ? rows[i / 3][i % 3] : ' ';
                crafting.Grid.Set(i, letter == ' ' ? default : new ItemStack(letter == 'S' ? s : p, 2));
            }
        }

        [Test]
        public void Crafting_FindsRecipesAnywhereAndMirrored()
        {
            var crafting = new Crafting();
            Assert.IsNull(crafting.Current);
            Lay(crafting, "PP/PS/ S", Blocks.Stone);
            Assert.AreEqual(Blocks.StoneAxe, crafting.Current.Makes.Id);
            Lay(crafting, " PP/ SP/ S", Blocks.Stone);
            Assert.AreEqual(Blocks.StoneAxe, crafting.Current.Makes.Id, "mirrored and moved over");
            Lay(crafting, " P/ S/ S", Blocks.IronIngot);
            Assert.AreEqual(Blocks.IronShovel, crafting.Current.Makes.Id);
            Lay(crafting, " P/ S/PS", Blocks.IronIngot);
            Assert.IsNull(crafting.Current, "one thing too many");
            Lay(crafting, "/ P/", Blocks.Log);
            Assert.AreEqual(Blocks.Planks, crafting.Current.Makes.Id);
            crafting.Grid.Set(4, new ItemStack { Id = Blocks.Log, Voxels = 100 });
            Assert.IsNull(crafting.Current, "part of a block isn't enough");
        }

        [Test]
        public void CoalOre_DropsCoalThatOnlyBurns()
        {
            BlockType coal = Blocks.Get(Blocks.Coal), ore = Blocks.Get(Blocks.CoalOre);
            Assert.AreEqual(Blocks.Coal, ore.Drop);
            Assert.IsTrue(coal.IsItem, "items can't be placed");
            Assert.AreEqual(Blocks.Air, coal.Bits);
            Assert.AreEqual(ore.Burns, coal.Burns, "coal is as good as the ore was");

            var crafting = new Crafting();
            Lay(crafting, "P/S", Blocks.Coal);
            Assert.AreEqual(Blocks.Torch, crafting.Current.Makes.Id);
            Lay(crafting, "P", Blocks.CoalOre);
            Assert.AreEqual(Blocks.Coal, crafting.Current.Makes.Id, "ore from before there was coal isn't lost");
        }

        [Test]
        public void Ores_SmeltIntoIngotsThatMakeBlocks()
        {
            BlockType ingot = Blocks.Get(Blocks.IronIngot);
            Assert.IsTrue(ingot.IsItem, "items can't be placed");
            Assert.AreEqual(Blocks.Air, ingot.Bits);
            Assert.AreEqual(Blocks.IronIngot, Process.Find(Blocks.Furnace, Blocks.IronOre).Makes.Id);
            Assert.AreEqual(Blocks.IronIngot, Process.Find(Blocks.Furnace, Blocks.CrushedIron).Makes.Id);

            var crafting = new Crafting();
            Lay(crafting, "PPP/PPP/PPP", Blocks.IronIngot);
            Assert.AreEqual(Blocks.Iron, crafting.Current.Makes.Id);
            Assert.AreEqual(1, crafting.Current.Makes.Count);
            Lay(crafting, "P", Blocks.Iron);
            Assert.AreEqual(Blocks.IronIngot, crafting.Current.Makes.Id);
            Assert.AreEqual(9, crafting.Current.Makes.Count, "nothing is lost on the way back");
        }

        [Test]
        public void Crafting_UsesUpOneOfEachAndNeedsRoom()
        {
            var crafting = new Crafting();
            Lay(crafting, "PPP/ S / S ", Blocks.Planks);
            var hand = new Inventory(1);
            Assert.IsTrue(crafting.Craft(hand));
            Assert.AreEqual(Blocks.WoodenPickaxe, hand[0].Id);
            Assert.AreEqual(1, crafting.Grid[0].Count);
            Assert.IsFalse(crafting.Craft(hand), "a second pickaxe doesn't fit");
            Assert.AreEqual(1, crafting.Grid[0].Count);

            var bag = new Inventory(4);
            crafting.CraftAll(bag);
            Assert.AreEqual(Blocks.WoodenPickaxe, bag[0].Id);
            Assert.IsTrue(bag[1].IsEmpty);
            Assert.IsNull(crafting.Current);
            Assert.IsTrue(crafting.Grid[0].IsEmpty);
        }

        [Test]
        public void Crafting_LaysOutEveryRecipeAndLosesNothing()
        {
            foreach (Recipe recipe in Recipe.All)
            {
                var crafting = new Crafting();
                var bag = new Inventory(10);
                int total = 0;
                foreach (KeyValuePair<ushort, int> need in recipe.Needs)
                {
                    bag.AddVoxels(need.Key, need.Value * 2 * CarvedBlock.Volume);
                    total += need.Value * 2;
                }
                int Left()
                {
                    int count = 0;
                    foreach (ushort id in recipe.Needs.Keys) count += bag.CountOf(id) + crafting.Grid.CountOf(id);
                    return count;
                }

                // Something else in the way goes back first.
                crafting.Grid.Set(8, new ItemStack(Blocks.Snow, 1));
                Assert.IsTrue(crafting.LayOut(recipe, bag));
                Assert.AreSame(recipe, crafting.Current);
                Assert.AreEqual(1, bag.CountOf(Blocks.Snow));
                Assert.IsTrue(crafting.LayOut(recipe, bag), "a second lot on top");
                Assert.AreSame(recipe, crafting.Current);
                Assert.IsFalse(crafting.LayOut(recipe, bag));
                Assert.AreEqual(total, Left());
                crafting.ReturnTo(bag);
                Assert.IsNull(crafting.Current);
                foreach (KeyValuePair<ushort, int> need in recipe.Needs) Assert.AreEqual(need.Value * 2, bag.CountOf(need.Key));
            }
        }

        [Test]
        public void Drops_FallJoinAndGetPickedUp()
        {
            VoxelWorld world = FlatWorld();
            var bag = new Inventory(1);
            Bounds away = BodyAt(20.5f, 10f, 0.5f);
            for (int i = 0; i < 3; i++) world.Drops.Add(new ItemStack(Blocks.Sand, 2), new Vector3(3.3f + i * 0.2f, 12f, 3.5f), Vector3.up);
            world.Drops.Add(new ItemStack(Blocks.WoodenAxe, 1), new Vector3(3.5f, 12f, 3.5f), Vector3.zero);
            world.Drops.Add(new ItemStack(Blocks.WoodenAxe, 1), new Vector3(3.5f, 12f, 3.5f), Vector3.zero);
            void Wait(float seconds, Bounds body)
            {
                for (float t = 0f; t < seconds; t += 0.05f) world.Drops.Tick(0.05f, body, bag);
            }

            Wait(3f, away);
            Assert.AreEqual(3, world.Drops.All.Count, "sand joins up, tools don't");
            foreach (ItemDrop drop in world.Drops.All)
            {
                Assert.AreEqual(10f, drop.Position.y, 0.01f);
                Assert.AreEqual(0f, drop.Velocity.y, 1.1f);
            }

            // Something is built on top of them.
            world.SetBlock(new Vector3Int(3, 10, 3), Blocks.Log);
            Wait(2f, away);
            foreach (ItemDrop drop in world.Drops.All) Assert.AreEqual(11f, drop.Position.y, 0.05f);

            Wait(2f, BodyAt(4.8f, 10f, 3.5f));
            Assert.AreEqual(2, world.Drops.All.Count, "there is only room for one kind");
            Assert.IsFalse(bag[0].IsEmpty);
            bag.Set(0, default);
            Wait(2f, BodyAt(4.8f, 10f, 3.5f));
            Assert.AreEqual(1, world.Drops.All.Count);
        }

        [Test]
        public void Drops_TellWhenTheyArePickedUp()
        {
            VoxelWorld world = FlatWorld();
            int pickups = 0;
            world.Drops.PickedUp += () => pickups++;
            world.Drops.Add(new ItemStack(Blocks.Sand, 2), new Vector3(3.5f, 10f, 3.5f), Vector3.zero);
            for (int i = 0; i < 20; i++) world.Drops.Tick(0.05f, BodyAt(20.5f, 10f, 0.5f), new Inventory(1));
            Assert.AreEqual(0, pickups);
            for (int i = 0; i < 20; i++) world.Drops.Tick(0.05f, BodyAt(4f, 10f, 3.5f), new Inventory(1));
            Assert.AreEqual(1, pickups);
        }

        [Test]
        public void Ground_IsWhatHoldsThePlayerUp()
        {
            VoxelWorld world = FlatWorld();
            Assert.AreEqual(Blocks.Stone, VoxelPhysics.GroundBelow(world, BodyAt(3.5f, 10.001f, 3.5f)));
            Assert.AreEqual(Blocks.Air, VoxelPhysics.GroundBelow(world, BodyAt(3.5f, 10.5f, 3.5f)), "in the air");

            world.SetBlock(new Vector3Int(3, 10, 3), Blocks.Log);
            Assert.AreEqual(Blocks.Log, VoxelPhysics.GroundBelow(world, BodyAt(3.5f, 11.001f, 3.5f)));
            Assert.AreEqual(Blocks.Log, VoxelPhysics.GroundBelow(world, BodyAt(4.2f, 11.001f, 4.2f)), "only a corner is on it");

            // A thin layer of sand on the floor.
            var layer = new List<Vector3Int>();
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++) layer.Add(new Vector3Int(6 * 16 + x, 10 * 16, 6 * 16 + z));
            world.AddVoxels(layer, Blocks.Sand, BlockLooks.Follow, layer.Count);
            Assert.AreEqual(Blocks.Sand, VoxelPhysics.GroundBelow(world, BodyAt(6.5f, 10f + 1f / 16f + 0.001f, 6.5f)));
        }

        [Test]
        public void Sounds_ThereIsAFileForEverything()
        {
            var names = new HashSet<string>(Resources.LoadAll<AudioClip>("Sounds").Select(clip => Sounds.NameOf(clip.name)));
            for (ushort id = 1; id < Blocks.Count; id++)
            {
                BlockType block = Blocks.Get(id);
                if (block.IsItem) continue;
                foreach (string what in new[] { "step", "hit", "place", "break" }) Assert.Contains($"{block.Sound}_{what}", names.ToList(), block.Name);
                if (block.IsMachine) Assert.Contains($"{block.Name.ToLowerInvariant()}_loop", names.ToList());
            }
            foreach (string name in new[] { "chisel", "pickup", "throw", "tool_break", "click", "slot", "craft", "chest_open", "chest_close",
                "pipe_switch", "wind_loop", "cave_loop", "bird", "water_splash", "water_swim", "water_out",
                "lava_loop", "lava_burn", "monster_growl", "monster_hurt", "monster_die", "player_hurt" }) Assert.Contains(name, names.ToList());
        }

        [Test]
        public void Models_ShowOnlyTheVisiblePixelsAndFaceOut()
        {
            var pixels = new Color32[256];
            pixels[0] = pixels[1] = pixels[17] = new Color32(200, 10, 10, 255);
            BlockLook look = new BlockLooks().For(Blocks.Stick)[0];
            MeshData model = new ItemModels(tile => pixels).Get(Blocks.Stick, look);
            // Three pixels in an L: a front and back each, and eight edges around.
            Assert.AreEqual((3 * 2 + 8) * 4, model.Vertices.Count);

            var turned = new MeshData();
            turned.Append(model, new Vector3(5f, 0f, 0f), 2f, 30f);
            for (int i = 0; i < turned.Vertices.Count; i += 4)
            {
                Vector3 up = turned.Vertices[i + 1] - turned.Vertices[i], right = turned.Vertices[i + 3] - turned.Vertices[i];
                Assert.AreEqual(1f, Vector3.Dot(Vector3.Cross(up.normalized, right.normalized), turned.Normals[i]), 1e-3f);
                Assert.AreEqual(2f / 16f, up.magnitude, 1e-4f);
                Assert.IsTrue(ChunkMesher.TileRect(look.Side).Contains((turned.Uvs[i] + turned.Uvs[i + 2]) / 2f));
            }
        }

        [Test]
        public void Cracks_GrowAndLieOnTheSurface()
        {
            Assert.Greater(Cracks.Count, 40);
            var mesh = new MeshData();
            Cracks.Add(mesh, null, Cracks.Count);
            Assert.AreEqual(6 * Cracks.Count * 4, mesh.Vertices.Count);
            var few = new MeshData();
            Cracks.Add(few, null, 5);
            for (int i = 0; i < 4 * 5; i++) Assert.AreEqual(mesh.Vertices[i], few.Vertices[i], "cracks only ever grow");

            // Half a block: from above, the cracks lie on the cut.
            var half = new CarvedBlock(Blocks.Stone, BlockLooks.Follow);
            for (int y = 8; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                half.Set(x, y, z, Blocks.Air);
            mesh.Clear();
            Cracks.Add(mesh, half, Cracks.Count);
            for (int i = 0; i < mesh.Vertices.Count; i++)
                Assert.LessOrEqual(mesh.Vertices[i].y, 0.504f);
            Assert.AreEqual(0.503f, mesh.Vertices[0].y, 1e-4f);
        }

        [Test]
        public void Chest_KeepsItemsThroughLooksAndSavingButNotMining()
        {
            VoxelWorld world = FlatWorld();
            var spot = new Vector3Int(-3, 12, 4);
            Vector2Int coord = VoxelWorld.ChunkOf(spot.x, spot.z);
            Assert.IsNull(world.GetContainer(spot));
            world.SetBlock(spot, Blocks.Chest);
            world.MarkSaved(coord);

            world.GetContainer(spot).Set(26, new ItemStack(Blocks.Get(Blocks.Sand).Bits, 5000));
            Assert.AreEqual(1, world.Unsaved.Count, "putting something in a chest has to be saved");
            world.SetLook(spot, Blocks.Chest, 3);
            Assert.AreEqual(5000, world.GetContainer(spot)[26].Voxels);

            world.RemoveCube(spot * 16, 4);
            Assert.AreEqual(Blocks.Chest, world.GetBlock(spot), "chests can't be cut");
            Assert.AreEqual(0, world.AddCube((spot + Vector3Int.up) * 16, 4, Blocks.Chest, 0, 64));

            var looks = new BlockLooks();
            var stream = new MemoryStream();
            ChunkCodec.Write(stream, world.GetChunk(coord), looks);
            stream.Position = 0;
            var loaded = new Chunk();
            ChunkCodec.Read(stream, loaded, looks);
            Inventory back = loaded.GetContainer(spot.x & Chunk.Mask, spot.y, spot.z & Chunk.Mask);
            Assert.AreEqual(Blocks.Get(Blocks.Sand).Bits, back[26].Id);
            Assert.AreEqual(5000, back[26].Voxels);
            Assert.IsTrue(back[0].IsEmpty);

            world.SetBlock(spot, Blocks.Air);
            world.SetBlock(spot, Blocks.Chest);
            Assert.IsTrue(world.GetContainer(spot)[26].IsEmpty, "a new chest starts empty");
        }

        /// <summary>A chest at x 0, pipes from 1 to 5 that take items out of it, and a chest at 6.</summary>
        static VoxelWorld PipeLine(out Inventory from, out Inventory to)
        {
            VoxelWorld world = FlatWorld();
            world.SetBlock(new Vector3Int(0, 12, 0), Blocks.Chest);
            world.SetBlock(new Vector3Int(6, 12, 0), Blocks.Chest);
            for (int x = 1; x <= 5; x++) world.SetBlock(new Vector3Int(x, 12, 0), Blocks.Pipe);
            world.TogglePull(new Vector3Int(1, 12, 0), SideToward(Vector3Int.left));
            from = world.GetContainer(new Vector3Int(0, 12, 0));
            to = world.GetContainer(new Vector3Int(6, 12, 0));
            return world;
        }

        static int SideToward(Vector3Int direction) => System.Array.IndexOf(ChunkMesher.Directions, direction);

        static void Run(VoxelWorld world, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f) world.Pipes.Tick(0.05f);
        }

        static int VoxelsIn(Inventory inventory)
        {
            int sum = 0;
            for (int i = 0; i < inventory.Size; i++) sum += inventory[i].Voxels;
            return sum;
        }

        static int VoxelsMoving(VoxelWorld world)
        {
            int sum = 0;
            foreach ((Vector3Int _, PipeItem item) in world.Pipes.Moving) sum += item.Stack.Voxels;
            return sum;
        }

        [Test]
        public void Pipes_CarryEverythingFromOneChestToTheOther()
        {
            VoxelWorld world = PipeLine(out Inventory from, out Inventory to);
            ushort sandBits = Blocks.Get(Blocks.Sand).Bits;
            from.Set(3, new ItemStack(sandBits, 5 * CarvedBlock.Volume + 70));
            from.Set(9, new ItemStack(Blocks.Log, 2));
            int total = VoxelsIn(from);

            for (int i = 0; i < 200; i++)
            {
                world.Pipes.Tick(0.05f);
                Assert.AreEqual(total, VoxelsIn(from) + VoxelsIn(to) + VoxelsMoving(world), "nothing is lost or copied");
            }
            Assert.AreEqual(0, VoxelsIn(from));
            Assert.AreEqual(sandBits, to[0].Id);
            Assert.AreEqual(5 * CarvedBlock.Volume + 70, to[0].Count);
            Assert.AreEqual(2, to[1].Count);

            Assert.AreEqual(0, world.Pipes.Moving.Count);
        }

        [Test]
        public void Pipes_NeverTakeMoreThanFits()
        {
            VoxelWorld world = PipeLine(out Inventory from, out Inventory to);
            from.Set(0, new ItemStack(Blocks.Sand, 10));
            for (int i = 0; i < to.Size; i++) to.Set(i, new ItemStack(Blocks.Log, 1));
            Run(world, 3f);
            Assert.AreEqual(10, from[0].Count, "no room, so nothing leaves");

            to.Set(4, new ItemStack(Blocks.Sand, Inventory.MaxStack - 3));
            Run(world, 10f);
            Assert.AreEqual(7, from[0].Count);
            Assert.AreEqual(Inventory.MaxStack, to[4].Count);
            Assert.AreEqual(0, world.Pipes.Moving.Count, "items on the way count as space taken");
        }

        [Test]
        public void Pipes_FillTheNearestChestFirstAndFindAnotherWay()
        {
            VoxelWorld world = PipeLine(out Inventory from, out Inventory to);
            // A side branch at 2 leads to a nearer chest with room for one kind only.
            var branch = new Vector3Int(2, 12, 1);
            world.SetBlock(branch, Blocks.Chest);
            Inventory near = world.GetContainer(branch);
            for (int i = 1; i < near.Size; i++) near.Set(i, new ItemStack(Blocks.Log, 1));
            from.Set(0, new ItemStack(Blocks.Sand, 2));
            Run(world, 4f);
            Assert.AreEqual(2, near[0].Count);

            near.Set(0, new ItemStack(Blocks.Dirt, 1));
            from.Set(0, new ItemStack(Blocks.Sand, 2));
            Run(world, 4f);
            Assert.AreEqual(2, to[0].Count);

            // The chest it was heading for goes away while the item is on its way.
            near.Set(0, default);
            from.Set(0, new ItemStack(Blocks.Sand, 1));
            for (int i = 0; i < 20 && world.Pipes.Moving.Count == 0; i++) world.Pipes.Tick(0.05f);
            Assert.AreEqual(1, world.Pipes.Moving.Count);
            world.SetBlock(branch, Blocks.Air);
            Run(world, 4f);
            Assert.AreEqual(3, to[0].Count);
        }

        [Test]
        public void Pipes_HoldItemsWithNowhereToGo()
        {
            VoxelWorld world = PipeLine(out Inventory from, out Inventory to);
            from.Set(0, new ItemStack(Blocks.Sand, 1));
            Run(world, 0.6f);
            world.SetBlock(new Vector3Int(6, 12, 0), Blocks.Air);
            Run(world, 5f);
            Assert.AreEqual(1, world.Pipes.Moving.Count);
            Assert.AreEqual(0, VoxelsIn(from), "it doesn't go back where it came from");

            world.SetBlock(new Vector3Int(6, 12, 0), Blocks.Chest);
            Run(world, 5f);
            Assert.AreEqual(1, world.GetContainer(new Vector3Int(6, 12, 0))[0].Count);
        }

        [Test]
        public void Pipes_SaveDirectionsAndItems()
        {
            VoxelWorld world = PipeLine(out Inventory from, out Inventory _);
            from.Set(0, new ItemStack { Id = Blocks.Sand, Voxels = 900 });
            Run(world, 0.5f);
            Assert.AreEqual(1, world.Pipes.Moving.Count);
            (Vector3Int position, PipeItem item) = world.Pipes.Moving[0];

            var looks = new BlockLooks();
            var stream = new MemoryStream();
            ChunkCodec.Write(stream, world.GetChunk(Vector2Int.zero), looks);
            stream.Position = 0;
            var loaded = new VoxelWorld((chunk, coord) =>
            {
                if (coord == Vector2Int.zero) ChunkCodec.Read(stream, chunk, looks);
            });
            Assert.IsTrue(loaded.PullsFrom(new Vector3Int(1, 12, 0), SideToward(Vector3Int.left)));
            PipeItem back = loaded.GetPipe(position).Items[0];
            Assert.AreEqual(900, back.Stack.Voxels);
            Assert.AreEqual(item.Progress, back.Progress);
            Run(loaded, 5f);
            Assert.AreEqual(900, loaded.GetContainer(new Vector3Int(6, 12, 0))[0].Voxels);
        }

        [Test]
        public void Pipes_AreThinToTouchAndWhole()
        {
            VoxelWorld world = PipeLine(out Inventory _, out Inventory _);
            var middle = new Vector3Int(3, 12, 0);
            Assert.IsFalse(VoxelPhysics.Raycast(world, new Vector3(3.5f, 12.9f, -2f), Vector3.forward, 4f, out _), "over the top");
            Assert.IsTrue(VoxelPhysics.Raycast(world, new Vector3(3.5f, 12.5f, -2f), Vector3.forward, 4f, out VoxelHit hit));
            Assert.AreEqual(middle, hit.Block);
            Assert.AreEqual(Blocks.Pipe, hit.Id);

            Assert.IsTrue(VoxelPhysics.Raycast(world, new Vector3(1.1f, 12.5f, -2f), Vector3.forward, 4f, out hit));
            int end = PipeShapes.EndAt(hit.Voxel - hit.Block * CarvedBlock.Size, world.GetPipeEnds(hit.Block), false);
            Assert.AreEqual(SideToward(Vector3Int.left), end);
            Assert.AreEqual(-1, PipeShapes.EndAt(new Vector3Int(8, 8, 5), world.GetPipeEnds(hit.Block), false));

            world.RemoveCube(middle * CarvedBlock.Size, 8);
            Assert.AreEqual(Blocks.Pipe, world.GetBlock(middle), "pipes can't be cut");
            Assert.AreEqual(0, world.AddCube(middle * CarvedBlock.Size, 4, Blocks.Stone, 0, 64));
        }

        static Machine PlaceMachine(VoxelWorld world, Vector3Int position, ushort kind)
        {
            world.SetBlock(position, kind);
            return world.GetMachine(position);
        }

        static void RunAll(VoxelWorld world, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f) world.Tick(0.05f);
        }

        [Test]
        public void Machine_WorksAsLongAsFuelLasts()
        {
            VoxelWorld world = FlatWorld();
            Machine furnace = PlaceMachine(world, new Vector3Int(1, 12, 1), Blocks.Furnace);
            furnace.Items.Set(Machine.Input, new ItemStack { Id = Blocks.IronOre, Voxels = 5 * CarvedBlock.Volume + 9 });
            RunAll(world, 5f);
            Assert.IsFalse(furnace.IsRunning, "no fuel yet");

            // A log burns for 10 seconds and one ore takes 4.
            furnace.Items.Set(Machine.Fuel, new ItemStack(Blocks.Log, 1));
            RunAll(world, 20f);
            Assert.AreEqual(Blocks.IronIngot, furnace.Items[Machine.Output].Id);
            Assert.AreEqual(2, furnace.Items[Machine.Output].Count);
            Assert.AreEqual(3, furnace.Items[Machine.Input].Count);
            Assert.AreEqual(2f, furnace.Progress, 0.1f, "half done when the fire went out");

            furnace.Items.Set(Machine.Fuel, new ItemStack(Blocks.Coal, 1));
            RunAll(world, 20f);
            Assert.AreEqual(5, furnace.Items[Machine.Output].Count);
            Assert.AreEqual(9, furnace.Items[Machine.Input].Voxels, "part of a block isn't enough");
            float left = furnace.FuelLeft;
            Assert.Greater(left, 0f);
            RunAll(world, 5f);
            Assert.AreEqual(left, furnace.FuelLeft, "idle machines don't use fuel");
        }

        [Test]
        public void Machine_StopsWhenTheOutputIsFullOrDifferent()
        {
            var crusher = new Machine(Blocks.Crusher);
            crusher.Items.Set(Machine.Input, new ItemStack(Blocks.IronOre, 3));
            crusher.Items.Set(Machine.Fuel, new ItemStack(Blocks.Coal, 1));
            crusher.Items.Set(Machine.Output, new ItemStack(Blocks.CrushedIron, Inventory.MaxStack - 1));
            for (int i = 0; i < 100; i++) crusher.Tick(0.1f);
            Assert.AreEqual(3, crusher.Items[Machine.Input].Count);
            Assert.AreEqual(1, crusher.Items[Machine.Fuel].Count, "nothing lit for nothing");

            crusher.Items.Set(Machine.Output, new ItemStack(Blocks.Sand, 1));
            for (int i = 0; i < 100; i++) crusher.Tick(0.1f);
            Assert.AreEqual(3, crusher.Items[Machine.Input].Count);

            crusher.Items.Set(Machine.Output, default);
            for (int i = 0; i < 130; i++) crusher.Tick(0.1f);
            Assert.AreEqual(6, crusher.Items[Machine.Output].Count, "one ore makes two");
        }

        [Test]
        public void Machine_SlotsOnlyTakeWhatBelongsThere()
        {
            var furnace = new Machine(Blocks.Furnace);
            var bag = new Inventory(4);
            bag.Set(0, new ItemStack(Blocks.IronOre, 2));
            bag.Set(1, new ItemStack(Blocks.Coal, 2));
            bag.Set(2, new ItemStack(Blocks.Stone, 2));
            for (int i = 0; i < 3; i++) bag.MoveTo(i, furnace.Items);
            Assert.AreEqual(2, furnace.Items[Machine.Input].Count);
            Assert.AreEqual(2, furnace.Items[Machine.Fuel].Count);
            Assert.AreEqual(2, bag[2].Count, "a furnace has no use for stone");

            furnace.Items.Set(Machine.Output, new ItemStack(Blocks.IronIngot, 1));
            bag.Set(3, new ItemStack(Blocks.IronIngot, 1));
            bag.DropOnto(2, furnace.Items, Machine.Input);
            bag.DropOnto(3, furnace.Items, Machine.Output);
            furnace.Items.DropOnto(Machine.Output, bag, 2);
            Assert.AreEqual(Blocks.IronOre, furnace.Items[Machine.Input].Id);
            Assert.AreEqual(1, furnace.Items[Machine.Output].Count);
            Assert.AreEqual(Blocks.Stone, bag[2].Id, "stone can't end up in the output by swapping");

            furnace.Items.DropOnto(Machine.Output, bag, 3);
            Assert.AreEqual(2, bag[3].Count);
        }

        [Test]
        public void Machines_WorkInALineWithPipes()
        {
            // Chest, crusher, furnace and chest, with a pipe after each that takes items out.
            VoxelWorld world = FlatWorld();
            world.SetBlock(new Vector3Int(0, 12, 0), Blocks.Chest);
            Machine crusher = PlaceMachine(world, new Vector3Int(2, 12, 0), Blocks.Crusher);
            Machine furnace = PlaceMachine(world, new Vector3Int(4, 12, 0), Blocks.Furnace);
            world.SetBlock(new Vector3Int(6, 12, 0), Blocks.Chest);
            for (int x = 1; x <= 5; x += 2)
            {
                world.SetBlock(new Vector3Int(x, 12, 0), Blocks.Pipe);
                world.TogglePull(new Vector3Int(x, 12, 0), SideToward(Vector3Int.left));
            }

            Inventory start = world.GetContainer(new Vector3Int(0, 12, 0));
            start.Set(0, new ItemStack(Blocks.Leaves, 3));
            start.Set(1, new ItemStack(Blocks.Coal, 2));
            start.Set(2, new ItemStack { Id = Blocks.IronOre, Voxels = 30 * CarvedBlock.Volume + 5 });
            furnace.Items.Set(Machine.Fuel, new ItemStack(Blocks.Coal, 10));
            RunAll(world, 20f);
            Assert.LessOrEqual(crusher.Items[Machine.Input].Count, Machine.PipeLimit);
            Assert.Greater(start[2].Count, 5, "pipes leave the rest in the chest");

            RunAll(world, 300f);
            Inventory end = world.GetContainer(new Vector3Int(6, 12, 0));
            // Two coal keep the crusher going for 80 seconds, which is 20 ore.
            Assert.AreEqual(Blocks.IronIngot, end[0].Id);
            Assert.AreEqual(40, end[0].Count);
            Assert.IsTrue(end[1].IsEmpty, "only finished items leave a machine");
            Assert.AreEqual(3, start[0].Count, "nothing on the line can use leaves");
            Assert.AreEqual(5, start[2].Voxels % CarvedBlock.Volume, "part of a block stays behind");
        }

        [Test]
        public void Machine_ComesBackMidwayAfterSaving()
        {
            VoxelWorld world = FlatWorld();
            var spot = new Vector3Int(5, 12, 9);
            Machine crusher = PlaceMachine(world, spot, Blocks.Crusher);
            crusher.Items.Set(Machine.Input, new ItemStack(Blocks.Stone, 4));
            crusher.Items.Set(Machine.Fuel, new ItemStack(Blocks.Log, 1));
            RunAll(world, 3f);
            world.MarkSaved(Vector2Int.zero);
            world.Tick(0.05f);
            Assert.AreEqual(1, world.Unsaved.Count, "a running machine has to be saved");
            world.SetLook(spot, Blocks.Crusher, 3);
            Assert.AreSame(crusher, world.GetMachine(spot));

            var looks = new BlockLooks();
            var stream = new MemoryStream();
            ChunkCodec.Write(stream, world.GetChunk(Vector2Int.zero), looks);
            stream.Position = 0;
            var loaded = new Chunk();
            ChunkCodec.Read(stream, loaded, looks);
            Machine back = loaded.GetMachine(spot.x, spot.y, spot.z);
            Assert.AreEqual(crusher.Progress, back.Progress);
            Assert.AreEqual(crusher.FuelLeft, back.FuelLeft);
            back.Tick(0.05f);
            crusher.Tick(0.05f);
            Assert.AreEqual(crusher.Progress, back.Progress, "it carries on where it was");

            world.SetBlock(spot, Blocks.Air);
            Assert.IsNull(world.GetMachine(spot));
        }

        [Test]
        public void SortingPipe_SendsListedItemsToItsChestFirst()
        {
            // The branch at 4 goes up through a sorting pipe to a chest farther away than the one at the end.
            VoxelWorld world = PipeLine(out Inventory from, out Inventory to);
            var sorter = new Vector3Int(4, 13, 0);
            world.SetBlock(sorter, Blocks.SortingPipe);
            for (int y = 14; y <= 20; y++) world.SetBlock(new Vector3Int(4, y, 0), Blocks.Pipe);
            world.SetBlock(new Vector3Int(4, 21, 0), Blocks.Chest);
            Inventory sorted = world.GetContainer(new Vector3Int(4, 21, 0));

            from.Set(0, new ItemStack(Blocks.Sand, 3));
            Run(world, 8f);
            Assert.AreEqual(3, to[0].Count, "without a list it is a normal pipe, so the nearest chest wins");

            world.ToggleFilter(sorter, Blocks.Iron);
            from.Set(0, new ItemStack(Blocks.Sand, 3));
            from.Set(1, new ItemStack(Blocks.Iron, 4));
            Run(world, 12f);
            Assert.AreEqual(6, to[0].Count);
            Assert.IsTrue(to[1].IsEmpty);
            Assert.AreEqual(Blocks.Iron, sorted[0].Id);
            Assert.AreEqual(4, sorted[0].Count);
            Assert.IsTrue(sorted[1].IsEmpty);

            // With no room left in its own chest, iron goes on to the other one.
            for (int i = 0; i < sorted.Size; i++) sorted.Set(i, new ItemStack(Blocks.Iron, Inventory.MaxStack));
            from.Set(0, new ItemStack(Blocks.Iron, 1));
            Run(world, 8f);
            Assert.AreEqual(1, to[1].Count);

            world.ToggleFilter(sorter, Blocks.Iron);
            Assert.AreEqual(0, world.GetPipe(sorter).Filter.Count);
        }

        [Test]
        public void SortingPipe_TakesOnlyListedItemsOutOfAChest()
        {
            VoxelWorld world = PipeLine(out _, out Inventory to);
            var first = new Vector3Int(1, 12, 0);
            world.SetBlock(first, Blocks.SortingPipe);
            world.TogglePull(first, SideToward(Vector3Int.left));
            world.ToggleFilter(first, Blocks.Log);
            world.ToggleFilter(first, Blocks.Dirt);
            Inventory from = world.GetContainer(new Vector3Int(0, 12, 0));
            from.Set(0, new ItemStack(Blocks.Sand, 2));
            from.Set(1, new ItemStack(Blocks.Log, 2));
            from.Set(2, new ItemStack(Blocks.Dirt, 2));
            Run(world, 8f);
            Assert.AreEqual(2, from[0].Count);
            Assert.AreEqual(2, to[0].Count);
            Assert.AreEqual(2, to[1].Count);
            Assert.IsTrue(from[1].IsEmpty && from[2].IsEmpty);
        }

        [Test]
        public void SortingPipe_KeepsItsListAndItemsKeepTheirWayAfterSaving()
        {
            VoxelWorld world = PipeLine(out Inventory from, out Inventory _);
            var sorter = new Vector3Int(4, 13, 0);
            world.SetBlock(sorter, Blocks.SortingPipe);
            for (int y = 14; y <= 20; y++) world.SetBlock(new Vector3Int(4, y, 0), Blocks.Pipe);
            world.SetBlock(new Vector3Int(4, 21, 0), Blocks.Chest);
            world.ToggleFilter(sorter, Blocks.Iron);
            world.ToggleFilter(sorter, Blocks.Brick);
            from.Set(0, new ItemStack(Blocks.Iron, 1));
            // Save when it is just past the sorting pipe, where the wrong chest is nearer.
            for (int i = 0; i < 200 && world.GetPipe(new Vector3Int(4, 14, 0)).Items.Count == 0; i++) world.Pipes.Tick(0.05f);
            Assert.AreEqual(1, world.GetPipe(new Vector3Int(4, 14, 0)).Items.Count);

            var looks = new BlockLooks();
            var stream = new MemoryStream();
            ChunkCodec.Write(stream, world.GetChunk(Vector2Int.zero), looks);
            stream.Position = 0;
            var loaded = new VoxelWorld((chunk, coord) =>
            {
                if (coord == Vector2Int.zero) ChunkCodec.Read(stream, chunk, looks);
            });
            CollectionAssert.AreEqual(new[] { Blocks.Iron, Blocks.Brick }, loaded.GetPipe(sorter).Filter);
            Run(loaded, 5f);
            Assert.AreEqual(1, loaded.GetContainer(new Vector3Int(4, 21, 0))[0].Count);
        }

        [Test]
        public void Arm_IsClosedAndUsesOnlyItsOwnTile()
        {
            MeshData arm = new ItemModels(tile => null).Arm;
            Assert.AreEqual(24, arm.Vertices.Count);
            int hand = BlockLooks.ItemTile(Blocks.HandTexture);
            for (int i = 0; i < arm.Vertices.Count; i++)
            {
                Assert.AreEqual(0.5f, Mathf.Abs(arm.Vertices[i].y), 1e-5f);
                Assert.AreEqual(0.1f, Mathf.Abs(arm.Vertices[i].x), 1e-5f);
                Assert.AreEqual(0.1f, Mathf.Abs(arm.Vertices[i].z), 1e-5f);
                Vector2 uv = arm.Uvs[i] * ChunkMesher.AtlasTiles;
                Assert.AreEqual(hand, Mathf.FloorToInt(uv.y) * ChunkMesher.AtlasTiles + Mathf.FloorToInt(uv.x));
            }
        }

        /// <summary>Runs a swing at 100 frames a second and counts the hits that land.</summary>
        static int CountHits(Swing swing, float seconds, bool mining)
        {
            int hits = 0;
            for (int i = 0; i < Mathf.RoundToInt(seconds * 100f); i++)
                if (swing.Tick(0.01f, mining)) hits++;
            return hits;
        }

        [Test]
        public void Swing_HitsOnceForAClickAndComesToRest()
        {
            var swing = new Swing();
            Assert.AreEqual(1, CountHits(swing, 0.01f, true) + CountHits(swing, 1f, false));
            Assert.AreEqual(Vector3.zero, swing.Current.Offset);
            Assert.AreEqual(Vector3.zero, swing.Current.Turn);

            swing.Jab();
            Assert.AreEqual(1, CountHits(swing, 1f, false));
            Assert.AreEqual(Vector3.zero, swing.Current.Turn);
        }

        [Test]
        public void Swing_KeepsHittingOnlyWhileMining()
        {
            var swing = new Swing();
            Assert.That(CountHits(swing, 3f, true), Is.InRange(9, 11));
            while (!swing.Tick(0.01f, true)) { }
            // Far enough for the bounce to end and the next swing to go back.
            CountHits(swing, 0.1f, true);
            Assert.AreEqual(0, CountHits(swing, 1f, false));
            Assert.AreEqual(Vector3.zero, swing.Current.Turn);
        }

        /// <summary>Walks at 100 frames a second and counts the steps.</summary>
        static int CountSteps(Stride stride, float speed, float seconds, bool grounded = true)
        {
            int steps = 0;
            for (int i = 0; i < Mathf.RoundToInt(seconds * 100f); i++)
                if (stride.Tick(speed * 0.01f, grounded, 0.01f)) steps++;
            return steps;
        }

        [Test]
        public void Stride_BobsOnlyWhileWalkingOnTheGround()
        {
            var stride = new Stride();
            Assert.AreEqual(0, CountSteps(stride, 0f, 1f));
            Assert.AreEqual(Vector2.zero, stride.Bob);

            // 9 blocks are 4 steps, as the first one is shorter.
            Assert.AreEqual(4, CountSteps(stride, 4.5f, 2f));
            Assert.AreNotEqual(Vector2.zero, stride.Bob);
            CountSteps(stride, 0f, 0.5f);
            Assert.AreEqual(Vector2.zero, stride.Bob);

            CountSteps(stride, 7f, 1f);
            Assert.AreEqual(0, CountSteps(stride, 7f, 0.5f, grounded: false));
            Assert.AreEqual(Vector2.zero, stride.Bob);
        }

        [Test]
        public void Stride_BobsSmoothlyAndIsLowestWhenAFootComesDown()
        {
            var stride = new Stride();
            Vector2 last = stride.Bob;
            bool left = false, right = false;
            for (int i = 0; i < 1000; i++)
            {
                // Sets off, sprints, stops and jumps along the way.
                float speed = i % 300 > 250 ? 0f : i < 500 ? 4.5f : 7f;
                bool stepped = stride.Tick(speed * 0.01f, i % 400 < 350, 0.01f);
                Vector2 bob = stride.Bob;
                Assert.Less((bob - last).magnitude, 0.012f);
                Assert.That(bob.y, Is.InRange(-Stride.Dip * Stride.MaxStrength - 1e-4f, 1e-4f));
                Assert.LessOrEqual(Mathf.Abs(bob.x), Stride.Sway * Stride.MaxStrength + 1e-4f);
                if (stepped && i % 300 > 50 && i % 400 > 50) Assert.Less(bob.y, -Stride.Dip * 0.9f);
                left |= bob.x < -0.02f;
                right |= bob.x > 0.02f;
                last = bob;
            }
            Assert.IsTrue(left && right);
        }

        /// <summary>Flat ground of one kind up to y = 9, with its chunks around the start loaded.</summary>
        static VoxelWorld FieldOf(ushort ground)
        {
            var world = new VoxelWorld((chunk, coord) =>
            {
                for (int y = 0; y < 10; y++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                    chunk[x, y, z] = ground;
            });
            for (int x = -7; x <= 7; x++)
            for (int z = -7; z <= 7; z++)
                world.GetChunk(new Vector2Int(x, z));
            return world;
        }

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        [Test]
        public void Animals_AppearWhereTheyLive()
        {
            foreach (AnimalKind kind in AnimalKind.All)
            foreach (ushort ground in kind.LivesOn)
            {
                var animals = new Animals(FieldOf(ground), new System.Random(1));
                for (int i = 0; i < 600; i++) animals.Tick(0.05f, new Vector3(0f, 10f, 0f), Vector3.forward);
                Assert.IsTrue(animals.All.Any(animal => animal.Kind == kind), $"{kind.Name} on {Blocks.Get(ground).Name}");
                Assert.LessOrEqual(animals.All.Count, Animals.Most);
                foreach (Animal animal in animals.All) CollectionAssert.Contains(animal.Kind.LivesOn, ground);
                foreach (AnimalKind each in AnimalKind.All) Assert.LessOrEqual(animals.All.Count(animal => animal.Kind == each), each.Most);
            }

            var none = new Animals(FieldOf(Blocks.Planks), new System.Random(1));
            for (int i = 0; i < 600; i++) none.Tick(0.05f, new Vector3(0f, 10f, 0f), Vector3.forward);
            Assert.AreEqual(0, none.All.Count);
        }

        [Test]
        public void Animals_AppearOutOfSightAndGoWhenFarAway()
        {
            VoxelWorld world = FieldOf(Blocks.Grass);
            var animals = new Animals(world, new System.Random(2));
            Vector3 player = new Vector3(0f, 10f, 0f);
            for (int i = 0; i < 120; i++) animals.Tick(0.05f, player, Vector3.forward);
            Assert.Greater(animals.All.Count, 0);

            // Everything from before is too far away now.
            Animal[] before = animals.All.ToArray();
            player.x = 300f;
            var known = new HashSet<Animal>();
            animals.Tick(0.05f, player, Vector3.forward);
            Assert.IsFalse(animals.All.Any(animal => before.Contains(animal)));
            Assert.AreEqual(0, animals.All.Count, "nothing may appear before its chunk is loaded");
            Assert.IsFalse(world.IsLoaded(VoxelWorld.ChunkOf(300, 64)));

            player.x = 0f;
            for (int i = 0; i < 4000; i++)
            {
                animals.Tick(0.05f, player, Vector3.forward);
                foreach (Animal animal in animals.All)
                {
                    if (!known.Add(animal)) continue;
                    Vector3 way = animal.Position - player;
                    float distance = FlatDistance(animal.Position, player);
                    Assert.Greater(distance, Animals.Nearest - 5f);
                    if (distance < Animals.SeenFrom - 5f) Assert.Less(way.z / distance, 0.6f, "appeared in plain view");
                }
            }
            Assert.Greater(known.Count, 5);
        }

        [Test]
        public void Animals_RunFromThePlayerAndCalmDown()
        {
            foreach (AnimalKind kind in AnimalKind.All)
            {
                var animals = new Animals(FieldOf(kind.LivesOn[0]), new System.Random(3));
                // Nothing on the ground scares what never comes down.
                if (kind.Way == AnimalWay.Soars) continue;
                float ground = kind.LivesOn[0] == Blocks.Water ? 9f + ChunkMesher.WaterHeight : 10.01f;
                var player = new Vector3(0.5f, 10f, 0.5f);
                Animal animal = animals.Add(kind, new Vector3(1.5f, ground, 0.5f));
                animals.Tick(0.02f, player, Vector3.forward);
                Assert.IsTrue(animal.Hurrying, kind.Name);
                for (int i = 0; i < 1000; i++) animals.Tick(0.02f, player, Vector3.forward);
                Assert.Greater(FlatDistance(animal.Position, player), kind.Shy, kind.Name);
                Assert.IsFalse(animal.Hurrying, kind.Name);
            }
        }

        [Test]
        public void Animals_StayOnTheirGround()
        {
            // An island with steep sides in a deep hole, and a pond in the middle of a field.
            VoxelWorld island = FieldOf(Blocks.Snow), pond = FieldOf(Blocks.Snow);
            for (int x = -14; x <= 14; x++)
            for (int z = -14; z <= 14; z++)
            {
                bool inner = Mathf.Abs(x) <= 7 && Mathf.Abs(z) <= 7;
                for (int y = 4; y < 10 && !inner; y++) island.SetBlock(new Vector3Int(x, y, z), Blocks.Air);
                for (int y = 7; y < 10 && inner; y++) pond.SetBlock(new Vector3Int(x, y, z), Blocks.Water);
            }

            var far = new Vector3(0f, 10f, 60f);
            var onIsland = new Animals(island, new System.Random(4));
            var onPond = new Animals(pond, new System.Random(4));
            var walkers = AnimalKind.All.Where(kind => kind.Way == AnimalWay.Walks).Select(kind => onIsland.Add(kind, new Vector3(0.5f, 10.01f, 0.5f))).ToArray();
            Animal duck = onPond.Add(AnimalKind.Duck, new Vector3(0.5f, 9f + ChunkMesher.WaterHeight, 0.5f));
            Animal goat = onPond.Add(AnimalKind.Goat, new Vector3(12.5f, 10.01f, 0.5f));
            float gone = 0f;
            for (int i = 0; i < 20000; i++)
            {
                onIsland.Tick(0.02f, far, Vector3.back);
                onPond.Tick(0.02f, far, Vector3.back);
                foreach (Animal walker in walkers) Assert.Greater(walker.Position.y, 9.9f, $"{walker.Kind.Name} fell off");
                Assert.IsTrue(pond.IsWater(Vector3Int.FloorToInt(duck.Position)), "the duck left the water");
                Assert.AreEqual(9f + ChunkMesher.WaterHeight, duck.Position.y, 0.4f);
                Assert.Greater(goat.Position.y, 9.9f, "the goat fell in");
                gone = Mathf.Max(gone, FlatDistance(duck.Position, new Vector3(0.5f, 0f, 0.5f)));
            }
            Assert.Greater(gone, 3f);
            foreach (Animal walker in walkers) Assert.Greater(walker.Walked, 20f, walker.Kind.Name);
        }

        [Test]
        public void Animals_JumpUpBlocksAndGetOutOfWaterAndWalls()
        {
            foreach (AnimalKind kind in AnimalKind.All)
            {
                if (kind.Way != AnimalWay.Walks) continue;
                // A pit one block deep on one side and filled with water on the other. The player drives them out.
                VoxelWorld world = FieldOf(Blocks.Grass);
                for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                    world.SetBlock(new Vector3Int(x, 9, z), Blocks.Air);
                for (int x = 30; x <= 34; x++)
                for (int z = -2; z <= 2; z++)
                    world.SetBlock(new Vector3Int(x, 9, z), Blocks.Water);

                foreach (float x in new[] { 0.5f, 32.5f })
                {
                    var animals = new Animals(world, new System.Random(5));
                    Animal animal = animals.Add(kind, new Vector3(x, 9.01f, 0.5f));
                    for (int i = 0; i < 500; i++) animals.Tick(0.02f, new Vector3(x - 1f, 10f, 0.5f), Vector3.forward);
                    Assert.Greater(animal.Position.y, 9.95f, $"{kind.Name} at {x}");
                    Assert.Greater(FlatDistance(animal.Position, new Vector3(x, 0f, 0.5f)), 2.5f, $"{kind.Name} at {x}");
                }

                var buried = new Animals(world, new System.Random(6));
                Animal covered = buried.Add(kind, new Vector3(10.5f, 10.01f, 10.5f));
                world.SetBlock(new Vector3Int(10, 10, 10), Blocks.Stone);
                for (int i = 0; i < 200; i++) buried.Tick(0.02f, new Vector3(10f, 10f, 60f), Vector3.forward);
                Assert.IsTrue(VoxelPhysics.IsFree(world, covered.Box), kind.Name);
            }
        }

        [Test]
        public void Animals_NeverEndUpInsideTheLand()
        {
            var world = new VoxelWorld(LandGenerator.Create(LandGenerator.Regions, 5, Biome.All).Generate);
            foreach (Vector2Int middle in new[] { new Vector2Int(0, 0), new Vector2Int(384, 0), new Vector2Int(0, 384), new Vector2Int(-384, 0), new Vector2Int(0, -384) })
            {
                Vector2Int home = VoxelWorld.ChunkOf(middle.x, middle.y);
                for (int x = -6; x <= 6; x++)
                for (int z = -6; z <= 6; z++)
                    world.GetChunk(home + new Vector2Int(x, z));
                var animals = new Animals(world, new System.Random(7));
                var seen = new HashSet<Animal>();
                for (int i = 0; i < 6000; i++)
                {
                    // Runs in a circle and scares everything on it.
                    float angle = i * 0.002f;
                    var player = new Vector3(middle.x + Mathf.Cos(angle) * 40f, 0f, middle.y + Mathf.Sin(angle) * 40f);
                    player.y = world.SurfaceY(Mathf.FloorToInt(player.x), Mathf.FloorToInt(player.z));
                    animals.Tick(0.03f, player, Vector3.forward);
                    foreach (Animal animal in animals.All)
                    {
                        seen.Add(animal);
                        Assert.IsTrue(VoxelPhysics.IsFree(world, animal.Box), $"{animal.Kind.Name} is stuck at {animal.Position}");
                    }
                }
                Assert.Greater(seen.Count, 5, $"around {middle}");
            }
        }

        [Test]
        public void Birds_FlyLandAndStayOutOfTheWater()
        {
            // A wall to fly over and a lake to keep away from.
            VoxelWorld world = FieldOf(Blocks.Grass);
            for (int z = -30; z <= 30; z++)
            {
                for (int y = 10; y < 22; y++) world.SetBlock(new Vector3Int(12, y, z), Blocks.Stone);
                for (int x = -25; x <= -8; x++) world.SetBlock(new Vector3Int(x, 9, z), Blocks.Water);
            }

            foreach (AnimalKind kind in AnimalKind.All.Where(kind => kind.Way == AnimalWay.Perches))
            {
                var birds = new Animals(world, new System.Random(8));
                Animal bird = birds.Add(kind, new Vector3(0.5f, 10.01f, 0.5f));
                int landings = 0;
                float highest = 0f, onGround = 0f, inAir = 0f;
                for (int i = 0; i < 30000; i++)
                {
                    bool flew = bird.Flying;
                    birds.Tick(0.02f, new Vector3(0f, 10f, 45f), Vector3.back);
                    if (flew && !bird.Flying) landings++;
                    if (bird.Flying) inAir += 0.02f;
                    else onGround += 0.02f;
                    highest = Mathf.Max(highest, bird.Position.y);
                    Assert.IsTrue(VoxelPhysics.IsFree(world, bird.Box), kind.Name);
                    Assert.AreEqual(0f, VoxelPhysics.WaterDepth(world, bird.Box), $"{kind.Name} got wet");
                }
                Assert.Contains(bird, birds.All.ToList(), $"{kind.Name} flew away");
                Assert.Greater(landings, 10, kind.Name);
                Assert.Greater(highest, 10f + kind.Altitude.x, kind.Name);
                Assert.Greater(onGround, 60f, kind.Name);
                Assert.Greater(inAir, 60f, kind.Name);
            }
        }

        [Test]
        public void Birds_TakeOffWhenScaredAndEaglesStayUp()
        {
            VoxelWorld world = FieldOf(Blocks.Snow);
            var animals = new Animals(world, new System.Random(9));
            var player = new Vector3(0.5f, 10f, 0.5f);
            Animal crow = animals.Add(AnimalKind.Crow, new Vector3(3.5f, 10.01f, 0.5f));
            Animal eagle = animals.Add(AnimalKind.Eagle, new Vector3(0.5f, 10.01f, 0.5f));
            for (int i = 0; i < 50; i++) animals.Tick(0.02f, player, Vector3.forward);
            Assert.IsTrue(crow.Flying);
            Assert.Greater(crow.Position.y, 12f);
            for (int i = 0; i < 20000; i++)
            {
                animals.Tick(0.02f, player, Vector3.forward);
                Assert.IsTrue(eagle.Flying);
                Assert.Greater(eagle.Position.y, 10f + AnimalKind.Eagle.Altitude.x - 2f);
                Assert.Less(FlatDistance(eagle.Position, player), 90f);
            }
        }

        [Test]
        public void Fish_StayUnderWater()
        {
            VoxelWorld world = FieldOf(Blocks.Stone);
            for (int x = -7; x <= 7; x++)
            for (int z = -7; z <= 7; z++)
            for (int y = 9; y >= 10 - Mathf.Min(5, 8 - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))); y--)
                world.SetBlock(new Vector3Int(x, y, z), Blocks.Water);

            var animals = new Animals(world, new System.Random(10));
            Animal fish = animals.Add(AnimalKind.Fish, new Vector3(0.5f, 9f + ChunkMesher.WaterHeight, 0.5f));
            float lowest = 10f, highest = 0f;
            for (int i = 0; i < 20000; i++)
            {
                animals.Tick(0.02f, new Vector3(0f, 10f, 60f), Vector3.back);
                Assert.IsTrue(VoxelPhysics.IsUnderwater(world, fish.Position + Vector3.up * fish.Kind.Height));
                lowest = Mathf.Min(lowest, fish.Position.y);
                highest = Mathf.Max(highest, fish.Position.y);
            }
            Assert.Greater(fish.Walked, 50f);
            Assert.Greater(highest - lowest, 2f);

            // It can't walk away when its water is gone.
            for (int y = 5; y < 10; y++)
            for (int x = -7; x <= 7; x++)
            for (int z = -7; z <= 7; z++)
                world.GetChunk(VoxelWorld.ChunkOf(x, z))[x & Chunk.Mask, y, z & Chunk.Mask] = Blocks.Air;
            for (int i = 0; i < 100; i++) animals.Tick(0.02f, new Vector3(0f, 10f, 60f), Vector3.back);
            float before = fish.Walked;
            for (int i = 0; i < 1000; i++) animals.Tick(0.02f, new Vector3(0f, 10f, 60f), Vector3.back);
            Assert.AreEqual(before, fish.Walked, 0.01f);
        }

        [Test]
        public void AnimalModels_FitTheirPicturesAndFaceOut()
        {
            AnimalKind[] kinds = AnimalKind.All.Concat(MonsterKind.All).ToArray();
            var models = new AnimalModels(kinds);
            foreach (AnimalKind kind in kinds)
            {
                var used = new Dictionary<Vector2Int, AnimalPart>();
                foreach (AnimalPart part in kind.Parts)
                for (int d = 0; d < 6; d++)
                    foreach (Vector2Int pixel in AnimalModels.FaceOn(part, d).allPositionsWithin)
                    {
                        Assert.IsTrue(pixel.x >= 0 && pixel.y >= 0 && pixel.x < AnimalModels.PictureSize && pixel.y < AnimalModels.PictureSize, kind.Name);
                        // Only parts that look the same share their pixels.
                        if (used.TryGetValue(pixel, out AnimalPart other))
                            Assert.IsTrue(other.Picture == part.Picture && other.Size == part.Size, $"{kind.Name} overlaps at {pixel}");
                        used[pixel] = part;
                    }

                var mesh = new MeshData();
                var animal = new Animal { Kind = kind, Yaw = 30f, Speed = kind.WalkSpeed, Walked = 0.3f, Bow = 0.5f, Age = 0.1f };
                models.Add(mesh, animal, Vector3.zero);
                Assert.Greater(mesh.Vertices.Count, 0);
                for (int i = 0; i < mesh.Vertices.Count; i += 4)
                {
                    Vector3 up = mesh.Vertices[i + 1] - mesh.Vertices[i], right = mesh.Vertices[i + 3] - mesh.Vertices[i];
                    Assert.AreEqual(1f, Vector3.Dot(Vector3.Cross(up.normalized, right.normalized), mesh.Normals[i]), 1e-3f, kind.Name);
                }
                // The feet are on the ground while it stands still.
                mesh.Clear();
                models.Add(mesh, new Animal { Kind = kind }, Vector3.zero);
                if (kind.Way != AnimalWay.Flutters) Assert.AreEqual(0f, mesh.Vertices.Min(vertex => vertex.y), 1e-4f, kind.Name);
            }
        }

        [Test]
        public void AnimalModels_ThereIsAPictureForEach()
        {
            IEnumerable<string> names = new AnimalModels(AnimalKind.All).Pictures.Select(name => $"Animals/{name}")
                .Concat(new AnimalModels(MonsterKind.All).Pictures.Select(name => $"Monsters/{name}"))
                .Concat(new AnimalModels(VillagerKind.All).Pictures.Select(name => $"Villagers/{name}"));
            foreach (string name in names)
            {
                var picture = Resources.Load<Texture2D>(name);
                Assert.IsNotNull(picture, name);
                Assert.IsTrue(picture.isReadable, name);
                Assert.AreEqual(AnimalModels.PictureSize, picture.width, name);
                Assert.AreEqual(AnimalModels.PictureSize, picture.height, name);
            }
        }

        // Light

        /// <summary>Works out both kinds of light the slow way: over and over, until nothing gets brighter.</summary>
        static Dictionary<Vector3Int, (int Sky, int Glow)> SlowLight(VoxelWorld world, Vector3Int from, Vector3Int to)
        {
            var light = new Dictionary<Vector3Int, (int Sky, int Glow)>();
            bool Passes(Vector3Int a, int d)
            {
                Vector3Int b = a + ChunkMesher.Directions[d];
                bool Closed(Vector3Int p, int side) => world.GetBlock(p) == Blocks.Carved
                    ? world.GetCarved(p).CoversSide(side) : Blocks.Get(world.GetBlock(p)).StopsLight;
                return !Closed(b, d ^ 1) && (world.GetBlock(a) != Blocks.Carved || !Closed(a, d));
            }
            for (int x = from.x; x <= to.x; x++)
            for (int z = from.z; z <= to.z; z++)
            {
                bool open = true;
                for (int y = to.y; y >= from.y; y--)
                {
                    BlockType block = Blocks.Get(world.GetBlock(x, y, z));
                    open &= !block.Opaque && !block.IsLiquid;
                    light[new Vector3Int(x, y, z)] = (open ? Lighting.Full : 0, block.Glow);
                }
            }
            for (bool changed = true; changed;)
            {
                changed = false;
                foreach (Vector3Int p in light.Keys.ToList())
                for (int d = 0; d < 6; d++)
                {
                    Vector3Int next = p + ChunkMesher.Directions[d];
                    if (!light.TryGetValue(next, out (int Sky, int Glow) there) || !Passes(p, d)) continue;
                    var better = (Mathf.Max(there.Sky, light[p].Sky - 1), Mathf.Max(there.Glow, light[p].Glow - 1));
                    if (better == there) continue;
                    light[next] = better;
                    changed = true;
                }
            }
            return light;
        }

        /// <summary>A roof over flat ground with a hole in it, and all sorts of things below that change now and then.</summary>
        [Test]
        public void Light_StaysRightWhateverChanges()
        {
            VoxelWorld world = FlatWorld();
            for (int x = -24; x < 40; x++)
            for (int z = -24; z < 40; z++) world.SetBlock(new Vector3Int(x, 18, z), Blocks.Stone);
            world.Light.Prepare(Vector2Int.zero);

            var random = new System.Random(5);
            var kinds = new[] { Blocks.Stone, Blocks.Stone, Blocks.Stone, Blocks.Air, Blocks.Air, Blocks.Air, Blocks.Torch, Blocks.Lava, Blocks.Leaves, Blocks.Water, Blocks.Pipe };
            for (int round = 0; round < 6; round++)
            {
                for (int i = 0; i < 250; i++)
                {
                    var spot = new Vector3Int(random.Next(-6, 22), random.Next(8, 20), random.Next(-6, 22));
                    if (random.Next(8) == 0 && world.GetBlock(spot) == Blocks.Stone)
                        world.RemoveVoxels(new[] { spot * CarvedBlock.Size + new Vector3Int(random.Next(16), random.Next(2) * 15, random.Next(16)) }, new Dictionary<ushort, int>());
                    else world.SetBlock(spot, kinds[random.Next(kinds.Length)]);
                }
                Dictionary<Vector3Int, (int Sky, int Glow)> right = SlowLight(world, new Vector3Int(-16, 8, -16), new Vector3Int(31, 21, 31));
                for (int x = 0; x < Chunk.Size; x++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int y = 8; y <= 21; y++)
                {
                    var p = new Vector3Int(x, y, z);
                    Assert.AreEqual(right[p], (world.Light.SkyAt(p), world.Light.GlowAt(p)), $"{p} in round {round}");
                }
            }
        }

        [Test]
        public void Light_IsTheSameInAnyOrder()
        {
            var worlds = new VoxelWorld[2];
            for (int i = 0; i < 2; i++)
            {
                worlds[i] = new VoxelWorld(LandGenerator.Create(LandGenerator.Latest, 7, Biome.All).Generate);
                for (int k = 0; k < 9; k++)
                {
                    int place = i == 0 ? k : 8 - k;
                    worlds[i].Light.Prepare(new Vector2Int(place % 3, place / 3));
                }
            }
            int lit = 0, dark = 0;
            for (int x = 0; x < 48; x++)
            for (int z = 0; z < 48; z++)
            for (int y = 0; y < 260; y++)
            {
                var p = new Vector3Int(x, y, z);
                int level = worlds[0].Light.At(p);
                Assert.AreEqual(level, worlds[1].Light.At(p), $"{p}");
                if (worlds[0].GetBlock(p) != Blocks.Air || y > 160) continue;
                if (level > 7) lit++;
                if (level == 0) dark++;
            }
            Assert.Greater(lit, 0, "nothing lights up the caves");
            Assert.Greater(dark, 1000, "the caves aren't dark");
        }

        [Test]
        public void Light_FadesWithEveryBlockAndIsDrawn()
        {
            VoxelWorld world = FlatWorld();
            for (int x = -40; x < 56; x++)
            for (int z = -40; z < 56; z++) world.SetBlock(new Vector3Int(x, 14, z), Blocks.Stone);
            world.Light.Prepare(Vector2Int.zero);
            var spot = new Vector3Int(8, 10, 8);
            Assert.AreEqual(0, world.Light.At(spot));
            Assert.AreEqual(Lighting.Full, world.Light.SkyAt(new Vector3Int(8, 15, 8)));

            world.SetBlock(spot, Blocks.Torch);
            Assert.AreEqual(14, world.Light.At(spot));
            Assert.AreEqual(11, world.Light.GlowAt(spot + new Vector3Int(2, 0, 1)));
            // On across the border, and all gone again with the torch.
            Assert.AreEqual(4, world.Light.GlowAt(spot + new Vector3Int(10, 0, 0)));

            var mesh = new MeshData();
            ChunkMesher.Build(world, new BlockLooks(), Vector2Int.zero, mesh);
            Assert.AreEqual(mesh.Vertices.Count, mesh.Colors.Count);
            int CornerAt(Vector3 place, Vector3 normal) => Enumerable.Range(0, mesh.Vertices.Count).First(i => mesh.Vertices[i] == place && mesh.Normals[i] == normal);
            Color32 near = mesh.Colors[CornerAt(new Vector3(8f, 10f, 8f), Vector3.up)], far = mesh.Colors[CornerAt(new Vector3(2f, 10f, 8f), Vector3.up)];
            Color32 roof = mesh.Colors[CornerAt(new Vector3(8f, 15f, 8f), Vector3.up)];
            Assert.Greater(near.g, far.g);
            Assert.AreEqual(0, near.r);
            Assert.AreEqual(255, roof.r);

            world.SetBlock(spot, Blocks.Air);
            for (int x = -15; x < 31; x++) Assert.AreEqual(0, world.Light.At(new Vector3Int(x, 10, 8)));
        }

        [Test]
        public void Torches_HoldOnToWallsAndFallWithThem()
        {
            VoxelWorld world = FlatWorld();
            Vector3Int wall = new Vector3Int(3, 12, 3), onWall = new Vector3Int(4, 12, 3), onGround = new Vector3Int(8, 10, 8);
            world.SetBlock(wall, Blocks.Stone);
            world.SetBlock(onWall, Blocks.Torch);
            world.SetBlock(onGround, Blocks.Torch);
            Assert.AreEqual(3, world.TorchHolder(onWall));
            Assert.AreEqual(1, world.TorchHolder(onGround));

            // It can be aimed at and walked through.
            Assert.IsTrue(VoxelPhysics.Raycast(world, new Vector3(8.5f, 10.4f, 5f), Vector3.forward, 5f, out VoxelHit hit));
            Assert.AreEqual(Blocks.Torch, hit.Id);
            Assert.IsTrue(Blocks.Get(Blocks.Torch).Mineable);
            Assert.IsTrue(VoxelPhysics.IsFree(world, BodyAt(8.5f, 10.01f, 8.5f)));

            world.SetBlock(wall, Blocks.Air);
            Assert.AreEqual(Blocks.Air, world.GetBlock(onWall));
            Assert.AreEqual(1, world.Drops.All.Count);
            Assert.AreEqual(Blocks.Torch, world.Drops.All[0].Stack.Id);
            world.SetBlock(onGround + Vector3Int.down, Blocks.Air);
            Assert.AreEqual(Blocks.Air, world.GetBlock(onGround));
        }

        // Glass

        [Test]
        public void Glass_ComesFromSandAndBecomesPanes()
        {
            Assert.AreEqual(Blocks.Glass, Process.Find(Blocks.Furnace, Blocks.Sand).Makes.Id);
            Recipe panes = Recipe.All.Single(recipe => recipe.Makes.Id == Blocks.GlassPane);
            Assert.AreEqual(16, panes.Makes.Count);
            Assert.AreEqual(6, panes.Needs[Blocks.Glass]);
        }

        [Test]
        public void Glass_PanesJoinWhatIsBesideThemAndLeaveTheRestOpen()
        {
            VoxelWorld world = FlatWorld();
            Vector3Int pane = At(4, 10, 4);
            world.SetBlock(pane, Blocks.GlassPane);
            Assert.AreEqual(0, world.PaneSides(pane), "alone it is only a post");
            world.SetBlock(At(3, 10, 4), Blocks.Stone);
            world.SetBlock(At(5, 10, 4), Blocks.GlassPane);
            world.SetBlock(At(4, 10, 5), Blocks.Torch);
            Assert.AreEqual(1 << 2 | 1 << 3, world.PaneSides(pane));

            // Close to it is still free, but nothing gets through.
            Assert.IsTrue(VoxelPhysics.IsFree(world, new Bounds(new Vector3(4.5f, 10.5f, 4.2f), Vector3.one * 0.2f)));
            Assert.IsTrue(VoxelPhysics.Raycast(world, new Vector3(4.2f, 10.5f, 2f), Vector3.forward, 5f, out VoxelHit hit));
            Assert.AreEqual(Blocks.GlassPane, hit.Id);
            Assert.AreEqual(2f + 7f / 16f, hit.Distance, 0.01f);
        }

        [Test]
        public void Glass_LetsLightThroughAndLanternsGlow()
        {
            VoxelWorld world = Rooms((At(1, 2, 1), At(7, 4, 3)));
            for (int y = 2; y <= 4; y++)
            for (int z = 1; z <= 3; z++) world.SetBlock(At(4, y, z), y == 3 ? Blocks.GlassPane : Blocks.Glass);
            world.SetBlock(At(2, 2, 2), Blocks.Lantern);
            Dictionary<Vector3Int, (int Sky, int Glow)> light = SlowLight(world, At(0, 1, 0), At(8, 5, 4));
            Assert.Greater(Blocks.Get(Blocks.Lantern).Glow, Blocks.Get(Blocks.Torch).Glow);
            Assert.AreEqual(Blocks.Get(Blocks.Lantern).Glow - 4, light[At(6, 2, 2)].Glow);
        }

        // Villages

        /// <summary>A village of a region, with the land around it.</summary>
        static Village FindVillage(Region region, out Landscape land, out VoxelWorld world)
        {
            for (int seed = 7; ; seed++)
            {
                land = new Landscape(seed);
                for (int i = 0; i < 25; i++)
                {
                    Village village = land.Settlements.VillageOf(i % 5 - 2, i / 5 - 2);
                    if (village == null || village.Region != region) continue;
                    land.Settlements.Prepare(village);
                    world = new VoxelWorld(land.Generate, seed);
                    Vector2Int middle = VoxelWorld.ChunkOf(village.Center.x, village.Center.z);
                    for (int z = -3; z <= 3; z++)
                    for (int x = -3; x <= 3; x++) world.GetChunk(middle + new Vector2Int(x, z));
                    return village;
                }
            }
        }

        [Test]
        public void Villages_ThereIsOneNearTheStart()
        {
            for (int seed = 1; seed <= 10; seed++)
            {
                var land = new Landscape(seed);
                Village village = land.Settlements.VillageOf(0, 0);
                Assert.IsNotNull(village, $"seed {seed}");
                Assert.IsFalse(land.Ravines.IsOpenWithin(village.Center.x, village.Center.z, Village.Radius), $"seed {seed}: no ravine runs through it");
                Assert.That(FlatDistance(village.Center, Vector3.zero), Is.InRange(50f, 140f), $"seed {seed}");
            }
            Assert.IsNull(new Landscape(1, LandGenerator.SplitGround).Settlements, "worlds from before stay as they are");
        }

        [Test]
        public void Villages_CanBeWalkedThroughInEveryRegion([Values] Region region)
        {
            Village village = FindVillage(region, out _, out VoxelWorld world);
            var paths = new Paths(world);
            var steps = new List<Vector3Int>();
            bool Leads(Vector3Int from, Vector3Int to)
            {
                // Long ways are found in parts.
                for (int i = 0; i < 4 && from != to; i++)
                {
                    paths.Find(from, to, 2, steps);
                    if (steps.Count > 0) from = steps[steps.Count - 1];
                }
                return from == to;
            }

            Vector3Int square = village.Spots.First(spot => spot.Use == SpotUse.Square).Place;
            Assert.Greater(village.Spots.Count, Villagers.PerVillage);
            Assert.IsTrue(village.Spots.Any(spot => spot.Use == SpotUse.Home));
            Assert.IsTrue(village.Spots.Any(spot => spot.Use == SpotUse.Stall));
            foreach (Village.Spot spot in village.Spots)
            {
                // Villagers go by the closest square when there is no straight way.
                Vector3Int near = village.SquareNear(spot);
                Assert.IsTrue(Leads(square, near) && Leads(near, spot.Place), $"{spot.Use} at {spot.Place} in {village.Center}");
                Assert.IsTrue(Leads(spot.Place, near), $"back from {spot.Use} at {spot.Place} in {village.Center}");
            }

            var found = new HashSet<ushort>();
            for (int z = -Village.Radius; z <= Village.Radius; z++)
            for (int x = -Village.Radius; x <= Village.Radius; x++)
            for (int y = -4; y < 24; y++)
            {
                Vector3Int p = village.Center + At(x, y, z);
                ushort id = world.GetBlock(p);
                found.Add(id);
                if (id == Blocks.Torch) Assert.GreaterOrEqual(world.TorchHolder(p), 0);
                if (id == Blocks.GlassPane) Assert.AreNotEqual(0, world.PaneSides(p));
            }
            CollectionAssert.IsSubsetOf(new[] { Blocks.GlassPane, Blocks.Chest, Blocks.Carved }, found);
        }

        // Villagers

        static void RunVillagers(Villagers villagers, Vector3 player, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f) villagers.Tick(0.05f, player);
        }

        [Test]
        public void Villagers_LiveInTheirVillageAndWalkAround([Values(Region.Meadow, Region.Blossom)] Region region)
        {
            Village village = FindVillage(region, out Landscape land, out VoxelWorld world);
            var villagers = new Villagers(world, land, new System.Random(1), work => work());
            Vector3 above = village.Center + Vector3.up * 40f;
            RunVillagers(villagers, above, 5f);
            Assert.AreEqual(Villagers.PerVillage, villagers.All.Count);
            CollectionAssert.AllItemsAreUnique(villagers.All.Select(villager => villager.Number));
            foreach (Job job in System.Enum.GetValues(typeof(Job))) Assert.IsTrue(villagers.All.Any(villager => villager.Job == job), job.ToString());

            Dictionary<Villager, Vector3> before = villagers.All.ToDictionary(villager => villager, villager => villager.Position);
            RunVillagers(villagers, above, 120f);
            Assert.AreEqual(Villagers.PerVillage, villagers.All.Count);
            Assert.GreaterOrEqual(villagers.All.Count(villager => before.TryGetValue(villager, out Vector3 at) && FlatDistance(at, villager.Position) > 3f), 3);
            foreach (Villager villager in villagers.All)
            {
                Assert.Less(FlatDistance(villager.Position, village.Center), Village.Reach);
                Assert.IsTrue(VoxelPhysics.IsFree(world, villager.Box), $"{villager.Job} at {villager.Position}");
            }

            // They wait while someone trades with them.
            Villager busy = villagers.All[0];
            busy.Busy = true;
            RunVillagers(villagers, busy.Position + Vector3.right * 2f, 1f);
            Vector3 stood = busy.Position;
            RunVillagers(villagers, stood + Vector3.right * 2f, 90f);
            Assert.Less(FlatDistance(stood, busy.Position), 0.1f);
            Vector3 eyes = busy.Box.center + Vector3.up * 3f;
            Assert.AreSame(busy, villagers.Find(eyes, Vector3.down, 4f));
            Assert.IsNull(villagers.Find(eyes, Vector3.up, 4f));
            busy.Busy = false;

            RunVillagers(villagers, village.Center + Vector3.right * 1000f, 1f);
            Assert.AreEqual(0, villagers.All.Count(villager => villager.Village == village));
        }

        [Test]
        public void Villagers_LookRightForTheirJobAndRegion()
        {
            foreach (Folk folk in System.Enum.GetValues(typeof(Folk)))
            foreach (Job job in System.Enum.GetValues(typeof(Job)))
            foreach (Region region in System.Enum.GetValues(typeof(Region)))
                for (int number = 0; number < Villagers.PerVillage; number++)
                {
                    VillagerKind kind = VillagerKind.For(folk, job, region, number, out int picture);
                    Assert.That(picture, Is.InRange(0, kind.Pictures.Length - 1));
                    CollectionAssert.Contains(VillagerKind.All, kind);
                    string name = kind.Pictures[picture];
                    if (job != Job.Villager && !(folk == Folk.Gnomes)) StringAssert.Contains(job.ToString().ToLowerInvariant(), name);
                    if (folk == Folk.People) StringAssert.Contains(region.ToString().ToLowerInvariant(), name);
                }
        }

        // Trades

        [Test]
        public void Trades_CanAllBeDoneAndFitOnTheScreen()
        {
            foreach (Region region in System.Enum.GetValues(typeof(Region)))
            foreach (Job job in System.Enum.GetValues(typeof(Job)))
            {
                IReadOnlyList<Trade> trades = Trade.For(job, region);
                Assert.That(trades.Count, Is.InRange(1, TradeMenu.MostRows));
                foreach (Trade trade in trades)
                {
                    Assert.That(trade.Wants.Count, Is.InRange(1, 2));
                    Assert.Greater(trade.Stock, 0);
                    Assert.LessOrEqual(trade.Gives.Count, Blocks.Get(trade.Gives.Id).MaxStack);
                    foreach (ItemStack want in trade.Wants)
                    {
                        Assert.AreNotEqual(trade.Gives.Id, want.Id);
                        // Plants can't be picked, and some blocks drop something else.
                        BlockType type = Blocks.Get(want.Id);
                        Assert.IsTrue(type.Drop == want.Id && !type.IsPlant && !type.IsBits, type.Name);
                    }
                }
            }
        }

        [Test]
        public void Trades_TakeWhatTheyWantAndRunOutUntilLater()
        {
            Village village = new Landscape(7).Settlements.VillageOf(0, 0);
            var trader = new Villager { Village = village, Number = 0, Job = Job.Trader, Trades = Trade.For(Job.Trader, village.Region) };
            var other = new Villager { Village = village, Number = 1, Job = Job.Trader, Trades = trader.Trades };
            Trade trade = trader.Trades[1];
            Assert.AreEqual(2, trade.Wants.Count);
            var market = new Market();
            var bag = new Inventory(6);
            bag.AddVoxels(trade.Wants[0].Id, trade.Wants[0].Voxels * (trade.Stock + 1));
            Assert.IsFalse(market.Do(trader, 1, 10, bag, out _), "half of it isn't enough");
            Assert.AreEqual(trade.Wants[0].Count * (trade.Stock + 1), bag.CountOf(trade.Wants[0].Id));

            bag.AddVoxels(trade.Wants[1].Id, trade.Wants[1].Voxels * (trade.Stock + 1));
            for (int i = trade.Stock; i > 0; i--)
            {
                Assert.AreEqual(i, market.Left(trader, 1, 10));
                Assert.IsTrue(market.Do(trader, 1, 10, bag, out ItemStack gets));
                Assert.AreEqual(trade.Gives.Id, gets.Id);
                Assert.AreEqual(trade.Gives.Count, gets.Count);
            }
            Assert.IsFalse(market.Do(trader, 1, 10, bag, out _), "sold out");
            foreach (ItemStack want in trade.Wants) Assert.AreEqual(want.Count, bag.CountOf(want.Id));
            Assert.AreEqual(trade.Stock, market.Left(other, 1, 10));
            Assert.AreEqual(trader.Trades[0].Stock, market.Left(trader, 0, 10));

            // That is saved with the world.
            var looks = new BlockLooks();
            var stream = new MemoryStream();
            new WorldState { Market = market }.Write(new BinaryWriter(stream), looks);
            market = WorldState.Read(new BinaryReader(new MemoryStream(stream.ToArray())), looks).Market;
            Assert.AreEqual(0, market.Left(trader, 1, 20));
            Assert.AreEqual(trade.Stock, market.Left(trader, 1, Market.NextRestock(20)));
        }

        // Monsters

        /// <summary>A wide, low hall without any light, 4 blocks high.</summary>
        static VoxelWorld DarkHall()
        {
            var world = new VoxelWorld((chunk, coord) =>
            {
                for (int y = 0; y < 30; y++)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                    if (y < 10 || y > 13) chunk[x, y, z] = Blocks.Stone;
            });
            for (int z = -4; z <= 4; z++)
            for (int x = -4; x <= 4; x++) world.Light.Prepare(new Vector2Int(x, z));
            return world;
        }

        static void RunMonsters(Monsters monsters, Bounds player, float seconds, System.Action each = null)
        {
            for (int i = 0; i < seconds * 50f; i++)
            {
                monsters.Tick(0.02f, player, player.center + Vector3.up * 0.7f);
                each?.Invoke();
            }
        }

        [Test]
        public void Monsters_AppearOnlyWhereItIsDarkEnough()
        {
            VoxelWorld world = DarkHall();
            // Torches light up one half of the hall.
            for (int x = -60; x <= 60; x += 6)
            for (int z = 4; z <= 60; z += 6) world.SetBlock(new Vector3Int(x, 10, z), Blocks.Torch);
            var player = BodyAt(0.5f, 10.01f, 0.5f);
            var known = new HashSet<Monster>();
            for (int seed = 0; seed < 8; seed++)
            {
                var monsters = new Monsters(world, new System.Random(seed));
                RunMonsters(monsters, player, 40f, () =>
                {
                    Assert.LessOrEqual(monsters.All.Count, Monsters.Most);
                    foreach (Monster monster in monsters.All)
                    {
                        if (!known.Add(monster)) continue;
                        Assert.LessOrEqual(world.Light.At(Vector3Int.FloorToInt(monster.Position)), monster.Breed.MostLight, monster.Kind.Name);
                        Assert.Greater((monster.Position - player.center).magnitude, Monsters.Nearest - 2f);
                    }
                });
            }
            Assert.Greater(known.Count(monster => monster.Position.z < 0f), 20);
            foreach (MonsterKind kind in MonsterKind.All) Assert.IsTrue(known.Any(monster => monster.Kind == kind), kind.Name);
        }

        [Test]
        public void Monsters_StayAwayFromLitPlacesAndDaylight()
        {
            // Everything in reach is lit by the sky here, or by torches in the hall.
            VoxelWorld field = FlatWorld(), hall = DarkHall();
            for (int z = -4; z <= 4; z++)
            for (int x = -4; x <= 4; x++) field.Light.Prepare(new Vector2Int(x, z));
            for (int x = -60; x <= 60; x += 4)
            for (int z = -60; z <= 60; z += 4) hall.SetBlock(new Vector3Int(x, 10, z), Blocks.Torch);
            foreach (VoxelWorld world in new[] { field, hall })
            {
                var monsters = new Monsters(world, new System.Random(2));
                RunMonsters(monsters, BodyAt(0.5f, 10.01f, 0.5f), 60f, () => Assert.AreEqual(0, monsters.All.Count));
            }

            var burning = new Monsters(field, new System.Random(1));
            int died = 0;
            burning.Died += _ => died++;
            Monster ghoul = burning.Add(MonsterKind.Ghoul, new Vector3(20.5f, 10.01f, 0.5f));
            RunMonsters(burning, BodyAt(0.5f, 10.01f, 0.5f), 10f);
            Assert.IsFalse(ghoul.IsAlive);
            Assert.AreEqual(1, died);
            Assert.AreEqual(0, burning.All.Count);
        }

        [Test]
        public void Monsters_HuntThePlayerAndHitThem()
        {
            foreach (MonsterKind kind in MonsterKind.All)
            {
                VoxelWorld world = DarkHall();
                // A wall between them, with a way around it.
                for (int x = -3; x <= 3; x++)
                for (int y = 10; y < 12; y++) world.SetBlock(new Vector3Int(x, y, 5), Blocks.Stone);
                var monsters = new Monsters(world, new System.Random(4));
                int struck = 0;
                Bounds player = BodyAt(0.5f, 10.01f, 0.5f);
                Monster hunter = monsters.Add(kind, new Vector3(0.5f, 10.01f, 9.5f));
                monsters.Struck += monster =>
                {
                    if (monster != hunter) return;
                    struck++;
                    Assert.Less(FlatDistance(monster.Position, player.center), 2.2f, kind.Name);
                };
                // It can't see them from there, but a hit tells it where they are.
                monsters.Hit(hunter, 1, player.center);
                RunMonsters(monsters, player, 12f);
                Assert.IsTrue(hunter.Hunting, kind.Name);
                Assert.Greater(struck, 2, kind.Name);
                Assert.Less(struck, 20, kind.Name);
                Assert.IsTrue(VoxelPhysics.IsFree(world, hunter.Box), kind.Name);
            }
        }

        [Test]
        public void Monsters_NoticeThePlayerAndGiveUpWithoutThem()
        {
            VoxelWorld world = DarkHall();
            var monsters = new Monsters(world, new System.Random(1));
            int noticed = 0;
            Monster ghoul = monsters.Add(MonsterKind.Ghoul, new Vector3(0.5f, 10.01f, 12.5f));
            monsters.Noticed += monster => noticed += monster == ghoul ? 1 : 0;
            RunMonsters(monsters, BodyAt(0.5f, 10.01f, 0.5f), 1f);
            Assert.AreEqual(1, noticed);
            Assert.IsTrue(ghoul.Hunting);
            Assert.Less(ghoul.Position.z, 12f);
            // The player is behind solid rock now.
            RunMonsters(monsters, BodyAt(0.5f, 20.01f, 0.5f), 12f);
            Assert.IsFalse(ghoul.Hunting);
        }

        [Test]
        public void Paths_LeadAroundWallsUpStepsAndPastLava()
        {
            VoxelWorld world = FlatWorld();
            // A wall with one gap, a channel of lava with a step beside it, and a platform one block up.
            for (int x = -40; x <= 40; x++)
            for (int y = 10; y < 13; y++)
                if (x != 6) world.SetBlock(new Vector3Int(x, y, 4), Blocks.Stone);
            for (int x = -40; x <= 40; x++) if (x != -7) world.SetBlock(new Vector3Int(x, 9, 7), Blocks.Lava);
            for (int x = -3; x <= 3; x++)
            for (int z = 10; z <= 13; z++) world.SetBlock(new Vector3Int(x, 10, z), Blocks.Stone);
            Vector3Int start = new Vector3Int(0, 10, 0), goal = new Vector3Int(0, 11, 12);
            var steps = new List<Vector3Int>();
            new Paths(world).Find(start, goal, 2, steps);
            Assert.AreEqual(goal, steps[steps.Count - 1]);
            CollectionAssert.Contains(steps, new Vector3Int(6, 10, 4));
            CollectionAssert.Contains(steps, new Vector3Int(-7, 10, 7));
            Vector3Int last = start;
            foreach (Vector3Int step in steps)
            {
                Vector3Int by = step - last;
                Assert.IsTrue(Mathf.Abs(by.x) <= 1 && Mathf.Abs(by.y) <= 1 && Mathf.Abs(by.z) <= 1, $"{last} to {step}");
                Assert.IsTrue(world.IsSolid(step.x, step.y - 1, step.z) && !world.IsSolid(step.x, step.y, step.z) && !world.IsSolid(step.x, step.y + 1, step.z));
                last = step;
            }

            // Out of reach, it ends right below.
            for (int y = 10; y < 14; y++) world.SetBlock(new Vector3Int(-3, y, 0), Blocks.Stone);
            new Paths(world).Find(start, new Vector3Int(-3, 14, 0), 2, steps);
            Assert.LessOrEqual((steps[steps.Count - 1] - new Vector3Int(-3, 10, 0)).sqrMagnitude, 2);
        }

        [Test]
        public void Monsters_CanBeAimedAtAndBeaten()
        {
            var monsters = new Monsters(DarkHall(), new System.Random(1));
            Monster ghoul = monsters.Add(MonsterKind.Ghoul, new Vector3(0.5f, 10.01f, 3.5f));
            Vector3 eyes = new Vector3(0.5f, 11.6f, 0.5f);
            Assert.AreSame(ghoul, monsters.Find(eyes, Vector3.forward, 5f));
            Assert.IsNull(monsters.Find(eyes, Vector3.forward, 2f));
            Assert.IsNull(monsters.Find(eyes, Vector3.right, 5f));
            Assert.IsNull(monsters.Find(eyes, Vector3.back, 5f));

            int damage = Blocks.Get(Blocks.IronAxe).Damage, hits = 0;
            Assert.Greater(damage, Blocks.Get(Blocks.Air).Damage);
            // Only so fast, however quick the clicks are.
            Assert.IsTrue(monsters.Hit(ghoul, damage, eyes));
            Assert.IsFalse(monsters.Hit(ghoul, damage, eyes));
            Assert.AreEqual(MonsterKind.Ghoul.Health - damage, ghoul.Health);
            float before = ghoul.Position.z;
            RunMonsters(monsters, BodyAt(0.5f, 10.01f, 0.5f), 0.2f);
            Assert.Greater(ghoul.Position.z, before + 0.3f);
            while (ghoul.IsAlive && hits++ < 20)
            {
                RunMonsters(monsters, BodyAt(0.5f, 10.01f, 0.5f), 0.5f);
                monsters.Hit(ghoul, damage, eyes);
            }
            Assert.IsFalse(ghoul.IsAlive);
            Assert.IsNull(monsters.Find(eyes, Vector3.forward, 5f));
            RunMonsters(monsters, BodyAt(0.5f, 10.01f, 0.5f), 1f);
            Assert.IsFalse(monsters.All.Contains(ghoul));
        }

        /// <summary>A torch held close shouldn't matter to a real cave, so this looks at one from the outside.</summary>
        [Test]
        public void Monsters_LiveInRealCaves()
        {
            var world = new VoxelWorld(LandGenerator.Create(LandGenerator.Latest, 3, Biome.All).Generate);
            // The nearest open floor far below the start.
            Vector3Int floor = default;
            for (int i = 0; i < 4000 && floor == default; i++)
            {
                var p = new Vector3Int(i % 63 - 31, 60 + i * 7 % 50, i * 31 % 63 - 31);
                if (world.GetBlock(p) == Blocks.Air && world.GetBlock(p + Vector3Int.up) == Blocks.Air && world.IsSolid(p.x, p.y - 1, p.z)) floor = p;
            }
            Assert.AreNotEqual(default(Vector3Int), floor);
            Vector2Int chunk = VoxelWorld.ChunkOf(floor.x, floor.z);
            for (int z = -3; z <= 3; z++)
            for (int x = -3; x <= 3; x++) world.Light.Prepare(chunk + new Vector2Int(x, z));
            var monsters = new Monsters(world, new System.Random(3));
            var known = new HashSet<Monster>();
            RunMonsters(monsters, BodyAt(floor.x + 0.5f, floor.y + 0.01f, floor.z + 0.5f), 90f, () =>
            {
                foreach (Monster monster in monsters.All)
                {
                    known.Add(monster);
                    Assert.IsTrue(VoxelPhysics.IsFree(world, monster.Box), monster.Kind.Name);
                }
            });
            Assert.Greater(known.Count, 4);
        }

        [Test]
        public void Health_GoesDownAndComesBackAfterAWhile()
        {
            var health = new Health();
            int hurt = 0, died = 0;
            health.Hurt += () => hurt++;
            health.Died += () => died++;
            Assert.IsTrue(health.Take(6));
            Assert.IsFalse(health.Take(6));
            Assert.AreEqual(Health.Most - 6, health.Now);
            for (int i = 0; i < 50; i++) health.Tick(0.1f);
            Assert.AreEqual(Health.Most - 6, health.Now);
            for (int i = 0; i < 400; i++) health.Tick(0.1f);
            Assert.AreEqual(Health.Most, health.Now);
            Assert.IsTrue(health.Take(50));
            Assert.AreEqual((0, 1, 1), (health.Now, hurt, died));
            Assert.IsFalse(health.Take(1));
            health.Reset();
            Assert.AreEqual(Health.Most, health.Now);
        }

        /// <summary>Counts the plants in some chunks around the middle by their stage.</summary>
        static int[] CountGrass(VoxelWorld world, int reach = 4)
        {
            var counts = new int[Growth.Stages + 1];
            for (int z = -reach * Chunk.Size; z < reach * Chunk.Size; z++)
            for (int x = -reach * Chunk.Size; x < reach * Chunk.Size; x++)
            {
                int stage = world.GetStage(At(x, world.SurfaceY(x, z), z));
                if (stage > 0) counts[stage]++;
            }
            return counts;
        }

        static void AssertSameGrass(VoxelWorld a, VoxelWorld b, int reach = 2)
        {
            for (int z = -reach * Chunk.Size; z < reach * Chunk.Size; z++)
            for (int x = -reach * Chunk.Size; x < reach * Chunk.Size; x++)
            {
                Vector3Int spot = At(x, a.SurfaceY(x, z), z);
                Assert.AreEqual(a.GetBlock(spot), b.GetBlock(spot), $"{spot}");
                Assert.AreEqual(a.GetStage(spot), b.GetStage(spot), $"{spot}");
            }
        }

        /// <summary>Lets time pass until every chunk had a turn after it.</summary>
        static void GrowFor(VoxelWorld world, float seconds)
        {
            for (float time = 0f; time < seconds; time += 5f) world.Growth.Tick(5f);
        }

        static Vector3Int FindGrass(VoxelWorld world, int leastStage)
        {
            for (int z = 0; z < 64; z++)
            for (int x = 0; x < 64; x++)
            {
                Vector3Int spot = At(x, world.SurfaceY(x, z), z);
                if (world.GetStage(spot) >= leastStage) return spot;
            }
            Assert.Fail("no grass");
            return default;
        }

        [Test]
        public void Grass_StartsInAnyStageAndGrowsIntoBiggerPatches()
        {
            var world = new VoxelWorld(new Landscape(3).Generate, 3);
            int[] before = CountGrass(world);
            for (int stage = 1; stage <= Growth.Stages; stage++) Assert.Greater(before[stage], 0, $"stage {stage}");
            GrowFor(world, 600f);
            int[] soon = CountGrass(world);
            GrowFor(world, 9000f);
            int[] late = CountGrass(world);
            Assert.Greater(soon[4] + soon[5], before[4] + before[5], "they get taller");
            Assert.Greater(late.Sum(), before.Sum() * 5 / 4, "and there are more of them");
            Assert.Less(late.Sum(), 128 * 128 * 3 / 4, "but some ground always stays open");
            for (int z = -64; z < 64; z++)
            for (int x = -64; x < 64; x++)
            {
                Vector3Int spot = At(x, world.SurfaceY(x, z), z);
                if (world.GetStage(spot) > 0) Assert.AreEqual(world.GetBlock(spot), GrassPatches.PlantOn(world.GetBlock(spot + Vector3Int.down)));
            }
            Assert.AreEqual(0, world.Unsaved.Count, "growing alone has to be worked out again, not saved");
        }

        [Test]
        public void Grass_IsMissingOnlyFromOlderLandAtFirst()
        {
            var world = new VoxelWorld(new Landscape(3, LandGenerator.SprawlingMines).Generate, 3);
            Assert.AreEqual(0, CountGrass(world).Sum());
            GrowFor(world, 900f);
            Assert.Greater(CountGrass(world).Sum(), 500);
        }

        [Test]
        public void Grass_CatchesUpWithWhatItMissed()
        {
            var watched = new VoxelWorld(new Landscape(3).Generate, 3);
            CountGrass(watched, 2);
            GrowFor(watched, 3000f);
            // Every chunk has to be at the same age to compare them.
            double age = watched.Growth.Age;
            var visited = new VoxelWorld(new Landscape(3).Generate, 3);
            visited.Growth.Age = age;
            var grass = new GrassPatches(3);
            for (int z = -2; z < 2; z++)
            for (int x = -2; x < 2; x++) grass.Grow(watched.GetChunk(new Vector2Int(x, z)), new Vector2Int(x, z), age);
            AssertSameGrass(watched, visited);
        }

        [Test]
        public void Grass_IsSavedAndGrowsOnFromThere()
        {
            var world = new VoxelWorld(new Landscape(3).Generate, 3);
            CountGrass(world, 2);
            GrowFor(world, 200f);
            Vector3Int cut = FindGrass(world, 1);
            world.SetBlock(cut, Blocks.Air);
            Assert.AreEqual(0, world.GetStage(cut));

            var looks = new BlockLooks();
            VoxelWorld Reload(double age)
            {
                var land = new Landscape(3);
                var loaded = new VoxelWorld((chunk, coord) =>
                {
                    if (!world.Unsaved.Contains(coord))
                    {
                        land.Generate(chunk, coord);
                        return;
                    }
                    var file = new MemoryStream();
                    ChunkCodec.Write(file, world.GetChunk(coord), looks);
                    file.Position = 0;
                    ChunkCodec.Read(file, chunk, looks);
                }, 3);
                loaded.Growth.Age = age;
                return loaded;
            }

            Vector2Int place = VoxelWorld.ChunkOf(cut.x, cut.z);
            VoxelWorld same = Reload(world.GetChunk(place).GrownUntil);
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                int wx = place.x * Chunk.Size + x, wz = place.y * Chunk.Size + z;
                Vector3Int spot = At(wx, world.SurfaceY(wx, wz), wz);
                Assert.AreEqual(world.GetStage(spot), same.GetStage(spot));
            }
            Assert.Greater(Reload(world.Growth.Age + 2000).GetStage(cut), 0, "it comes back");
        }

        [Test]
        public void Grass_MakesWayForEverythingElse()
        {
            var world = new VoxelWorld(new Landscape(3).Generate, 3);
            Vector3Int spot = FindGrass(world, 3);
            BlockType grass = Blocks.Get(world.GetBlock(spot));
            Assert.IsTrue(grass.IsPlant && grass.Mineable && grass.IsOpen && !grass.Solid);
            Assert.IsFalse(grass.DropsFor(Blocks.Get(Blocks.Air)));

            Vector3 above = spot + new Vector3(0.5f, 1.5f, 0.5f);
            Assert.IsTrue(VoxelPhysics.Raycast(world, above, Vector3.down, 5f, out VoxelHit hit));
            Assert.AreEqual(spot + Vector3Int.down, hit.Block, "it isn't in the way");
            Assert.IsTrue(VoxelPhysics.Raycast(world, above, Vector3.down, 5f, out hit, hitPlants: true));
            Assert.AreEqual(spot, hit.Block);
            Assert.AreEqual(1.5f - PlantShapes.Height(world.GetStage(spot)) / 16f, hit.Distance, 1e-4f);

            int stage = world.GetStage(spot);
            world.SetLook(spot, grass.Id, BlockLooks.Fixed(2));
            Assert.AreEqual(stage, world.GetStage(spot), "a new look doesn't cut it");

            world.SetBlock(spot + Vector3Int.down, Blocks.Air);
            Assert.AreEqual(Blocks.Air, world.GetBlock(spot), "it goes with the ground");
            Assert.AreEqual(0, world.Drops.All.Count);

            spot = FindGrass(world, 1);
            Assert.AreEqual(8, world.AddCube(spot * CarvedBlock.Size, 2, Blocks.Brick, BlockLooks.Follow, 8));
            Assert.AreEqual(Blocks.Carved, world.GetBlock(spot));
            Assert.AreEqual(8, Total(world, spot, Blocks.Brick));
            Assert.AreEqual(0, Total(world, spot, grass.Id), "grass never turns into bits");

            spot = FindGrass(world, 1);
            world.SetBlock(spot + Vector3Int.up, Blocks.Water);
            for (int i = 0; i < 20; i++) world.Water.Tick(0.1f);
            Assert.IsTrue(world.IsWater(spot), "water washes it away");
            Assert.AreEqual(0, world.GetStage(spot));
        }

        [Test]
        public void Grass_IsDrawnAsTallAsItHasGrown()
        {
            var world = new VoxelWorld(new Landscape(3).Generate, 3);
            var looks = new BlockLooks();
            MeshData mesh = new MeshData(), land = new MeshData();
            Vector3Int spot = FindGrass(world, 2);
            Vector2Int coord = VoxelWorld.ChunkOf(spot.x, spot.z);
            Chunk chunk = world.GetChunk(coord);
            ChunkMesher.BuildPlants(world, looks, coord, mesh);
            Assert.AreEqual(chunk.Plants.Count * 8, mesh.Vertices.Count);
            Assert.AreEqual(chunk.Plants.Count * 12, mesh.Triangles.Count);
            var tiles = new[] { Blocks.TallGrass, Blocks.GoldenTallGrass }.Select(id => ChunkMesher.TileRect(looks.For(id)[0].Side)).ToArray();
            int plant = 0;
            foreach (KeyValuePair<int, byte> grown in chunk.Plants)
            {
                int first = plant++ * 8;
                Assert.AreEqual(PlantShapes.Height(grown.Value) / 16f, mesh.Vertices[first + 1].y - mesh.Vertices[first].y, 1e-4f);
                Assert.IsTrue(tiles.Any(tile => tile.Contains((mesh.Uvs[first] + mesh.Uvs[first + 2]) / 2f) && Mathf.Abs(tile.yMax - mesh.Uvs[first + 1].y) < 1e-4f));
                Assert.Greater(mesh.Colors[first].r, 150, "lit by the sky");
            }

            // The land is the same without it.
            ChunkMesher.Build(world, looks, coord, land);
            int faces = land.Vertices.Count;
            foreach (int index in chunk.Plants.Keys.ToList()) world.SetBlock(At(coord.x * 16 + (index & 15), index >> 8, coord.y * 16 + (index >> 4 & 15)), Blocks.Air);
            ChunkMesher.Build(world, looks, coord, land);
            Assert.AreEqual(faces, land.Vertices.Count);
            ChunkMesher.BuildPlants(world, looks, coord, mesh);
            Assert.AreEqual(0, mesh.Vertices.Count);
        }

        /// <summary>A roof of one kind of block over flat ground, with its chunks around the start loaded.</summary>
        static VoxelWorld RoofOf(ushort roof, ushort ground)
        {
            VoxelWorld world = FieldOf(ground);
            for (int z = -48; z < 48; z++)
            for (int x = -48; x < 48; x++)
                world.SetBlock(new Vector3Int(x, 15, z), roof);
            return world;
        }

        [Test]
        public void Leaves_FallFromTreesLieDownAndGo()
        {
            var player = new Vector3(0f, 10f, 0f);
            var leaves = new FallingLeaves(RoofOf(Blocks.OrangeLeaves, Blocks.Stone), new System.Random(1));
            int landed = 0;
            for (int i = 0; i < 1200; i++)
            {
                leaves.Tick(0.05f, player);
                Assert.LessOrEqual(leaves.All.Count, FallingLeaves.Most);
                foreach (FallingLeaf leaf in leaves.All)
                {
                    Assert.AreEqual(Blocks.OrangeLeaves, leaf.Id);
                    Assert.That(leaf.Position.y, Is.InRange(10f, 15f));
                    Assert.That(leaf.Size, Is.InRange(0f, 1f));
                    if (!leaf.Landed) continue;
                    landed++;
                    Assert.Less(leaf.Position.y, 10.05f);
                }
            }
            Assert.Greater(landed, 0);

            // All of them are behind the player now, and nothing is loaded here.
            leaves.Tick(0.05f, player + Vector3.right * 500f);
            Assert.AreEqual(0, leaves.All.Count);
        }

        [Test]
        public void Leaves_OnlyComeFromLeavesWithOpenAirBelow()
        {
            var player = new Vector3(0f, 10f, 0f);
            foreach (VoxelWorld world in new[] { RoofOf(Blocks.Planks, Blocks.Stone), FieldOf(Blocks.OrangeLeaves) })
            {
                // The underside of the field is the bottom of the world.
                var leaves = new FallingLeaves(world, new System.Random(1));
                for (int i = 0; i < 200; i++) leaves.Tick(0.05f, player);
                Assert.AreEqual(0, leaves.All.Count);
            }
        }

        [Test]
        public void Leaves_FloatOnWaterAndBurnInLava()
        {
            var player = new Vector3(0f, 10f, 0f);
            var leaves = new FallingLeaves(RoofOf(Blocks.BlossomLeaves, Blocks.Water), new System.Random(1));
            for (int i = 0; i < 300; i++) leaves.Tick(0.05f, player);
            FallingLeaf[] floating = leaves.All.Where(leaf => leaf.Landed).ToArray();
            Assert.Greater(floating.Length, 0);
            foreach (FallingLeaf leaf in floating) Assert.AreEqual(9f + ChunkMesher.WaterHeight, leaf.Position.y, 0.05f);
            // Also with very short frames, in which they hardly sink.
            leaves.Tick(0.002f, player);
            Assert.GreaterOrEqual(leaves.All.Count(leaf => leaf.Landed), floating.Length);

            leaves = new FallingLeaves(RoofOf(Blocks.BlossomLeaves, Blocks.Lava), new System.Random(1));
            for (int i = 0; i < 300; i++)
            {
                leaves.Tick(0.05f, player);
                Assert.IsFalse(leaves.All.Any(leaf => leaf.Landed));
            }
        }

        [Test]
        public void Leaves_AreDrawnFromBothSides()
        {
            var mesh = new MeshData();
            var look = new BlockLook { Top = 5 };
            ChunkMesher.AddLeaf(mesh, new FallingLeaf { Turn = 1f, Tip = 0.4f, Roll = -0.7f, Size = 1f, Part = 1234 }, Vector3.one, 0.2f, look);
            Assert.AreEqual(8, mesh.Vertices.Count);
            Rect tile = ChunkMesher.TileRect(look.Top);
            foreach (Vector2 uv in mesh.Uvs) Assert.IsTrue(tile.Contains(uv));
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[i]], b = mesh.Vertices[mesh.Triangles[i + 1]], c = mesh.Vertices[mesh.Triangles[i + 2]];
                Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a).normalized, mesh.Normals[mesh.Triangles[i]]), 0.999f);
            }
            Assert.AreEqual(-1f, Vector3.Dot(mesh.Normals[0], mesh.Normals[4]), 0.001f);
        }
    }

    /// <summary>Cutting and filling whole cubes of voxels, by their lowest corner.</summary>
    static class CubeExtensions
    {
        static List<Vector3Int> Cube(Vector3Int corner, int size)
        {
            var voxels = new List<Vector3Int>();
            for (int i = 0; i < size * size * size; i++) voxels.Add(corner + new Vector3Int(i % size, i / size / size, i / size % size));
            return voxels;
        }

        public static void RemoveCube(this VoxelWorld world, Vector3Int corner, int size) =>
            world.RemoveVoxels(Cube(corner, size), new Dictionary<ushort, int>());

        public static int AddCube(this VoxelWorld world, Vector3Int corner, int size, ushort id, byte look, int most) =>
            world.AddVoxels(Cube(corner, size), id, look, most);
    }
}
