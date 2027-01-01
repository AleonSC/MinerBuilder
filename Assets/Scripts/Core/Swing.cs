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

        /// <summary>The places a swing goes through: all the way back, where it hits, and where it bounces to.</summary>
        public sealed class Style
        {
            public readonly Pose Raised, Hit, Bounced;

            public Style(Pose raised, Pose hit, Pose bounced)
            {
                Raised = raised;
                Hit = hit;
                Bounced = bounced;
            }
        }

        /// <summary>Comes down from above, for anything held.</summary>
        public static readonly Style Chop = new Style(
            raised: new Pose(new Vector3(0.01f, 0.05f, -0.02f), new Vector3(-28f, 6f, -8f)),
            hit: new Pose(new Vector3(-0.11f, 0.07f, 0.12f), new Vector3(52f, -14f, 10f)),
            bounced: new Pose(new Vector3(-0.095f, 0.075f, 0.09f), new Vector3(40f, -12f, 8f)));

        /// <summary>Goes straight ahead, for a bare fist.</summary>
        public static readonly Style Punch = new Style(
            raised: new Pose(new Vector3(0.02f, -0.02f, -0.07f), new Vector3(-6f, 8f, 0f)),
            hit: new Pose(new Vector3(-0.11f, 0.085f, 0.15f), new Vector3(4f, -10f, 0f)),
            bounced: new Pose(new Vector3(-0.09f, 0.065f, 0.1f), new Vector3(2f, -8f, 0f)));

        enum Phase { Rest, Raise, Strike, Bounce, Recover }

        // Shorter for the first hit, so it comes soon after the click.
        const float FirstRaiseSeconds = 0.1f;
        const float RaiseSeconds = 0.17f;
        const float StrikeSeconds = 0.08f;
        const float BounceSeconds = 0.05f;
        const float RecoverSeconds = 0.2f;

        Phase phase;
        Pose from, to;
        float elapsed, length;
        // The first hit always lands, even after a short click. Later ones stop when the button is let go.
        bool first;

        public Pose Current { get; private set; }
        /// <summary>A change shows from the next move on.</summary>
        public Style Motion { get; set; } = Chop;

        /// <summary>Hits once right away, without going back first, for things that are already done on the click.</summary>
        public void Jab()
        {
            if (phase != Phase.Strike) Begin(Phase.Strike, Motion.Hit, StrikeSeconds);
        }

        /// <summary>Moves on. Keeps hitting while <paramref name="mining"/>. Returns true when a hit lands.</summary>
        public bool Tick(float seconds, bool mining)
        {
            if (mining && (phase == Phase.Rest || phase == Phase.Recover))
            {
                first = true;
                Begin(Phase.Raise, Motion.Raised, FirstRaiseSeconds);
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
                    Begin(Phase.Strike, Motion.Hit, StrikeSeconds);
                    break;
                case Phase.Strike:
                    Begin(Phase.Bounce, Motion.Bounced, BounceSeconds);
                    break;
                case Phase.Bounce when mining:
                    first = false;
                    Begin(Phase.Raise, Motion.Raised, RaiseSeconds);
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
