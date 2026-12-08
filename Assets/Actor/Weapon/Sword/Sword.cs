using UnityEngine;

public class Sword : Weapon, IAttack, IWeaponStatusType<SwordBaseData>
{
    public override WeaponType weaponType => WeaponType.Sword;
    [SerializeField] private SwordBaseData swordBaseData;
    public override void WeaponInit(Actor master, WeaponStatus status)
    {
        if (!((IWeaponStatusType<SwordBaseData>)this).IsWeaponStatusApprove(status, out SwordBaseData weaponData))
            return;

        base.WeaponInit(master, status);

        swordBaseData = weaponData;
        weaponRenderer.material = swordBaseData.weaponMaterial;
    }
    public int DoDamage()
    {
        if (weaponUser == null) return 0;

        return Mathf.FloorToInt(weaponUser.atkIndex * swordBaseData.atkBuffIndex);
    }

    public override void WeaponReaction(Collider other)
    {
        if (!isFirstReaction) return;
        IDamageable iDamageable = other.GetComponentInParent<IDamageable>();
        if (iDamageable == null) return;

        int damage = DoDamage();
        iDamageable.TakeDamage(damage, swordBaseData.posieDamageIndex);
        isFirstReaction = false;

    }

}
