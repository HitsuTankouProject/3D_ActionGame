using UnityEngine;

/// <summary>
/// 武器ごとのステータスと表示情報を管理するScriptableObject。
/// 攻撃補正、防御補正、マテリアル、アイコンを保持する。
/// </summary>
public abstract class WeaponStatus : ScriptableObject
{
    [Header("Weapon Information")]

    public abstract WeaponType type { get;}
    [Range(1, 5)] public uint rare = 1;
    [Range(1, 42)] public uint item_id = 1;

    public string item_code => $"{type.ToString()}_{rare}_{item_id}";

    /// <summary>
    /// 武器の表示に使用するマテリアル。
    /// </summary>
    public Material weaponMaterial;
    /// <summary>
    /// UI上で武器を表示するために使用するアイコン。
    /// </summary>
    public Sprite weaponIcon;
}
