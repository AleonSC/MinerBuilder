using System;

namespace MinerBuilder
{
    /// <summary>How well the player is. It comes back by itself after a while without getting hurt.</summary>
    public sealed class Health
    {
        public const int Most = 20;
        /// <summary>Seconds after getting hurt in which nothing else hurts.</summary>
        const float Shield = 0.5f;
        /// <summary>Seconds until it starts to come back, and between each point after that.</summary>
        const float Quiet = 8f, HealInterval = 2f;

        float sinceHurt = Quiet, healing;

        public int Now { get; private set; } = Most;

        public event Action Hurt, Died;

        /// <summary>Takes some health away. Returns false if that came too soon after the last time.</summary>
        public bool Take(int amount)
        {
            if (Now == 0 || sinceHurt < Shield) return false;
            sinceHurt = healing = 0f;
            Now = Math.Max(0, Now - amount);
            (Now > 0 ? Hurt : Died)?.Invoke();
            return true;
        }

        public void Tick(float seconds)
        {
            sinceHurt += seconds;
            if (Now == 0 || Now == Most || sinceHurt < Quiet) return;
            healing += seconds;
            if (healing < HealInterval) return;
            healing = 0f;
            Now++;
        }

        /// <summary>Starts over with this much, or with all of it.</summary>
        public void Reset(int now = Most)
        {
            Now = now > 0 && now < Most ? now : Most;
            sinceHurt = healing = 0f;
        }
    }
}
