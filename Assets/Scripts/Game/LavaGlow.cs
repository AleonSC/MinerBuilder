using System.Collections.Generic;
using UnityEngine;

namespace MinerBuilder
{
    /// <summary>Lights up the caves around the lava nearest to the player, and lets it bubble.</summary>
    public sealed class LavaGlow : MonoBehaviour
    {
        const int Count = 10;
        const float Distance = 48f, Range = 22f, Brightness = 16f;
        const float FadePerSecond = 1.5f, LookInterval = 0.25f;
        static readonly Color Tint = new Color(1f, 0.5f, 0.16f);

        [SerializeField] WorldView worldView;
        [SerializeField] PlayerController player;

        readonly Light[] lights = new Light[Count];
        readonly Vector3[] places = new Vector3[Count];
        readonly List<Vector3> spots = new List<Vector3>();
        AudioSource bubbling;
        float wait;

        void Start()
        {
            for (int i = 0; i < Count; i++)
            {
                var child = new GameObject("Light");
                child.transform.SetParent(transform, false);
                lights[i] = child.AddComponent<Light>();
                lights[i].type = LightType.Point;
                lights[i].color = Tint;
                lights[i].range = Range;
                lights[i].intensity = 0f;
            }
            bubbling = Sounds.AddLoop("lava_loop", transform, inWorld: true);
        }

        void Update()
        {
            wait -= Time.deltaTime;
            if (wait <= 0f)
            {
                wait = LookInterval;
                worldView.FindLava(player.transform.position, Distance, Count, spots);
            }

            // A light goes out before it moves to another place, so nothing jumps.
            for (int i = 0; i < Count; i++)
            {
                Light lamp = lights[i];
                bool stays = spots.Contains(places[i]);
                lamp.intensity = Mathf.MoveTowards(lamp.intensity, stays ? Brightness : 0f, Brightness * FadePerSecond * Time.deltaTime);
                if (!stays && lamp.intensity == 0f && TryFindDark(out Vector3 spot)) lamp.transform.position = places[i] = spot;
                lamp.enabled = lamp.intensity > 0f;
            }

            if (bubbling == null) return;
            if (spots.Count > 0) bubbling.transform.position = spots[0];
            bubbling.volume = Mathf.MoveTowards(bubbling.volume, spots.Count > 0 ? 0.8f : 0f, FadePerSecond * Time.deltaTime);
        }

        /// <summary>A place near lava that has no light yet, the nearest first.</summary>
        bool TryFindDark(out Vector3 spot)
        {
            foreach (Vector3 candidate in spots)
            {
                if (System.Array.IndexOf(places, candidate) >= 0) continue;
                spot = candidate;
                return true;
            }
            spot = default;
            return false;
        }
    }
}
