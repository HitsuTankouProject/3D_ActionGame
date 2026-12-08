using Cysharp.Threading.Tasks;
using Fusion;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TMPro;
using Unity.VisualScripting;
using Unity.VisualScripting.Antlr3.Runtime;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

/// <summary>
/// モンスターの種類。
/// </summary>
public enum MonsterType
{
    Dullahan, Golem, Wolf
}
/// <summary>
/// モンスターが現在実行している行動。
/// </summary>
//public enum MonsterAction { None, Run, Thinking, Attack, Skill }
/// <summary>
/// モンスター共通移動、巡回、追跡クラス
/// </summary>
[RequireComponent(typeof(PatrolPath))]
[RequireComponent(typeof(NavMeshAgent))]
/// <summary>
/// モンスター共通の管理の基底クラス。
/// </summary>
public abstract class Monster : Actor, IItemDrop
{

    [Header("Monster Basic")]
    /// <summary>
    /// モンスターの種類。
    /// </summary>
    public abstract MonsterType monsterType { get; }
    public MonsterBaseData monsterBaseData;
    [Header("Monster Behavior")]
    public MonsterBehaviorTree monsterBehaviorTree;
    public abstract MonsterBehavior monsterBehavior { get; }

    protected virtual void InitMonsterBehavior()
    {
        if (!Object.HasStateAuthority) return;

        if (monsterBehaviorTree == null || monsterBehavior == null)
        {
            Debug.LogError("Monster Behavior references are missing.", this);
            return;
        }

        monsterBehaviorTree.InitTree(monsterBehavior);
    }

    #region Monster Status

    [Header("Monster Status")]
    /// <summary>
    /// 現在のモンスターレベル。
    /// </summary>
    public int monsterLevel { get; private set; } = 10;

    protected override int maxPoise => monsterBaseData.actorMaxPoise;
    protected override float poiseResistance => monsterBaseData.actorPoiseResistance;
    protected override float poiseRecoveryPerSecond => monsterBaseData.actorPoiseRecoveryPerSecond;

    /// <summary>
    /// ゲームに参加しているプレイヤーの平均レベルから、
    /// モンスターのレベルを設定する。
    /// </summary>
    public void SetMonsterLevel()
    {

        if(_inGame.allPlayerCharacters.Count == 0)
        {
            monsterLevel = 50;
            return;
        }

        int totalLevel = 0;

        // 全プレイヤーのレベルを合計する。
        foreach (Character character in _inGame.allPlayerCharacters)
        {
            totalLevel += character.characterBaseData.status.Lv;
        }

        // プレイヤーの平均レベルをモンスターレベルとして使用する。
        monsterLevel = Mathf.RoundToInt(totalLevel/ _inGame.allPlayerCharacters.Count);
        // モンスターレベルを10～99の範囲に制限する。
        monsterLevel = Mathf.Clamp(monsterLevel, 10, 99);
    }
    /// <summary>
    /// 指定された合計値を、指定された個数の正の整数へランダムに分配する。
    /// </summary>
    /// <param name="targetNumber">分配する合計値。</param>
    /// <param name="numberCount">生成する数値の個数。</param>
    /// <returns>
    /// 合計がtargetNumberになるランダムな整数リスト。
    /// 条件を満たさない場合は空のリストを返す。
    /// </returns>
    private List<int> CreateRandomNumbers(int targetNumber, int numberCount)
    {
        List<int> randomNumbers = new();

        if (targetNumber <= 0 || numberCount <= 0)
        {
            Debug.LogError("Target number or Number count must be more than 0.");
            return randomNumbers;
        }
        // 各要素へ最低1を割り当てるため、
        // 合計値は要素数以上である必要がある。
        if (targetNumber < numberCount)
        {
            Debug.LogError($"Target number must be at least {numberCount}.");
            return randomNumbers;
        }
        // 最後の1要素を除いてランダムに値を決定する。
        int remainingNumber = targetNumber;

        for (int i = 0; i < numberCount - 1; i++)
        {
            int remainingSlots = numberCount - i - 1;

            // 残りの各要素へ最低1を残した状態で、
            // 現在の要素に設定可能な最大値を計算する。
            int maximumNumber = remainingNumber - remainingSlots;

            int randomNumber = UnityEngine.Random.Range(1, maximumNumber + 1);

            randomNumbers.Add(randomNumber);

            remainingNumber -= randomNumber;
        }
        // 残った値を最後の要素として追加する。
        randomNumbers.Add(remainingNumber);
        // 生成された値の順番をランダムに並び替える。
        for (int i = randomNumbers.Count - 1; i > 0; i--)
        {
            int randomIndex = UnityEngine.Random.Range(0, i + 1);

            (randomNumbers[i], randomNumbers[randomIndex]) = (randomNumbers[randomIndex], randomNumbers[i]);
        }

        return randomNumbers;
    }

    /// <summary>
    /// モンスターレベルをHP・防御力・攻撃力・
    /// アクティブスキルレベルへランダムに分配し、
    /// モンスター用のステータスを生成する。
    /// </summary>
    /// <returns>生成されたモンスターのステータス。</returns>
    protected virtual Status MonsterStatus()
    {
        Status status = new();
        List<int> list = CreateRandomNumbers(monsterLevel, 4);
        status.Lv = monsterLevel;

        status.HpLv = list[0];
        status.DefLv = list[1];
        status.AtkLv = list[2];
        status.ActiveLv = list[3];

        return status;
    }

    /// <summary>
    /// モンスターのレベル・ステータス・NavMesh・
    /// 攻撃設定の初期化が完了しているかを表す。
    /// </summary>
    private bool levelInitDone = false;
    /// <summary>
    /// モンスターのレベル、ステータス、NavMesh、
    /// 攻撃重みなどの初期設定を行う。
    /// </summary>

    protected override void AllStatusInit()
    {
        maxHp = monsterBaseData.actorBasicHp;
        networkMaxHp = maxHp;
        nowHp = networkMaxHp;

        defIndex = monsterBaseData.actorBasicDef;
        nowDefScale = monsterBaseData.actorMinDefScale;

        networkPoise = maxPoise;

    }
    public override void ActorInit()
    {
        if (!levelInitDone)
        {
            SetMonsterLevel();
            monsterBaseData.StatusInit(MonsterStatus());

            // Initialize monster status.
            AllStatusInit();

            // Initialize NavMeshAgent.
            if (!TryGetNavMesh())
            {
                Debug.LogError($"No NavMesh near: {transform.position}", this);
                return;
            }

            canBeTrack = true;
            levelInitDone = true;
        }

        InitMonsterBehavior();

    }

    #endregion


    #region Movement and Rotation

    public override float moveSpeedIndex => monsterBaseData.actorMoveSpeed;

    protected override bool IsAllowMove()
    {
        return Object.HasStateAuthority
                && monsterBehaviorTree.monsterState != MonsterState.Death
                && monsterBehaviorTree.monsterState != MonsterState.Start
                && monsterBehaviorTree.monsterAction != MonsterAction.NormalAttacking
                && monsterBehaviorTree.monsterAction != MonsterAction.SkillAttacking
                && monsterBehaviorTree.monsterAction != MonsterAction.Stiffing;
    }

    /// <summary>
    /// 指定された位置の方向へモンスターを回転させる。
    /// Y軸方向の差は回転計算から除外する。
    /// </summary>
    /// <param name="targetPosition">向く対象の位置。</param>
    protected override void Turn(Vector3 targetPosition)
    {
        Vector3 direction = targetPosition - transform.position;
        direction.y = 0.0f;

        if (direction.sqrMagnitude <= 0.0f)
            return;

        transform.rotation = Quaternion.LookRotation(direction);
    }
    /// <summary>
    /// NavMeshAgentを使用して指定された位置へ移動する。
    /// </summary>
    /// <param name="targetPosition">移動先の位置。</param>
    public override void Move(Vector3 targetPosition)
    {
        if (!Object.HasStateAuthority || !navMeshAgent.isOnNavMesh) return;
        navMeshAgent.speed = monsterBaseData.actorMoveSpeed;
        Turn(targetPosition);
        navMeshAgent.SetDestination(targetPosition);
    }
    /// <summary>
    /// 指定された位置から一定距離を保つように移動する。
    /// </summary>
    /// <param name="targetPosition">移動対象の位置。</param>
    /// <param name="stoppingDistance">対象から停止する距離。</param>
    protected void MoveAndStopInDistance(Vector3 targetPosition, float stoppingDistance = 0.1f)
    {
        if (!Object.HasStateAuthority || !navMeshAgent.isOnNavMesh) return;
        navMeshAgent.stoppingDistance = stoppingDistance;
        Move(targetPosition);
    }



    [Header("PatrolPath")]
    /// <summary>
    /// モンスターが巡回する経路。
    /// </summary>
    [SerializeField] protected PatrolPath patrolPath;
    /// <summary>
    /// モンスターのNavMesh移動を制御するAgent。
    /// </summary>
    [SerializeField] protected NavMeshAgent navMeshAgent;

    /// <summary>
    /// モンスター付近のNavMeshを検索し、
    /// 見つかった位置へNavMeshAgentを配置する。
    /// </summary>
    /// <returns>NavMeshを取得できた場合はtrue。</returns>
    private bool TryGetNavMesh()
    {
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5.0f, NavMesh.AllAreas)) return false;

        navMeshAgent.Warp(hit.position);
        return true;
    }

    /// <summary>
    /// NavMeshAgentが現在移動中か確認する。
    /// </summary>
    public bool IsNavMeshMoving()
    {
        if (navMeshAgent == null || !navMeshAgent.isActiveAndEnabled || !navMeshAgent.isOnNavMesh) return false;

        return navMeshAgent.velocity.sqrMagnitude > 0.01f;
    }
    /// <summary>
    /// NavMeshAgentが現在の目的地へ到着したか確認する。
    /// </summary>
    public bool HasReachedSpot()
    {
        if (navMeshAgent == null 
            ||!navMeshAgent.isActiveAndEnabled 
            ||!navMeshAgent.isOnNavMesh 
            ||navMeshAgent.pathPending ||!navMeshAgent.hasPath)
            return false;

        return navMeshAgent.pathStatus == NavMeshPathStatus.PathComplete &&
               navMeshAgent.remainingDistance <= Mathf.Max(navMeshAgent.stoppingDistance, 0.2f);
    }
    /// <summary>
    /// NavMeshAgentの現在の移動経路を解除する。
    /// </summary>
    public void StopNavMeshMovement()
    {
        if (navMeshAgent == null || 
            !navMeshAgent.isActiveAndEnabled || !navMeshAgent.isOnNavMesh) return;
        navMeshAgent.ResetPath();
    }


    #endregion

    #region Patrol
    /// <summary>
    /// 現在選択されている巡回地点のIndex。
    /// </summary>
    private int patrolIndex = 0;
    /// <summary>
    /// 次に移動する巡回地点をランダムに選択する。
    /// 可能な場合は現在の地点と同じ地点を避ける。
    /// </summary>
    /// <returns>
    /// 選択された巡回地点のIndex。
    /// 取得できない場合は-1。
    /// </returns>
    private int GetPatrolPointIndex()
    {
        if (patrolPath == null || patrolPath.pointCount <= 0)
        {
            Debug.LogWarning("Monster Patrol Point = null", this);
            return -1;
        }
        if (patrolPath.pointCount == 1) return 0;

        int index = patrolIndex;

        do index = UnityEngine.Random.Range(0, patrolPath.pointCount);
        while (index == patrolIndex);
        Debug.Log(index);
        return index;

    }
    /// <summary>
    /// 次の巡回地点を選択し、その地点へ移動する。
    /// </summary>
    public void GoToNextPatrolPoint()
    {
        patrolIndex = GetPatrolPointIndex();
        if (patrolIndex == -1) return;

        Vector3 targetPosition = patrolPath.GetPoint(patrolIndex);
        Move(targetPosition);
    }



    #endregion

    #region Tracking

    public bool canTrackCharacter { get; protected set; } = true;
    public void TrackCharacterSwitch(bool canTrack) => canTrackCharacter = canTrack;
    protected bool IsTracking() => canTrackCharacter && trackingActor != null;
    public bool IsTrackingCharacterWithinAttackRange() => IsTracking() && (trackingActorDistance <= normalAttackDistance || trackingActorDistance <= skillAttackDistance);
    public bool IsTrackingCharacterAttacking()
    {
        if (!IsTracking()) return false;
        if (trackingActor is not Character character) return false;
        return character.characterAction == CharacterAction.NormalAttack
            || character.characterAction == CharacterAction.ActiveSkill
            || character.characterAction == CharacterAction.Ult 
            || character.characterAction == CharacterAction.PassiveSkill;
    }


    protected float normalAttackDistance => monsterBaseData.maxNormalAttackDistance;
    public float normalAttackWeight => monsterBaseData.normalAttackWeight;

    public bool CanNormalAttack() => IsTracking() && IsAllowNormalAttack() && trackingActorDistance <= normalAttackDistance;
    public int[] GetAvailableNormalAttackIndices()
    {
        if (!IsTracking()) return Array.Empty<int>();
        return monsterBaseData.GetAvailableNormalAttackIndices(trackingActorDistance);
    }
    public float GetNormalAttackWeight(int index)
    {
        if (index < 0 || index >= monsterBaseData.allNormalAttackDetails.Count) return 0.0f;
        return monsterBaseData.allNormalAttackDetails[index].battleActionWeight;
    }



    protected float skillAttackDistance => monsterBaseData.skillAttackDistance;
    public float skillAttackWeight => monsterBaseData.skillAttackWeight;
    public bool CanSkillAttack() => IsTracking() && trackingActorDistance <= skillAttackDistance;
    public float GetSkillAttackWeight() => monsterBaseData.skillAttackWeight;


    protected override float trackDistance => monsterBaseData.actorTrackDistance;


    /// <summary>
    /// 追跡可能範囲内にいる最も近いプレイヤーを検索し、
    /// 追跡対象として設定する。
    /// </summary>
    /// <returns>追跡対象を取得できた場合はtrue。</returns>
    public override bool TryTrackActor()
    {
        if (!canTrackCharacter || _inGame == null || _inGame.allPlayerCharacters == null)
        {
            trackingActor = null;
            return false;
        }

        // 現在の追跡対象が引き続き追跡可能か確認する。
        if (trackingActor != null)
        {
            if (trackingActor.Object != null
                && trackingActor.canBeTrack
                && !IsTrackingActorOutOfTrackDistance())
            {
                return true;
            }

            // 追跡できなくなった対象を解除する。
            trackingActor = null;
        }

        float closestDistance = float.MaxValue;

        // 追跡可能な最も近いCharacterを検索する。
        foreach (Character character in _inGame.allPlayerCharacters)
        {
            if (character == null || character.Object == null) continue;
            if (!character.canBeTrack) continue;

            float distance = Vector3.Distance(transform.position, character.transform.position);

            if (distance > trackDistance || distance >= closestDistance) continue;

            closestDistance = distance;
            trackingActor = character;
        }

        return trackingActor != null;
    }

    //public int[] GetAvailableSkillAttackIndices()
    //{
    //    if (!IsTracking()) return Array.Empty<int>();
    //    return monsterBaseData.GetAvailableSkillAttackIndices(trackingActorDistance);
    //}
    //public float GetAvailableSkillWeight(int index)
    //{
    //    if (index < 0 || index >= monsterBaseData.allSkillAttackDetails.Count) return 0.0f;
    //    return monsterBaseData.allSkillAttackDetails[index].battleActionWeight;
    //}



    public float dodgeWeight => monsterBaseData.dodgeWeight;
    public void DodgeProcess()
    {

    }


    public float thinkWeight => monsterBaseData.thinkWeight;

    public void ThinkingProcess()
    {

    }


    public void LostTracking()
    {

    }


    #endregion

    //#region Tracking

    ///// <summary>
    ///// 現在位置から最も近い巡回地点。
    ///// </summary>
    //private Vector3 theClosePatrolSpot = Vector3.positiveInfinity;
    ///// <summary>
    ///// 現在位置から最も近い巡回地点を検索する。
    ///// </summary>
    ///// <returns>最も近い巡回地点の位置。</returns>
    //private Vector3 FindTheClosePatrolSpot()
    //{
    //    Vector3 closePatrolSpot = Vector3.positiveInfinity;
    //    float closestDistance = float.MaxValue;
    //    foreach (Transform spot in patrolPath.patrolPoints)
    //    {
    //        float distance = Vector3.Distance(transform.position, spot.position);
    //        if ( distance > closestDistance) continue;

    //        closestDistance = distance;
    //        closePatrolSpot = spot.position;
    //    }

    //    return closePatrolSpot;
    //}
    ///// <summary>
    ///// 最も近い巡回地点が追跡可能範囲外にあるか確認する。
    ///// </summary>
    ///// <returns>追跡可能範囲外の場合はtrue。</returns>
    //private bool IsTheClosePatrolSpotOutOfTrackDistance()
    //{
    //    if (theClosePatrolSpot != Vector3.positiveInfinity 
    //        && Vector3.Distance(transform.position, theClosePatrolSpot) < trackDistance)
    //        return false;

    //    theClosePatrolSpot = FindTheClosePatrolSpot();

    //    return Vector3.Distance(transform.position, theClosePatrolSpot) > trackDistance;
    //}

    ///// <summary>
    ///// 追跡対象を見失った後の処理中かを表す。
    ///// </summary>
    //private bool isLostTracking = false;
    ///// <summary>
    ///// 追跡対象を見失った際に、
    ///// 最も近い巡回地点へ戻る処理を行う。
    ///// </summary>
    //private void LostTracking()
    //{
    //    // 初回は待機タイマーを開始し、
    //    // 最も近い巡回地点へ移動する。
    //    if (!isLostTracking)
    //    {
    //        if(!TrySetStateTimer(monsterActionDuration.lostTrackingWaitSeconds)) return;
    //        isLostTracking = true;
    //        SetNetworkAction(MonsterAction.Run);
    //        Move(theClosePatrolSpot);
    //        return;
    //    }
    //    // 移動処理終了後に追跡状態をリセットする。
    //    isLostTracking = false;
    //    StopNavMeshMovement();
    //    SetNetworkAction(MonsterAction.Thinking);
    //    theClosePatrolSpot = Vector3.positiveInfinity;
    //    ReturnIdle();
    //}

    ///// <summary>
    ///// モンスター固有の攻撃行動を実行する。
    ///// </summary>
    //protected abstract void AttackAction();
    ///// <summary>
    ///// 追跡対象との距離に応じて移動または攻撃を行う。
    ///// </summary>
    //protected virtual void Tracking()
    //{
    //    isLostTracking = false;
    //    // 攻撃距離外の場合は、
    //    // 最も近い攻撃可能距離まで移動する。
    //    if (!CanAttack())
    //    {
    //        MoveAndStopInDistance(trackingActor.transform.position, monsterActionDuration.ClosestAttackDistance());
    //        return;
    //    }
    //    // 次の行動が許可されていない、
    //    // または思考時間を開始できない場合は待機する。
    //    if (!canDoNextCommand || !TrySetStateTimer(monsterActionDuration.actionThinkingSeconds)) return;
    //    StopNavMeshMovement();
    //    canDoNextCommand = false;
    //    AttackAction();
    //}

    ///// <summary>
    ///// Tracking状態の更新処理。
    ///// 追跡可能範囲を確認しながら追跡・攻撃処理を行う。
    ///// </summary>
    //protected override void UpdateTracking()
    //{
    //    if (!Object.HasStateAuthority || IsStateTimerRunning()) return;

    //    // 巡回範囲または追跡距離から外れた場合、
    //    // 追跡終了処理へ移行する。
    //    if (IsTheClosePatrolSpotOutOfTrackDistance() 
    //        || IsTrackingActorOutOfTrackDistance()) 
    //    {
    //        LostTracking();
    //        return;
    //    }

    //    Tracking();

    //}


    //#endregion

    //#region GotHit
    ///// <summary>
    ///// 基底クラスのダメージ計算を使用して、
    ///// モンスターが実際に受けるダメージを取得する。
    ///// </summary>
    //protected override int GotHitHpLost(int damage)
    //{
    //    int result =  base.GotHitHpLost(damage);
    //    Debug.Log($" {nowDefScale}, got hit: {damage}, nowHp: {nowHp}");
    //    return result;
    //}
    ///// <summary>
    ///// ダメージ適用後のHPに応じて、
    ///// GetHitまたはDeath状態へ変更する。
    ///// </summary>
    //protected override void GotHit(int damage)
    //{
    //    base.GotHit(damage);

    //    if (nowHp > 0) stage = MonsterStage.GetHit;
    //    else stage = MonsterStage.Death;
    //}
    ///// <summary>
    ///// GetHit状態の更新処理。
    ///// 被ダメージアニメーションを再生してIdleへ戻る。
    ///// </summary>
    //private void UpdateGetHit()
    //{
    //    if (!canDoNextCommand) return;
    //    SetGetHitAnimation();
    //    canDoNextCommand = false;
    //    ReturnIdle();
    //}




    //#endregion

    //#region Death
    ///// <summary>
    ///// 死亡処理がすでに開始されているかを表す。
    ///// </summary>
    //private bool isStartDeathProcessing = false;
    ///// <summary>
    ///// モンスターの死亡処理を行い、
    ///// InGameのモンスター管理から登録を解除する。
    ///// </summary>
    //protected override void Death()
    //{
    //    if (!Object.HasStateAuthority) return;
    //    base.Death();
    //    InGame.Instance?.UnregisterMonster(this);
    //    this.DropMultiColorBallIn(transform.position, 3);

    //}
    ///// <summary>
    ///// Death状態の更新処理。
    ///// 死亡処理、撃破数更新、死亡アニメーションの適用を行う。
    ///// </summary>
    //private void UpdateDeath()
    //{
    //    if (!Object.HasStateAuthority) return;
    //    // 死亡処理の重複実行を防止する。
    //    if (isStartDeathProcessing) return;
    //    isStartDeathProcessing = true;
    //    _gameManager.gamePlayer.AddKillMonsterStatus(actorStatus.status.Lv);

    //    Death();
    //    ApplyCurrentAnimation();
    //    SetNetworkAction(MonsterAction.None);
    //}
    ///// <summary>
    ///// 死亡アニメーション終了後に呼び出され、
    ///// モンスターのNetworkObjectをDespawnする。
    ///// </summary>
    //public void OnDeathAnimationFinished()
    //{
    //    if (Object == null || !Object.HasStateAuthority) return;
    //    Runner.Despawn(Object);
    //}
    ///// <summary>
    ///// NetworkObjectがDespawnされた際に、
    ///// InGameのモンスター管理から登録を解除する。
    ///// </summary>
    //public override void Despawned(NetworkRunner runner, bool hasState)
    //{

    //}

    //#endregion







    /// <summary>
    /// State Authority側でモンスターの現在Stageに応じた
    /// AI処理を毎Network Tick更新する。
    /// </summary>
    public override void FixedUpdateNetwork()
    {
        if (!levelInitDone)
        {
            ActorInit();
            return;
        }

        if (!Object.HasStateAuthority /*|| !_inGame.IsGamePlaying()*/) return;

        base.FixedUpdateNetwork();
        monsterBehaviorTree.MonsterBehavior(Runner.DeltaTime);

    }

    //private void Update()
    //{
    //    if (!levelInitDone)
    //    {
    //        ActorInit();
    //        return;
    //    }
    //    monsterBehaviorTree.MonsterBehavior(Time.deltaTime);
    //}




}
