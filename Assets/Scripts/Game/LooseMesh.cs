using UnityEngine;
using UnityEngine.Rendering;

namespace MinerBuilder
{
    /// <summary>One mesh, rebuilt as often as needed, for small things around the player.</summary>
    public sealed class LooseMesh
    {
        readonly Mesh mesh;
        readonly Transform view;
        bool wasEmpty = true;

        /// <summary>Fill this between <see cref="Begin"/> and <see cref="End"/>, with positions relative to <see cref="Origin"/>.</summary>
        public MeshData Data { get; } = new MeshData();
        public Vector3Int Origin { get; private set; }

        public LooseMesh(string label, Transform parent, Material material, bool shadows = true)
        {
            mesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            var owner = new GameObject(label);
            view = owner.transform;
            view.SetParent(parent, false);
            owner.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!shadows) renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Starts over. Far from the world's middle floats get too coarse, so it measures from nearby.</summary>
        public void Begin(Vector3 near)
        {
            Origin = Vector3Int.FloorToInt(near);
            Data.Clear();
        }

        public void End()
        {
            bool empty = Data.Vertices.Count == 0;
            if (empty && wasEmpty) return;
            wasEmpty = empty;
            view.localPosition = Origin;
            Data.CopyTo(mesh);
        }

        public void Destroy() => Object.Destroy(mesh);
    }
}
