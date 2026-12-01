using UnityEngine;

namespace Noryangjin.Weapon
{
    public abstract class GadgetWeapon : WeaponData
    {
        [Tooltip("한 판에 팀당 몇 번 쓸 수 있는지 (같은 턴에 다시 쓰는 건 안 셈, 0이면 무제한)")]
        public int MaxUses = 3;

        public abstract bool Activate(WeaponUser user, Vector2 aimDir);

        public override void Fire(WeaponUser user, Vector2 aimDir, float power) => Activate(user, aimDir);
    }

    public static class GadgetUses
    {
        private const int Teams = 2;
        private const int Slots = 4;

        private static readonly int[] _used = new int[Teams * Slots];
        private static readonly int[] _lastTurn = new int[Teams * Slots];

        private static int Key(int team, int slot) =>
            team >= 0 && team < Teams && slot >= 0 && slot < Slots ? team * Slots + slot : -1;

        public static void Reset()
        {
            for (int i = 0; i < _used.Length; i++)
            {
                _used[i] = 0;
                _lastTurn[i] = -1;
            }
        }

        public static int Left(int team, int slot, int maxUses)
        {
            int k = Key(team, slot);
            if (maxUses <= 0 || k < 0) return -1;
            return Mathf.Max(0, maxUses - _used[k]);
        }

        public static bool CanUse(int team, int slot, int maxUses, int turn)
        {
            int k = Key(team, slot);
            if (maxUses <= 0 || k < 0) return true;
            return _lastTurn[k] == turn || _used[k] < maxUses;
        }

        public static void Commit(int team, int slot, int maxUses, int turn)
        {
            int k = Key(team, slot);
            if (maxUses <= 0 || k < 0 || _lastTurn[k] == turn) return;
            _used[k]++;
            _lastTurn[k] = turn;
        }

        public static int Pack()
        {
            uint packed = 0;
            for (int i = 0; i < _used.Length; i++)
                packed |= (uint)Mathf.Clamp(_used[i], 0, 15) << (i * 4);
            return unchecked((int)packed);
        }

        public static void Unpack(int value)
        {
            uint packed = unchecked((uint)value);
            for (int i = 0; i < _used.Length; i++)
                _used[i] = (int)((packed >> (i * 4)) & 0xF);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Reset();
    }
}
