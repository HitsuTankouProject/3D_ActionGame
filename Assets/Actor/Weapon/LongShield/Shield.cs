using UnityEngine;
using static UnityEngine.GraphicsBuffer;

public class Shield : Weapon, IDamageable, IWeaponStatusType<ShieldBaseData>
{
    public override WeaponType weaponType => WeaponType.Shield;
    [SerializeField] private ShieldBaseData shieldBaseData;

    public override void WeaponInit(Actor master, WeaponStatus status)
    {
        if (!((IWeaponStatusType<ShieldBaseData>)this).IsWeaponStatusApprove(status, out ShieldBaseData weaponData))
            return;

        base.WeaponInit(master, status);

        shieldBaseData = weaponData;
        weaponRenderer.material = shieldBaseData.weaponMaterial;
    }

    public int GetReducedDamage(int damage)
    {
        int result = 0;
        float reduceScale = isFirstReaction ? 1.0f : 0.7f;
        float reduceDamage = damage * shieldBaseData.damageReductionRate;
        reduceDamage *= reduceScale;

        result = Mathf.FloorToInt(reduceDamage);
        result = result < shieldBaseData.maxDamageReduction ? result : shieldBaseData.maxDamageReduction;

        return result;
    }

    public int GetReducedPoise(int poiseReduce)
    {
        int result = 0;

        float reducedPoise = poiseReduce * shieldBaseData.poiseReductionRate;
        result = Mathf.FloorToInt(poiseReduce - reducedPoise);
        result = result < 0 ? 0 : result;
        return result;
    }


    public void TakeDamage(int damage, int poiseReduce)
    {
        isFirstReaction = false;
        int reduceDamage = GetReducedDamage(damage);
        int reducedPoise = GetReducedPoise(poiseReduce);

        weaponUser.TakeDamage(damage, poiseReduce);
    }

}
