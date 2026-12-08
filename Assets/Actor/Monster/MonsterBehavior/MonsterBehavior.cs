using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
public enum MonsterState : byte { Error = 0, Start, Idle, Patrol, Tracking, Death }
public enum MonsterAction : byte { None = 0, Thinking, Running, Searching, NormalAttacking, SkillAttacking, Dodging, Stiffing }
public abstract class MonsterBehavior
{
    public bool CanStateChangeInForce(MonsterState monsterState)
    {
        return monsterState == MonsterState.Start
            || monsterState == MonsterState.Idle 
            || monsterState == MonsterState.Patrol 
            || monsterState == MonsterState.Tracking 
            || monsterState == MonsterState.Death;
    }

    public abstract void MonsterBehaviorInit();
    protected virtual MonsterBehaviorCell startCell { get; set; }
    protected virtual MonsterBehaviorCell deadCell { get; set; }
    public abstract Dictionary<BehaviorCellLevel, MonsterBehaviorCell[]> allMainStateBehaviorCellsByLevel { get; protected set; }
    protected void RegisterMainStateCells(BehaviorCellLevel level, params MonsterBehaviorCell[] cells)
    {
        if (allMainStateBehaviorCellsByLevel.TryGetValue(level, out MonsterBehaviorCell[] existingCells))
            allMainStateBehaviorCellsByLevel[level] = existingCells.Concat(cells).ToArray();
        else
            allMainStateBehaviorCellsByLevel[level] = cells;
    }

    public abstract Dictionary<MonsterState, Action> allMainStateResumeProcess { get; protected set; }

    public abstract bool TryPrepareMainStateResume(MonsterState resumeState, out MonsterBehaviorCell returnCell);
}

public abstract class MonsterBehavior<TInterruptState> : MonsterBehavior where TInterruptState : struct, Enum
{
    public abstract Dictionary<TInterruptState, MonsterBehaviorCell[]> allInterruptStateProcessCells { get; protected set; }
    public bool TryGetTargetInterruptCell(TInterruptState targetState, out MonsterBehaviorCell cell)
    {
        cell = null;

        if (allInterruptStateProcessCells == null
            || !allInterruptStateProcessCells.TryGetValue(targetState, out MonsterBehaviorCell[] targetCells)
            || targetCells == null
            || targetCells.Length == 0) return false;

        cell = targetCells[0];

        return cell != null;
    }



}