using Cysharp.Threading.Tasks;
using Fusion;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;


/// <summary>
/// ネットワーク上で同期されるアクターの基本的なステータスを管理するクラス。
/// </summary>
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(NetworkTransform))]
/// <summary>
/// アクター共通の処理を提供する基底クラス。
/// </summary>
public abstract class Actor : NetworkBehaviour, IDamageable
{
    protected GameManager _gameManager => GameManager.Instance;
    protected Player _player => _gameManager.gamePlayer;
    protected InGame _inGame => InGame.Instance;
    protected NetworkManager _networkManager => NetworkManager.Instance;


    [Header("Actor Basic")]
    [SerializeField] protected SkinnedMeshRenderer actorBodyMesh;
    /// <summary>
    /// アクターのアニメーションを制御するAnimator。
    /// </summary>
    [SerializeField] protected Animator actorAnimator;
    protected virtual void ResetAllAnimatorHashAndIndex()
    {

        actorAnimator.ResetTrigger(gotHitAndFlyTriggerHash);
        actorAnimator.ResetTrigger(gotHitTriggerHash);

        actorAnimator.ResetTrigger(deadTriggerHash);
        actorAnimator.SetBool(isMoveBoolHash, false);

        
        actorAnimator.ResetTrigger(normalAttackTriggerHash);
        TrySetNormalAttackIndex(0);

        actorAnimator.ResetTrigger(activeSkillTriggerHash);


    }

    /// <summary>
    /// ActorStatusからHP・攻撃力・防御力を取得し、
    /// 戦闘で使用するステータスを初期化する。
    /// </summary>
    protected abstract void AllStatusInit();



    /// <summary>
    /// アクター固有の初期化処理を行う。
    /// </summary>
    public abstract void ActorInit();

    /// <summary>
    /// NetworkObjectがDespawnされた際の処理。
    /// </summary>
    /// <param name="runner">使用中のNetworkRunner。</param>
    /// <param name="hasState">
    /// Despawn時にオブジェクトの状態を保持しているか。
    /// </param>
    public override void Despawned(NetworkRunner runner, bool hasState) { }

    #region LifeCycle

    #region Hp

    [Header("Hp")]
    /// <summary>
    /// アクターの最大HP。
    /// </summary>
    public int maxHp;
    /// <summary>
    /// 現在のHP。
    /// HPが変更された場合、HealthBarの表示を更新する。
    /// </summary>
    [Networked, OnChangedRender(nameof(OnHpChanged))]
    public int nowHp { get; protected set; }
    /// <summary>
    /// ネットワーク上で同期される最大HP。
    /// </summary>
    [Networked] protected int networkMaxHp { get; set; }

    /// <summary>
    /// アクターのHPを表示するHealthBar。
    /// </summary>
    public HealthBar healthBar;

    /// <summary>
    /// 現在のHPを基にHealthBarの表示を更新する。
    /// </summary>
    /// <param name="useAnimation">
    /// trueの場合はアニメーション付きで更新し、
    /// falseの場合は即座に更新する。
    /// </param>
    protected void UpdateHealthBar(bool useAnimation)
    {
        if (healthBar == null)
        {
            Debug.LogError("Health Bar is not assigned.", this);
            return;
        }

        if (networkMaxHp <= 0) return;
        // 現在HPを0～1の割合へ変換する。
        float normalizedHp = Mathf.Clamp01((float)nowHp / networkMaxHp);

        if (useAnimation) healthBar.ChangeValueTo(normalizedHp).Forget();
        else healthBar.SetFrontBarValueImmediately(normalizedHp);
    }


    /// <summary>
    /// HPが変更された際にHealthBarを更新する。
    /// </summary>
    protected void OnHpChanged() => UpdateHealthBar(true);

    #endregion

    #region Def
    [Header("Def")]


    /// <summary> 防御力レベルの補正を適用した現在の防御力を取得します。 </summary>
    public float defIndex { get; protected set; }

    /// <summary>
    /// 現在の防御力倍率。
    /// </summary>
    public float nowDefScale { get; protected set; }

    #endregion

    #region Poise

    [Header("Poise")]
    protected abstract int maxPoise { get; }
    protected abstract float poiseResistance { get; }
    protected abstract float poiseRecoveryPerSecond { get; }
    [Networked] protected int networkPoise { get; set; } 
    [Networked] private bool canRecoverPoise { get; set; } = true;

    protected void SetPoiseRecoverable(bool canRecovery) => canRecoverPoise = canRecovery;
    private void RecoverPoiseProcess(float runnerDeltaTime)
    {
        if (!canRecoverPoise || networkPoise == maxPoise) return;

        int recovery = Mathf.FloorToInt(poiseRecoveryPerSecond * runnerDeltaTime);

        networkPoise += recovery;
    }



    #endregion

    [Header("Hp Reeducation")]
    [Networked] private bool canReduceHp { get; set; } = true;
    protected void AllowHpReduce() => canReduceHp = true;


    #region GotHitReaction

    protected enum GotHitReactionType { None, GotHit, GotHitAndFly, }

    protected readonly int gotHitTriggerHash = Animator.StringToHash("GotHitTrigger");
    protected virtual void GotHit()
    {
        canReduceHp = false;
        SetActorAnimatorTrigger(gotHitTriggerHash);

    }

    protected readonly int gotHitAndFlyTriggerHash = Animator.StringToHash("GotHitAndFlyTrigger");
    protected virtual void GotHitAndFly()
    {
        canReduceHp = false;
        SetActorAnimatorTrigger(gotHitAndFlyTriggerHash);
    }

    protected GotHitReactionType GetGotHitReactionType(int roiseReduce)
    {
        networkPoise -= roiseReduce;

        if (networkPoise <= 0)
        {
            networkPoise = 0;
            return GotHitReactionType.GotHitAndFly;
        }

        bool haveGotReaction = (maxPoise * poiseResistance) <= roiseReduce;
        if (haveGotReaction) return GotHitReactionType.GotHit;
        else return GotHitReactionType.None;

    }
    protected virtual void GotHitReaction(GotHitReactionType gotHitReactionType)
    {
        switch(gotHitReactionType)
        { 
            case GotHitReactionType.None:                           return;
            case GotHitReactionType.GotHit:         GotHit();       return;
            case GotHitReactionType.GotHitAndFly:   GotHitAndFly(); return;
            default:                                                return;
        }
    }

    #endregion

    #region Hp Reducation

    /// <summary>
    /// 受けたダメージと現在の防御力・防御倍率から、
    /// 実際に減少するHP量を計算する。
    /// </summary>
    /// <param name="damage">受ける元のダメージ量。</param>
    /// <returns>防御計算後の最終ダメージ量。</returns>
    protected virtual int GotHitHpLost(int damage, bool isCritical)
    {
        float criticalConus = isCritical ? 1.25f : 1.0f;
        // 防御力が0以下の場合は、ダメージをそのまま適用する。
        // 通常は発生しない想定だが、0除算を防ぐために確認する。
        if (defIndex <= 0) return Mathf.FloorToInt(damage * criticalConus);

        // ダメージが防御力以下の場合は、現在の防御倍率を直接適用する。
        if (damage <= defIndex) return Mathf.RoundToInt(damage * (1.0f - nowDefScale));

        // ダメージが防御力の何回分に相当するかを計算する。
        float damage_per_defValue = damage / (float)defIndex;
        int totalDamage = 0;
        int maxCalculate = Mathf.CeilToInt(damage_per_defValue);

        for (int calculateTurn = 1; calculateTurn <= maxCalculate; calculateTurn++)
        {
            float index;
            // 計算回数が増えるほど、適用する防御倍率を低下させる。
            float defScale = nowDefScale / calculateTurn;

            // 防御倍率が最低値を下回る場合は最低値に制限し、
            // 残りのダメージをまとめて計算する。
            if (defScale < nowDefScale)
            {
                defScale = nowDefScale;
                index = damage_per_defValue;
            }
            // 1回につき、防御力1回分までのダメージを計算する。
            else index = Mathf.Min(damage_per_defValue, 1.0f);

            int damageValue = Mathf.RoundToInt(defIndex * index * (1 - defScale));
            totalDamage += damageValue;
            damage_per_defValue -= index;

            // すべてのダメージを計算し終えた場合は終了する。
            if (damage_per_defValue <= 0) break;
        }


        return Mathf.FloorToInt(totalDamage * criticalConus);
    }

    protected virtual void HpReducation(int damage)
    {
        if (!Object.HasStateAuthority || nowHp == 0) return;
        nowHp = Mathf.Max((nowHp - damage), 0);
        if (nowHp == 0) Death();

    }
    /// <summary>
    /// State Authority側でダメージ計算を行い、
    /// 最終ダメージをアクターへ適用する。
    /// </summary>
    /// <param name="damage">受ける元のダメージ量。</param>
    protected virtual void ApplyDamage(int damage, int poiseReduce)
    {
        if (!Object.HasStateAuthority || !canReduceHp) return;

        GotHitReactionType gotHitReactionType = GetGotHitReactionType(poiseReduce);
        bool isCritical = gotHitReactionType != GotHitReactionType.GotHitAndFly;

        int finalDamage = GotHitHpLost(damage, isCritical);
        if (finalDamage <= 0) return;
        HpReducation(finalDamage);
        GotHitReaction(gotHitReactionType);
    }

    /// <summary>
    /// State Authorityへダメージ処理を要求するRPC。
    /// </summary>
    /// <param name="damage">与えるダメージ量。</param>
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RequestDamage(int damage, int poiseReduce) => ApplyDamage(damage, poiseReduce);

    /// <summary>
    /// アクターへダメージを与える。
    /// State Authorityを持っていない場合は、
    /// RPCを使用してState Authorityへダメージ処理を要求する。
    /// </summary>
    /// <param name="damage">与えるダメージ量。</param>
    public void TakeDamage(int damage, int poiseReduce)
    {
        if (!canReduceHp || damage <= 0) return;

        if (Object.HasStateAuthority) ApplyDamage(damage, poiseReduce);
        else RPC_RequestDamage(damage, poiseReduce);
    }


    #endregion

    #region Dead

    protected readonly int deadTriggerHash = Animator.StringToHash("DeadTrigger");
    /// <summary>
    /// アクターの死亡処理を行う。
    /// 追跡対象として選択できない状態にし、
    /// 現在の追跡情報を解除する。
    /// </summary>
    protected virtual void Death()
    {
        if (!Object.HasStateAuthority) return;

        canBeTrack = false;
        canReduceHp = false;
        StopTracking();
        SetActorAnimatorTrigger(deadTriggerHash);

    }

    #endregion

    #endregion

    #region Moving
    [Header("Move")]
    public abstract float moveSpeedIndex { get; }
    protected readonly string isMoveBoolHash = "IsMove";
    protected abstract bool IsAllowMove();

    /// <summary>
    /// 指定された方向へアクターを移動させる。
    /// </summary>
    /// <param name="moveDirection">移動方向。</param>
    public abstract void Move(Vector3 moveDirection);
    [Header("Turn")]
    /// <summary>
    /// アクターの回転速度。
    /// </summary>
    protected readonly float turnSpeed = 180.0f;
    /// <summary>
    /// 指定された方向へアクターを向かせる。
    /// </summary>
    /// <param name="direction">向く方向。</param>
    protected abstract void Turn(Vector3 direction);

    #endregion

    [Header("Attack Index")]

    /// <summary> 攻撃力レベルの補正を適用した現在の攻撃力を取得します。 </summary>
    public int atkIndex { get; protected set; }

    #region Tracking
    [Header("Tracking")]
    /// <summary>
    /// このアクターが他のアクターから追跡対象として選択可能かを表す。
    /// </summary>
    [Networked] public NetworkBool canBeTrack { get; protected set; } = true;
    /// <summary>
    /// 現在追跡しているアクター。
    /// </summary>
    public Actor trackingActor { get; protected set; } = null;
    /// <summary>
    /// アクターが追跡可能な最大距離。
    /// </summary>
    protected abstract float trackDistance { get; }

    /// <summary>
    /// 現在追跡しているアクターの位置。
    /// 対象が存在しない場合は自身の前方位置を返す。
    /// </summary>
    public Vector3 trackingActorPosition => trackingActor == null ? transform.position + transform.forward : trackingActor.transform.position;
    /// <summary>
    /// 現在追跡しているアクターまでの距離。
    /// 対象が存在しない場合は最大値を返す。
    /// </summary>
    protected float trackingActorDistance => trackingActor == null ? float.MaxValue : Vector3.Distance(transform.position, trackingActor.transform.position);
    /// <summary>
    /// 現在の追跡対象が追跡可能距離の外にいるか判定する。
    /// </summary>
    /// <returns>
    /// 対象が存在しない、または追跡距離外の場合はtrue。
    /// </returns>
    public bool IsTrackingActorOutOfTrackDistance()
    {
        if (trackingActor == null) return true;
        return trackingActorDistance > trackDistance;
    }


    /// <summary>
    /// 追跡可能なアクターを検索し、
    /// 追跡対象として設定する。
    /// </summary>
    /// <returns>
    /// 追跡対象を取得できた場合はtrue。
    /// </returns>
    public abstract bool TryTrackActor();


    protected virtual bool IsLostTrack() => IsTrackingActorOutOfTrackDistance();

    /// <summary>
    /// 現在の追跡対象を解除する。
    /// </summary>
    protected virtual void StopTracking() => trackingActor = null;

    #endregion

    /// <summary>
    /// 次の行動を実行可能かを表す。
    /// </summary>
    public bool canDoNextCommand {  get; protected set; } = true;
    /// <summary>
    /// 次の行動を実行可能な状態へ変更する。
    /// </summary>
    public virtual void CanDoNextCommand()
    {
        if (!Object.HasStateAuthority) return;
        canDoNextCommand = true; 
    }

    #region Weapon

    [Header("Weapon")]
    /// <summary>
    /// アクターが現在装備しているメイン武器。
    /// </summary>
    public Weapon mainWeapon;
    /// <summary>
    /// メイン武器を配置するTransform。
    /// </summary>
    [SerializeField] protected Transform mainWeaponTransform;

    [SerializeField] private GameObject mainWeaponSheathObject;
    public virtual void SheathWeapon()
    {
        mainWeaponSheathObject.SetActive(true);
        mainWeapon.gameObject.SetActive(false);
    }

    public virtual void DrawWeapon()
    {
        mainWeaponSheathObject.SetActive(false);
        mainWeapon.gameObject.SetActive(true);
    }


    /// <summary>
    /// メイン武器の当たり判定を有効にする。
    /// </summary>
    public virtual void UseMainWeapon()
    {
        if (mainWeapon != null) mainWeapon.OpenTheBox();
    }
    /// <summary>
    /// メイン武器の当たり判定を無効にする。
    /// </summary>
    public virtual void NoneUseMainWeapon()
    {
        if (mainWeapon != null) mainWeapon.CloseTheBox();
    }

    #endregion


    protected virtual bool IsAllowAttack() => Object.HasStateAuthority && canDoNextCommand && mainWeapon != null;

    #region Normal Attack
    /// <summary>
    /// 通常攻撃アニメーションのTrigger Hash一覧。
    /// </summary>
    protected static readonly int normalAttackTriggerHash = Animator.StringToHash("NormalAttackTrigger");
    protected static readonly string normalAttackIndexHash = "NormalAttackIndex";

    protected int normalAttackIndex = 0;
    protected abstract Action[] allNormalAttackFunctions { get; }

    protected bool TrySetNormalAttackIndex(int index)
    {
        if (index < 0 || index >= allNormalAttackFunctions.Length) return false;
        normalAttackIndex = index;
        SetActorAnimatorInt(normalAttackIndexHash, normalAttackIndex);
        return true;
    }
    public virtual bool IsAllowNormalAttack()
        => IsAllowAttack() && !(normalAttackIndex < 0 || normalAttackIndex >= allNormalAttackFunctions.Length);

    public virtual void NormalAttack()
    {
        canDoNextCommand = true;
        allNormalAttackFunctions[normalAttackIndex]?.Invoke();
        SetActorAnimatorTrigger(normalAttackTriggerHash);
    }
    public virtual void NormalAttack(int index)
    {
        if(!TrySetNormalAttackIndex(index)) return;
        canDoNextCommand = true;
        allNormalAttackFunctions[normalAttackIndex]?.Invoke();
        SetActorAnimatorTrigger(normalAttackTriggerHash);
    }



    public virtual void DoneNormalAttack() => CanDoNextCommand();

    #endregion

    #region ActiveSkill
    protected readonly int activeSkillTriggerHash = Animator.StringToHash("ActiveSkillTrigger");
    protected virtual bool IsAllowActiveSkill() => IsAllowAttack();
    public abstract void ActiveSkill();





    public virtual void DoneActiveSkill() => CanDoNextCommand();

    #endregion

    protected virtual void SetActorAnimatorTrigger(int triggerHash) => actorAnimator.SetTrigger(triggerHash);
    protected virtual void SetActorAnimatorBool(string boolHash, bool value) => actorAnimator.SetBool(boolHash, value);
    protected virtual void SetActorAnimatorInt(string intHash, int value) => actorAnimator.SetInteger(intHash, value);



    public override void FixedUpdateNetwork()
    {
        RecoverPoiseProcess(Runner.DeltaTime);



    }


}
