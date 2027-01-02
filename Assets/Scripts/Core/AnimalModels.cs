using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// Builds animals out of their boxes, in the pose they have right now. All their pictures are in one texture, on top of
    /// each other in the order of <see cref="Pictures"/>.
    /// </summary>
    public sealed class AnimalModels
    {
        /// <summary>How wide and high each picture is, in pixels.</summary>
        public const int PictureSize = 64;
        const float Pixel = 1f / 16f;

        readonly List<string> pictures = new List<string>();
        readonly Dictionary<(AnimalKind Kind, int Picture), MeshData[]> models = new Dictionary<(AnimalKind, int), MeshData[]>();

        public IReadOnlyList<string> Pictures => pictures;

        public AnimalModels(IReadOnlyList<AnimalKind> kinds)
        {
            foreach (AnimalKind kind in kinds) pictures.AddRange(kind.Pictures);
            int first = 0;
            foreach (AnimalKind kind in kinds)
            {
                for (int i = 0; i < kind.Pictures.Length; i++)
                    models.Add((kind, i), System.Array.ConvertAll(kind.Parts, part => Build(part, first + i)));
                first += kind.Pictures.Length;
            }
        }

        /// <summary>Where each face of a box is on its picture, in pixels from the top left. Numbered like <see cref="ChunkMesher.Directions"/>.</summary>
        public static RectInt FaceOn(AnimalPart part, int direction)
        {
            int w = part.Size.x, h = part.Size.y, d = part.Size.z, x = part.Picture.x, y = part.Picture.y;
            switch (direction)
            {
                case 0: return new RectInt(x, y, w, d);
                case 1: return new RectInt(x + w, y, w, d);
                case 2: return new RectInt(x, y + d, d, h);
                case 4: return new RectInt(x + d, y + d, w, h);
                case 3: return new RectInt(x + d + w, y + d, d, h);
                default: return new RectInt(x + d * 2 + w, y + d, w, h);
            }
        }

        MeshData Build(AnimalPart part, int picture)
        {
            var mesh = new MeshData();
            Vector3 size = part.Size;
            for (int d = 0; d < 6; d++)
            {
                RectInt face = FaceOn(part, d);
                // Wings are flat and have only a top and a bottom.
                if (face.width == 0 || face.height == 0) continue;
                // Pull in from the edge a hair, or rounding picks up the pixels next door.
                const float inset = 0.02f;
                int down = picture * PictureSize;
                var uv = new Rect((face.x + inset) / PictureSize, 1f - (down + face.yMax - inset) / (pictures.Count * PictureSize),
                    (face.width - inset * 2f) / PictureSize, (face.height - inset * 2f) / (pictures.Count * PictureSize));
                // Both wings share a picture, which is drawn for the right one.
                if (part.Motion == PartMotion.LeftWing) uv = new Rect(uv.xMax, uv.y, -uv.width, uv.height);
                Vector3 corner = part.From - part.Pivot + Vector3.Scale(ChunkMesher.FaceCorner(d, 0), size);
                ChunkMesher.AddFace(mesh, d, corner * Pixel, new Vector2(face.width, face.height) * Pixel, uv);
            }
            return mesh;
        }

        /// <summary>Adds an animal, with its feet at a place and in the light that the mesh has now.</summary>
        public void Add(MeshData into, Animal animal, Vector3 feet)
        {
            AnimalKind kind = animal.Kind;
            MeshData[] model = models[(kind, animal.Picture)];
            float pace = Mathf.Clamp01(animal.Speed / kind.WalkSpeed);
            float step = animal.Walked / kind.Stride * Mathf.PI * 2f;
            Color32 light = into.Light;
            feet.y += Mathf.Abs(Mathf.Sin(step / 2f)) * kind.Hop * pace;
            for (int i = 0; i < model.Length; i++)
            {
                AnimalPart part = kind.Parts[i];
                bool spread = part.Motion == PartMotion.RightWing || part.Motion == PartMotion.LeftWing;
                if (animal.Flying ? part.Motion == PartMotion.FoldedWing : spread && kind.Way == AnimalWay.Perches) continue;
                into.Light = part.Shines ? new Color32(light.r, light.g, light.b, 255) : light;
                Append(into, model[i], feet, part.Pivot * Pixel, TurnOf(part.Motion, animal, step, pace), animal.Lean, animal.Yaw);
            }
            into.Light = light;
        }

        /// <summary>How far a part is turned right now, in degrees around each axis.</summary>
        static Vector3 TurnOf(PartMotion motion, Animal animal, float step, float pace)
        {
            float swing = Mathf.Sin(step) * pace;
            // Big wings are held still unless it has to climb.
            bool soars = animal.Kind.Way == AnimalWay.Soars;
            float wing = (soars ? 6f : animal.Flying ? 5f : 20f)
                + Mathf.Sin(animal.Age * animal.Kind.WingBeat) * (soars ? Mathf.Lerp(3f, 32f, animal.Rise) : 50f);
            switch (motion)
            {
                case PartMotion.Head: return new Vector3(animal.Bow * (animal.Kind.Graze + Mathf.Sin(animal.Age * 6f) * 5f), 0f, 0f);
                case PartMotion.Tail: return new Vector3(0f, Mathf.Sin(animal.Age * 1.5f) * 6f + swing * 18f, 0f);
                case PartMotion.Leg when animal.Flying:
                case PartMotion.OtherLeg when animal.Flying: return new Vector3(75f, 0f, 0f);
                case PartMotion.Leg: return new Vector3(swing * 32f, 0f, 0f);
                case PartMotion.OtherLeg: return new Vector3(swing * -32f, 0f, 0f);
                // Out in front while it fights, and down with a blow.
                case PartMotion.Arm: return new Vector3(Mathf.Lerp(swing * -32f, Mathf.Sin(animal.Age * 2.5f) * 6f - 85f, animal.Raise) + animal.Blow * 50f, 0f, 0f);
                case PartMotion.OtherArm: return new Vector3(Mathf.Lerp(swing * 32f, Mathf.Sin(animal.Age * 2.5f + 1f) * 6f - 85f, animal.Raise) + animal.Blow * 50f, 0f, 0f);
                case PartMotion.RightWing: return new Vector3(0f, 0f, wing);
                case PartMotion.LeftWing: return new Vector3(0f, 0f, -wing);
                default: return Vector3.zero;
            }
        }

        static void Append(MeshData into, MeshData part, Vector3 feet, Vector3 pivot, Vector3 turn, float lean, float yaw)
        {
            int first = into.Vertices.Count;
            // Around z, then x, then y, like Unity does.
            Spin roll = new Spin(turn.z), pitch = new Spin(turn.x), side = new Spin(turn.y), over = new Spin(-lean), whole = new Spin(yaw);
            Vector3 Turn(Vector3 v)
            {
                (v.x, v.y) = roll.Turn(v.x, v.y);
                (v.y, v.z) = pitch.Turn(v.y, v.z);
                (v.z, v.x) = side.Turn(v.z, v.x);
                return v;
            }
            Vector3 Face(Vector3 v)
            {
                (v.x, v.y) = over.Turn(v.x, v.y);
                (v.z, v.x) = whole.Turn(v.z, v.x);
                return v;
            }
            foreach (Vector3 vertex in part.Vertices) into.Vertices.Add(feet + Face(pivot + Turn(vertex)));
            foreach (Vector3 normal in part.Normals) into.Normals.Add(Face(Turn(normal)));
            into.Uvs.AddRange(part.Uvs);
            for (int i = 0; i < part.Vertices.Count; i++) into.Colors.Add(into.Light);
            foreach (int corner in part.Triangles) into.Triangles.Add(first + corner);
        }

        /// <summary>A turn by some degrees, from the first axis toward the second.</summary>
        readonly struct Spin
        {
            readonly float sin, cos;

            public Spin(float degrees)
            {
                sin = Mathf.Sin(degrees * Mathf.Deg2Rad);
                cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
            }

            public (float, float) Turn(float a, float b) => (a * cos - b * sin, a * sin + b * cos);
        }
    }
}
