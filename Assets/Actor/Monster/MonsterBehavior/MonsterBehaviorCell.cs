using UnityEngine;
using System.Collections.Generic;
using System;


public enum BehaviorCellLevel : int
{
    Error = -1 ,F0 = 0, F1 = 1, F2 = 2, F3 = 3, F4 = 4, F5 = 5, F6 = 6, F7 = 7
}

public enum CellProcessResult
{
    Error,
    StayInCurrentCell,      // Stay in current Cell
    ReturnToParentCell,     // Return to Parent Cell
    PassToChildCell         // Evaluate child Cell conditions
}
[System.Serializable]
public class MonsterBehaviorCell
{
    public string cellName = "NewCell";
    public MonsterState state = MonsterState.Error;

    public BehaviorCellLevel level = BehaviorCellLevel.Error;

    public MonsterBehaviorCell parentCell;

    public MonsterBehaviorCell[] childCells;

    public bool IsChildCell(MonsterBehaviorCell monsterBehaviorCell)
    {
        if (monsterBehaviorCell == null|| childCells == null) return false;


        foreach (MonsterBehaviorCell childCell in childCells)
        {
            if (ReferenceEquals(childCell, monsterBehaviorCell)) return true;
        }

        return false;
    }

    public object defaultCellData;
    

    public Action OnCellEntered;

    public Action<float> ThisCellProcess;

    public MonsterBehaviorCell(
        string cellName,
        MonsterState state, BehaviorCellLevel level, 
        object defaultCellData, 
        Action onCellEntered, 
        Action<float> thisCellProcess)
    {
        this.cellName = cellName;
        this.state = state;
        this.level = level;
        this.defaultCellData = defaultCellData;
        OnCellEntered = onCellEntered;
        ThisCellProcess = thisCellProcess;
    }

    public void SetRelationCells(MonsterBehaviorCell parentCell, MonsterBehaviorCell[] childCells)
    {
        this.parentCell = parentCell;
        this.childCells = childCells;
    }


}