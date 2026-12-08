using System;
using UnityEngine;

public enum MapBlockType
{
    Empty = 0,
    Normal = 1,
    Town = 2,
    Boss = 3,
    FloorLink = 4,
    Dungeon = 5
}

[Serializable]
public class MapLayoutRow
{
    [SerializeField] private int[] blocks;
    public int Count => blocks.Length;
    public int GetBlock(int column) => blocks[column];

    public MapLayoutRow(int[] source)
    {
        blocks = (int[])source.Clone();
    }
}

[CreateAssetMenu(fileName = "MapLayout", menuName = "Game/Map/Map Layout")]
public class MapLayoutData : ScriptableObject
{
    [SerializeField] private int generationSeed;
    [SerializeField] private MapLayoutRow[] rows = Array.Empty<MapLayoutRow>();

    public int GenerationSeed => generationSeed;
    public int RowCount => rows.Length;
    public int ColumnCount => rows.Length == 0 ? 0 : rows[0].Count;

    // row 0 is the top row. Only orthogonally adjacent non-empty cells connect.
    public MapBlockType GetBlock(int row, int column)
    {
        if (row < 0 || row >= RowCount || column < 0 || column >= ColumnCount)
            return MapBlockType.Empty;

        return (MapBlockType)rows[row].GetBlock(column);
    }

    public void SetLayout(int[,] layout, int seed)
    {
        if (layout == null) throw new ArgumentNullException(nameof(layout));
        rows = new MapLayoutRow[layout.GetLength(0)];
        for (int row = 0; row < rows.Length; row++)
        {
            int[] blocks = new int[layout.GetLength(1)];
            for (int column = 0; column < blocks.Length; column++)
                blocks[column] = layout[row, column];
            rows[row] = new MapLayoutRow(blocks);
        }
        generationSeed = seed;
    }

    public int[,] CreateLayoutCopy()
    {
        int[,] copy = new int[RowCount, ColumnCount];
        for (int row = 0; row < RowCount; row++)
            for (int column = 0; column < ColumnCount; column++)
                copy[row, column] = rows[row].GetBlock(column);
        return copy;
    }
}
