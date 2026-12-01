using Noryangjin.Character;
using UnityEngine;

namespace Noryangjin.Weapon
{
    [CreateAssetMenu(menuName = "Noryangjin/Weapon/Pogo")]
    public class PogoWeapon : GadgetWeapon
    {
        private void Reset()
        {
            DisplayName = "콩콩이";
            UsesCharge = false;
            MaxUses = 3;
        }

        public override bool Activate(WeaponUser user, Vector2 aimDir)
        {
            CharacterMovement move = user.Movement;
            if (move.Gadget == CharacterMovement.GadgetMode.Pogo)
            {
                move.ReleaseGadget();
                return false;
            }
            move.StartPogo();
            Fx.Burst((Vector2)user.transform.position, 6, 3f, new Color(0.9f, 0.8f, 0.35f), new Color(0.85f, 0.25f, 0.2f));
            return true;
        }
    }
}
