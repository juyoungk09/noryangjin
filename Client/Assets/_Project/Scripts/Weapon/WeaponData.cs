using UnityEngine;

namespace Noryangjin.Weapon
{
    public abstract class WeaponData : ScriptableObject
    {
        [Tooltip("화면에 뜨는 이름")]
        public string DisplayName = "무기";
        [Tooltip("아래 무기 칸에 뜨는 아이콘")]
        public Sprite Icon;
        [Tooltip("켜면 꾹 눌러서 파워 모으고 떼면 씀 (던지는 무기용)")]
        public bool UsesCharge;
        [Tooltip("파워 0에서 최대까지 차는 시간 (초)")]
        public float ChargeTime = 1.2f;

        public abstract void Fire(WeaponUser user, Vector2 aimDir, float power);

        public virtual bool HasPreview => false;

        public virtual int Predict(WeaponUser user, Vector2 aimDir, float power, Vector2[] points) => 0;
    }
}
