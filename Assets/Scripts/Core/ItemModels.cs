using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Models of everything that can be carried, one block big around their middle. Blocks are cubes,
    /// bits are a few little cubes, pipes are a short piece of pipe and items are thin pictures.
    /// </summary>
    public sealed class ItemModels
    {
        // A straight piece of pipe with a ring at both ends.
        const int LeftAndRight = (1 << 2) | (1 << 3);

        readonly Func<int, Color32[]> pixelsOfTile;
        readonly PipeShapes pipeShapes = new PipeShapes();
        readonly Dictionary<(ushort Id, BlockLook Look), MeshData> models = new Dictionary<(ushort, BlockLook), MeshData>();

        public ItemModels(Func<int, Color32[]> pixelsOfTile)
        {
            this.pixelsOfTile = pixelsOfTile;
            Arm = new MeshData();
            ChunkMesher.AddArm(Arm, BlockLooks.ItemTile(Blocks.HandTexture));
            Center(Arm);
        }

        /// <summary>The player's arm, pointing up.</summary>
        public MeshData Arm { get; }

        public MeshData Get(ushort id, BlockLook look)
        {
            if (models.TryGetValue((id, look), out MeshData model)) return model;
            BlockType block = Blocks.Get(id);
            model = new MeshData();
            if (block.IsBits) ChunkMesher.AddBits(model, look);
            else if (block.IsItem || block.IsPlant) ChunkMesher.AddPicture(model, pixelsOfTile(look.Side), look.Side);
            else if (block.IsPipe) ChunkMesher.AddShape(model, pipeShapes.Frame(LeftAndRight, LeftAndRight, LeftAndRight, block.IsSorter), look);
            else if (block.IsTorch) ChunkMesher.AddShape(model, TorchShapes.Get(1), look);
            else ChunkMesher.AddCube(model, Vector3.zero, 1f, look);
            Center(model);
            models.Add((id, look), model);
            return model;
        }

        static void Center(MeshData model)
        {
            for (int i = 0; i < model.Vertices.Count; i++) model.Vertices[i] -= Vector3.one * 0.5f;
        }
    }
}
