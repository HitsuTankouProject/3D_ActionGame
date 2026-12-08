
using Cysharp.Threading.Tasks;
using Fusion;
using System;
using System.Collections.Generic;

using System.Threading;
using UnityEngine;


/// <summary>プレイヤーデータの種類を表します。</summary>
[System.Serializable] public enum PlayerDataType { Character, Bag }
/// <summary>キャラクターの職業を表します。</summary>
[System.Serializable] public enum CharacterType { Adventurer = 1, Magician, Thief, Warrior }

/// <summary>キャラクターが現在行っているアクションを表します。</summary>
//public enum PlayerStage { Idle, Run, Attack, PassiveSkill, ActiveSkill, UltSkill, Hit, Death }

/// <summary>キャラクターが現在行っているアクションを表します。</summary>
public enum CharacterState { NonBattle, Battling, Death }
public enum CharacterAction { Idle, Move, NormalAttack, ActiveSkill, PassiveSkill, Ult, GotHit }


[RequireComponent(typeof(NetworkMecanimAnimator))]
/// <summary>
/// プレイヤーキャラクターに共通する
/// 1. ステータス、
/// 2. アニメーション、
/// 3. 移動、
/// 4. 戦闘処理を管理します。
/// </summary>
public abstract class Character : Actor, IColorDamageable
{
    /// <summary>
    /// キャラクターの職業を取得する。
    /// </summary>
    public abstract CharacterType characterType { get; }
    [Header("Character Basic")]

    public CharacterBaseData characterBaseData;
    /// <summary>
    /// ネットワーク上でAnimatorのTriggerを同期するために使用する。
    /// </summary>
    public NetworkMecanimAnimator networkAnimator;
    /// <summary>
    /// キャラクターの移動処理に使用するCharacterController。
    /// </summary>
    [SerializeField] protected CharacterController characterController;

    protected Material bodyMaterial => actorBodyMesh.material;
    protected void ChangeCoverTexture(Texture2D texture2D) => bodyMaterial.SetTexture("Cover", texture2D);

    protected override void AllStatusInit()
    {
        maxHp = characterBaseData.actorBasicHp;
        networkMaxHp = maxHp;
        nowHp = networkMaxHp;

        defIndex = characterBaseData.actorBasicDef;
        nowDefScale = characterBaseData.actorMinDefScale;

        networkPoise = maxPoise;

    }


    #region LifeCycle

    #region Recover

    /// <summary> 現在の色喪失レベルから、回復可能な最大HPを計算します。 </summary>
    /// <returns>現在回復できるHPの上限。</returns>
    private int CanRecoverMaxHp()
    {
        if (!characterBaseData.TryGetMaxHpScale(colorSystem.lostColorLevel,out float maxHpScale)) return maxHp;
        return Mathf.RoundToInt(maxHp * maxHpScale);
    }

    /// <summary> 色喪失レベルに応じて、HPバーの回復可能範囲を更新します。 </summary>
    protected void RecoverMaxHpBarChange()
    {
        if (!characterBaseData.TryGetMaxHpScale(colorSystem.lostColorLevel, out float maxHpScale)) return;
        healthBar.ChangeBackBar(maxHpScale).Forget();

    }


    /// <summary> 回復可能な最大HPを超えない範囲でHPを回復します。 </summary>
    /// <param name="recoverAmount">回復するHP量。</param>
    public virtual void Recover(int recoverAmount)
    {
        if (!Object.HasStateAuthority) return;
        int canRecoverMaxHp = CanRecoverMaxHp();
        nowHp = Mathf.Min((nowHp + recoverAmount), canRecoverMaxHp);
    }


    /// <summary>
    /// 色喪失レベルを1段階回復し、
    /// 更新後の回復可能上限までHPを回復します。
    /// マップ上に設置された回復設備から呼び出すことを想定しています。
    /// </summary>
    public void PurifyRecover()
    {
        int nextLostLevel = Mathf.Max(colorSystem.lostColorLevel - 1, 0);
        colorSystem.ColorCharge(0, nextLostLevel);
        Recover(maxHp);
    }

    #endregion

    #region Poise

    protected override int maxPoise => characterBaseData.actorMaxPoise;
    protected override float poiseResistance => characterBaseData.actorPoiseResistance;
    protected override float poiseRecoveryPerSecond => characterBaseData.actorPoiseRecoveryPerSecond;


    #endregion

    /// <summary>
    /// キャラクターの死亡処理を行い、
    /// 死亡アニメーションを再生してInGameの管理対象から解除する。
    /// </summary>
    protected override void Death()
    {
        base.Death();
        characterState = CharacterState.Death;
        _inGame.UnregisterCharacter(this);
    }
    #endregion

    #region Character State And Action

    [Header("Character State")]
    /// <summary>キャラクターの現在の行動状態を表します。</summary>
    //public PlayerStage stage;

    [SerializeField] protected CharacterState characterState = CharacterState.NonBattle;
    public CharacterAction characterAction { get; protected set; } = CharacterAction.Idle;

    #region CommandWatcher

    // 現在実行中のアクションをキャンセルするために使用するToken。
    private CancellationTokenSource actionToken;
    /// <summary>次のコマンドを待機する時間を取得します。</summary>
    /// 連続入力のエラーを防ぐため
    private float _commandTime => GameManager.commandTime;

    /// <summary>
    /// 次のコマンドを実行できる状態が一定時間続いた場合、自動的に待機状態へ戻します。
    /// </summary>
    /// <param name="token">監視処理を中止するためのキャンセルトークン。</param>
    private async UniTask AutoTurnToIdle(CancellationToken token)
    {
        try
        {
            //　次のコマンドを実行できる状態になるまで待機する。
            //　canDoNextCommandは動画スタートのときfalseになって、
            //　動画の指定フレームでtrueにもどる
            while (!canDoNextCommand) await UniTask.Yield(cancellationToken: token);

            float timer = 0.0f;
            // コマンドを実行可能な間、経過時間を計測する。
            while (canDoNextCommand)
            {
                timer += Time.deltaTime;

                // 指定時間コマンドが入力されなかった場合、待機状態へ戻る。
                if (timer >= _commandTime)
                {
                    ReturnIdle();
                    return;
                }
                await UniTask.Yield(cancellationToken: token);
            }
        }
        catch (OperationCanceledException)
        {
            // 新しい監視処理が開始された場合のキャンセルは正常終了として扱う。
        }
    }

    /// <summary>
    /// 現在の待機処理を中止し、次のコマンド受付後に自動で待機状態へ戻る監視を開始します。
    /// </summary>
    public void WaitTheNextAction()
    {
        // 以前のToken監視処理を停止して破棄する。
        actionToken?.Cancel();
        actionToken?.Dispose();

        // 新しい監視処理で使用するTokenを生成する。
        actionToken = new CancellationTokenSource();

        AutoTurnToIdle(actionToken.Token).Forget();
    }

    #endregion

    protected override void ResetAllAnimatorHashAndIndex()
    {
        base.ResetAllAnimatorHashAndIndex();
        actorAnimator.ResetTrigger(passiveSkillTriggerHash);
        actorAnimator.ResetTrigger(ultTriggerHash);

    }

    /// <summary>
    /// キャラクターを待機状態へ変更し、
    /// 現在設定されているアニメーションパラメーターを解除します。
    /// </summary>
    protected virtual void ReturnIdle()
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority) return;
        characterAction = CharacterAction.Idle;
        // 実行中または予約されているアニメーショントリガーを解除する。
        ResetAllAnimatorHashAndIndex();
        AllowHpReduce();

    }

    #region Turn
    /// <summary>
    /// 指定された方向へキャラクターを回転させる。
    /// Y軸方向の値は回転計算から除外する。
    /// </summary>
    /// <param name="faceTo">キャラクターが向く方向。</param>
    protected override void Turn(Vector3 faceTo)
    {
        // 水平方向のみを使用して回転する。
        faceTo.y = 0f;
        // 方向ベクトルがほぼ0の場合は回転しない。
        if (faceTo.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(faceTo, Vector3.up);


    }

    #endregion

    #region Move
    public override float moveSpeedIndex => characterBaseData.actorMoveSpeed;
    private const float gravity = -9.81f;
    private const float groundedVelocity = -2f;

    private float verticalVelocity;

    protected override bool IsAllowMove()
    {
        return Object.HasStateAuthority
                && characterState != CharacterState.Death
                && (characterAction == CharacterAction.Idle || characterAction == CharacterAction.Move);

    }
    /// <summary>
    /// FixedUpdateNetworkで使用する移動入力。
    /// </summary>
    private Vector3 moveInput;

    /// <summary>
    /// キャラクターの移動入力を設定する。
    /// </summary>
    /// <param name="direction">移動方向。</param>
    public void SetMoveInput(Vector3 direction)
    {
        if (!Object.HasStateAuthority) return;
        moveInput = direction;
    }

    /// <summary>
    /// 指定された方向へキャラクターを移動する。
    /// 移動入力がない場合は走行アニメーションを停止する。
    /// </summary>
    /// <param name="moveDirection">キャラクターの移動方向。</param>
    public override void Move(Vector3 moveDirection)
    {
        if (moveDirection == Vector3.zero)
        {
            // 移動入力がない場合は走行状態を解除する。
            actorAnimator.SetBool(isMoveBoolHash, false);
            return;
        }

        if (!IsAllowMove()) return;



        // Y軸方向の入力は移動に使用しない。
        moveDirection.y = 0.0f;

        // 入力値が1未満の場合は方向ベクトルを正規化する。
        if (moveDirection.sqrMagnitude < 1.0f) moveDirection.Normalize();
        Turn(moveDirection);
        float deltaTime = Runner.DeltaTime;

        if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = groundedVelocity;
        verticalVelocity += gravity * deltaTime;
        // 水平方向と落下速度を合成する。
        Vector3 velocity = moveDirection * moveSpeedIndex;
        velocity.y = verticalVelocity;

        if (!actorAnimator.GetBool(isMoveBoolHash)) SetActorAnimatorBool(isMoveBoolHash, true);
        characterController.Move(velocity * deltaTime);
    }

    #endregion

    #region Tracking
    protected override float trackDistance => characterBaseData.actorTrackDistance; 

    private readonly int changeStateTriggerHash = Animator.StringToHash("ChangeStateTrigger");
    private readonly string isBattleHash = "IsBattle";

    protected virtual void ChangeStateToBattling()
    {
        ReturnIdle();
        SetActorAnimatorBool(isBattleHash, true);
        SetActorAnimatorTrigger(changeStateTriggerHash);
        
    }

    protected virtual void ChangeStateToNonBattle()
    {
        ReturnIdle();
        SetActorAnimatorBool(isBattleHash, false);
        SetActorAnimatorTrigger(changeStateTriggerHash);
        
    }


    public override bool TryTrackActor()
    {
        if (_inGame.allMonsters == null || _inGame.allMonsters.Count == 0) return false;

        foreach (Monster monster in _inGame.allMonsters)
        {
            // 存在しないモンスター、または追跡不可能なモンスターは除外する。
            if (monster == null || !monster.canBeTrack) continue;
            // 追跡可能距離より遠いモンスターは対象外とする。
            if (Vector3.Distance(monster.transform.position, transform.position) > trackDistance) continue;

            trackingActor = monster;
            Turn(trackingActorPosition);
            return true;

        }

        return false;
    }

    protected readonly float searchTimeLimit = 0.5f;
    protected float searchTimer = 0.0f;

    protected virtual void SearchingMonster(float runnerDeltaTime)
    {
        searchTimer += runnerDeltaTime;
        if (searchTimer < searchTimeLimit) return;
        searchTimer = 0;

        if (TryTrackActor()) ChangeStateToBattling();
    }


    protected readonly float lostTrackTimeLimit = 1.0f;
    protected float lostTrackTimer = 0.0f;

    protected virtual void TrackingMonster(float runnerDeltaTime)
    {
        if(!IsLostTrack())
        {
            lostTrackTimer = 0.0f;
            return;
        }
        else lostTrackTimer += runnerDeltaTime;

        if (lostTrackTimer > lostTrackTimeLimit) ChangeStateToNonBattle();
    }



    protected virtual void UpdateTracking(float runnerDeltaTime)
    {
        if (characterState == CharacterState.Death) return;
        else if (characterState == CharacterState.NonBattle) SearchingMonster(runnerDeltaTime);
        else if (characterState == CharacterState.Battling) TrackingMonster(runnerDeltaTime);
    }




    #endregion

    protected override bool IsAllowAttack()
    {
        return characterState == CharacterState.Battling
            && characterState != CharacterState.Death
            && characterAction != CharacterAction.GotHit
            && base.IsAllowAttack();
    }


    #region Normal Attack

    [Header("Normal Attack")]
    /// <summary>
    /// 通常攻撃のコンボを最初へ戻すまでの時間。
    /// </summary>
    [SerializeField] private float attackReturnToFirstAttackTime = 0.5f;
    /// <summary>
    /// 通常攻撃のコンボ継続時間を管理するタイマー。
    /// </summary>
    [Networked] private TickTimer normalAttackReturnTimer { get; set; }
    /// <summary>
    /// 通常攻撃のコンボ継続タイマーが動作中か確認する。
    /// </summary>
    /// <returns>タイマーが動作中の場合はtrue。</returns>
    private bool IsNormalAttackReturnTimerCounting() => normalAttackReturnTimer.IsRunning && !normalAttackReturnTimer.Expired(Runner);
    /// <summary>
    /// 通常攻撃のコンボ継続タイマーを開始する。
    /// </summary>
    private void SetAttackReturnTimer() => normalAttackReturnTimer = TickTimer.CreateFromSeconds(Runner, attackReturnToFirstAttackTime);


    public override bool IsAllowNormalAttack() => base.IsAllowNormalAttack();
    public override void NormalAttack()
    {
        if (!IsAllowNormalAttack()) return;
        if (!IsNormalAttackReturnTimerCounting()) TrySetNormalAttackIndex(0);
        Turn(trackingActorPosition);
        base.NormalAttack();
        int nestIndex = (normalAttackIndex + 1) % allNormalAttackFunctions.Length;
        TrySetNormalAttackIndex(nestIndex);
        SetAttackReturnTimer();
    }

    #endregion

    #region ActiveSkill
    public abstract uint activeSkillCost { get; }
    protected override bool IsAllowActiveSkill() => TryReduceColor(activeSkillCost, true) && base.IsAllowActiveSkill();

    #endregion

    #region PassiveSkill

    public abstract uint passiveSkillCost { get; }

    protected readonly int passiveSkillTriggerHash = Animator.StringToHash("PassiveSkillTrigger");
    protected virtual bool IsAllowPassiveSkill() => TryReduceColor(passiveSkillCost, true) && base.IsAllowActiveSkill();

    public abstract void PassiveSkill();

    public virtual void DonePassiveSkill() => CanDoNextCommand();

    #endregion Ult

    #region Ult

    public readonly uint ultCost = 99;

    protected readonly int ultTriggerHash = Animator.StringToHash("Ult");
    protected virtual bool IsAllowUlt() => TryReduceColor(ultCost, false) && IsAllowAttack();

    public abstract void Ult();
    public virtual void DoneUlt() => CanDoNextCommand();

    #endregion

    /// <summary>
    /// NetworkMecanimAnimatorを使用して、
    /// ネットワーク上でAnimatorのTriggerを再生する。
    /// </summary>
    /// <param name="triggerHash">再生するAnimator TriggerのHash値。</param>
    protected override void SetActorAnimatorTrigger(int triggerHash)
    {
        if (!Object.HasStateAuthority || networkAnimator == null) return;
        networkAnimator.SetTrigger(triggerHash);
    }

    #endregion

    #region Color   

    [Header("Color Charge")]
    /// <summary> キャラクターの色チャージ状態を管理するシステム。 </summary>
    public ColorSystem colorSystem;
    /// <summary> このキャラクターが使用する色システムを取得します。 </summary>
    public ColorSystem actorColorSystem => colorSystem;
    /// <summary> 自分が操作しているキャラクターの色チャージを表示するUIバー。 </summary>
    public ColorBar colorBar;

    /// <summary>
    /// 現在の色レベルに対応するマテリアルを、
    /// キャラクター本体と各ボディパーツへ適用します。
    /// </summary>
    protected virtual void ChangeMeshTexture()
    {
        if (!characterBaseData.TryGetTexture2D(colorSystem.lostColorLevel, out Texture2D texture2D)) return;
        ChangeCoverTexture (texture2D);
    }

    /// <summary>
    /// 指定された量の色チャージを消費する。
    /// 色喪失レベルが変化した場合は、HP回復上限と
    /// キャラクターのマテリアルを更新する。
    /// </summary>
    /// <param name="value">消費する色チャージ量。</param>
    /// <returns>色チャージを消費できた場合はtrue。</returns>
    public virtual bool TryReduceColor(uint value, bool canPassNext)
    {
        if (colorSystem == null) return false;
        // 減少後の色チャージ量と色喪失レベルを計算する。
        bool canUse = colorSystem.CanColorCharge(ColorChargeType.Decrease, value, canPassNext, out int nextCharge, out int nextLostLevel);
        // 必要な色チャージを消費できない場合は変更しない。
        if (!canUse) return false;
        bool needToChangeMaterial = colorSystem.lostColorLevel != nextLostLevel;
        // 計算済みの色チャージ量と色喪失レベルを反映する。
        colorSystem.ColorCharge(nextCharge, nextLostLevel);
        // 自分が操作しているキャラクターの場合のみ、
        // Canvas上の色チャージバーを更新する。
        if (colorBar != null) colorBar.ChangeValueTo(-value).Forget();
        // 色喪失レベルに応じてHPの回復可能上限を更新する。
        RecoverMaxHpBarChange();
        // 色喪失レベルが変化した場合のみ、マテリアルを変更する。
        if (needToChangeMaterial) ChangeMeshTexture();
        return true;
    }

    /// <summary>
    /// 指定された量の色チャージを増加させる。
    /// 色喪失レベルが変化した場合は、HP回復上限と
    /// キャラクターのマテリアルを更新する。
    /// </summary>
    /// <param name="value">増加する色チャージ量。</param>
    /// <returns>色チャージを変更できた場合はtrue。</returns>
    public virtual bool TryIncreaseColor(uint value)
    {
        if (colorSystem == null) return false;
        // 減少後の色チャージ量と色喪失レベルを計算する。
        bool canUse = colorSystem.CanColorCharge(ColorChargeType.Increase, value, true, out int nextCharge, out int nextLostLevel);
        // 必要な色チャージを消費できない場合は変更しない。
        if (!canUse) return false;
        bool needToChangeMaterial = colorSystem.lostColorLevel != nextLostLevel;

        if (nextLostLevel == 0 && nextCharge >= ColorSystem.maxColorCharge) 
        {
            nextCharge = ColorSystem.maxColorCharge;
            value = (uint)(nextCharge - colorSystem.nowColorCharge);
        }

        // 計算済みの色チャージ量と色喪失レベルを反映する。
        colorSystem.ColorCharge(nextCharge, nextLostLevel);

        // 自分が操作しているキャラクターの場合のみ、
        // Canvas上の色チャージバーを更新する。
        if (colorBar != null) colorBar.ChangeValueTo(+value).Forget();
        // 色喪失レベルに応じてHPの回復可能上限を更新する。
        RecoverMaxHpBarChange();
        // 色喪失レベルが変化した場合のみ、マテリアルを変更する。
        if (needToChangeMaterial) ChangeMeshTexture();
        return true;
    }

    #endregion

    /// <summary>
    /// プレイヤーデータに登録されている武器情報を取得し、
    /// キャラクターのメイン武器を初期化する。
    /// </summary>
    protected virtual void InitializeCharacterWeapon()
    {
        //WeaponStatus[] allWeaponStatus
        if (_player.allWeaponStatus.Length <= 0)
        {
            Debug.LogError("[Character] Player`s AllWeaponStatus Length <=0");
            return;
        }
        // 登録されている最初の武器をメイン武器として使用する。
        WeaponStatus mainWeaponStatus = _player.allWeaponStatus[0];
        mainWeapon.WeaponInit(this, mainWeaponStatus);
    }


    /// <summary>
    /// プレイヤーデータから現在の職業に対応する
    /// ステータスを取得し、ActorStatusへ設定する。
    /// </summary>
    protected void InitializeCharacter()
    {
        if (!Object.HasStateAuthority) return;
        if(!_player.TryGetCharacterStatus(characterType,out Status status))
        {
            Debug.LogError($"[Chectaor] Can Find {characterType.ToString()}`s Status");
            return;
        }
        characterBaseData.StatusInit(status);
    }


    /// <summary>
    /// キャラクターが使用するHPバーと色チャージバーを
    /// Canvas上のUIへ切り替える。
    /// </summary>
    /// <param name="canvasHealthBar">変更後のHPバー。</param>
    /// <param name="canvasColorBar">変更後の色チャージバー。</param>
    public void ChangeCanvasBar(HealthBar canvasHealthBar, ColorBar canvasColorBar)
    {
        // キャラクター側に設定されていたHPバーを非表示にする。
        healthBar.gameObject.SetActive(false);
        healthBar = canvasHealthBar;
        colorBar = canvasColorBar;
    }
    /// <summary>
    /// キャラクターをInGameへ登録し、
    /// ステータスと武器などの初期設定を行う。
    /// </summary>
    public override void ActorInit()
    {
        InGame.Instance?.RegisterCharacter(this);
        canBeTrack = true;

        if (!Object.HasStateAuthority) return;
        InitializeCharacter();
        InitializeCharacterWeapon();
        if (networkMaxHp > 0) UpdateHealthBar(false);
    }
    /// <summary>
    /// NetworkObjectがSpawnされた際に、
    /// キャラクターとステータスを初期化する。
    /// </summary>
    public override void Spawned()
    {
        Debug.Log($"[Spawned Before Init] {transform.position}");

        ActorInit();
        if (!Object.HasStateAuthority) return;
        AllStatusInit();

        Debug.Log($"[Spawned After Init] {transform.position}");


    }
    /// <summary>
    /// NetworkObjectがDespawnされた際に、
    /// InGameのキャラクター管理から登録を解除する。
    /// </summary>
    /// <param name="runner">使用中のNetworkRunner。</param>
    /// <param name="hasState">Despawn時にStateを保持しているか。</param>
    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        InGame.Instance?.UnregisterCharacter(this);
    }


    /// <summary>
    /// State Authority側で毎Network Tick、
    /// 移動・回転・追跡対象の更新を行う。
    /// </summary>
    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority || !_inGame.IsGamePlaying()) return;

        // 保存されている入力を使用して移動と回転を更新する。
        Move(moveInput);

        // 追跡対象が存在しない場合は新しい対象を検索する。
        //if (trackingActor == null)
        //{
        //    TryTrackActor(); 
        //}
        // すでに対象が存在する場合は追跡状態を更新する。
        //else
        //{
        //    UpdateTracking();
        //}

    }

}
