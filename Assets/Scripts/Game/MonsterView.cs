using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Runs the monsters around the player, draws them and lets them hurt the player.</summary>
    public sealed class MonsterView : MonoBehaviour
    {
        const float Shove = 7f;

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;
        [SerializeField] Transform head;

        CreatureMesh mesh;

        public Monsters Monsters { get; private set; }

        void Start()
        {
            Monsters = new Monsters(worldView.World, new System.Random());
            mesh = new CreatureMesh("Monsters", MonsterKind.All, worldView, transform);
            Monsters.Struck += OnStruck;
            Monsters.Noticed += monster => Play("monster_growl", monster);
            Monsters.Hurt += monster => Play("monster_hurt", monster);
            Monsters.Died += monster => Play("monster_die", monster);
        }

        void OnDestroy() => mesh?.Destroy();

        void Update()
        {
            if (player.Paused) return;
            Monsters.Tick(Mathf.Min(Time.deltaTime, 0.05f), player.Body, head.position);
            mesh.Draw(Monsters.All, player.transform.position);
        }

        void OnStruck(Monster monster)
        {
            // After dying the player is somewhere else, with full health.
            if (player.Health.Take(monster.Breed.Damage) && player.Health.Now < Health.Most)
                player.Push((player.transform.position - monster.Position).normalized * Shove);
        }

        /// <summary>Plays a sound where a monster is. The bigger it is, the deeper it sounds.</summary>
        static void Play(string sound, Monster monster) =>
            Sounds.PlayAt(sound, monster.Box.center, 0.9f, Mathf.Lerp(1.45f, 0.65f, monster.Kind.Height / 2f));
    }
}
