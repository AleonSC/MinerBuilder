using System;
using System.Text;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Puts where the player is into words, for the info that F3 shows.</summary>
    public static class PlaceInfo
    {
        // Clockwise from a yaw of 0.
        static readonly string[] Directions = { "North (+Z)", "East (+X)", "South (-Z)", "West (-X)" };

        /// <summary>The way someone looks, from how far they have turned in degrees.</summary>
        public static string Facing(float yaw) => Directions[Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 90f) % 4];

        /// <summary>One line for each thing there is to know about a place.</summary>
        /// <param name="feet">Where the player stands.</param>
        /// <param name="target">What is under the crosshair, or null if nothing is in reach.</param>
        public static string Describe(VoxelWorld world, LandGenerator land, Vector3 feet, float yaw, VoxelHit? target)
        {
            Vector3Int block = Vector3Int.FloorToInt(feet);
            Vector2Int chunk = VoxelWorld.ChunkOf(block.x, block.z);
            var text = new StringBuilder();
            // Always with a point, because a decimal comma would run into the ones between the numbers.
            text.Append(FormattableString.Invariant($"Position: {feet.x:0.00}, {feet.y:0.00}, {feet.z:0.00}\n"));
            text.Append($"Block: {Spot(block)}\n");
            text.Append($"Chunk: {chunk.x}, {chunk.y}\n");
            text.Append($"Facing: {Facing(yaw)}\n");
            text.Append($"Biome: {land.PlaceName(block.x, block.z)}\n");
            text.Append(world.Light.IsReady(chunk)
                ? $"Light: {world.Light.At(block)} (sky {world.Light.SkyAt(block)}, blocks {world.Light.GlowAt(block)})\n"
                : "Light: not known yet\n");
            text.Append(target is VoxelHit hit ? $"Looking at: {Blocks.Get(hit.Id).Name} ({Spot(hit.Block)})" : "Looking at: nothing in reach");
            return text.ToString();
        }

        static string Spot(Vector3Int p) => $"{p.x}, {p.y}, {p.z}";
    }
}
