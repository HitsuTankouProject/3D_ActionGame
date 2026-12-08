using System;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

/// <summary>
/// Adventurer職業のキャラクターを管理するクラス。
/// 通常攻撃に加えて、左手の盾を使用した防御処理を行う。
/// </summary>
public sealed class Adventurer : Character
{
    /// <summary>
    /// キャラクターの職業を取得する。
    /// </summary>
    public override CharacterType characterType => CharacterType.Adventurer;

    #region Normal Attack

    // put the effect of normal attack in the function below.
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

    #endregion

    #region Active Skill
    /// <summary>
    /// アクティブスキルの発動に必要な色チャージ量。
    /// </summary>
    public override uint activeSkillCost => 30;

    public override void ActiveSkill()
    {
        if (!IsAllowActiveSkill()) return;
        characterAction = CharacterAction.ActiveSkill;

        SetActorAnimatorTrigger(activeSkillTriggerHash);
    }



    #endregion

    #region PassiveSkill

    public override uint passiveSkillCost => 1;

    /// <summary>
    /// 防御状態を表すAnimatorパラメーター名。
    /// </summary>
    private readonly string isBlockingHash = "IsBlocking";
    private bool isBlocking = false;

    /// <summary>
    /// 盾を使用したパッシブスキルを実行する。
    /// すでに防御状態の場合は次の行動受付処理を開始し、
    /// 防御状態でない場合は盾による防御を開始する。
    /// </summary>
    public override void PassiveSkill()
    {
        if(!IsAllowPassiveSkill()) return;
        characterAction = CharacterAction.PassiveSkill;

        if (!isBlocking)
        {
            isBlocking = true;
            SetActorAnimatorBool(isBlockingHash, isBlocking);
        }

        // 盾の防御判定を開始する。
        leftHand.OpenTheBox();
    }
    public override void DonePassiveSkill()
    {
        isBlocking = false;
        SetActorAnimatorBool(isBlockingHash, isBlocking);
        leftHand.CloseTheBox();
        base.DonePassiveSkill();

    }



    #endregion

    #region Ult
    public override void Ult()
    {
        if(!IsAllowUlt()) return;

        SetActorAnimatorTrigger(ultTriggerHash);

    }

    #endregion


    protected override void ResetAllAnimatorHashAndIndex()
    {
        base.ResetAllAnimatorHashAndIndex();
        // 防御アニメーションを解除する。
        isBlocking = false;
        SetActorAnimatorBool(isBlockingHash, isBlocking);
        // 盾による防御状態を終了する。
        leftHand.CloseTheBox();
    }


    [Header("Adventurer Special")]
    /// <summary>
    /// Adventurerが左手に装備する盾。
    /// </summary>
    public Shield leftHand;
    /// <summary>
    /// 左手の武器を配置するTransform。
    /// </summary>
    public Transform leftHandTransform;




    /// <summary>
    /// プレイヤーデータに登録されている武器情報を使用して、
    /// メイン武器と左手の盾を初期化する。
    /// </summary>
    protected override void InitializeCharacterWeapon()
    {
        base.InitializeCharacterWeapon();
        // 盾に使用する2つ目の武器情報が存在するか確認する。
        if (_player.allWeaponStatus.Length < 2)
        {
            Debug.LogError("[Adventurer] Player`s AllWeaponStatus Length < 2");
            return;
        }
        // 2つ目の武器を左手の盾として初期化する。
        WeaponStatus supWeaponStatus = _player.allWeaponStatus[1];
        leftHand.WeaponInit(this, supWeaponStatus);

    }


}