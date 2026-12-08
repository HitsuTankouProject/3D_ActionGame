using UnityEngine;

[CreateAssetMenu(fileName = "NewWeaponStatus", menuName = "Game/Weapon/Shield Base Data")]

public class ShieldBaseData : WeaponStatus
{
    [Header("Sword Status")]
    [SerializeField]
    private WeaponType weaponType = WeaponType.Shield;
    public override WeaponType type => weaponType;


    // Damage reduction percentage (0.01 = 1%, 0.5 = 50%)
    [Range(0.01f, 0.5f)]
    public float damageReductionRate;

    // Maximum damage reduction per hit
    [Range(100, 10000)]
    public int maxDamageReduction;


    // Poise reduction percentage (0.1 = 10%, 1.0 = 100%)
    [Range(0.1f, 1.0f)]
    public float poiseReductionRate;

}
