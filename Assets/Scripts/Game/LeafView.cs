using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Runs the leaves that fall from the trees around the player and draws them, all in one mesh.</summary>
    public sealed class LeafView : MonoBehaviour
    {
        // Two pixels of a block's picture, drawn a little bigger than on its tree so a leaf is easy to see.
        const float Size = 2.6f / BlockAtlas.TileSize;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;

        FallingLeaves leaves;
        LooseMesh mesh;

        void Start()
        {
            leaves = new FallingLeaves(worldView.World, new System.Random());
            // Their shadows would be too small to see and only flicker.
            mesh = new LooseMesh("Leaves", transform, worldView.BlockMaterial, shadows: false);
        }

        void OnDestroy() => mesh?.Destroy();

        void Update()
        {
            if (player.Paused) return;
            // A long hitch must not turn into one huge step.
            leaves.Tick(Mathf.Min(Time.deltaTime, 0.05f), player.transform.position);

            mesh.Begin(player.transform.position);
            foreach (FallingLeaf leaf in leaves.All)
            {
                mesh.Data.Light = worldView.LightOn(leaf.Position);
                ChunkMesher.AddLeaf(mesh.Data, leaf, leaf.Position - mesh.Origin, Size, worldView.Looks.Resolve(leaf.Id, leaf.Look));
            }
            mesh.End();
        }
    }
}
