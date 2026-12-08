using System;
using System.Collections.Generic;
using UnityEngine;

// Editor-only generation. The generated asset itself has no UnityEditor dependency.
public static class MapLayoutGenerator
{
    private const int minimumDungeonCount = 1;
    private const int maximumDungeonCount = 2;

    private static readonly int[,] baseLayout =
    {
        { 0, 0, 1, 1, 1, 1, 0 },
        { 4, 2, 1, 1, 1, 3, 4 },
        { 0, 0, 1, 1, 1, 1, 0 }
    };

    private static readonly Vector2Int[] directions =
    {
        Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
    };

    public static int[,] CreateBaseLayoutCopy() => (int[,])baseLayout.Clone();

    public static int[,] Generate(int seed, float removalChance)
    {
        if (float.IsNaN(removalChance) || removalChance < 0f || removalChance > 1f)
            throw new ArgumentOutOfRangeException(nameof(removalChance));

        System.Random random = new System.Random(seed);
        int[,] layout = CreateBaseLayoutCopy();
        List<Vector2Int> candidates = new List<Vector2Int>();

        for (int row = 0; row < layout.GetLength(0); row++)
            for (int column = 0; column < layout.GetLength(1); column++)
                if (layout[row, column] == (int)MapBlockType.Normal)
                    candidates.Add(new Vector2Int(column, row));

        Shuffle(candidates, random);

        // Choose 1-2 dungeon cells first. They may be on a route or a branch.
        int dungeonCount = random.Next(minimumDungeonCount, maximumDungeonCount + 1);
        for (int index = 0; index < dungeonCount; index++)
        {
            Vector2Int position = candidates[index];
            layout[position.y, position.x] = (int)MapBlockType.Dungeon;
        }

        // Remove optional normal rooms only when all remaining rooms stay connected.
        for (int index = dungeonCount; index < candidates.Count; index++)
        {
            if (random.NextDouble() >= removalChance) continue;

            Vector2Int position = candidates[index];
            layout[position.y, position.x] = (int)MapBlockType.Empty;
            if (!IsConnected(layout))
                layout[position.y, position.x] = (int)MapBlockType.Normal;
        }

        return layout;
    }

    private static void Shuffle(List<Vector2Int> positions, System.Random random)
    {
        for (int index = positions.Count - 1; index > 0; index--)
        {
            int swapIndex = random.Next(index + 1);
            Vector2Int temporary = positions[index];
            positions[index] = positions[swapIndex];
            positions[swapIndex] = temporary;
        }
    }

    private static bool IsConnected(int[,] layout)
    {
        int rowCount = layout.GetLength(0);
        int columnCount = layout.GetLength(1);
        int activeCount = 0;
        Vector2Int townPosition = new Vector2Int(-1, -1);

        for (int row = 0; row < rowCount; row++)
        {
            for (int column = 0; column < columnCount; column++)
            {
                if (layout[row, column] != (int)MapBlockType.Empty) activeCount++;
                if (layout[row, column] == (int)MapBlockType.Town)
                    townPosition = new Vector2Int(column, row);
            }
        }

        if (townPosition.x < 0) return false;

        bool[,] visited = new bool[rowCount, columnCount];
        Queue<Vector2Int> pending = new Queue<Vector2Int>();
        pending.Enqueue(townPosition);
        visited[townPosition.y, townPosition.x] = true;
        int reachedCount = 0;

        while (pending.Count > 0)
        {
            Vector2Int current = pending.Dequeue();
            reachedCount++;

            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = current + direction;
                if (next.x < 0 || next.x >= columnCount || next.y < 0 || next.y >= rowCount)
                    continue;
                if (visited[next.y, next.x] || layout[next.y, next.x] == (int)MapBlockType.Empty)
                    continue;

                visited[next.y, next.x] = true;
                pending.Enqueue(next);
            }
        }

        return reachedCount == activeCount;
    }
}
