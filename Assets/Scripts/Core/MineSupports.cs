using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// The chiselled wood that holds up mines: posts on a sole plate, braced against the beam above, with iron straps and
    /// boards under the roof. Each piece is made once and then used all over the mine.
    /// </summary>
    public sealed class MineSupports
    {
        /// <summary>The carved blocks of one support, by how far they are from the block it was asked for.</summary>
        public sealed class Piece
        {
            public readonly Dictionary<Vector3Int, CarvedBlock> Cells = new Dictionary<Vector3Int, CarvedBlock>();
        }

        /// <summary>How many kinds of frames there are, which only differ in their roof boards.</summary>
        public const int Variants = 4;

        const int Size = CarvedBlock.Size;
        /// <summary>Voxels from the underside of a beam to the roof.</summary>
        const int BeamDepth = 9;
        /// <summary>How far braces reach out and down from a post.</summary>
        const int Brace = 14;

        enum Kind { Frame, StairsFrame, Fallen, Hall, Porch, PorchPost, PorchFoot }

        readonly Dictionary<(Kind Kind, Vector3Int Forward, int Variant), Piece> pieces = new Dictionary<(Kind, Vector3Int, int), Piece>();
        // The piece being made, and where its passage leads.
        Piece piece;
        Vector3Int forward, right;

        /// <summary>A frame in a passage 3 wide and 3 high, from the lowest open block in the middle of it.</summary>
        public Piece Frame(Vector3Int forward, int variant) => Find(Kind.Frame, forward, variant);

        /// <summary>A frame on stairs, which are 4 high.</summary>
        public Piece StairsFrame(Vector3Int forward) => Find(Kind.StairsFrame, forward, 0);

        /// <summary>A frame that came down. It leaves one side free to walk past: the left for 0 and the right for 1.</summary>
        public Piece Fallen(Vector3Int forward, int side) => Find(Kind.Fallen, forward, side);

        /// <summary>Everything in a hall 7 wide and 4 high, from the middle of its start.</summary>
        public Piece Hall(Vector3Int forward, int length) => Find(Kind.Hall, forward, length);

        /// <summary>The roof where stairs come out, with the tops of its four posts, from the last step.</summary>
        public Piece Porch(Vector3Int forward) => Find(Kind.Porch, forward, 0);

        /// <summary>One block of a post under that roof.</summary>
        public CarvedBlock PorchPost(bool foot) => Find(foot ? Kind.PorchFoot : Kind.PorchPost, Vector3Int.forward, 0).Cells[Vector3Int.zero];

        Piece Find(Kind kind, Vector3Int forward, int variant)
        {
            if (pieces.TryGetValue((kind, forward, variant), out Piece found)) return found;
            piece = new Piece();
            this.forward = forward;
            right = new Vector3Int(forward.z, 0, -forward.x);
            switch (kind)
            {
                case Kind.Frame:
                    AddFrame(3 * Size);
                    AddFrameBoards(variant);
                    break;
                case Kind.StairsFrame:
                    AddFrame(4 * Size);
                    for (int i = 0; i < 4; i++) Box(i * 12 - 22, 4 * Size - 2, 0, i * 12 - 14, 4 * Size, Size, Blocks.Planks);
                    break;
                case Kind.Fallen:
                    AddFallen(variant == 0 ? 1 : -1);
                    break;
                case Kind.Hall:
                    AddHall(variant);
                    break;
                case Kind.Porch:
                    AddPorch();
                    break;
                default:
                    if (kind == Kind.PorchFoot) Box(-6, 0, 2, 6, 3, 14, Blocks.Stone);
                    Box(-4, kind == Kind.PorchFoot ? 3 : 0, 4, 4, Size, 12, Blocks.Log);
                    break;
            }
            pieces.Add((kind, forward, variant), piece);
            return piece;
        }

        // Sizes below are in voxels. They count to the right from the middle of the passage, up from its floor, and
        // forward from where the block starts that the piece was asked for.

        void AddFrame(int height)
        {
            AddPost(1, height);
            AddPost(-1, height);
            int beam = height - BeamDepth;
            Box(-24, beam, 4, 24, beam + 7, 12, Blocks.Planks);
            // Wedges hold it tight against the roof.
            SideBox(1, 17, beam + 7, 6, 24, height, 10, Blocks.Planks);
            SideBox(-1, 17, beam + 7, 6, 24, height, 10, Blocks.Planks);
        }

        /// <param name="side">1 for the right wall and -1 for the left.</param>
        void AddPost(int side, int height)
        {
            int beam = height - BeamDepth;
            SideBox(side, 14, 0, 2, 24, 2, 14, Blocks.Planks);
            SideBox(side, 16, 2, 5, 23, beam, 11, Blocks.Log);
            for (int i = 0; i < Brace; i++)
                SideBox(side, 16 - i, beam - Brace - 1 + i, 5, 17 - i, Mathf.Min(beam - Brace + 4 + i, beam), 11, Blocks.Log);
            SideBox(side, 15, beam - 4, 4, 24, beam - 1, 12, Blocks.Iron);
        }

        void AddFrameBoards(int variant)
        {
            for (int i = 0; i < 4; i++)
            {
                // Rough ends, which look random enough.
                int back = 3 + (variant * 5 + i * 7) % 9, front = 3 + (variant * 7 + i * 4 + 2) % 9;
                Box(i * 12 - 22, 3 * Size - 2, -back, i * 12 - 14, 3 * Size, Size + front, Blocks.Planks);
            }
        }

        /// <param name="side">Where the post still stands, as for <see cref="AddPost"/>. Nothing may get in the way on the other one.</param>
        void AddFallen(int side)
        {
            const int height = 3 * Size;
            AddPost(side, height);
            // The beam slid off and leans on the post.
            for (int i = 0; i < 28; i++)
            {
                int middle = i * 27 / 20;
                SideBox(side, i - 6, Mathf.Max(middle - 6, 0), 11, i - 5, Mathf.Min(middle + 6, height - 2), 19, Blocks.Planks);
            }
            // What is left of the other post, and rock from the roof.
            for (int i = 0; i < 14; i++) SideBox(side, 7 + i / 3, 0, 18 + i, 13 + i / 3, 6, 19 + i, Blocks.Log);
            SideBox(side, -7, 0, 21, -2, 4, 27, Blocks.Stone);
            SideBox(side, 0, 0, 25, 6, 5, 31, Blocks.Stone);
            SideBox(side, -3, 0, 28, 1, 2, 32, Blocks.Stone);
            SideBox(side, 15, 0, 19, 22, 6, 25, Blocks.Stone);
            SideBox(side, 19, 0, 26, 23, 3, 30, Blocks.CoalOre);
            SideBox(side, 7, 0, 3, 12, 3, 8, Blocks.Stone);
            SideBox(side, -5, 0, 5, 0, 2, 9, Blocks.Stone);
            SideBox(side, 2, 0, 0, 5, 2, 4, Blocks.CoalOre);
        }

        void AddHall(int length)
        {
            const int height = 4 * Size, beam = height - BeamDepth, side = 7 * Size / 2;
            foreach (int step in new[] { 1, length - 2 })
            {
                int middle = step * Size + Size / 2;
                Box(-side, beam, middle - 4, side, beam + 7, middle + 4, Blocks.Planks);
                foreach (int post in new[] { -2 * Size, 2 * Size })
                {
                    Box(post - 7, 0, middle - 7, post + 7, 2, middle + 7, Blocks.Planks);
                    Box(post - 4, 2, middle - 4, post + 4, beam, middle + 4, Blocks.Log);
                    for (int i = 4; i < 4 + Brace; i++)
                    {
                        int low = beam - Brace - 5 + i, high = Mathf.Min(low + 6, beam);
                        Box(post + i, low, middle - 3, post + i + 1, high, middle + 3, Blocks.Log);
                        Box(post - i - 1, low, middle - 3, post - i, high, middle + 3, Blocks.Log);
                        Box(post - 3, low, middle + i, post + 3, high, middle + i + 1, Blocks.Log);
                        Box(post - 3, low, middle - i - 1, post + 3, high, middle - i, Blocks.Log);
                    }
                    Box(post - 5, beam - 4, middle - 5, post + 5, beam - 1, middle + 5, Blocks.Iron);
                }
            }
            foreach (int post in new[] { -2 * Size, 2 * Size }) Box(post - 3, beam + 1, 0, post + 3, beam + 6, length * Size, Blocks.Planks);
            for (int step = 0; step < length; step++) Box(-side, height - 2, step * Size + 2, side, height, step * Size + 12, Blocks.Planks);
        }

        void AddPorch()
        {
            // The ground is one block above the last step, and the roof three above that.
            const int eaves = 4 * Size, back = -3 * Size, overhang = 9;
            foreach (int start in new[] { back, 0 })
            {
                foreach (int side in new[] { 1, -1 })
                {
                    SideBox(side, 28, eaves - Size, start + 4, 36, eaves, start + 12, Blocks.Log);
                    for (int i = 0; i < Brace; i++)
                        SideBox(side, 28 - i, eaves - Size + i, start + 5, 29 - i, Mathf.Min(eaves - Size + 6 + i, eaves), start + 11, Blocks.Log);
                    SideBox(side, 27, eaves - 5, start + 3, 37, eaves - 2, start + 13, Blocks.Iron);
                }
                Box(-43, eaves, start + 4, 43, eaves + 7, start + 12, Blocks.Planks);
                Box(-3, eaves + 7, start + 5, 3, eaves + 24, start + 11, Blocks.Log);
            }
            foreach (int side in new[] { 1, -1 }) SideBox(side, 28, eaves + 7, back - 6, 36, eaves + 12, Size + 6, Blocks.Planks);
            for (int i = 0; i < 50; i++)
            {
                int y = eaves + 4 + i / 2;
                foreach (int side in new[] { 1, -1 }) SideBox(side, 49 - i, y, back - overhang, 50 - i, y + 4, Size + overhang, Blocks.Planks);
            }
            Box(-3, eaves + 27, back - overhang, 3, eaves + 31, Size + overhang, Blocks.Log);
        }

        /// <summary>A box on the right, or the same on the left if the side is -1.</summary>
        void SideBox(int side, int fromRight, int fromUp, int fromForward, int toRight, int toUp, int toForward, ushort id)
        {
            if (side > 0) Box(fromRight, fromUp, fromForward, toRight, toUp, toForward, id);
            else Box(-toRight, fromUp, fromForward, -fromRight, toUp, toForward, id);
        }

        void Box(int fromRight, int fromUp, int fromForward, int toRight, int toUp, int toForward, ushort id)
        {
            for (int up = fromUp; up < toUp; up++)
            for (int ahead = fromForward; ahead < toForward; ahead++)
            for (int side = fromRight; side < toRight; side++)
            {
                // The passage's middle runs through the middle of a block. Voxels that count backwards start at its other end.
                int across = side + Size / 2;
                int x = right.x + forward.x > 0 ? 0 : CarvedBlock.Mask, z = right.z + forward.z > 0 ? 0 : CarvedBlock.Mask;
                var voxel = new Vector3Int(x, up, z) + right * across + forward * ahead;
                Vector3Int block = VoxelWorld.BlockOfVoxel(voxel);
                if (!piece.Cells.TryGetValue(block, out CarvedBlock carved))
                    piece.Cells.Add(block, carved = new CarvedBlock(Blocks.Air, BlockLooks.Follow));
                carved.Set(voxel.x & CarvedBlock.Mask, voxel.y & CarvedBlock.Mask, voxel.z & CarvedBlock.Mask, id);
            }
        }
    }
}
