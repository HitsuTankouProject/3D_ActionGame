using System;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using static Dullahan;



public class DullahanBehavior : MonsterBehavior<Dullahan.DullahanInterruptState>
{
    public Dullahan dullahan = null;
    public DullahanBehavior(Dullahan dullahan)
    {
        this.dullahan = dullahan;
        MonsterBehaviorInit();
    }


    private MonsterBehaviorTree monsterBehaviorTree => dullahan.monsterBehaviorTree;
    public override Dictionary<BehaviorCellLevel, MonsterBehaviorCell[]> allMainStateBehaviorCellsByLevel { get; protected set; } = new();
    public override Dictionary<MonsterState, Action> allMainStateResumeProcess { get; protected set; } = new();
    public override Dictionary<DullahanInterruptState, MonsterBehaviorCell[]> allInterruptStateProcessCells { get; protected set; } = new();


    public override void MonsterBehaviorInit()
    {

        allMainStateBehaviorCellsByLevel.Clear();

        StateInit_Start();
        StateInit_Idle();
        StateInit_Patrol();
        StateInit_Tracking();

        // Start
        startCell.SetRelationCells(null, new[] { idleCell });
        RegisterMainStateCells(BehaviorCellLevel.F0, startCell);


        // Cellの接続関係を設定し、階層ごとに登録する。
        StateCellSetRelationship_Idle();
        StateCellSetRelationship_Patrol();
        StateCellSetRelationship_Tracking();
    }

    public override bool TryPrepareMainStateResume(MonsterState resumeState,out MonsterBehaviorCell returnCell)
    {
        returnCell = null;
        return false;
    }
    //public override void ResumeMainProcess(MonsterState resumeState)
    //{
    //    switch(resumeState)
    //    {
    //        case MonsterState.Idle:
    //            StateResumeProcess_Idle();
    //            break;
    //        case MonsterState.Patrol:
    //            StateResumeProcess_Patrol();
    //            break;
    //        case MonsterState.Tracking:
    //            StateResumeProcess_Tracking();
    //            break;
    //        default:
    //            Debug.LogError($"Invalid resume state: {resumeState}");
    //            break;
    //    }
    //}




    #region Start
    // it should do the monster init here
    protected override MonsterBehaviorCell startCell { get; set; } // F0

    private void Start_OnCellEntered()
    {
        

    }

    private void Start_Process(float runnerDeltaTime)
    {
        monsterBehaviorTree.PassToChildCell(idleCell);
    }

    private void StateInit_Start()
    {
        startCell = new MonsterBehaviorCell(nameof(startCell), MonsterState.Start, BehaviorCellLevel.F0, true, Start_OnCellEntered, Start_Process);
    }


    #endregion


    #region Idle

    private MonsterBehaviorCell idleCell;
    private const float idleJudgeTime = 0.5f;
    private struct IdleCellData
    {
        public bool isSuccess;
        public MonsterState monsterState;
        public float elapsedTime;
        public IdleCellData(bool isSuccess, MonsterState monsterState, float elapsedTime)
        {
            this.isSuccess = isSuccess;
            this.monsterState = monsterState;
            this.elapsedTime = elapsedTime;
        }
    }

    private void Idle_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(idleCell, idleCell.defaultCellData);

    }
    private void Idle_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(
            idleCell.state, BehaviorCellLevel.F1,
            out IdleCellData data)) { Idle_OnCellEntered(); return; }

        float elapsedTime = data.elapsedTime + runnerDeltaTime;

        if (dullahan.TryTrackActor())
        {
            monsterBehaviorTree.TrySetMonsterBehaviorData(idleCell, new IdleCellData(true, MonsterState.Tracking, elapsedTime));
            monsterBehaviorTree.PassToChildCell(idleStateTransitionCell);
            return;
        }

        if (elapsedTime >= idleJudgeTime)
        {
            monsterBehaviorTree.TrySetMonsterBehaviorData(idleCell, new IdleCellData(true, MonsterState.Patrol, elapsedTime));
            monsterBehaviorTree.PassToChildCell(idleStateTransitionCell);
            return;
        }

        monsterBehaviorTree.TrySetMonsterBehaviorData(idleCell, new IdleCellData(false, MonsterState.Idle, elapsedTime));

    }


    /**************************************/

    private MonsterBehaviorCell idleStateTransitionCell;
    private readonly (bool isSuccess, MonsterState state) idleToOtherStateData = (false, MonsterState.Idle);

    private bool IsIdleToAllowState(MonsterState monsterState) => monsterState == MonsterState.Patrol || monsterState == MonsterState.Tracking;

    private void IdleToOtherState_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(idleStateTransitionCell, idleStateTransitionCell.defaultCellData);
    }
    private void IdleToOtherState_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(
            MonsterState.Idle, BehaviorCellLevel.F1, out IdleCellData data)
            || !IsIdleToAllowState(data.monsterState))
        {
            monsterBehaviorTree.ReturnToParentCell(idleStateTransitionCell);
            return;
        }

        monsterBehaviorTree.TrySetMonsterBehaviorData(idleStateTransitionCell, (true, data.monsterState));
        monsterBehaviorTree.ChangeStateInForce(data.monsterState);
    }


    /**************************************/

    private void StateInit_Idle()
    {
        idleCell = new(nameof(idleCell),
            MonsterState.Idle, BehaviorCellLevel.F1,
            new IdleCellData { isSuccess = false, monsterState = MonsterState.Idle, elapsedTime = 0f },
            Idle_OnCellEntered, Idle_Process
            );


        idleStateTransitionCell = new(nameof(idleStateTransitionCell),
            MonsterState.Idle, BehaviorCellLevel.F2,
            idleToOtherStateData, 
            IdleToOtherState_OnCellEntered, IdleToOtherState_Process
            );




    }

    private void StateCellSetRelationship_Idle()
    {
        idleCell.SetRelationCells(startCell, new[] { idleStateTransitionCell });
        idleStateTransitionCell.SetRelationCells(idleCell, null);

        // Cellを階層ごとに登録する。
        RegisterMainStateCells(BehaviorCellLevel.F1, idleCell);
        RegisterMainStateCells(BehaviorCellLevel.F2, idleStateTransitionCell);
    }
    private void StateResumeProcess_Idle()
    {
        monsterBehaviorTree.ChangeStateInForce(MonsterState.Idle);
    }

    #endregion


    #region Patrol


    private MonsterBehaviorCell patrolCell; // F1
    private struct PatrolCellData
    {
        public bool isSuccess;
        public MonsterState monsterState;

        public PatrolCellData(bool isSuccess, MonsterState monsterState)
        {
            this.isSuccess = isSuccess;
            this.monsterState = monsterState;
        }
    }
    private void Patrol_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(patrolCell, patrolCell.defaultCellData);
    }

    private void Patrol_Process(float runnerDeltaTime)
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(patrolCell, new PatrolCellData(true, MonsterState.Patrol));
        monsterBehaviorTree.PassToChildCell(patrolTrackingCell);
    }


    /**************************************/


    private MonsterBehaviorCell patrolTrackingCell;          // F2
    private struct PatrolTrackingCellData
    {
        public bool isSuccess;
        public MonsterState monsterState;
        public PatrolTrackingCellData(bool isSuccess, MonsterState monsterState)
        {
            this.isSuccess = isSuccess;
            this.monsterState = monsterState;
        }
    }

    private void PatrolTracking_OnCellEntered()
    {

        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(patrolTrackingCell.state, patrolTrackingCell.level,out PatrolTrackingCellData data))
            monsterBehaviorTree.TrySetMonsterBehaviorData(patrolTrackingCell, patrolTrackingCell.defaultCellData);
    }

    private void PatrolTracking_Process(float runnerDeltaTime)
    {
        // Check whether an Actor can be tracked.
        if (dullahan.TryTrackActor())
        {
            monsterBehaviorTree.TrySetMonsterBehaviorData(patrolTrackingCell, new PatrolTrackingCellData(true, MonsterState.Tracking));
            dullahan.StopNavMeshMovement();
            monsterBehaviorTree.PassToChildCell(patrolStateTransitionCell);
            return;
        }

        // Get current F3 action.
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(MonsterState.Patrol, BehaviorCellLevel.F3, out PatrolActionCellData data))
        {
            monsterBehaviorTree.PassToChildCell(patrolMoveToPointCell);
            return;
        }

        switch (data.monsterAction)
        {
            case MonsterAction.Running: monsterBehaviorTree.PassToChildCell(patrolMoveToPointCell);
                return;

            case MonsterAction.Searching: monsterBehaviorTree.PassToChildCell(patrolCharacterSearchCell);
                return;

            default:
                monsterBehaviorTree.monsterAction = MonsterAction.None;
                monsterBehaviorTree.ReturnToParentCell(patrolTrackingCell);
                return;
        }
    }


    /**************************************/

    private struct PatrolActionCellData
    {
        public bool isSuccess;
        public MonsterAction monsterAction;
        public float elapsedTime;
        public float trackElapsedTime;

        public PatrolActionCellData(
            bool isSuccess,
            MonsterAction monsterAction,
            float elapsedTime,
            float trackElapsedTime = 0f)
        {
            this.isSuccess = isSuccess;
            this.monsterAction = monsterAction;
            this.elapsedTime = elapsedTime;
            this.trackElapsedTime = trackElapsedTime;
        }
    }

    private MonsterBehaviorCell patrolCharacterSearchCell;    // F3

    // it should be set in the monsterBaseData, but for now, will set it here.
    private float patrolCharacterSearchTime = 0.5f;
    private float maxPatrolCharacterSearchTime = 1.0f;

    private void PatrolCharacterSearch_OnCellEntered()
    {

        if (!monsterBehaviorTree.TryGetMonsterBehaviorData( patrolCharacterSearchCell, out PatrolActionCellData data))
        {
            monsterBehaviorTree.TrySetMonsterBehaviorData( patrolCharacterSearchCell, patrolCharacterSearchCell.defaultCellData);
        }
    }

    private void PatrolCharacterSearch_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(patrolCharacterSearchCell, out PatrolActionCellData data))
            {
                monsterBehaviorTree.ReturnToParentCell(patrolCharacterSearchCell);
                return;
            }


        float elapsedTime = data.elapsedTime + runnerDeltaTime;
        float trackElapsedTime = data.trackElapsedTime + runnerDeltaTime;

        // Search finished, return to Running.
        if (elapsedTime >= maxPatrolCharacterSearchTime)
        {
            monsterBehaviorTree.TrySetMonsterBehaviorData(patrolCharacterSearchCell,
                new PatrolActionCellData(true, MonsterAction.Running, 0.0f, 0.0f));
            monsterBehaviorTree.ReturnToParentCell(patrolCharacterSearchCell);
            return;
        }

        // Return to F2 periodically to check for an Actor.
        if (trackElapsedTime >= patrolCharacterSearchTime)
        {
            monsterBehaviorTree.TrySetMonsterBehaviorData(patrolCharacterSearchCell, 
                new PatrolActionCellData(true, MonsterAction.Searching, elapsedTime, trackElapsedTime - patrolCharacterSearchTime));
            monsterBehaviorTree.ReturnToParentCell(patrolCharacterSearchCell);
            return;
        }

        // Continue searching.
        monsterBehaviorTree.TrySetMonsterBehaviorData(patrolCharacterSearchCell,
            new PatrolActionCellData( true, MonsterAction.Searching, elapsedTime,trackElapsedTime)
        );
    }


    /**************************************/

    private MonsterBehaviorCell patrolMoveToPointCell;       // F3

    private float patrolTrackDeltaTime = 1.0f;

    private void PatrolMoveToPoint_OnCellEntered()
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(patrolMoveToPointCell, out PatrolActionCellData data))
            monsterBehaviorTree.TrySetMonsterBehaviorData(patrolMoveToPointCell, patrolMoveToPointCell.defaultCellData);
    }

    private void PatrolMoveToPoint_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(patrolMoveToPointCell, out PatrolActionCellData data)) 
        {
            monsterBehaviorTree.ReturnToParentCell(patrolMoveToPointCell);
            return;
        }

        float elapsedTime = data.elapsedTime;
        float trackElapsedTime = data.trackElapsedTime;

        // First time entering MoveToPoint.
        if (elapsedTime <= 0f)
        {
            dullahan.GoToNextPatrolPoint();

            monsterBehaviorTree.TrySetMonsterBehaviorData( patrolMoveToPointCell,
                    new PatrolActionCellData( true, MonsterAction.Running, runnerDeltaTime, 0.0f )
            );
            return;
        }

        // Reached patrol point.
        if (dullahan.HasReachedSpot() || !dullahan.IsNavMeshMoving())
        {
            dullahan.TrackCharacterSwitch(true);

            dullahan.StopNavMeshMovement();

            monsterBehaviorTree.TrySetMonsterBehaviorData(patrolMoveToPointCell,
                new PatrolActionCellData(true, MonsterAction.Searching, 0f, 0f)
            );

            monsterBehaviorTree.ReturnToParentCell(patrolMoveToPointCell);
            return;
        }
        elapsedTime += runnerDeltaTime;
        trackElapsedTime += runnerDeltaTime;

        // Return to F2 every patrolTrackDeltaTime.
        if (trackElapsedTime >= patrolTrackDeltaTime)
        {
            monsterBehaviorTree.TrySetMonsterBehaviorData(
                patrolMoveToPointCell,
                new PatrolActionCellData(true, MonsterAction.Running, elapsedTime, trackElapsedTime - patrolTrackDeltaTime)
            );

            monsterBehaviorTree.ReturnToParentCell(patrolMoveToPointCell);
            return;
        }


        monsterBehaviorTree.TrySetMonsterBehaviorData(patrolMoveToPointCell,
            new PatrolActionCellData(true, MonsterAction.Running, elapsedTime, trackElapsedTime)
        );

    }


    /**************************************/

    private MonsterBehaviorCell patrolStateTransitionCell;  // F3
    private readonly (bool isSuccess, MonsterState state) patrolToOtherStateData = (false, MonsterState.Patrol);

    private bool IsPatrolToAllowState(MonsterState monsterState) => monsterState == MonsterState.Tracking;

    private void PatrolStateTransition_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(patrolStateTransitionCell, patrolStateTransitionCell.defaultCellData);

    }

    private void PatrolStateTransition_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(patrolTrackingCell,
            out PatrolTrackingCellData data))
        {
            monsterBehaviorTree.ReturnToParentCell(patrolStateTransitionCell);
            return;
        }

        if (!data.isSuccess || !IsPatrolToAllowState(data.monsterState))
        {
            monsterBehaviorTree.ReturnToParentCell(patrolStateTransitionCell);
            return;
        }
        // Record the transition process.
        monsterBehaviorTree.TrySetMonsterBehaviorData(patrolStateTransitionCell, (true, data.monsterState));

        monsterBehaviorTree.ChangeStateInForce(data.monsterState);
    }

    /**************************************/

    private void StateInit_Patrol()
    {
        // F1 - Patrol
        patrolCell = new MonsterBehaviorCell(
            nameof(patrolCell),
            MonsterState.Patrol, BehaviorCellLevel.F1,
            new PatrolCellData(false, MonsterState.Patrol),
            Patrol_OnCellEntered, Patrol_Process
        );

        // F2 - PatrolTracking
        patrolTrackingCell = new MonsterBehaviorCell(
            nameof(patrolTrackingCell),
            MonsterState.Patrol, BehaviorCellLevel.F2,
            new PatrolTrackingCellData(false, MonsterState.Patrol),
            PatrolTracking_OnCellEntered, PatrolTracking_Process
        );

        // F3 - PatrolMoveToPoint
        patrolMoveToPointCell = new MonsterBehaviorCell(
            nameof(patrolMoveToPointCell),
            MonsterState.Patrol, BehaviorCellLevel.F3,
            new PatrolActionCellData(false, MonsterAction.Running, 0f, 0f),
            PatrolMoveToPoint_OnCellEntered, PatrolMoveToPoint_Process
        );

        // F3 - PatrolCharacterSearch
        patrolCharacterSearchCell = new MonsterBehaviorCell(
            nameof(patrolCharacterSearchCell),
            MonsterState.Patrol, BehaviorCellLevel.F3,
            new PatrolActionCellData(false, MonsterAction.Searching, 0f, 0f),
            PatrolCharacterSearch_OnCellEntered, PatrolCharacterSearch_Process
        );

        // F3 - PatrolStateTransition
        patrolStateTransitionCell = new MonsterBehaviorCell(
            nameof(patrolStateTransitionCell),
            MonsterState.Patrol, BehaviorCellLevel.F3,
            patrolToOtherStateData,
            PatrolStateTransition_OnCellEntered,PatrolStateTransition_Process
        );
    }
    private void StateCellSetRelationship_Patrol()
    {
        patrolCell.SetRelationCells(null, new[] { patrolTrackingCell });

        patrolTrackingCell.SetRelationCells(patrolCell,
            new[] { patrolMoveToPointCell, patrolCharacterSearchCell, patrolStateTransitionCell }
        );

        patrolMoveToPointCell.SetRelationCells(patrolTrackingCell, null);
        patrolCharacterSearchCell.SetRelationCells(patrolTrackingCell, null);
        patrolStateTransitionCell.SetRelationCells(patrolTrackingCell, null);

        // Cellを階層ごとに登録する。
        RegisterMainStateCells(BehaviorCellLevel.F1, patrolCell);
        RegisterMainStateCells(BehaviorCellLevel.F2, patrolTrackingCell);

        RegisterMainStateCells(BehaviorCellLevel.F3, patrolMoveToPointCell, patrolCharacterSearchCell, patrolStateTransitionCell);
    }
    private void StateResumeProcess_Patrol()
    {
        


    }




    #endregion


    #region Tracking


    private MonsterBehaviorCell trackingCell;                    // F1
    private struct TrackingCellData
    {
        public bool isSuccess;
        public Vector3 lastKnownCharacterPosition;
        public bool hasLastKnownCharacterPosition;
    }


    private void Tracking_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData( trackingCell,
            new TrackingCellData
            {
                isSuccess = false,
                lastKnownCharacterPosition = Vector3.zero,
                hasLastKnownCharacterPosition = false
            }
        );
    }

    private void Tracking_Process(float runnerDeltaTime)
    {
        monsterBehaviorTree.PassToChildCell(tryTrackCharacterCell);
    }


    /**************************************/


    private MonsterBehaviorCell tryTrackCharacterCell;           // F2
    private struct TryTrackCharacterCellData
    {
        public bool isSuccess;
        public MonsterAction monsterAction;
        public MonsterState monsterState;
    }
    private void TryTrackCharacter_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData( tryTrackCharacterCell,
            new TryTrackCharacterCellData
            {
                isSuccess = false,
                monsterAction = MonsterAction.None,
                monsterState = MonsterState.Tracking
            }
        );
    }
    private void TryTrackCharacter_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(
            MonsterState.Tracking, BehaviorCellLevel.F1,
            out TrackingCellData trackingData))
        {
            monsterBehaviorTree.ReturnToParentCell(tryTrackCharacterCell);
            return;
        }

        // 探索が失敗したかどうかを確認する。
        bool isSearchFailed = monsterBehaviorTree.TryGetMonsterBehaviorData(searchingCharacterCell, out SearchingCharacterCellData searchingData)
            && searchingData.isFinished && !searchingData.isSuccess;

        // 追跡が禁止されている、または探索に失敗した場合
        if (!dullahan.canTrackCharacter || isSearchFailed)
        {
            monsterBehaviorTree.TrySetMonsterBehaviorData( tryTrackCharacterCell,
                new TryTrackCharacterCellData
                {
                    isSuccess = false,
                    monsterState = MonsterState.Patrol
                }
            );

            monsterBehaviorTree.PassToChildCell(trackingStateTransitionCell);
            return;
        }

        // ターゲットを追跡できる場合
        if (dullahan.TryTrackActor())
        {
            trackingData.isSuccess = true;
            trackingData.hasLastKnownCharacterPosition = true;
            trackingData.lastKnownCharacterPosition = dullahan.trackingActorPosition;

            monsterBehaviorTree.TrySetMonsterBehaviorData(trackingCell, trackingData);

            monsterBehaviorTree.PassToChildCell(actionDecisionCell);
            return;
        }

        // ターゲットの最後の位置が記録されている場合
        if (trackingData.hasLastKnownCharacterPosition)
        {
            monsterBehaviorTree.PassToChildCell(searchingCharacterCell);
            return;
        }

        // ターゲットの位置情報が存在しない場合
        monsterBehaviorTree.TrySetMonsterBehaviorData(tryTrackCharacterCell,
            new TryTrackCharacterCellData
            {
                isSuccess = false,
                monsterState = MonsterState.Patrol
            }
        );

        monsterBehaviorTree.PassToChildCell(trackingStateTransitionCell);
    }

    /**************************************/


    private MonsterBehaviorCell searchingCharacterCell;          // F3
    private const float searchingDuration = 5.0f;
    private const float searchingTrackInterval = 0.5f;

    private struct SearchingCharacterCellData
    {
        public bool isSuccess;
        public bool isFinished;
        public float elapsedTime;
        public float trackElapsedTime;
    }

    private void SearchingCharacter_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(searchingCharacterCell, new SearchingCharacterCellData());

        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(MonsterState.Tracking, BehaviorCellLevel.F1, out TrackingCellData trackingData))
            return;

        // ターゲットの最後に確認した位置へ移動する。
        dullahan.Move(trackingData.lastKnownCharacterPosition);
    }

    private void SearchingCharacter_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(MonsterState.Tracking, BehaviorCellLevel.F3, out SearchingCharacterCellData data)) 
        {
            SearchingCharacter_OnCellEntered();
            return;
        }

        // 目的地に到着するまで探索を開始しない。
        if (!dullahan.HasReachedSpot()) return;

        // 探索時間を更新する。
        data.elapsedTime += runnerDeltaTime;
        data.trackElapsedTime += runnerDeltaTime;

        // 一定間隔でターゲットを探索する。
        if (data.trackElapsedTime >= searchingTrackInterval)
        {
            data.trackElapsedTime = 0f;

            if (dullahan.TryTrackActor())
            {
                data.isSuccess = true;
                data.isFinished = true;
            }
        }

        // 制限時間内にターゲットを発見できなかった場合
        if (!data.isSuccess && data.elapsedTime >= searchingDuration)
        {
            data.isSuccess = false;
            data.isFinished = true;
        }

        // 探索結果を保存する。
        monsterBehaviorTree.TrySetMonsterBehaviorData(searchingCharacterCell, data);

        // 探索が終了した場合、親Cellへ戻る。
        if (data.isFinished)
        {
            dullahan.StopNavMeshMovement();

            monsterBehaviorTree.ReturnToParentCell(searchingCharacterCell);
        }
    }

    /**************************************/


    private MonsterBehaviorCell actionDecisionCell;              // F3
    private struct ActionDecisionCellData
    {
        public bool isSuccess;
        public MonsterAction monsterAction;
        public MonsterState monsterState;
    }

    private void ActionDecision_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(
            actionDecisionCell,
            new ActionDecisionCellData
            {
                isSuccess = false,
                monsterAction = MonsterAction.None,
                monsterState = MonsterState.Tracking
            }
        );
    }

    private void ActionDecision_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(
            MonsterState.Tracking, BehaviorCellLevel.F3,
            out ActionDecisionCellData data))
        {
            ActionDecision_OnCellEntered();
            return;
        }

        // 追跡可能範囲を超えている場合
        if (dullahan.IsTrackingActorOutOfTrackDistance())
        {
            dullahan.TrackCharacterSwitch(false);
            dullahan.StopNavMeshMovement();

            data.isSuccess = false;
            data.monsterAction = MonsterAction.None;
            data.monsterState = MonsterState.Patrol;

            monsterBehaviorTree.TrySetMonsterBehaviorData( actionDecisionCell, data );

            monsterBehaviorTree.ReturnToParentCell(actionDecisionCell);
            return;
        }

        // ターゲットが攻撃範囲内にいる場合
        if (dullahan.IsTrackingCharacterWithinAttackRange())
        {
            dullahan.StopNavMeshMovement();

            data.isSuccess = true;
            data.monsterAction = MonsterAction.None;
            data.monsterState = MonsterState.Tracking;

            monsterBehaviorTree.TrySetMonsterBehaviorData(actionDecisionCell, data);

            monsterBehaviorTree.PassToChildCell(battleDecisionCell);
            return;
        }

        // ターゲットへの追跡を継続する。
        data.isSuccess = true;
        data.monsterAction = MonsterAction.Running;
        data.monsterState = MonsterState.Tracking;

        monsterBehaviorTree.TrySetMonsterBehaviorData(actionDecisionCell, data);

        monsterBehaviorTree.PassToChildCell(trackingMoveToPointCell);
    }
    /**************************************/


    private MonsterBehaviorCell trackingStateTransitionCell;     // F3

    private readonly (bool isSuccess, MonsterState state) trackingToOtherStateData = (false, MonsterState.Tracking);


    private void TrackingStateTransition_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(trackingStateTransitionCell, trackingToOtherStateData);
    }

    private void TrackingStateTransition_Process(float runnerDeltaTime)
    {
        // 親Cellのデータを取得する。
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(MonsterState.Tracking, BehaviorCellLevel.F2, out TryTrackCharacterCellData parentData)) 
        {
            monsterBehaviorTree.ReturnToParentCell(trackingStateTransitionCell);
            return;
        }

        // 遷移先が現在のState、または無効なStateの場合
        if (parentData.monsterState == MonsterState.Tracking || parentData.monsterState == MonsterState.Error)
        {
            monsterBehaviorTree.ReturnToParentCell(trackingStateTransitionCell);
            return;
        }

        // 遷移先のStateを記録する。
        monsterBehaviorTree.TrySetMonsterBehaviorData(trackingStateTransitionCell, (true, parentData.monsterState));

        // NavMeshによる移動を停止する。
        dullahan.StopNavMeshMovement();

        // 指定されたStateへ強制遷移する。
        monsterBehaviorTree.ChangeStateInForce(parentData.monsterState);
    }
    /**************************************/


    private MonsterBehaviorCell trackingMoveToPointCell;         // F4
    private const float trackingMoveDuration = 0.5f;

    private struct TrackingMoveToPointCellData
    {
        public bool isSuccess;
        public float elapsedTime;
    }

    private void TrackingMoveToPoint_OnCellEntered()
    {
        monsterBehaviorTree.TrySetMonsterBehaviorData(trackingMoveToPointCell, new TrackingMoveToPointCellData());
        // ターゲットの現在位置へ移動する。
        dullahan.Move(dullahan.trackingActorPosition);

    }

    private void TrackingMoveToPoint_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(MonsterState.Tracking, BehaviorCellLevel.F4, out TrackingMoveToPointCellData data))
        {
            TrackingMoveToPoint_OnCellEntered();
            return;
        }

        // 移動経過時間を更新する。
        data.elapsedTime += runnerDeltaTime;

        // 一定時間が経過した、または目的地に到着した場合
        if (data.elapsedTime >= trackingMoveDuration || dullahan.HasReachedSpot())
        {
            data.isSuccess = true;

            monsterBehaviorTree.TrySetMonsterBehaviorData(trackingMoveToPointCell, data);

            monsterBehaviorTree.ReturnToParentCell(trackingMoveToPointCell);
            return;
        }

        monsterBehaviorTree.TrySetMonsterBehaviorData(trackingMoveToPointCell, data);
    }

    /**************************************/

    private MonsterBehaviorCell battleDecisionCell;              // F4
    private const float battleDecisionDuration = 0.5f;
    private const float basicCurrentCost = 1000.0f;
    private readonly List<MonsterAction> allowAction = new(){ MonsterAction.NormalAttacking, MonsterAction.SkillAttacking, MonsterAction.Dodging, MonsterAction.Thinking };
    private List<MonsterAction> AllowAction(MonsterAction previousAction)
    {
        List<MonsterAction> result = new(allowAction);

        // 通常攻撃が可能か確認する。
        if (!dullahan.CanNormalAttack()) result.Remove(MonsterAction.NormalAttacking);

        // スキル攻撃が可能か確認する。
        if (!dullahan.CanSkillAttack()) result.Remove(MonsterAction.SkillAttacking);
        // 前回と同じ行動を選択候補から除外する。
        result.Remove(previousAction);

        if(result.Count == 0) result.Add(MonsterAction.Thinking);
        return result;
    }

    private readonly Dictionary<MonsterAction, float> actionWeights = new();
    private void InitializeActionWeights()
    {
        actionWeights[MonsterAction.NormalAttacking] = dullahan.normalAttackWeight;
        actionWeights[MonsterAction.SkillAttacking] = dullahan.skillAttackWeight;
        actionWeights[MonsterAction.Dodging] = dullahan.dodgeWeight;
        actionWeights[MonsterAction.Thinking] = dullahan.thinkWeight;
    }
    private float GetActionWeight(MonsterAction monsterAction, float currentCost)
    {
        if (!actionWeights.TryGetValue(monsterAction, out float weight)) return 0.0f;

        if (weight <= 0.0f) return 0.0f;

        float costRatio = currentCost / basicCurrentCost;

        // コスト残量が50%以下の場合、スキルの選択重みを増加させる。
        if (monsterAction == MonsterAction.SkillAttacking && costRatio <= 0.5f)
        {
            weight *= 1.5f;
        }

        return weight;
    }
    private MonsterAction PickAction(MonsterAction previousAction, float currentCost)
    {
        List<MonsterAction> availableActions = AllowAction(previousAction);

        float totalWeight = 0.0f;

        // 選択可能な行動の重みを合計する。
        foreach (var action in availableActions)
        {
            totalWeight += GetActionWeight(action, currentCost);
        }

        if (totalWeight <= 0.0f) return MonsterAction.Thinking;

        float randomValue = UnityEngine.Random.Range(0.0f, totalWeight);

        MonsterAction lastValidAction = MonsterAction.Thinking;

        // 重みに応じて行動を選択する。
        foreach (var action in availableActions)
        {
            float weight = GetActionWeight(action, currentCost);

            if (weight <= 0.0f) continue;

            lastValidAction = action;

            if (randomValue < weight) return action;

            randomValue -= weight;
        }

        return lastValidAction;
    }


    private struct BattleDecisionCellData
    {
        public MonsterAction monsterAction;

        public float waitDurationTime;
        public float currentCost;

    }

    private void BattleDecision_OnCellEntered()
    {
        if (!dullahan.IsTrackingCharacterWithinAttackRange()) 
        {
            monsterBehaviorTree.ReturnToParentCell(battleDecisionCell);
            return;
        }

        if (actionWeights.Count == 0) InitializeActionWeights();

        // CellDataが存在しない場合は初期化する。
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData( battleDecisionCell, out BattleDecisionCellData cellData))
        {
            cellData = new BattleDecisionCellData
            {
                monsterAction = MonsterAction.Thinking,
                waitDurationTime = 0.0f,
                currentCost = basicCurrentCost
            };
        }

        cellData.waitDurationTime = 0.0f;

        // 前回の行動データを取得する。
        bool haveActionData = monsterBehaviorTree.TryGetMonsterBehaviorData(battleActionCell, out BattleActionCellData actionData);

        if (!haveActionData) cellData.monsterAction = MonsterAction.Thinking;
        else
        {
            // 前回の行動によるコスト変化を反映する。
            cellData.currentCost = Mathf.Clamp(cellData.currentCost + actionData.totalWeightUsed, 0.0f, basicCurrentCost);

            // コストの重複反映を防止する。
            actionData.totalWeightUsed = 0.0f;

            monsterBehaviorTree.TrySetMonsterBehaviorData(battleActionCell, actionData);

            // コストが不足している場合は強制的にThinkingを選択する。
            if (cellData.currentCost <= 0.0f) cellData.monsterAction = MonsterAction.Thinking;
            else cellData.monsterAction = PickAction(actionData.monsterAction, cellData.currentCost);

        }

        monsterBehaviorTree.TrySetMonsterBehaviorData(battleDecisionCell, cellData);

    }
    private void BattleDecision_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(battleDecisionCell, out BattleDecisionCellData data))
        {
            monsterBehaviorTree.ReturnToParentCell(battleDecisionCell);
            return;
        }

        data.waitDurationTime += runnerDeltaTime;

        monsterBehaviorTree.TrySetMonsterBehaviorData(battleDecisionCell, data);

        if (data.waitDurationTime >= battleDecisionDuration)
        {
            monsterBehaviorTree.PassToChildCell(battleActionCell);
            return;
        }
    }


    /**************************************/

    private MonsterBehaviorCell battleActionCell;                // F5

    private struct BattleActionCellData
    {
        public MonsterAction monsterAction;

        public Queue<Action> actionQueue;

        public float elapsedTime;
        public float totalWeightUsed;
    }

    private void PrepareNormalAttack(ref BattleActionCellData cellData)
    {
        int[] allowUseNormalIndex = dullahan.GetAvailableNormalAttackIndices();

        if (allowUseNormalIndex.Length == 0) return;

        // 使用可能な通常攻撃の重みを合計する。
        float totalWeight = 0.0f;

        foreach (int attackIndex in allowUseNormalIndex) totalWeight += Mathf.Max(0.0f, dullahan.GetNormalAttackWeight(attackIndex));


        if (totalWeight <= 0.0f) return;

        float randomValue = UnityEngine.Random.Range(0.0f, totalWeight);

        int startAttackIndex = -1;

        // コンボの開始攻撃を決定する。
        foreach (int attackIndex in allowUseNormalIndex)
        {
            float weight = dullahan.GetNormalAttackWeight(attackIndex);

            if (weight <= 0.0f) continue;

            startAttackIndex = attackIndex;

            if (randomValue < weight) break;

            randomValue -= weight;
        }

        if (startAttackIndex < 0) return;

        float finishWeight = 0.0f;
        int currentAttackIndex = startAttackIndex;

        // 通常攻撃のコンボを決定する。
        while (true)
        {
            int attackIndex = currentAttackIndex;

            float attackWeight = dullahan.GetNormalAttackWeight(attackIndex);

            // 攻撃処理をQueueに追加する。
            cellData.actionQueue.Enqueue(() => dullahan.NormalAttack(attackIndex));

            // コンボ終了の重みを加算する。
            finishWeight += attackWeight;

            int nextAttackIndex = currentAttackIndex + 1;

            // 次の攻撃が使用できない場合は終了する。
            if (Array.IndexOf(allowUseNormalIndex, nextAttackIndex) < 0) break;

            float nextAttackWeight = dullahan.GetNormalAttackWeight(nextAttackIndex);

            if (nextAttackWeight <= 0.0f) break;
            // コンボの継続または終了を決定する。
            float comboRandomValue = UnityEngine.Random.Range(0.0f, finishWeight + nextAttackWeight);

            if (comboRandomValue >= nextAttackWeight) break;

            currentAttackIndex = nextAttackIndex;
        }
        cellData.totalWeightUsed = finishWeight * -1;
    }

    private void PrepareSkillAttack(ref BattleActionCellData cellData)
    {
        cellData.actionQueue.Enqueue(dullahan.ActiveSkill);
        cellData.totalWeightUsed = -dullahan.GetSkillAttackWeight();
    }

    private const float shortThinkingDuration = 1.0f;
    private const float longThinkingDuration = 3.0f;

    private float thinkingDuration;

    private void PrepareThinking(ref BattleActionCellData cellData,float currentCost)
    {
        thinkingDuration = currentCost <= 0.0f ? longThinkingDuration : shortThinkingDuration;
    }

    private void Thinking_Process(ref BattleActionCellData cellData, float runnerDeltaTime)
    {
        // 思考時間を超えないように経過時間を制限する。
        float previousElapsedTime = cellData.elapsedTime;

        cellData.elapsedTime = Mathf.Min(cellData.elapsedTime + runnerDeltaTime, thinkingDuration);

        float deltaTime = cellData.elapsedTime - previousElapsedTime;

        // 思考時間に応じてコスト回復速度を増加させる。
        float recoveryRate = dullahan.thinkWeight * (1.0f + (previousElapsedTime + cellData.elapsedTime) * 0.5f);

        cellData.totalWeightUsed += recoveryRate * deltaTime;

        monsterBehaviorTree.TrySetMonsterBehaviorData(battleActionCell, cellData);

        if (cellData.elapsedTime >= thinkingDuration) monsterBehaviorTree.ReturnToParentCell(battleActionCell);
    }

    private float dodgingDuration = 0.5f;
    private void PrepareDodging(ref BattleActionCellData cellData)
    {
        cellData.totalWeightUsed = dullahan.dodgeWeight;
    }
    private void Dodging_Process(ref BattleActionCellData cellData, float runnerDeltaTime)
    {
        if (cellData.elapsedTime < dodgingDuration)
        {
            cellData.elapsedTime += runnerDeltaTime;
            if (dullahan.IsTrackingCharacterAttacking())
            {
                dullahan.DodgeProcess();
                cellData.totalWeightUsed *= -1.0f;
                cellData.elapsedTime = dodgingDuration;
                monsterBehaviorTree.TrySetMonsterBehaviorData(battleActionCell, cellData);
            }
            else
            {
                monsterBehaviorTree.TrySetMonsterBehaviorData(battleActionCell, cellData);
                return;
            }

        }

        if (!dullahan.canDoNextCommand) return;
        monsterBehaviorTree.ReturnToParentCell(battleActionCell);
    }



    private void BattleAction_OnCellEntered()
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(battleDecisionCell, out BattleDecisionCellData decisionData))
        {
            monsterBehaviorTree.ReturnToParentCell(battleActionCell);
            return;
        }

        // 行動データを初期化する。
        BattleActionCellData cellData = new()
        {
            monsterAction = decisionData.monsterAction,
            actionQueue = new Queue<Action>(),
            elapsedTime = 0.0f,
            totalWeightUsed = 0.0f
        };

        // 選択された行動の実行内容を決定する。
        switch (cellData.monsterAction)
        {
            case MonsterAction.NormalAttacking:
                PrepareNormalAttack(ref cellData);
                break;

            case MonsterAction.SkillAttacking:
                PrepareSkillAttack(ref cellData);
                break;

            case MonsterAction.Thinking:
                PrepareThinking(ref cellData, decisionData.currentCost);
                break;

            case MonsterAction.Dodging:
                PrepareDodging(ref cellData);
                break;
        }

        monsterBehaviorTree.TrySetMonsterBehaviorData(battleActionCell, cellData);
    }

    private const float commandWaitTimeout = 5.0f;
    private void BattleAction_Process(float runnerDeltaTime)
    {
        if (!monsterBehaviorTree.TryGetMonsterBehaviorData(battleActionCell, out BattleActionCellData cellData)) 
        {
            monsterBehaviorTree.ReturnToParentCell(battleActionCell);
            return;
        }

        // 思考中の処理を実行する。
        if (cellData.monsterAction == MonsterAction.Thinking)
        {
            Thinking_Process(ref cellData, runnerDeltaTime);
            return;
        }
        if (cellData.monsterAction == MonsterAction.Dodging)
        {
            Dodging_Process(ref cellData, runnerDeltaTime);
            return;
        }

        // 次の行動が許可されるまで待機する。
        if (!dullahan.canDoNextCommand)
        {
            cellData.elapsedTime += runnerDeltaTime;
            monsterBehaviorTree.TrySetMonsterBehaviorData(battleActionCell, cellData);
            if (cellData.elapsedTime >= commandWaitTimeout) 
            {
                monsterBehaviorTree.ReturnToParentCell(battleActionCell);
                return;
            }

            return;
        }

        // 全ての行動が終了した場合、親Cellに戻る。
        if (cellData.actionQueue.Count == 0)
        {
            monsterBehaviorTree.ReturnToParentCell(battleActionCell);
            return;
        }

        // 次の行動を取得する。
        Action nextAction = cellData.actionQueue.Dequeue();

        cellData.elapsedTime = 0.0f;

        monsterBehaviorTree.TrySetMonsterBehaviorData(battleActionCell, cellData);

        // 次の行動を実行する。
        nextAction.Invoke();
    }


    /**************************************/

    private void StateInit_Tracking()
    {
        // F1
        trackingCell = new(
            nameof(trackingCell),
            MonsterState.Tracking, BehaviorCellLevel.F1,
            new TrackingCellData(),
            Tracking_OnCellEntered,
            Tracking_Process
        );

        // F2
        tryTrackCharacterCell = new(
            nameof(tryTrackCharacterCell),
            MonsterState.Tracking, BehaviorCellLevel.F2,
            new TryTrackCharacterCellData(),
            TryTrackCharacter_OnCellEntered,
            TryTrackCharacter_Process
        );

        // F3
        searchingCharacterCell = new(
            nameof(searchingCharacterCell),
            MonsterState.Tracking, BehaviorCellLevel.F3,
            new SearchingCharacterCellData(),
            SearchingCharacter_OnCellEntered,
            SearchingCharacter_Process
        );

        trackingStateTransitionCell = new(
            nameof(trackingStateTransitionCell),
            MonsterState.Tracking, BehaviorCellLevel.F3,
            (false, MonsterState.Tracking),
            TrackingStateTransition_OnCellEntered,
            TrackingStateTransition_Process
        );

        actionDecisionCell = new(
            nameof(actionDecisionCell),
            MonsterState.Tracking, BehaviorCellLevel.F3,
            new ActionDecisionCellData(),
            ActionDecision_OnCellEntered,
            ActionDecision_Process
        );

        // F4
        trackingMoveToPointCell = new(
            nameof(trackingMoveToPointCell),
            MonsterState.Tracking, BehaviorCellLevel.F4,
            new TrackingMoveToPointCellData(),
            TrackingMoveToPoint_OnCellEntered,
            TrackingMoveToPoint_Process
        );

        battleDecisionCell = new(
            nameof(battleDecisionCell),
            MonsterState.Tracking, BehaviorCellLevel.F4,
            new BattleDecisionCellData
            {
                monsterAction = MonsterAction.Thinking,
                waitDurationTime = 0.0f,
                currentCost = basicCurrentCost
            },
            BattleDecision_OnCellEntered,
            BattleDecision_Process
        );

        // F5
        battleActionCell = new(
            nameof(battleActionCell),
            MonsterState.Tracking, BehaviorCellLevel.F5,
            new BattleActionCellData(),
            BattleAction_OnCellEntered,
            BattleAction_Process
        );


    }

    private void StateCellSetRelationship_Tracking()
    {
        trackingCell.SetRelationCells(startCell, new[] { tryTrackCharacterCell });

        tryTrackCharacterCell.SetRelationCells(trackingCell,
            new[] { searchingCharacterCell, trackingStateTransitionCell, actionDecisionCell }
        );

        searchingCharacterCell.SetRelationCells(tryTrackCharacterCell, null);

        trackingStateTransitionCell.SetRelationCells(tryTrackCharacterCell, null);

        actionDecisionCell.SetRelationCells(tryTrackCharacterCell,
            new[] { trackingMoveToPointCell, battleDecisionCell }
        );

        trackingMoveToPointCell.SetRelationCells(actionDecisionCell, null);

        battleDecisionCell.SetRelationCells(actionDecisionCell, new[] { battleActionCell });

        battleActionCell.SetRelationCells(battleDecisionCell, null);

        // Cellを階層ごとに登録する。
        RegisterMainStateCells(BehaviorCellLevel.F1, trackingCell);
        RegisterMainStateCells(BehaviorCellLevel.F2, tryTrackCharacterCell);
        RegisterMainStateCells(BehaviorCellLevel.F3, searchingCharacterCell, trackingStateTransitionCell, actionDecisionCell);
        RegisterMainStateCells(BehaviorCellLevel.F4, trackingMoveToPointCell, battleDecisionCell);
        RegisterMainStateCells(BehaviorCellLevel.F5, battleActionCell);
    }

    private void StateResumeProcess_Tracking()
    {

    }

    #endregion

        #region GotHit

    private MonsterBehaviorCell gotHitCell;
    private readonly MonsterState gotHitReturnState = MonsterState.Tracking;

    private void GotHitCell_OnCellEntered()
    {


    }

    private void GotHitCell_Process()
    {



    }




    #endregion

    #region GotHitAndFly

    private MonsterBehaviorCell gotHitAndFlyCell;



    #endregion


}
