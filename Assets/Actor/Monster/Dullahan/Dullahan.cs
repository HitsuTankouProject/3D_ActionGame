using System;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

public class Dullahan : Monster
{
    public enum DullahanInterruptState : byte { None = 0, GotHit, GotHitAndFly }
    private DullahanBehavior dullahanBehavior;
    public override MonsterBehavior monsterBehavior => dullahanBehavior;

    [Header("Dullahan")]
    [SerializeField] private Weapon subWeapon;
    public override MonsterType monsterType => MonsterType.Dullahan;

    public override void ActorInit()
    {
        dullahanBehavior = new DullahanBehavior(this);
        base.ActorInit();

    }


    public virtual void UseSubWeapon()
    {
        if (subWeapon != null) subWeapon.OpenTheBox();
    }
    public virtual void NoneUseSubMainWeapon()
    {
        if (subWeapon != null) subWeapon.CloseTheBox();
    }

    public void UseBothWeapon()
    {
        UseMainWeapon();
        UseSubWeapon();
    }
    public void NoneUseBothWeapon()
    {
        NoneUseMainWeapon();
        NoneUseSubMainWeapon();
    }

    private void NormalAttackFunction_01()
    {

    }
    private void NormalAttackFunction_02()
    {

    }
    private void NormalAttackFunction_03()
    {

    }

    protected override Action[] allNormalAttackFunctions => new Action[]
    {
        NormalAttackFunction_01, NormalAttackFunction_02, NormalAttackFunction_03
    };


    public override void ActiveSkill()
    {
        if (!IsAllowActiveSkill()) return;
    }






}
