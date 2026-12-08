using System;
using UnityEditor;
using UnityEngine;

public class MapLayoutCreatorWindow : EditorWindow
{
    private const float cellSize = 44f;
    private const float cellGap = 8f;
    private const float pathWidth = 6f;

    private static readonly Color[] blockColors =
    {
        new Color(0.18f, 0.18f, 0.18f), Color.lightGray,
        Color.green, Color.red, Color.yellow, new Color(0.7f, 0.3f, 1f)
    };

    private static readonly string[] blockNames =
    {
        "Empty", "Normal", "Town", "Boss", "Floor Link", "Dungeon"
    };

    [SerializeField] private int seed;
    [SerializeField] private bool randomSeed = true;
    [SerializeField] private float removalChance = 0.5f;
    private int[,] generatedLayout;
    private int generatedSeed;

    [MenuItem("Tools/Map/Map Layout Creator")]
    private static void OpenWindow()
    {
        MapLayoutCreatorWindow window = GetWindow<MapLayoutCreatorWindow>("Map Layout Creator");
        window.minSize = new Vector2(430f, 430f);
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Random Map Generator", EditorStyles.boldLabel);
        randomSeed = EditorGUILayout.Toggle("Random Seed", randomSeed);
        using (new EditorGUI.DisabledScope(randomSeed))
            seed = EditorGUILayout.IntField("Seed", seed);

        removalChance = EditorGUILayout.Slider("Room Removal Chance", removalChance, 0f, 1f);
        EditorGUILayout.HelpBox(
            "Higher values try to remove more normal rooms. Required connections are always preserved.",
            MessageType.Info);

        if (GUILayout.Button("Generate / Regenerate", GUILayout.Height(32f)))
        {
            generatedSeed = randomSeed ? Guid.NewGuid().GetHashCode() : seed;
            generatedLayout = MapLayoutGenerator.Generate(generatedSeed, removalChance);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField(generatedLayout == null ? "Base Template" : $"Generated Map - Seed: {generatedSeed}");
        DrawPreview(generatedLayout ?? MapLayoutGenerator.CreateBaseLayoutCopy());

        EditorGUILayout.LabelField("0 Empty / 1 Normal / 2 Town / 3 Boss / 4 Floor Link / 5 Dungeon",
            EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(generatedLayout == null))
        {
            if (GUILayout.Button("Save MapLayoutData", GUILayout.Height(32f)))
                SaveMap();
        }
    }

    private static void DrawPreview(int[,] layout)
    {
        int rowCount = layout.GetLength(0);
        int columnCount = layout.GetLength(1);
        float width = columnCount * cellSize + (columnCount - 1) * cellGap;
        float height = rowCount * cellSize + (rowCount - 1) * cellGap;
        Rect area = GUILayoutUtility.GetRect(width, height);

        // Every adjacent pair of non-empty cells has a bidirectional path.
        for (int row = 0; row < rowCount; row++)
        {
            for (int column = 0; column < columnCount; column++)
            {
                if (layout[row, column] == 0) continue;
                Rect cell = GetCellRect(area, row, column);
                if (column + 1 < columnCount && layout[row, column + 1] != 0)
                    EditorGUI.DrawRect(new Rect(cell.xMax, cell.center.y - pathWidth / 2f,
                        cellGap, pathWidth), Color.gray);
                if (row + 1 < rowCount && layout[row + 1, column] != 0)
                    EditorGUI.DrawRect(new Rect(cell.center.x - pathWidth / 2f, cell.yMax,
                        pathWidth, cellGap), Color.gray);
            }
        }

        GUIStyle labelStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            alignment = TextAnchor.MiddleCenter
        };
        labelStyle.normal.textColor = Color.black;

        for (int row = 0; row < rowCount; row++)
        {
            for (int column = 0; column < columnCount; column++)
            {
                int block = layout[row, column];
                Rect cell = GetCellRect(area, row, column);
                EditorGUI.DrawRect(cell, blockColors[block]);
                if (block != 0)
                    GUI.Label(cell, new GUIContent(block.ToString(),
                        $"{blockNames[block]} | row: {row}, column: {column}"), labelStyle);
            }
        }
    }

    private static Rect GetCellRect(Rect area, int row, int column)
    {
        return new Rect(area.x + column * (cellSize + cellGap),
            area.y + row * (cellSize + cellGap), cellSize, cellSize);
    }

    private void SaveMap()
    {
        string assetPath = EditorUtility.SaveFilePanelInProject(
            "Save Map Layout", "MapLayout", "asset", "Choose where to save this generated map.");
        if (string.IsNullOrEmpty(assetPath)) return;

        MapLayoutData mapData = ScriptableObject.CreateInstance<MapLayoutData>();
        mapData.SetLayout(generatedLayout, generatedSeed);
        AssetDatabase.CreateAsset(mapData, assetPath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = mapData;
        EditorGUIUtility.PingObject(mapData);
    }
}
