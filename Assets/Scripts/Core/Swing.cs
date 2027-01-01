using UnityEngine;

namespace MinerBuilder
{
    /// <summary>
    /// How a held item moves when it is used: it goes back, comes down fast, bounces off what it hit and then
    /// goes back again for the next hit, or to rest. Every move starts where the last one got to, so nothing jumps.
    /// </summary>
    public sealed class Swing
    {
        /// <summary>How far the item is from where it rests, and how far it is turned around its grip, in degrees.</summary>
        public readonly struct Pose
        {
            public readonly Vector3 Offset, Turn;

            public Pose(Vector3 offset, Vector3 turn)
            {
                Offset = offset;
                Turn = turn;
            }

            public static Pose Lerp(Pose a, Pose b, float t) =>
                new Pose(Vector3.Lerp(a.Offset, b.Offset, t), Vector3.Lerp(a.Turn, b.Turn, t));
        }

        enum Phase { Rest, Raise, Strike, Bounce, Recover }

        // Shorter for the first hit, so it comes soon after the click.
        const float FirstRaiseSeconds = 0.1f;
        const float RaiseSeconds = 0.17f;
        const float StrikeSeconds = 0.08f;
        const float BounceSeconds = 0.05f;
        const float RecoverSeconds = 0.2f;

        static readonly Pose Raised = new Pose(new Vector3(0.01f, 0.05f, -0.02f), new Vector3(-28f, 6f, -8f));
        static readonly Pose Hit = new Pose(new Vector3(-0.11f, 0.07f, 0.12f), new Vector3(52f, -14f, 10f));
        static readonly Pose Bounced = new Pose(new Vector3(-0.095f, 0.075f, 0.09f), new Vector3(40f, -12f, 8f));

        Phase phase;
        Pose from, to;
        float elapsed, length;
        // The first hit always lands, even after a short click. Later ones stop when the button is let go.
        bool first;

        public Pose Current { get; private set; }

        /// <summary>Hits once right away, without going back first, for things that are already done on the click.</summary>
        public void Jab()
        {
            if (phase != Phase.Strike) Begin(Phase.Strike, Hit, StrikeSeconds);
        }

        /// <summary>Moves on. Keeps hitting while <paramref name="mining"/>. Returns true when a hit lands.</summary>
        public bool Tick(float seconds, bool mining)
        {
            if (mining && (phase == Phase.Rest || phase == Phase.Recover))
            {
                first = true;
                Begin(Phase.Raise, Raised, FirstRaiseSeconds);
            }
            else if (!mining && phase == Phase.Raise && !first) Begin(Phase.Recover, default, RecoverSeconds);
            if (phase == Phase.Rest) return false;

            bool landed = false;
            elapsed += seconds;
            while (phase != Phase.Rest && elapsed >= length)
            {
                float left = elapsed - length;
                landed |= phase == Phase.Strike;
                Current = to;
                BeginNext(mining);
                elapsed = left;
            }
            if (phase != Phase.Rest) Current = Pose.Lerp(from, to, Ease(elapsed / length));
            return landed;
        }

        void BeginNext(bool mining)
        {
            switch (phase)
            {
                case Phase.Raise:
                    Begin(Phase.Strike, Hit, StrikeSeconds);
                    break;
                case Phase.Strike:
                    Begin(Phase.Bounce, Bounced, BounceSeconds);
                    break;
                case Phase.Bounce when mining:
                    first = false;
                    Begin(Phase.Raise, Raised, RaiseSeconds);
                    break;
                case Phase.Bounce:
                    Begin(Phase.Recover, default, RecoverSeconds);
                    break;
                default:
                    phase = Phase.Rest;
                    break;
            }
        }

        void Begin(Phase next, Pose target, float seconds)
        {
            phase = next;
            from = Current;
            to = target;
            length = seconds;
            elapsed = 0f;
        }

        float Ease(float t)
        {
            // Strikes get faster until they land, bounces slow down, and the rest starts and ends gently.
            if (phase == Phase.Strike) return t * t;
            if (phase == Phase.Bounce) return t * (2f - t);
            return t * t * (3f - 2f * t);
        }
    }
}
