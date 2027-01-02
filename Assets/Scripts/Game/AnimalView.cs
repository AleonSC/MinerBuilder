using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Runs the animals around the player and draws them.</summary>
    public sealed class AnimalView : MonoBehaviour
    {
        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;

        Animals animals;
        CreatureMesh mesh;

        void Start()
        {
            animals = new Animals(worldView.World, new System.Random());
            mesh = new CreatureMesh("Animals", AnimalKind.All, worldView, transform);
        }

        void OnDestroy() => mesh?.Destroy();

        void Update()
        {
            if (player.Paused) return;
            // A long hitch must not turn into one huge step.
            animals.Tick(Mathf.Min(Time.deltaTime, 0.05f), player.transform.position, player.transform.forward);
            mesh.Draw(animals.All, player.transform.position);
        }
    }
}
