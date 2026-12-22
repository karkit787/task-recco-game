using System;
using UnityEngine;

namespace TaskReccoGame.Progression
{
    public sealed class PlayerProgression : MonoBehaviour
    {
        public int Coins { get; private set; }
        public int Score { get; private set; }

        public event Action Changed;

        public bool TrySpendCoins(int amount) => TrySpendCoins(amount, true);

        internal bool TrySpendCoins(int amount, bool notify)
        {
            if (amount < 0 || amount > Coins) return false;
            Coins -= amount;
            if (notify) NotifyChanged();
            return true;
        }

        internal void NotifyChanged() => Changed?.Invoke();

        public void AddCoins(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            Coins = checked(Coins + amount);
            Changed?.Invoke();
        }

        public void AddScore(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            Score = checked(Score + amount);
            Changed?.Invoke();
        }
    }
}
