using UnityEngine;
using System.Collections.Generic;

public sealed class CellData
{
    public MonsterBehaviorCell OwnerCell { get; }
    public object Data { get; set; }

    public CellData(MonsterBehaviorCell ownerCell, object data)
    {
        OwnerCell = ownerCell;
        Data = data;
    }
}


public sealed class MonsterBehaviorDataSpace
{

    public Dictionary<BehaviorCellLevel, CellData> levelData { get; private set; } = new();
    private bool IsAllowLevel(BehaviorCellLevel cellLevel) => cellLevel != BehaviorCellLevel.Error;

    // Set or replace data
    public bool TrySetData(MonsterBehaviorCell cell, object data)
    {
        if (cell == null || data == null) return false;

        BehaviorCellLevel cellLevel = cell.level;
        if (!IsAllowLevel(cellLevel)) return false;

        // F2 or deeper must have valid parent data.
        if (cellLevel > BehaviorCellLevel.F1)
        {
            BehaviorCellLevel parentLevel = (BehaviorCellLevel)((int)cellLevel - 1);

            if (!levelData.TryGetValue(parentLevel, out CellData parentData) 
                || !ReferenceEquals(parentData.OwnerCell, cell.parentCell))
                // ReferenceEquals is that checking those are the same refence
                return false;
        }

        // If the owner changes, clear data from the old child branch.
        if (levelData.TryGetValue(cellLevel, out CellData currentData))
        {
            if (ReferenceEquals(currentData.OwnerCell, cell))
            {
                // Check whether the data types match.
                if (currentData.Data?.GetType() != data.GetType()) return false;

                currentData.Data = data;
                return true;
            }
            // Different Cell: clear old child branch.
            ClearDeeperThan(cellLevel);
        }

        // Set or replace current level data.
        levelData[cellLevel] = new CellData(cell, data);

        return true;
    }




    // Get data from a specific Level
    public bool TryGetData<T>(MonsterState monsterState, BehaviorCellLevel level, out T data)
    {
        data = default;
        if (!IsAllowLevel(level)) return false;
        if (!levelData.TryGetValue(level, out CellData cellData)) return false;
        if (cellData.OwnerCell.state != monsterState) return false;
        if (cellData.Data is not T typedData) return false;
        data = typedData;
        return true;
    }
    // Get data from a specific Cell
    public bool TryGetData<T>(MonsterBehaviorCell cell, out T data)
    {
        data = default;

        if (cell == null || !IsAllowLevel(cell.level)) return false;

        if (!levelData.TryGetValue(cell.level, out CellData cellData)) return false;

        // Check the exact owner Cell.
        if (!ReferenceEquals(cellData.OwnerCell, cell)) return false;

        if (cellData.Data is not T typedData) return false;
        data = typedData;
        return true;
    }


    // Remove data belonging to a specific Cell
    private bool RemoveData(MonsterBehaviorCell cell)
    {
        if (cell == null) return false;

        if (!levelData.TryGetValue(cell.level, out CellData cellData))
            return false;

        if (!ReferenceEquals(cellData.OwnerCell, cell))
            return false;

        ClearDeeperThan(cell.level);

        return levelData.Remove(cell.level);
    }

    // Clear data deeper than the specified Level
    public void ClearDeeperThan(BehaviorCellLevel level)
    {
        List<BehaviorCellLevel> removeLevels = new();

        foreach (BehaviorCellLevel storedLevel in levelData.Keys)
            if (storedLevel > level) removeLevels.Add(storedLevel);

        foreach (BehaviorCellLevel removeLevel in removeLevels)
            levelData.Remove(removeLevel);
    }

    // Force Change State
    public void ClearAll() => levelData.Clear();
}
