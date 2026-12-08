using UnityEngine;

public interface IWeaponStatusType<T> where T : WeaponStatus
{
    public virtual bool IsWeaponStatusApprove(WeaponStatus status, out T weaponData)
    {
        weaponData = status as T;
        return weaponData != null;
    }

}
