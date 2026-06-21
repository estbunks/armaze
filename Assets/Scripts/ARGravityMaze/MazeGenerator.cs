using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 迷宫生成结果数据，供 LevelManager 使用。
/// </summary>
public class MazeBuildResult
{
    /// <summary>迷宫根节点（挂在 Image Target 下）</summary>
    public GameObject MazeRoot;

    /// <summary>小球出生点（迷宫本地坐标）</summary>
    public Vector3 SpawnLocalPosition;

    /// <summary>小球出生点（世界坐标）</summary>
    public Vector3 SpawnWorldPosition;

    /// <summary>迷宫可活动区域半边长（米）</summary>
    public float MazeHalfExtent;

    /// <summary>出口格子坐标 (x, z)</summary>
    public Vector2Int ExitCell;
}

/// <summary>
/// 随机迷宫生成器。
/// 使用递归回溯算法生成迷宫，并用 BFS 验证从中心到出口必定有解。
/// 所有 3D 对象都会作为 Image Target 的子物体生成。
/// </summary>
public class MazeGenerator : MonoBehaviour
{
    [Header("材质颜色（可在 Inspector 中调整）")]
    [SerializeField] private Color groundColor = new Color(0.25f, 0.25f, 0.28f);
    [SerializeField] private Color wallColor = new Color(0.55f, 0.35f, 0.2f);
    [SerializeField] private Color exitColor = new Color(0.2f, 0.9f, 0.35f, 0.45f);

    // 迷宫二维数组：true = 墙，false = 通道
    private bool[,] wallGrid;
    private int gridSize;
    private Vector2Int centerCell;
    private Vector2Int exitCell;

    /// <summary>
    /// 在指定 Image Target 下生成迷宫。
    /// </summary>
    /// <param name="imageTargetParent">Vuforia Image Target 的 Transform</param>
    /// <param name="size">迷宫尺寸（5/7/9/11/13）</param>
    public MazeBuildResult BuildMaze(Transform imageTargetParent, int size)
    {
        gridSize = size;
        centerCell = new Vector2Int(size / 2, size / 2);

        // 多次尝试，确保迷宫从中心到出口有解
        bool pathValid = false;
        for (int attempt = 0; attempt < GameConstants.MaxMazeGenerationAttempts; attempt++)
        {
            GenerateWallGrid();
            PickExitOnBorder();
            pathValid = HasPathFromCenterToExit();
            if (pathValid)
                break;
        }

        if (!pathValid)
        {
            Debug.LogWarning("迷宫生成多次失败，使用保底通道。");
            ForceGuaranteedPath();
        }

        return BuildMazeObjects(imageTargetParent);
    }

    /// <summary>
    /// 初始化全部为墙，再用递归回溯算法从中心向外挖通道。
    /// </summary>
    private void GenerateWallGrid()
    {
        wallGrid = new bool[gridSize, gridSize];

        // 先全部设为墙
        for (int x = 0; x < gridSize; x++)
        {
            for (int z = 0; z < gridSize; z++)
            {
                wallGrid[x, z] = true;
            }
        }

        // 中心出生点必须是通道
        wallGrid[centerCell.x, centerCell.y] = false;

        // 从中心开始递归挖迷宫
        CarvePassagesFrom(centerCell.x, centerCell.y);
    }

    /// <summary>
    /// 递归回溯挖通道（经典 DFS 迷宫算法）。
    /// 每次向相邻 2 格的方向挖，中间格子和目标格子都变成通道。
    /// </summary>
    private void CarvePassagesFrom(int startX, int startZ)
    {
        // 四个方向：上、下、左、右
        List<Vector2Int> directions = new List<Vector2Int>
        {
            new Vector2Int(0, 2),
            new Vector2Int(0, -2),
            new Vector2Int(2, 0),
            new Vector2Int(-2, 0)
        };

        // 随机打乱方向，让每次生成的迷宫不同
        ShuffleList(directions);

        foreach (Vector2Int dir in directions)
        {
            int nextX = startX + dir.x;
            int nextZ = startZ + dir.y;

            // 目标格必须在边界内，且仍是墙（未访问过）
            if (!IsInsideGrid(nextX, nextZ))
                continue;

            if (!wallGrid[nextX, nextZ])
                continue;

            // 打通中间墙和目标格
            int betweenX = startX + dir.x / 2;
            int betweenZ = startZ + dir.y / 2;
            wallGrid[betweenX, betweenZ] = false;
            wallGrid[nextX, nextZ] = false;

            CarvePassagesFrom(nextX, nextZ);
        }
    }

    /// <summary>
    /// 在迷宫外圈选择一个出口，与内部通道相邻。
    /// </summary>
    private void PickExitOnBorder()
    {
        List<Vector2Int> candidateExits = new List<Vector2Int>();

        for (int x = 0; x < gridSize; x++)
        {
            for (int z = 0; z < gridSize; z++)
            {
                // 只考虑最外圈格子
                bool isBorder = x == 0 || z == 0 || x == gridSize - 1 || z == gridSize - 1;
                if (!isBorder)
                    continue;

                // 外圈格子本身要是通道，且与内部通道连通
                if (!wallGrid[x, z] && HasInnerNeighborPath(x, z))
                {
                    candidateExits.Add(new Vector2Int(x, z));
                }
            }
        }

        // 如果没有合适出口，强制在外圈中心方向开一个
        if (candidateExits.Count == 0)
        {
            exitCell = new Vector2Int(gridSize - 1, centerCell.y);
            wallGrid[exitCell.x, exitCell.y] = false;
            if (gridSize - 2 >= 0)
                wallGrid[exitCell.x - 1, exitCell.y] = false;
            return;
        }

        exitCell = candidateExits[Random.Range(0, candidateExits.Count)];
    }

    /// <summary>
    /// 检查某外圈格子是否贴着内部通道。
    /// </summary>
    private bool HasInnerNeighborPath(int x, int z)
    {
        Vector2Int[] neighbors =
        {
            new Vector2Int(x + 1, z),
            new Vector2Int(x - 1, z),
            new Vector2Int(x, z + 1),
            new Vector2Int(x, z - 1)
        };

        foreach (Vector2Int n in neighbors)
        {
            if (!IsInsideGrid(n.x, n.y))
                continue;

            if (!wallGrid[n.x, n.y])
                return true;
        }

        return false;
    }

    /// <summary>
    /// BFS 验证：从中心到出口是否存在通路。
    /// </summary>
    private bool HasPathFromCenterToExit()
    {
        if (wallGrid[centerCell.x, centerCell.y])
            return false;

        if (wallGrid[exitCell.x, exitCell.y])
            return false;

        bool[,] visited = new bool[gridSize, gridSize];
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        queue.Enqueue(centerCell);
        visited[centerCell.x, centerCell.y] = true;

        Vector2Int[] dirs =
        {
            new Vector2Int(1, 0),
            new Vector2Int(-1, 0),
            new Vector2Int(0, 1),
            new Vector2Int(0, -1)
        };

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            if (current.x == exitCell.x && current.y == exitCell.y)
                return true;

            foreach (Vector2Int d in dirs)
            {
                int nx = current.x + d.x;
                int nz = current.y + d.y;

                if (!IsInsideGrid(nx, nz))
                    continue;

                if (visited[nx, nz])
                    continue;

                if (wallGrid[nx, nz])
                    continue;

                visited[nx, nz] = true;
                queue.Enqueue(new Vector2Int(nx, nz));
            }
        }

        return false;
    }

    /// <summary>
    /// 保底方案：从中心到出口挖一条直通道，确保一定有解。
    /// </summary>
    private void ForceGuaranteedPath()
    {
        int x = centerCell.x;
        int z = centerCell.y;

        wallGrid[x, z] = false;

        // 先水平挖到出口列
        while (x != exitCell.x)
        {
            x += x < exitCell.x ? 1 : -1;
            wallGrid[x, z] = false;
        }

        // 再垂直到出口行
        while (z != exitCell.y)
        {
            z += z < exitCell.y ? 1 : -1;
            wallGrid[x, z] = false;
        }
    }

    /// <summary>
    /// 根据 wallGrid 动态创建地面、墙体、出口 Trigger。
    /// </summary>
    private MazeBuildResult BuildMazeObjects(Transform imageTargetParent)
    {
        GameObject mazeRoot = new GameObject("MazeRoot");
        mazeRoot.transform.SetParent(imageTargetParent, false);
        mazeRoot.transform.localPosition = Vector3.zero;
        mazeRoot.transform.localRotation = Quaternion.identity;

        CreateGround(mazeRoot.transform);
        CreateWalls(mazeRoot.transform);
        CreatePerimeterWalls(mazeRoot.transform);
        CreateCeiling(mazeRoot.transform);
        CreateExitTrigger(mazeRoot.transform);

        Vector3 spawnLocal = CellToLocalPosition(centerCell.x, centerCell.y);
        spawnLocal.y = GameConstants.GroundThickness + GameConstants.BallRadius + 0.01f;
        float mazeHalfExtent = gridSize * GameConstants.CellSize * 0.5f;

        return new MazeBuildResult
        {
            MazeRoot = mazeRoot,
            SpawnLocalPosition = spawnLocal,
            SpawnWorldPosition = mazeRoot.transform.TransformPoint(spawnLocal),
            MazeHalfExtent = mazeHalfExtent,
            ExitCell = exitCell
        };
    }

    /// <summary>
    /// 创建地面（使用 Cube 作为薄板，比 Plane 更容易对齐格子）。
    /// </summary>
    private void CreateGround(Transform parent)
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.SetParent(parent, false);

        float mazeWorldSize = gridSize * GameConstants.CellSize;
        ground.transform.localScale = new Vector3(
            mazeWorldSize,
            GameConstants.GroundThickness,
            mazeWorldSize
        );
        ground.transform.localPosition = new Vector3(0f, -GameConstants.GroundThickness * 0.5f, 0f);

        ApplyColor(ground, groundColor);
    }

    /// <summary>
    /// 为每个墙格创建一个 Cube。
    /// </summary>
    private void CreateWalls(Transform parent)
    {
        GameObject wallsRoot = new GameObject("Walls");
        wallsRoot.transform.SetParent(parent, false);

        for (int x = 0; x < gridSize; x++)
        {
            for (int z = 0; z < gridSize; z++)
            {
                if (!wallGrid[x, z])
                    continue;

                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = $"Wall_{x}_{z}";
                wall.transform.SetParent(wallsRoot.transform, false);

                wall.transform.localPosition = CellToLocalPosition(x, z) +
                    new Vector3(0f, GameConstants.WallHeight * 0.5f, 0f);

                wall.transform.localScale = new Vector3(
                    GameConstants.CellSize,
                    GameConstants.WallHeight,
                    GameConstants.CellSize
                );

                ApplyColor(wall, wallColor);
            }
        }
    }

    private enum PerimeterEdgeAxis
    {
        /// <summary>沿 X 轴延伸，固定 Z（南北墙）</summary>
        AlongX,

        /// <summary>沿 Z 轴延伸，固定 X（东西墙）</summary>
        AlongZ
    }

    /// <summary>
    /// 在迷宫四周边缘创建围墙，仅在出口位置留出缺口。
    /// </summary>
    private void CreatePerimeterWalls(Transform parent)
    {
        GameObject perimeterRoot = new GameObject("PerimeterWalls");
        perimeterRoot.transform.SetParent(parent, false);

        float halfExtent = gridSize * GameConstants.CellSize * 0.5f;
        float thickness = GameConstants.PerimeterWallThickness;
        float wallOffset = halfExtent + thickness * 0.5f;

        CreatePerimeterEdge(
            perimeterRoot.transform,
            "South",
            PerimeterEdgeAxis.AlongX,
            -wallOffset,
            exitCell.y == 0,
            CellCenterOnAxis(exitCell.x));

        CreatePerimeterEdge(
            perimeterRoot.transform,
            "North",
            PerimeterEdgeAxis.AlongX,
            wallOffset,
            exitCell.y == gridSize - 1,
            CellCenterOnAxis(exitCell.x));

        CreatePerimeterEdge(
            perimeterRoot.transform,
            "West",
            PerimeterEdgeAxis.AlongZ,
            -wallOffset,
            exitCell.x == 0,
            CellCenterOnAxis(exitCell.y));

        CreatePerimeterEdge(
            perimeterRoot.transform,
            "East",
            PerimeterEdgeAxis.AlongZ,
            wallOffset,
            exitCell.x == gridSize - 1,
            CellCenterOnAxis(exitCell.y));
    }

    /// <summary>
    /// 创建单条周边围墙，可在出口位置留出缺口。
    /// </summary>
    private void CreatePerimeterEdge(
        Transform parent,
        string edgeName,
        PerimeterEdgeAxis axis,
        float fixedCoord,
        bool gapOnThisEdge,
        float gapCenterOnEdge)
    {
        float edgeLength = gridSize * GameConstants.CellSize;
        float halfLength = edgeLength * 0.5f;
        float gapHalf = GameConstants.CellSize * 0.5f;
        float thickness = GameConstants.PerimeterWallThickness;
        float height = GameConstants.WallHeight;
        bool alongX = axis == PerimeterEdgeAxis.AlongX;

        if (!gapOnThisEdge)
        {
            Vector3 center = alongX
                ? new Vector3(0f, height * 0.5f, fixedCoord)
                : new Vector3(fixedCoord, height * 0.5f, 0f);
            Vector3 scale = alongX
                ? new Vector3(edgeLength + thickness * 2f, height, thickness)
                : new Vector3(thickness, height, edgeLength + thickness * 2f);

            CreatePerimeterWallPiece(parent, $"{edgeName}_Full", center, scale);
            return;
        }

        float gapMin = gapCenterOnEdge - gapHalf;
        float gapMax = gapCenterOnEdge + gapHalf;
        float edgeMin = -halfLength;
        float edgeMax = halfLength;

        if (gapMin > edgeMin + 0.001f)
        {
            float segmentCenter = (edgeMin + gapMin) * 0.5f;
            float segmentLength = gapMin - edgeMin;
            Vector3 center = alongX
                ? new Vector3(segmentCenter, height * 0.5f, fixedCoord)
                : new Vector3(fixedCoord, height * 0.5f, segmentCenter);
            Vector3 scale = alongX
                ? new Vector3(segmentLength, height, thickness)
                : new Vector3(thickness, height, segmentLength);

            CreatePerimeterWallPiece(parent, $"{edgeName}_Left", center, scale);
        }

        if (edgeMax > gapMax + 0.001f)
        {
            float segmentCenter = (gapMax + edgeMax) * 0.5f;
            float segmentLength = edgeMax - gapMax;
            Vector3 center = alongX
                ? new Vector3(segmentCenter, height * 0.5f, fixedCoord)
                : new Vector3(fixedCoord, height * 0.5f, segmentCenter);
            Vector3 scale = alongX
                ? new Vector3(segmentLength, height, thickness)
                : new Vector3(thickness, height, segmentLength);

            CreatePerimeterWallPiece(parent, $"{edgeName}_Right", center, scale);
        }
    }

    private void CreatePerimeterWallPiece(Transform parent, string name, Vector3 localPosition, Vector3 localScale)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = localPosition;
        wall.transform.localScale = localScale;
        ApplyColor(wall, wallColor);
    }

    /// <summary>
    /// 创建顶部隐形盖板（仅碰撞体，完全不可见），防止翻转迷宫时小球飞出。
    /// </summary>
    private void CreateCeiling(Transform parent)
    {
        GameObject ceiling = new GameObject("Ceiling");
        ceiling.transform.SetParent(parent, false);

        float mazeWorldSize = gridSize * GameConstants.CellSize;
        float perimeterPadding = GameConstants.PerimeterWallThickness * 2f;
        float thickness = GameConstants.CeilingThickness;
        float ceilingBottomY = GameConstants.WallHeight + 0.005f;

        ceiling.transform.localScale = new Vector3(
            mazeWorldSize + perimeterPadding,
            thickness,
            mazeWorldSize + perimeterPadding);
        ceiling.transform.localPosition = new Vector3(
            0f,
            ceilingBottomY + thickness * 0.5f,
            0f);

        BoxCollider collider = ceiling.AddComponent<BoxCollider>();
        collider.isTrigger = false;
    }

    /// <summary>
    /// 把格子索引转为对应轴上的本地中心坐标。
    /// </summary>
    private float CellCenterOnAxis(int cellIndex)
    {
        float offset = (gridSize - 1) * 0.5f;
        return (cellIndex - offset) * GameConstants.CellSize;
    }

    /// <summary>
    /// 在出口位置创建半透明 Trigger 区域。
    /// </summary>
    private void CreateExitTrigger(Transform parent)
    {
        GameObject exitObj = new GameObject("ExitTrigger");
        exitObj.transform.SetParent(parent, false);
        exitObj.transform.localPosition = CellToLocalPosition(exitCell.x, exitCell.y) +
            new Vector3(0f, GameConstants.WallHeight * 0.5f, 0f);

        exitObj.transform.localScale = new Vector3(
            GameConstants.CellSize,
            GameConstants.WallHeight,
            GameConstants.CellSize
        );

        // 可视化用的半透明 Cube
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "ExitVisual";
        visual.transform.SetParent(exitObj.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localScale = Vector3.one;

        // 去掉可视 Cube 的碰撞体，避免挡住小球
        Collider visualCollider = visual.GetComponent<Collider>();
        if (visualCollider != null)
            Destroy(visualCollider);

        ApplyTransparentColor(visual, exitColor);

        // 出口 Trigger 碰撞体
        BoxCollider trigger = exitObj.AddComponent<BoxCollider>();
        trigger.isTrigger = true;

        ExitTrigger exitTrigger = exitObj.AddComponent<ExitTrigger>();
        exitTrigger.Initialize(this);
    }

    /// <summary>
    /// 把格子坐标 (x,z) 转为迷宫本地坐标（中心对齐）。
    /// </summary>
    private Vector3 CellToLocalPosition(int x, int z)
    {
        float offset = (gridSize - 1) * 0.5f;
        return new Vector3(
            (x - offset) * GameConstants.CellSize,
            0f,
            (z - offset) * GameConstants.CellSize
        );
    }

    private bool IsInsideGrid(int x, int z)
    {
        return x >= 0 && x < gridSize && z >= 0 && z < gridSize;
    }

    /// <summary>
    /// Fisher-Yates 洗牌，打乱方向列表。
    /// </summary>
    private void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }

    private void ApplyColor(GameObject obj, Color color)
    {
        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer == null)
            return;

        Material mat = new Material(Shader.Find("Standard"));
        mat.color = color;
        renderer.material = mat;
    }

    /// <summary>
    /// 设置半透明材质（用于出口区域）。
    /// </summary>
    private void ApplyTransparentColor(GameObject obj, Color color)
    {
        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer == null)
            return;

        Material mat = new Material(Shader.Find("Standard"));
        mat.SetFloat("_Mode", 3f); // Transparent
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
        mat.color = color;
        renderer.material = mat;
    }
}
