using System.IO;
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
        public void Terrain_IsTheSameForTheSameSeed()
        {
            var a = new VoxelWorld(new TerrainGenerator(5).Generate);
            var b = new VoxelWorld(new TerrainGenerator(5).Generate);
            b.GetChunk(new Vector2Int(1, 0));
            for (int x = -20; x < 20; x++)
            for (int y = 0; y < Chunk.Height; y++)
                Assert.AreEqual(a.GetBlock(x, y, 3), b.GetBlock(x, y, 3));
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
            Assert.AreEqual(0, inventory.Add(Blocks.Dirt, Inventory.MaxStack));
            Assert.AreEqual(0, inventory.Add(Blocks.Dirt, 1));
            Assert.AreEqual(1, inventory[1].Count);
            Assert.IsFalse(inventory.HasRoomFor(Blocks.Stone));
            Assert.AreEqual(4, inventory.Add(Blocks.Stone, 4));
            Assert.IsTrue(inventory.TakeOne(1));
            Assert.IsTrue(inventory[1].IsEmpty);
            Assert.IsFalse(inventory.TakeOne(1));
            Assert.IsTrue(inventory.HasRoomFor(Blocks.Stone));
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
            var used = new System.Collections.Generic.HashSet<int>();
            for (int tile = 0; tile < BlockLooks.Styles.Length * Blocks.Textures.Count; tile++) used.Add(tile);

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
            Assert.Greater(added, 300);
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

        static string TemporaryFolder() => Path.Combine(Path.GetTempPath(), "MinerBuilderTests", System.Guid.NewGuid().ToString("N"));

        [Test]
        public void Save_EditedWorldComesBackTheSame()
        {
            string path = TemporaryFolder();
            try
            {
                var terrain = new TerrainGenerator(9);
                var looks = new BlockLooks();
                looks.AddCustom(Blocks.Log, "Mine");
                var folder = new WorldFolder(path, looks);
                var world = new VoxelWorld(terrain.Generate);
                world.SetBlock(new Vector3Int(-1, 40, -1), Blocks.Log, looks.Find(Blocks.Log, "Mine"));
                world.SetBlock(new Vector3Int(20, 5, 3), Blocks.Air);
                Assert.AreEqual(2, world.Unsaved.Count, "reading neighbours must not mark them");
                foreach (Vector2Int coord in new System.Collections.Generic.List<Vector2Int>(world.Unsaved))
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
                    if (!laterFolder.TryLoadChunk(coord, chunk)) terrain.Generate(chunk, coord);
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
                Assert.IsTrue(new WorldFolder(path, fewerLooks).TryLoadChunk(new Vector2Int(-1, -1), chunkWithout));
                Assert.AreEqual(Blocks.Log, chunkWithout[15, 40, 15]);
                Assert.AreEqual(BlockLooks.Follow, chunkWithout.GetLook(15, 40, 15));
            }
            finally
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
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
                    Seed = -77, HasPlayer = true, Position = new Vector3(1.5f, 20f, -3f), Yaw = 90f, Pitch = -10f, SelectedSlot = 4,
                    Items = new[] { default, new ItemStack { Id = Blocks.IronOre, Count = 12 } },
                };
                state.PlacingLooks[Blocks.Sand] = BlockLooks.Fixed(5);
                folder.SaveState(state);
                folder.SaveState(state);

                WorldState loaded = folder.LoadState();
                Assert.AreEqual(-77, loaded.Seed);
                Assert.IsTrue(loaded.HasPlayer);
                Assert.AreEqual(state.Position, loaded.Position);
                Assert.AreEqual(90f, loaded.Yaw);
                Assert.AreEqual(-10f, loaded.Pitch);
                Assert.AreEqual(4, loaded.SelectedSlot);
                Assert.IsTrue(loaded.Items[0].IsEmpty);
                Assert.AreEqual(Blocks.IronOre, loaded.Items[1].Id);
                Assert.AreEqual(12, loaded.Items[1].Count);
                Assert.AreEqual(BlockLooks.Fixed(5), loaded.PlacingLooks[Blocks.Sand]);

                string file = Path.Combine(path, "world.dat");
                byte[] whole = File.ReadAllBytes(file);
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
                    AssertFileProblem(() => folder.TryLoadChunk(Vector2Int.zero, target));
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
    }
}
