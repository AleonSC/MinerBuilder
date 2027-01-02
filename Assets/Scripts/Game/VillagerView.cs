using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Runs the villagers around the player and draws them.</summary>
    public sealed class VillagerView : MonoBehaviour
    {
        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;

        CreatureMesh mesh;

        public Villagers Villagers { get; private set; }

        void Start()
        {
            WorldState state = worldView.State;
            Villagers = new Villagers(worldView.World, LandGenerator.Create(state.Land, state.Seed, state.Biomes), new System.Random());
            mesh = new CreatureMesh("Villagers", VillagerKind.All, worldView, transform);
        }

        void OnDestroy() => mesh?.Destroy();

        void Update()
        {
            if (player.Paused) return;
            Villagers.Tick(Mathf.Min(Time.deltaTime, 0.05f), player.transform.position);
            mesh.Draw(Villagers.All, player.transform.position);
        }
    }
}
