using UnityEngine;

[CreateAssetMenu(fileName = "NewWeaponStatus", menuName = "Game/Weapon/Sword Base Data")]
public class SwordBaseData : WeaponStatus
{
    [Header("Sword Status")]
    [SerializeField]
    private WeaponType weaponType = WeaponType.Sword;
    public override WeaponType type => weaponType;

    /// <summary>
    /// 武器による攻撃力の補正値。
    /// </summary>
    [Range(0.0f, 2.0f)] public float atkBuffIndex;

    [Range(10, 50)] public int posieDamageIndex;

}
