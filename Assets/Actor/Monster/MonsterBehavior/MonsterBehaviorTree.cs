using Fusion;
using UnityEngine;

public class MonsterBehaviorTree : MonoBehaviour
{
    public Monster monster;
    private MonsterBehavior monsterBehavior => monster.monsterBehavior;
    public MonsterBehaviorDataSpace monsterBehaviorDataSpace {  get; private set; } = new MonsterBehaviorDataSpace();

    public bool TrySetMonsterBehaviorData(MonsterBehaviorCell cell, object data)
        => monsterBehaviorDataSpace.TrySetData(cell, data);
    public bool TryGetMonsterBehaviorData<T>(MonsterState monsterState, BehaviorCellLevel level, out T data)
        => monsterBehaviorDataSpace.TryGetData(monsterState, level, out data);
    public bool TryGetMonsterBehaviorData<T>(MonsterBehaviorCell cell, out T data)
    => monsterBehaviorDataSpace.TryGetData(cell, out data);


    public MonsterState monsterState/* {  get; private set; }*/ = MonsterState.Error;
    public MonsterAction monsterAction /* {  get; private set; }*/ = MonsterAction.None;

    #region Normal Transition

    private bool canRunTheProcess = true;
    //public void RunTheProcess() => canRunTheProcess = true;
    //public void StopTheProcess() => canRunTheProcess = false;

    [SerializeField] private MonsterBehaviorCell nowRunningCell;
    public void MonsterBehavior(float runnerDeltaTime)
    {
        if (!canRunTheProcess) return;
        if(isInterrupting) nowRunningInterruptCell.ThisCellProcess(runnerDeltaTime);
        else nowRunningCell.ThisCellProcess(runnerDeltaTime);
    }

    // Stay in current Cell
    public void StayInCurrentCell(MonsterBehaviorCell monsterBehaviorCell)
    {
        if (!ReferenceEquals(nowRunningCell, monsterBehaviorCell)) return;
    }

    // Return to Parent Cell
    public void ReturnToParentCell(MonsterBehaviorCell cell)
    {
        if (!ReferenceEquals(nowRunningCell, cell)) return;
        if (cell.parentCell == null) return;
        canRunTheProcess = false;

        monsterBehaviorDataSpace.ClearDeeperThan(cell.level);
        nowRunningCell = cell.parentCell;
        nowRunningCell.OnCellEntered?.Invoke();

        canRunTheProcess = true;

    }
    public void PassToChildCell(MonsterBehaviorCell childCell)
    {
        if (nowRunningCell == null || childCell == null) return;
        if (!nowRunningCell.IsChildCell(childCell)) return;

        canRunTheProcess = false;
        nowRunningCell = childCell;
        nowRunningCell.OnCellEntered?.Invoke();
        canRunTheProcess = true;

    }

    public void ChangeStateInForce(MonsterState state)
    {
        if (monsterBehavior == null || !monsterBehavior.CanStateChangeInForce(state)) return;

        // get the all the state cell F1
        if (!monsterBehavior.allMainStateBehaviorCellsByLevel.TryGetValue(BehaviorCellLevel.F1, out MonsterBehaviorCell[] stateCells)) return;

        foreach (MonsterBehaviorCell cell in stateCells)
        {
            if (cell == null || cell.state != state) continue;

            canRunTheProcess = false;
            monsterBehaviorDataSpace.ClearAll();

            nowRunningCell = cell;
            monsterState = state;
            monsterAction = MonsterAction.None;

            //Debug.Log($"[BT] Change State → {state}", this);

            nowRunningCell.OnCellEntered?.Invoke();
            return;
        }

        Debug.LogWarning($"[BT] State not found: {state}", this);
    }

    #endregion

    #region Interrupt State Transition
    private MonsterBehaviorCell nowRunningInterruptCell;
    public bool isInterrupting => nowRunningInterruptCell != null;

    /// <summary>
    /// メイン処理を一時停止し、指定された中断状態へ遷移する。
    /// </summary>
    public void ChangeInterruptStateInForce<TInterruptState>(TInterruptState interruptState) 
        where TInterruptState : struct, System.Enum
    {
        // 中断処理中の再中断を防止する。
        if (isInterrupting) return;

        // 死亡状態では中断処理を実行しない。
        if (monsterState == MonsterState.Death) return;

        // 中断状態の型が一致するか確認する。
        if (monsterBehavior is not MonsterBehavior<TInterruptState> targetBehavior)
        {
            Debug.LogError($"Invalid Interrupt State Type: " + $"{typeof(TInterruptState).Name}", this);
            return;
        }

        // 指定された中断セルを取得する。
        if (!targetBehavior.TryGetTargetInterruptCell(interruptState, out MonsterBehaviorCell targetCell)
            || targetCell == null) return;

        // メイン処理を一時停止する。
        canRunTheProcess = false;

        // 中断処理を開始する。
        nowRunningInterruptCell = targetCell;

        nowRunningInterruptCell.OnCellEntered?.Invoke();

        canRunTheProcess = true;

    }

    /// <summary>
    /// 中断処理を終了し、指定されたメイン状態へ復帰する。
    /// </summary>
    public void ResumeState(MonsterState resumeState)
    {
        if (!isInterrupting) return;
        canRunTheProcess = false;

        if (!monsterBehavior.TryPrepareMainStateResume(resumeState, out MonsterBehaviorCell returnCell)) return;


        nowRunningInterruptCell = null;
        nowRunningCell = returnCell;

        nowRunningCell.OnCellEntered?.Invoke();

        canRunTheProcess = true;
    }

    /// <summary>
    /// 中断処理を強制終了し、指定されたメイン状態へ遷移する。
    /// </summary>
    public void ForceStopInterrupt(MonsterState targetState)
    {
        if (targetState == MonsterState.Error) return;

        canRunTheProcess = false;

        // 中断処理を強制終了する。
        nowRunningInterruptCell = null;

        // 指定されたメイン状態へ強制遷移する。
        ChangeStateInForce(targetState);
    }




    #endregion
    public void InitTree(MonsterBehavior behavior)
    {
        if (behavior == null) return;

        if (!monsterBehavior.allMainStateBehaviorCellsByLevel.TryGetValue( BehaviorCellLevel.F0, out MonsterBehaviorCell[] startCells))
        {
            Debug.LogError("Start Cell not found.");
            return;
        }

        if (startCells == null || startCells.Length == 0)
            return;

        monsterBehaviorDataSpace.ClearAll();

        nowRunningCell = startCells[0];
        monsterState = MonsterState.Start;
        monsterAction = MonsterAction.None;

        canRunTheProcess = false;
        nowRunningCell.OnCellEntered?.Invoke();
    }
}
