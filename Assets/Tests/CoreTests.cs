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
            ChunkMesher.Build(world, Vector2Int.zero, mesh);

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
            ChunkMesher.Build(world, Vector2Int.zero, mesh);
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
    }
}
