using UnityEngine;

/// <summary>
/// Управляет генерацией гексагональной сетки на сцене.
/// </summary>
public class GridManager : MonoBehaviour
{
    // Типы местности для генерации мира (совпадают с TileType)
    public const int TypeGrass        = (int)TileType.Grass;
    public const int TypeForest       = (int)TileType.Forest;
    public const int TypePlains       = (int)TileType.Plains;
    public const int TypeWater        = (int)TileType.Water;
    public const int TypeHill         = (int)TileType.Hill;
    public const int TypeMountain     = (int)TileType.Mountain;
    public const int TypeSnowMountain = (int)TileType.SnowMountain;

    // Устаревшие константы (здания на карте не генерируются)
    public const int TypeStone    = TypeMountain;
    public const int TypeFarmland = (int)TileType.Farmland;

    [Header("Размер сетки")]
    public int gridWidth = 20;
    public int gridHeight = 15;

    [Header("Шаги сетки (flat-top)")]
    /// <summary>Расстояние между центрами гексов по горизонтали (ось X).</summary>
    public float stepX = 1f;

    /// <summary>Расстояние между рядами по вертикали (ось Z).</summary>
    public float stepZ = 0.865f;

    /// <summary>Смещение нечётных строк (row % 2 == 1) по оси X.</summary>
    public float rowOffsetX = 0.5f;

    [Header("Генерация местности (Perlin)")]
    /// <summary>
    /// Масштаб шума: меньше = крупнее пятна биомов.
    /// Не путать с долями target*Percent.
    /// </summary>
    public float perlinScale = 0.12f;

    /// <summary>Число октав FBM — больше = детальнее берега и границы биомов.</summary>
    [Range(1, 5)]
    public int noiseOctaves = 4;

    /// <summary>Искажение координат шума — ломает полосы и «решётку» Unity Perlin.</summary>
    [Range(0f, 2.5f)]
    public float noiseWarp = 1.1f;

    [Header("Размер пятен (клетки)")]
    [Tooltip("Средний размер рощи / поля. Меньше — больше отдельных пятен.")]
    [Range(4, 40)]
    public int avgFlatBlobSize = 11;

    [Tooltip("Средний размер озера.")]
    [Range(3, 30)]
    public int avgWaterBlobSize = 7;

    [Tooltip("Средний размер горного массива.")]
    [Range(4, 40)]
    public int avgElevatedBlobSize = 9;

    [Header("Целевые доли биомов (примерно, сумма ≈ 100)")]
    [Tooltip("Вода — низины, горы — вершины; трава/поля/лес — по влажности на равнине.")]
    public float targetWaterPercent = 10f;
    public float targetGrassPercent = 25f;
    public float targetPlainsPercent = 15f;
    public float targetForestPercent = 30f;
    /// <summary>Доля холмов + гор + снежных гор вместе.</summary>
    public float targetElevatedPercent = 20f;

    [Header("Внутри возвышенностей (сумма долей ≈ 1)")]
    /// <summary>Какая часть elevated — холмы.</summary>
    [Range(0f, 1f)]
    public float hillShareOfElevated = 0.35f;
    /// <summary>Какая часть elevated — обычные горы.</summary>
    [Range(0f, 1f)]
    public float mountainShareOfElevated = 0.40f;
    /// <summary>Какая часть elevated — снежные горы.</summary>
    [Range(0f, 1f)]
    public float snowShareOfElevated = 0.25f;

    /// <summary>Шанс «приклеить» холм к соседней горе (кластеры).</summary>
    [Range(0f, 1f)]
    public float mountainClusterChance = 0.45f;

    /// <summary>Шанс одиночной горы на холме без горных соседей.</summary>
    [Range(0f, 1f)]
    public float isolatedMountainChance = 0.04f;

    /// <summary>Убирать одиночные клетки воды.</summary>
    public bool removeIsolatedWater = true;

    /// <summary>Сид генерации. 0 — случайный при каждом запуске.</summary>
    public int seed = 0;

    [Header("Разнообразие миров")]
    [Tooltip("Случайно сдвигать доли биомов вокруг target*Percent (0 = всегда одинаково).")]
    [Range(0f, 0.6f)]
    public float biomeVariance = 0.4f;

    [Tooltip("Случайно менять масштаб шума и размер пятен от сида.")]
    public bool varyLayoutBySeed = true;

    [Header("Префабы местности")]
    public GameObject HexGrass;
    public GameObject HexForest;
    public GameObject HexHill;
    public GameObject HexFarm;
    public GameObject HexWater;
    public GameObject HexDirt;
    public GameObject HexMountain;
    public GameObject HexSnowMountain;
    public GameObject HexLogs;
    public GameObject HexBridge;

    [Header("Префабы зданий и объектов")]
    public GameObject HexHouse;
    public GameObject HexVillage;
    public GameObject HexCastle;
    public GameObject HexTower;
    public GameObject HexWizardTower;
    public GameObject HexForge;
    public GameObject HexMill;
    public GameObject HexMarket;
    public GameObject HexMine;
    public GameObject HexDock;
    public GameObject HexSheep;
    public GameObject HexArchery;
    public GameObject HexMountainHouse;

    // Данные карты скрыты в инспекторе — задаются из кода или через кастомный редактор
    [HideInInspector]
    public int[,] mapData;

    // Созданные клетки сетки
    private HexTile[,] hexGrid;

    // Родительский объект для всех гексов
    private Transform gridParent;

    private void Start()
    {
        GenerateGrid();
    }

    /// <summary>
    /// Создаёт гексагональную flat-top сетку. Если mapData пуст — генерирует карту шумом Перлина.
    /// </summary>
    public void GenerateGrid()
    {
        if (HexGrass == null)
        {
            Debug.LogError("GridManager: не назначен префаб HexGrass — генерация сетки невозможна.");
            return;
        }

        // Если карта не задана вручную — генерируем через Perlin
        if (!IsMapDataValid())
        {
            GenerateMapWithPerlinNoise();
        }

        Debug.Log($"Параметры сетки: stepX={stepX}, stepZ={stepZ}, rowOffsetX={rowOffsetX}, размер={gridWidth}x{gridHeight}");

        ClearGrid();
        EnsureGridParent();

        hexGrid = new HexTile[gridHeight, gridWidth];

        for (int row = 0; row < gridHeight; row++)
        {
            for (int col = 0; col < gridWidth; col++)
            {
                CreateHexAt(row, col);
            }
        }

        HexTile firstHex = GetHex(0, 0);
        HexTile lastHex = GetHex(gridHeight - 1, gridWidth - 1);
        if (firstHex != null)
        {
            Vector3 p = firstHex.transform.position;
            string layerName = LayerMask.LayerToName(firstHex.gameObject.layer);
            Collider firstCollider = firstHex.GetComponentInChildren<Collider>(true);
            string colliderStatus = firstCollider != null
                ? $"есть, enabled={firstCollider.enabled}"
                : "отсутствует";

            Debug.Log(
                $"Первый гекс row=0, col=0: позиция ({p.x}, {p.y}, {p.z}), " +
                $"слой=\"{layerName}\", коллайдер: {colliderStatus}");
        }
        if (lastHex != null)
        {
            Vector3 p = lastHex.transform.position;
            Debug.Log($"Последний гекс row={gridHeight - 1}, col={gridWidth - 1}: позиция ({p.x}, {p.y}, {p.z})");
        }
    }

    // Параметры шума на текущую генерацию (задаются от сида)
    private float runScale;
    private float runWarp;
    private float runRotCos;
    private float runRotSin;
    private float runScaleX;
    private float runScaleY;
    private int runFlatBlob;
    private int runWaterBlob;
    private int runElevBlob;

    /// <summary>
    /// Вода/горы — несколько средних бассейнов и хребтов.
    /// Лес/поля — несколько средних рощ. Каждый сид даёт заметно другой мир.
    /// </summary>
    private void GenerateMapWithPerlinNoise()
    {
        int usedSeed = seed == 0 ? Random.Range(1, int.MaxValue) : seed;
        Random.InitState(usedSeed);

        // Раскладка от сида: поворот, анизотропия, масштаб, размер пятен
        SetupRunLayout(usedSeed);

        Vector2 elevOff = NoiseOffset(usedSeed, 1);
        Vector2 forestOff = NoiseOffset(usedSeed, 2);
        Vector2 plainsOff = NoiseOffset(usedSeed, 3);
        Vector2 warpOff = NoiseOffset(usedSeed, 4);
        Vector2 elevOffB = NoiseOffset(usedSeed, 5); // второй слой высоты

        int cellCount = gridWidth * gridHeight;
        float[,] elev = new float[gridHeight, gridWidth];
        float[,] forestMask = new float[gridHeight, gridWidth];
        float[,] plainsMask = new float[gridHeight, gridWidth];
        float[,] lowPriority = new float[gridHeight, gridWidth];

        float elevMix = SeedFloat(usedSeed, 11, 0.25f, 0.75f);

        for (int row = 0; row < gridHeight; row++)
        {
            for (int col = 0; col < gridWidth; col++)
            {
                Vector2 hex = TransformHexForNoise(col, row);
                float e0 = WarpedFbm(hex, elevOff, warpOff);
                float e1 = WarpedFbm(hex * 1.37f, elevOffB, warpOff + new Vector2(71.2f, 19.4f));
                elev[row, col] = e0 * elevMix + e1 * (1f - elevMix);
                lowPriority[row, col] = 1f - elev[row, col];
                forestMask[row, col] = WarpedFbm(hex, forestOff, warpOff + new Vector2(13.1f, 4.7f));
                plainsMask[row, col] = WarpedFbm(hex, plainsOff, warpOff + new Vector2(3.9f, 21.4f));
            }
        }

        // Доли биомов: база из инспектора + джиттер от сида
        float wWater = JitterWeight(targetWaterPercent, usedSeed, 21);
        float wGrass = JitterWeight(targetGrassPercent, usedSeed, 22);
        float wPlains = JitterWeight(targetPlainsPercent, usedSeed, 23);
        float wForest = JitterWeight(targetForestPercent, usedSeed, 24);
        float wElev = JitterWeight(targetElevatedPercent, usedSeed, 25);
        float wSum = wWater + wGrass + wPlains + wForest + wElev;
        if (wSum <= 0.0001f) { wGrass = 1f; wSum = 1f; }

        int waterCount = Mathf.Clamp(Mathf.RoundToInt(cellCount * (wWater / wSum)), 0, cellCount);
        int elevCount = Mathf.Clamp(Mathf.RoundToInt(cellCount * (wElev / wSum)), 0, cellCount - waterCount);

        mapData = new int[gridHeight, gridWidth];
        for (int row = 0; row < gridHeight; row++)
            for (int col = 0; col < gridWidth; col++)
                mapData[row, col] = TypeGrass;

        GrowMediumBlobs(TypeGrass, lowPriority, waterCount, TypeWater, runWaterBlob);
        GrowMediumBlobs(TypeGrass, elev, elevCount, TypeHill, runElevBlob);
        AssignElevatedTiers(elev);

        float flatWeight = wGrass + wPlains + wForest;
        if (flatWeight <= 0.0001f) { flatWeight = 1f; wGrass = 1f; }

        int flatTotal = CountTilesOfType(TypeGrass);
        int plainsTarget = Mathf.Clamp(Mathf.RoundToInt(flatTotal * (wPlains / flatWeight)), 0, flatTotal);
        int forestTarget = Mathf.Clamp(Mathf.RoundToInt(flatTotal * (wForest / flatWeight)), 0, flatTotal - plainsTarget);

        GrowMediumBlobs(TypeGrass, forestMask, forestTarget, TypeForest, runFlatBlob);
        GrowMediumBlobs(TypeGrass, plainsMask, plainsTarget, TypePlains, runFlatBlob);

        ApplyMountainClustering();
        ScatterIsolatedMountains();
        if (removeIsolatedWater) RemoveIsolatedWaterTiles();
        EnsureBiomesPresent();
        LogBiomeDistribution(usedSeed, wWater, wGrass, wPlains, wForest, wElev);
    }

    /// <summary>
    /// От сида: поворот поля шума, анизотропия, масштаб, размеры пятен —
    /// чтобы миры не выглядели как один шаблон со сдвигом.
    /// </summary>
    private void SetupRunLayout(int usedSeed)
    {
        if (!varyLayoutBySeed)
        {
            runScale = perlinScale;
            runWarp = noiseWarp;
            runRotCos = 1f;
            runRotSin = 0f;
            runScaleX = 1f;
            runScaleY = 1f;
            runFlatBlob = avgFlatBlobSize;
            runWaterBlob = avgWaterBlobSize;
            runElevBlob = avgElevatedBlobSize;
            return;
        }

        float angle = SeedFloat(usedSeed, 1, 0f, Mathf.PI * 2f);
        runRotCos = Mathf.Cos(angle);
        runRotSin = Mathf.Sin(angle);

        runScaleX = SeedFloat(usedSeed, 2, 0.65f, 1.45f);
        runScaleY = SeedFloat(usedSeed, 3, 0.65f, 1.45f);
        runScale = perlinScale * SeedFloat(usedSeed, 4, 0.55f, 1.7f);
        runWarp = noiseWarp * SeedFloat(usedSeed, 5, 0.5f, 1.6f);

        runFlatBlob = Mathf.Clamp(
            Mathf.RoundToInt(avgFlatBlobSize * SeedFloat(usedSeed, 6, 0.55f, 1.55f)), 4, 40);
        runWaterBlob = Mathf.Clamp(
            Mathf.RoundToInt(avgWaterBlobSize * SeedFloat(usedSeed, 7, 0.5f, 1.6f)), 3, 30);
        runElevBlob = Mathf.Clamp(
            Mathf.RoundToInt(avgElevatedBlobSize * SeedFloat(usedSeed, 8, 0.5f, 1.6f)), 4, 40);
    }

    private float JitterWeight(float baseWeight, int usedSeed, int channel)
    {
        float w = Mathf.Max(0f, baseWeight);
        if (biomeVariance <= 0.0001f || w <= 0f)
            return w;

        float factor = SeedFloat(usedSeed, channel, 1f - biomeVariance, 1f + biomeVariance);
        return Mathf.Max(0.01f, w * factor);
    }

    /// <summary>Детерминированное [min,max] от сида и канала.</summary>
    private static float SeedFloat(int usedSeed, int channel, float min, float max)
    {
        uint h = HashUInt((uint)usedSeed ^ ((uint)channel * 0x9E3779B9u));
        float t = (h & 0xFFFFFF) / (float)0xFFFFFF;
        return Mathf.Lerp(min, max, t);
    }

    private static uint HashUInt(uint x)
    {
        // Wang hash — соседние сиды дают сильно разные значения
        x = (x ^ 61u) ^ (x >> 16);
        x *= 9u;
        x ^= x >> 4;
        x *= 0x27d4eb2du;
        x ^= x >> 15;
        return x;
    }

    /// <summary>Гекс → координаты шума с поворотом и растяжением текущего прогона.</summary>
    private Vector2 TransformHexForNoise(int col, int row)
    {
        float x = col + (row % 2) * 0.5f;
        float z = row * 0.8660254f;
        float rx = x * runRotCos - z * runRotSin;
        float rz = x * runRotSin + z * runRotCos;
        return new Vector2(rx * runScaleX, rz * runScaleY);
    }

    /// <summary>
    /// Большой прыжок по пространству шума: соседние seed не дают почти ту же карту.
    /// </summary>
    private static Vector2 NoiseOffset(int usedSeed, int channel)
    {
        uint h1 = HashUInt((uint)usedSeed ^ (uint)(channel * 0x85EBCA6B));
        uint h2 = HashUInt(h1 ^ 0xC2B2AE35u ^ (uint)channel);
        float a = (h1 % 20000) / 100f + channel * 17.3f;
        float b = (h2 % 20000) / 100f + channel * 29.1f;
        return new Vector2(a, b);
    }

    /// <summary>FBM с domain-warp — пятна вместо полос Unity Perlin.</summary>
    private float WarpedFbm(Vector2 hex, Vector2 offset, Vector2 warpOffset)
    {
        float sx = hex.x * runScale;
        float sy = hex.y * runScale;
        float wx = Fbm(sx + warpOffset.x, sy + warpOffset.y) * runWarp;
        float wy = Fbm(sx + warpOffset.x + 40.2f, sy + warpOffset.y + 17.8f) * runWarp;
        return Fbm(sx + offset.x + wx, sy + offset.y + wy);
    }

    private float Fbm(float x, float y)
    {
        float amp = 1f, freq = 1f, sum = 0f, norm = 0f;
        int octaves = Mathf.Max(1, noiseOctaves);
        for (int o = 0; o < octaves; o++)
        {
            sum += Mathf.PerlinNoise(x * freq + o * 19.7f, y * freq + o * 31.3f) * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2.03f;
        }
        return norm > 0f ? sum / norm : 0f;
    }

    /// <summary>
    /// Красит targetCount клеток fromType → tileType несколькими средними пятнами.
    /// Семена разносятся по карте; размер каждого пятна около avgBlobSize.
    /// </summary>
    private void GrowMediumBlobs(int fromType, float[,] priority, int targetCount, int tileType, int avgBlobSize)
    {
        if (targetCount <= 0 || priority == null)
            return;

        avgBlobSize = Mathf.Clamp(avgBlobSize, 3, 80);
        int blobBudget = Mathf.Max(1, Mathf.RoundToInt(targetCount / (float)avgBlobSize));
        float minSeedDist = Mathf.Max(2.5f, Mathf.Sqrt(avgBlobSize) * 1.35f);

        var candidates = new System.Collections.Generic.List<(float value, int row, int col)>();
        for (int row = 0; row < gridHeight; row++)
            for (int col = 0; col < gridWidth; col++)
                if (mapData[row, col] == fromType)
                    candidates.Add((priority[row, col], row, col));

        if (candidates.Count == 0)
            return;

        candidates.Sort((a, b) => b.value.CompareTo(a.value));

        int painted = 0;
        var seeds = new System.Collections.Generic.List<(int row, int col)>();
        int guard = 0;

        while (painted < targetCount && guard < blobBudget * 4)
        {
            guard++;
            int remaining = targetCount - painted;
            int blobSize = Mathf.Clamp(
                avgBlobSize + Random.Range(-avgBlobSize / 3, avgBlobSize / 3 + 1),
                Mathf.Min(4, remaining),
                Mathf.Min(avgBlobSize + avgBlobSize / 2, remaining));

            // Когда пятен уже много — чуть мельче, чтобы добрать остаток несколькими кусками
            if (seeds.Count >= blobBudget)
                blobSize = Mathf.Clamp(blobSize, 3, Mathf.Max(3, avgBlobSize * 2 / 3));

            var seed = PickSpreadSeed(candidates, seeds, fromType, minSeedDist);
            if (seed.row < 0)
            {
                minSeedDist *= 0.7f;
                seed = PickSpreadSeed(candidates, seeds, fromType, minSeedDist);
                if (seed.row < 0)
                    break;
            }

            seeds.Add(seed);
            painted += GrowOneBlob(seed.row, seed.col, fromType, tileType, priority, blobSize);
        }

        // Добор: если не хватило — маленькие дополнительные пятна
        guard = 0;
        while (painted < targetCount && guard < targetCount)
        {
            guard++;
            int bit = Mathf.Min(Random.Range(3, Mathf.Max(4, avgBlobSize / 2)), targetCount - painted);
            var seed = PickSpreadSeed(candidates, seeds, fromType, 1.5f);
            if (seed.row < 0)
                break;
            seeds.Add(seed);
            painted += GrowOneBlob(seed.row, seed.col, fromType, tileType, priority, bit);
        }
    }

    private (int row, int col) PickSpreadSeed(
        System.Collections.Generic.List<(float value, int row, int col)> ranked,
        System.Collections.Generic.List<(int row, int col)> existingSeeds,
        int fromType,
        float minDist)
    {
        float minDistSq = minDist * minDist;
        for (int i = 0; i < ranked.Count; i++)
        {
            var c = ranked[i];
            if (mapData[c.row, c.col] != fromType)
                continue;

            bool far = true;
            for (int s = 0; s < existingSeeds.Count; s++)
            {
                float dx = c.col - existingSeeds[s].col;
                float dy = c.row - existingSeeds[s].row;
                if (dx * dx + dy * dy < minDistSq)
                {
                    far = false;
                    break;
                }
            }

            if (far)
                return (c.row, c.col);
        }

        return (-1, -1);
    }

    /// <summary>Рост одного пятна: BFS с приоритетом соседей по маске.</summary>
    private int GrowOneBlob(int startRow, int startCol, int fromType, int tileType, float[,] priority, int maxSize)
    {
        if (maxSize <= 0 || mapData[startRow, startCol] != fromType)
            return 0;

        mapData[startRow, startCol] = tileType;
        int grown = 1;
        if (grown >= maxSize)
            return grown;

        var frontier = new System.Collections.Generic.List<(float value, int row, int col)>();
        AddEligibleNeighbors(frontier, startRow, startCol, fromType, priority);

        while (grown < maxSize && frontier.Count > 0)
        {
            int best = 0;
            for (int i = 1; i < frontier.Count; i++)
                if (frontier[i].value > frontier[best].value)
                    best = i;

            var pick = frontier[best];
            frontier.RemoveAt(best);

            if (mapData[pick.row, pick.col] != fromType)
                continue;

            mapData[pick.row, pick.col] = tileType;
            grown++;
            AddEligibleNeighbors(frontier, pick.row, pick.col, fromType, priority);
        }

        return grown;
    }

    private void AddEligibleNeighbors(
        System.Collections.Generic.List<(float value, int row, int col)> frontier,
        int row, int col, int fromType, float[,] priority)
    {
        foreach (Vector2Int n in GetHexNeighbors(col, row))
        {
            if (!IsInsideGrid(n.y, n.x) || mapData[n.y, n.x] != fromType)
                continue;
            frontier.Add((priority[n.y, n.x], n.y, n.x));
        }
    }

    /// <summary>Среди холмов: ниже → hill, выше → mountain, вершины → snow.</summary>
    private void AssignElevatedTiers(float[,] elev)
    {
        var elevated = new System.Collections.Generic.List<(float value, int row, int col)>();
        for (int row = 0; row < gridHeight; row++)
            for (int col = 0; col < gridWidth; col++)
                if (mapData[row, col] == TypeHill)
                    elevated.Add((elev[row, col], row, col));

        if (elevated.Count == 0)
            return;

        elevated.Sort((a, b) => a.value.CompareTo(b.value));

        float elevShareSum = hillShareOfElevated + mountainShareOfElevated + snowShareOfElevated;
        if (elevShareSum <= 0.0001f) { elevShareSum = 1f; hillShareOfElevated = 1f; }

        int elevCount = elevated.Count;
        int hillCount = Mathf.FloorToInt(elevCount * (hillShareOfElevated / elevShareSum));
        int mountainCount = Mathf.FloorToInt(elevCount * (mountainShareOfElevated / elevShareSum));
        int snowCount = elevCount - hillCount - mountainCount;

        int i = 0;
        for (; i < hillCount && i < elevCount; i++)
            mapData[elevated[i].row, elevated[i].col] = TypeHill;
        int mEnd = i + mountainCount;
        for (; i < mEnd && i < elevCount; i++)
            mapData[elevated[i].row, elevated[i].col] = TypeMountain;
        for (; i < elevCount; i++)
            mapData[elevated[i].row, elevated[i].col] = TypeSnowMountain;
    }

    private void LogBiomeDistribution(int usedSeed, float wWater, float wGrass, float wPlains, float wForest, float wElev)
    {
        int total = gridWidth * gridHeight;
        if (total <= 0) return;
        Debug.Log(
            $"Местность (seed={usedSeed}, scale={runScale:F3}, warp={runWarp:F2}, blob~{runFlatBlob}). " +
            $"Факт: W={Pct(TypeWater, total):F0} G={Pct(TypeGrass, total):F0} " +
            $"P={Pct(TypePlains, total):F0} F={Pct(TypeForest, total):F0} " +
            $"H={Pct(TypeHill, total):F0} M={Pct(TypeMountain, total):F0} " +
            $"S={Pct(TypeSnowMountain, total):F0}. " +
            $"Веса: W{wWater:F0}/G{wGrass:F0}/P{wPlains:F0}/F{wForest:F0}/E{wElev:F0}");
    }

    private float Pct(int tileType, int total) => 100f * CountTilesOfType(tileType) / total;

    /// <summary>
    /// Расширяет горные массивы: холмы рядом с горами часто становятся горами того же типа.
    /// </summary>
    private void ApplyMountainClustering()
    {
        int[,] result = (int[,])mapData.Clone();

        for (int row = 0; row < gridHeight; row++)
        {
            for (int col = 0; col < gridWidth; col++)
            {
                int current = mapData[row, col];
                if (current != TypeHill && current != TypeGrass && current != TypePlains && current != TypeForest)
                {
                    continue;
                }

                int mountainNeighbor = FindMountainNeighborType(col, row);
                if (mountainNeighbor < 0)
                {
                    continue;
                }

                // Высокий шанс «прирасти» к соседней горе
                if (Random.value < mountainClusterChance)
                {
                    result[row, col] = mountainNeighbor;
                }
            }
        }

        mapData = result;
    }

    /// <summary>
    /// Редкие одиночные горы на холмах без горных соседей.
    /// </summary>
    private void ScatterIsolatedMountains()
    {
        for (int row = 0; row < gridHeight; row++)
        {
            for (int col = 0; col < gridWidth; col++)
            {
                if (mapData[row, col] != TypeHill)
                {
                    continue;
                }

                if (FindMountainNeighborType(col, row) >= 0)
                {
                    continue;
                }

                if (Random.value < isolatedMountainChance)
                {
                    float mountainOrSnow = mountainShareOfElevated + snowShareOfElevated;
                    float snowChance = mountainOrSnow > 0.0001f
                        ? snowShareOfElevated / mountainOrSnow
                        : 0.5f;
                    mapData[row, col] = Random.value < snowChance
                        ? TypeSnowMountain
                        : TypeMountain;
                }
            }
        }
    }

    /// <summary>
    /// Тип соседней горы (Mountain / SnowMountain) или -1, если рядом гор нет.
    /// </summary>
    private int FindMountainNeighborType(int col, int row)
    {
        foreach (Vector2Int n in GetHexNeighbors(col, row))
        {
            if (!IsInsideGrid(n.y, n.x))
            {
                continue;
            }

            int t = mapData[n.y, n.x];
            if (IsMountainType(t))
            {
                return t;
            }
        }

        return -1;
    }

    private static bool IsMountainType(int tileType)
    {
        return tileType == TypeMountain || tileType == TypeSnowMountain;
    }

    /// <summary>
    /// Заменяет одиночную воду (все 6 соседей не вода) на траву.
    /// </summary>
    private void RemoveIsolatedWaterTiles()
    {
        int[,] result = (int[,])mapData.Clone();

        for (int row = 0; row < gridHeight; row++)
        {
            for (int col = 0; col < gridWidth; col++)
            {
                if (mapData[row, col] != TypeWater)
                {
                    continue;
                }

                if (CountWaterNeighbors(col, row) == 0)
                {
                    result[row, col] = TypeGrass;
                }
            }
        }

        mapData = result;
    }

    /// <summary>
    /// Считает, сколько из 6 гекс-соседей являются водой.
    /// </summary>
    private int CountWaterNeighbors(int col, int row)
    {
        int count = 0;
        foreach (Vector2Int n in GetHexNeighbors(col, row))
        {
            if (IsInsideGrid(n.y, n.x) && mapData[n.y, n.x] == TypeWater)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// 6 соседей для flat-top сетки с смещением нечётных рядов (odd-r).
    /// </summary>
    private Vector2Int[] GetHexNeighbors(int col, int row)
    {
        if (row % 2 == 1)
        {
            return new[]
            {
                new Vector2Int(col + 1, row),
                new Vector2Int(col - 1, row),
                new Vector2Int(col, row - 1),
                new Vector2Int(col + 1, row - 1),
                new Vector2Int(col, row + 1),
                new Vector2Int(col + 1, row + 1),
            };
        }

        return new[]
        {
            new Vector2Int(col + 1, row),
            new Vector2Int(col - 1, row),
            new Vector2Int(col, row - 1),
            new Vector2Int(col - 1, row - 1),
            new Vector2Int(col, row + 1),
            new Vector2Int(col - 1, row + 1),
        };
    }

    private bool IsInsideGrid(int row, int col)
    {
        return row >= 0 && row < gridHeight && col >= 0 && col < gridWidth;
    }

    /// <summary>
    /// Гарантирует наличие основных биомов местности.
    /// </summary>
    private void EnsureBiomesPresent()
    {
        EnsureBiomeExists(TypeWater, TypeGrass, 3);
        EnsureBiomeExists(TypeForest, TypeGrass, 3);
        EnsureBiomeExists(TypeHill, TypeGrass, 2);
        EnsureBiomeExists(TypePlains, TypeGrass, 2);

        if (CountTilesOfType(TypeMountain) == 0 && CountTilesOfType(TypeSnowMountain) == 0)
        {
            EnsureBiomeExists(TypeMountain, TypeHill, 2);
            EnsureBiomeExists(TypeSnowMountain, TypeMountain, 1);
        }
    }

    /// <summary>
    /// Если на карте нет клеток targetType, заменяет до count клеток fromType на targetType.
    /// </summary>
    private void EnsureBiomeExists(int targetType, int fromType, int count)
    {
        if (CountTilesOfType(targetType) > 0)
        {
            return;
        }

        System.Collections.Generic.List<Vector2Int> candidates = new System.Collections.Generic.List<Vector2Int>();
        for (int row = 0; row < gridHeight; row++)
        {
            for (int col = 0; col < gridWidth; col++)
            {
                if (mapData[row, col] == fromType)
                {
                    candidates.Add(new Vector2Int(col, row));
                }
            }
        }

        if (candidates.Count == 0)
        {
            for (int row = 0; row < gridHeight; row++)
            {
                for (int col = 0; col < gridWidth; col++)
                {
                    candidates.Add(new Vector2Int(col, row));
                }
            }
        }

        int toReplace = Mathf.Min(count, candidates.Count);
        for (int i = 0; i < toReplace; i++)
        {
            int index = Random.Range(0, candidates.Count);
            Vector2Int cell = candidates[index];
            candidates.RemoveAt(index);
            mapData[cell.y, cell.x] = targetType;
        }

        Debug.LogWarning($"GridManager: биом {((TileType)targetType)} отсутствовал — добавлено: {toReplace}.");
    }

    private int CountTilesOfType(int tileType)
    {
        int count = 0;
        for (int row = 0; row < gridHeight; row++)
        {
            for (int col = 0; col < gridWidth; col++)
            {
                if (mapData[row, col] == tileType)
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>
    /// Создаёт или находит родительский объект "Grid".
    /// </summary>
    private void EnsureGridParent()
    {
        GameObject gridObject = GameObject.Find("Grid");
        if (gridObject == null)
        {
            gridObject = new GameObject("Grid");
        }

        gridParent = gridObject.transform;
    }

    /// <summary>
    /// Создаёт один гекс в указанной ячейке сетки.
    /// </summary>
    private void CreateHexAt(int row, int col)
    {
        int tileType = GetTileType(row, col);
        GameObject prefab = GetPrefabForType(tileType);

        if (prefab == null)
        {
            Debug.LogWarning($"GridManager: префаб для типа {tileType} не назначен (row={row}, col={col}).");
            return;
        }

        Vector3 position = CalculateHexPosition(row, col);
        GameObject newHex = Instantiate(prefab, position, Quaternion.identity, gridParent);
        newHex.name = $"Hex_{col}_{row}";

        // Устанавливаем слой Hexagon для рейкастов BuildManager
        int hexagonLayer = LayerMask.NameToLayer("Hexagon");
        if (hexagonLayer >= 0)
        {
            newHex.layer = hexagonLayer;
            // Слой также у дочерних объектов с коллайдерами (часто меш — в child)
            foreach (Transform child in newHex.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = hexagonLayer;
            }
        }
        else
        {
            Debug.LogWarning("GridManager: слой «Hexagon» не найден. Создай его в Project Settings → Tags and Layers.");
        }

        // Убеждаемся, что коллайдер включён (лучше настроить в префабе)
        Collider collider = newHex.GetComponentInChildren<Collider>(true);
        if (collider != null)
        {
            collider.enabled = true;
        }
        else
        {
            // Запасной вариант: если коллайдера нет, добавляем MeshCollider на корень
            MeshFilter meshFilter = newHex.GetComponentInChildren<MeshFilter>(true);
            if (meshFilter != null)
            {
                MeshCollider meshCollider = meshFilter.gameObject.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = meshFilter.sharedMesh;
                meshCollider.enabled = true;
                Debug.LogWarning($"GridManager: у «{newHex.name}» не было коллайдера — добавлен MeshCollider. Лучше добавить его в префаб.");
            }
        }

        // Добавляем HexTile, если его ещё нет на префабе
        HexTile hexTile = newHex.GetComponent<HexTile>();
        if (hexTile == null)
        {
            hexTile = newHex.AddComponent<HexTile>();
        }

        hexTile.row = row;
        hexTile.col = col;
        // Тип из mapData или Grass, если mapData == null / невалиден
        hexTile.tileType = (TileType)tileType;

        hexGrid[row, col] = hexTile;
    }

    /// <summary>
    /// Возвращает тип гекса. Если mapData отсутствует или не совпадает по размеру — трава (Grass).
    /// </summary>
    private int GetTileType(int row, int col)
    {
        if (!IsMapDataValid())
        {
            return TypeGrass;
        }

        return mapData[row, col];
    }

    /// <summary>
    /// Проверяет, что mapData задан и совпадает с gridWidth / gridHeight.
    /// </summary>
    private bool IsMapDataValid()
    {
        if (mapData == null)
        {
            return false;
        }

        return mapData.GetLength(0) == gridHeight && mapData.GetLength(1) == gridWidth;
    }

    /// <summary>
    /// Рассчитывает позицию гекса (col, row) на плоскости XZ по ручным шагам сетки.
    /// </summary>
    private Vector3 CalculateHexPosition(int row, int col)
    {
        // x: столбцы с шагом stepX; нечётные строки смещены на rowOffsetX
        float x = col * stepX + (row % 2 == 1 ? rowOffsetX : 0f);

        // z: ряды с шагом stepZ; y всегда 0
        float z = row * stepZ;

        return new Vector3(x, 0f, z);
    }

    /// <summary>
    /// Префаб только для местности. Здания через генерацию карты не создаются.
    /// </summary>
    private GameObject GetPrefabForType(int tileType)
    {
        switch (tileType)
        {
            case TypeGrass:        return HexGrass;
            case TypeForest:       return HexForest;
            case TypePlains:       return HexDirt;
            case TypeWater:        return HexWater;
            case TypeHill:         return HexHill != null ? HexHill : HexMountain;
            case TypeMountain:     return HexMountain != null ? HexMountain : HexHill;
            case TypeSnowMountain: return HexSnowMountain != null ? HexSnowMountain : HexMountain;
            default:
                // Старые значения (Stone/Farmland) на всякий случай → безопасный fallback
                if (tileType == (int)TileType.Stone) return HexHill != null ? HexHill : HexMountain;
                if (tileType == (int)TileType.Farmland) return HexGrass;
                Debug.LogWarning($"GridManager: тип {tileType} не является местностью, используется трава.");
                return HexGrass;
        }
    }

    /// <summary>
    /// Удаляет ранее созданную сетку.
    /// </summary>
    private void ClearGrid()
    {
        GameObject existingGrid = GameObject.Find("Grid");
        if (existingGrid != null)
        {
            Destroy(existingGrid);
        }

        gridParent = null;
        hexGrid = null;
    }

    /// <summary>
    /// Возвращает HexTile по координатам сетки.
    /// </summary>
    public HexTile GetHex(int row, int col)
    {
        if (hexGrid == null || row < 0 || row >= gridHeight || col < 0 || col >= gridWidth)
        {
            return null;
        }

        return hexGrid[row, col];
    }
}
