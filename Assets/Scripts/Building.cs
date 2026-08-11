using UnityEngine;
using UnityEngine.UI;
using System.Text;

/// <summary>
/// Тип ресурса, который может производить здание.
/// </summary>
public enum ResourceType
{
    Wood,   // Дерево
    Stone,  // Камень
    Food,   // Еда
    Gold    // Золото
}

/// <summary>
/// Базовый класс для всех зданий в кликере с градостроением.
/// Отвечает за строительство, назначение работников, производство и улучшения.
/// </summary>
public class Building : MonoBehaviour
{
    /// <summary>Отображаемое название здания.</summary>
    public string buildingName;

    /// <summary>Текущий уровень здания.</summary>
    public int level = 1;

    /// <summary>Базовое время строительства в секундах.</summary>
    public float buildTime = 5f;

    /// <summary>Сколько секунд осталось до завершения текущего строительства.</summary>
    public float currentBuildTime;

    /// <summary>True, если строительство завершено и здание готово к работе.</summary>
    public bool isBuilt = false;

    /// <summary>
    /// True, если на здании есть хотя бы один рабочий (currentWorkers &gt; 0).
    /// </summary>
    public bool hasWorker => currentWorkers > 0;

    /// <summary>
    /// True — это склад: не производит ресурсы и не требует рабочих,
    /// только увеличивает лимиты хранилища.
    /// </summary>
    public bool isStorage = false;

    /// <summary>
    /// На сколько увеличивается лимит населения при завершении постройки
    /// (например, для домов). 0 — здание не даёт жилья.
    /// </summary>
    public int populationIncrease = 0;

    [Header("Бонусы склада")]
    /// <summary>На сколько увеличивается лимит дерева при постройке/улучшении склада.</summary>
    public int storageWood = 0;

    /// <summary>На сколько увеличивается лимит камня.</summary>
    public int storageStone = 0;

    /// <summary>На сколько увеличивается лимит еды.</summary>
    public int storageFood = 0;

    /// <summary>На сколько увеличивается лимит золота.</summary>
    public int storageGold = 0;

    [Header("Стоимость строительства")]
    /// <summary>Сколько дерева нужно для постройки.</summary>
    public int woodCost = 0;

    /// <summary>Сколько камня нужно для постройки.</summary>
    public int stoneCost = 0;

    /// <summary>Сколько еды нужно для постройки.</summary>
    public int foodCost = 0;

    /// <summary>Сколько золота нужно для постройки.</summary>
    public int goldCost = 0;

    /// <summary>Гекс, на котором размещено здание.</summary>
    public HexTile occupiedTile;

    [Header("Размещение")]
    /// <summary>Тип гекса, на котором можно построить это здание.</summary>
    public TileType requiredTileType = TileType.Grass;

    /// <summary>Можно ли поставить здание на указанный гекс.</summary>
    public bool CanPlaceOnTile(HexTile tile)
    {
        if (tile == null)
        {
            return false;
        }

        return tile.tileType == requiredTileType;
    }

    [Header("Прогресс строительства")]
    /// <summary>Префаб UI Slider (лучше World Space Canvas) над строящимся зданием.</summary>
    public GameObject buildProgressBarPrefab;

    /// <summary>Смещение прогресс-бара над зданием.</summary>
    public Vector3 progressBarOffset = new Vector3(0f, 1.2f, 0f);

    /// <summary>Масштаб World Space Canvas (пиксели → мир).</summary>
    public float progressBarWorldScale = 0.01f;

    /// <summary>Экземпляр слайдера прогресса (создаётся на время стройки).</summary>
    private Slider progressBarInstance;

    /// <summary>Корень прогресс-бара (Canvas), чтобы корректно удалять и двигать.</summary>
    private Transform progressBarRoot;

    [Header("Внешний вид (3D модели)")]
    /// <summary>Модель «в процессе стройки» — видна, пока !isBuilt.</summary>
    public GameObject constructionModel;

    /// <summary>Модель готового здания — включается после FinishConstruction.</summary>
    public GameObject builtModel;

    /// <summary>Интервал в секундах между автоматическими производственными тиками.</summary>
    public float productionInterval = 1f;

    [Header("Производство")]
    /// <summary>Сколько ресурса даёт один рабочий за пассивный тик (основной доход).</summary>
    public int passiveProductionAmount = 2;

    /// <summary>Сколько ресурса даёт один клик (не зависит от числа рабочих).</summary>
    public int clickProductionAmount = 1;

    /// <summary>Какой ресурс производит это здание.</summary>
    public ResourceType resourceType;

    [Header("Улучшение")]
    /// <summary>Базовая стоимость улучшения: дерево (настраивается в инспекторе).</summary>
    public int upgradeWoodCost = 10;

    /// <summary>Базовая стоимость улучшения: камень.</summary>
    public int upgradeStoneCost = 0;

    /// <summary>Базовая стоимость улучшения: золото.</summary>
    public int upgradeGoldCost = 0;

    /// <summary>
    /// Требование к населению для следующего улучшения.
    /// 0 — без ограничения.
    /// </summary>
    public int requiredPopulationForNextLevel = 0;

    [Header("Рабочие места")]
    /// <summary>Максимум рабочих мест (слотов) на здании.</summary>
    public int maxWorkers = 1;

    /// <summary>Сколько рабочих сейчас назначено.</summary>
    private int currentWorkers = 0;

    /// <summary>Текущая стоимость следующего улучшения (дерево).</summary>
    private int currentWoodCost;

    /// <summary>Текущая стоимость следующего улучшения (камень).</summary>
    private int currentStoneCost;

    /// <summary>Текущая стоимость следующего улучшения (золото).</summary>
    private int currentGoldCost;

    /// <summary>Текущее требование к населению для следующего уровня.</summary>
    private int currentRequiredPopulation;

    /// <summary>Накопитель времени до следующего автоматического тика производства.</summary>
    private float productionTimer = 0f;

    /// <summary>Публичный доступ к числу занятых рабочих (для UI).</summary>
    public int CurrentWorkers => currentWorkers;

    private void Start()
    {
        // Копируем базовые стоимости улучшения в текущие
        currentWoodCost = upgradeWoodCost;
        currentStoneCost = upgradeStoneCost;
        currentGoldCost = upgradeGoldCost;
        currentRequiredPopulation = requiredPopulationForNextLevel;

        if (maxWorkers < 1 && NeedsWorkers())
        {
            maxWorkers = 1;
        }
    }

    private void OnDestroy()
    {
        // На случай сноса здания во время стройки
        DestroyProgressBar();
    }

    /// <summary>
    /// Проверяет, хватает ли ресурсов на строительство этого здания (без списания).
    /// </summary>
    public bool CanAfford()
    {
        if (ResourceManager.Instance == null)
        {
            Debug.LogWarning("Building: ResourceManager не найден на сцене.");
            return false;
        }

        if (woodCost > 0 && ResourceManager.Instance.wood < woodCost) return false;
        if (stoneCost > 0 && ResourceManager.Instance.stone < stoneCost) return false;
        if (foodCost > 0 && ResourceManager.Instance.food < foodCost) return false;
        if (goldCost > 0 && ResourceManager.Instance.gold < goldCost) return false;

        return true;
    }

    /// <summary>
    /// Списывает стоимость строительства через ResourceManager.ConsumeResource.
    /// </summary>
    public void SpendResources()
    {
        if (ResourceManager.Instance == null)
        {
            Debug.LogWarning("Building: ResourceManager не найден на сцене.");
            return;
        }

        if (woodCost > 0) ResourceManager.ConsumeResource("Wood", woodCost);
        if (stoneCost > 0) ResourceManager.ConsumeResource("Stone", stoneCost);
        if (foodCost > 0) ResourceManager.ConsumeResource("Food", foodCost);
        if (goldCost > 0) ResourceManager.ConsumeResource("Gold", goldCost);
    }

    /// <summary>
    /// Привязывает здание к гексу и запускает строительство.
    /// </summary>
    public virtual void StartConstruction(HexTile tile)
    {
        occupiedTile = tile;
        isBuilt = false;
        currentBuildTime = buildTime;
        productionTimer = 0f;
        currentWorkers = 0;

        // Показываем «недостроенный» вид
        ApplyConstructionVisuals();

        // Создаём прогресс-бар над зданием
        SpawnProgressBar();

        Debug.Log($"Строительство начато, время: {buildTime} сек.");
    }

    /// <summary>
    /// Создаёт экземпляр Slider над зданием (World Space Canvas) и настраивает диапазон 0…buildTime.
    /// </summary>
    private void SpawnProgressBar()
    {
        DestroyProgressBar();

        if (buildProgressBarPrefab == null)
        {
            Debug.LogWarning($"Building «{buildingName}»: не назначен buildProgressBarPrefab.");
            return;
        }

        Vector3 spawnPos = transform.position + progressBarOffset;
        GameObject barObj = Instantiate(buildProgressBarPrefab, spawnPos, Quaternion.identity);
        progressBarRoot = barObj.transform;
        progressBarRoot.SetParent(transform, true);
        progressBarRoot.localScale = Vector3.one * Mathf.Max(0.001f, progressBarWorldScale);

        // UI без Canvas не рисуется — гарантируем World Space
        Canvas canvas = barObj.GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = barObj.AddComponent<Canvas>();
        }

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.sortingOrder = 50;

        if (barObj.GetComponent<CanvasScaler>() == null)
        {
            barObj.AddComponent<CanvasScaler>();
        }

        progressBarInstance = barObj.GetComponent<Slider>();
        if (progressBarInstance == null)
        {
            progressBarInstance = barObj.GetComponentInChildren<Slider>(true);
        }

        if (progressBarInstance == null)
        {
            Debug.LogWarning($"Building «{buildingName}»: у префаба прогресс-бара нет Slider.");
            DestroyProgressBar();
            return;
        }

        RectTransform rt = barObj.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.sizeDelta = new Vector2(160f, 20f);
        }

        // Заполнение слева направо: 0 = только начали, buildTime = готово
        progressBarInstance.minValue = 0f;
        progressBarInstance.maxValue = Mathf.Max(0.01f, buildTime);
        progressBarInstance.value = 0f;
        progressBarInstance.interactable = false;
    }

    /// <summary>Удаляет прогресс-бар, если он ещё висит над зданием.</summary>
    private void DestroyProgressBar()
    {
        if (progressBarRoot != null)
        {
            Destroy(progressBarRoot.gameObject);
            progressBarRoot = null;
            progressBarInstance = null;
            return;
        }

        if (progressBarInstance != null)
        {
            Destroy(progressBarInstance.gameObject);
            progressBarInstance = null;
        }
    }

    /// <summary>Держит бар над зданием и поворачивает к камере.</summary>
    private void UpdateProgressBarTransform()
    {
        if (progressBarRoot == null)
        {
            return;
        }

        progressBarRoot.position = transform.position + progressBarOffset;

        Camera cam = Camera.main;
        if (cam != null)
        {
            progressBarRoot.rotation = cam.transform.rotation;
        }
    }

    /// <summary>
    /// Включает вид «стройка»: модель constructionModel.
    /// </summary>
    private void ApplyConstructionVisuals()
    {
        if (constructionModel != null)
        {
            constructionModel.SetActive(true);
        }

        if (builtModel != null)
        {
            builtModel.SetActive(false);
        }
    }

    /// <summary>
    /// Включает вид готового здания: builtModel.
    /// </summary>
    private void ApplyBuiltVisuals()
    {
        if (constructionModel != null)
        {
            constructionModel.SetActive(false);
        }

        if (builtModel != null)
        {
            builtModel.SetActive(true);
        }
    }

    /// <summary>
    /// Ускоряет строительство на указанное количество секунд (клик-ускорение).
    /// </summary>
    public void SpeedUpConstruction(float amount)
    {
        if (isBuilt)
        {
            return;
        }

        currentBuildTime -= amount;

        if (currentBuildTime <= 0f)
        {
            currentBuildTime = 0f;
            FinishConstruction();
        }
    }

    /// <summary>
    /// Завершает строительство и пытается назначить рабочих.
    /// </summary>
    public virtual void FinishConstruction()
    {
        isBuilt = true;
        currentBuildTime = 0f;
        productionTimer = 0f;

        // Убираем прогресс-бар и включаем готовый вид
        DestroyProgressBar();
        ApplyBuiltVisuals();

        Debug.Log("Строительство завершено!");

        if (NeedsWorkers())
        {
            TryAutoAssign();
        }

        if (populationIncrease > 0 && PopulationManager.Instance != null)
        {
            PopulationManager.Instance.UpdateMaxPopulation(
                PopulationManager.Instance.maxPopulation + populationIncrease);
            PopulationManager.Instance.UpdateAverageHouseLevel(level);
        }

        if (PopulationManager.Instance != null)
        {
            PopulationManager.Instance.TryAutoAssignWorkers();
        }

        // Склад: расширяем лимиты ресурсов
        if (isStorage)
        {
            ResourceManager.IncreaseLimits(storageWood, storageStone, storageFood, storageGold);
            Debug.Log(
                $"Склад «{buildingName}»: лимиты +" +
                $"W{storageWood}/S{storageStone}/F{storageFood}/G{storageGold}");
        }
        else if (HasStorageBonus())
        {
            // На всякий случай: бонусы склада без флага isStorage
            ResourceManager.IncreaseLimits(storageWood, storageStone, storageFood, storageGold);
            Debug.Log(
                $"«{buildingName}»: лимиты склада +" +
                $"W{storageWood}/S{storageStone}/F{storageFood}/G{storageGold}");
        }
    }

    /// <summary>
    /// True, если здание даёт бонус к лимитам склада (или помечено как склад).
    /// </summary>
    public bool HasStorageBonus()
    {
        return isStorage || storageWood > 0 || storageStone > 0 || storageFood > 0 || storageGold > 0;
    }

    /// <summary>
    /// Нужны ли зданию рабочие: не склад и не жилой дом.
    /// </summary>
    public bool NeedsWorkers()
    {
        if (isStorage || populationIncrease > 0)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Можно ли нанять ещё одного рабочего: есть слот и здание вообще принимает рабочих.
    /// </summary>
    public bool CanAssignWorker()
    {
        return isBuilt && NeedsWorkers() && currentWorkers < maxWorkers;
    }

    /// <summary>
    /// Автонайм: один свободный житель, если есть слот.
    /// </summary>
    public void TryAutoAssign()
    {
        if (!CanAssignWorker())
        {
            return;
        }

        AssignWorker();
    }

    /// <summary>
    /// Назначает одного свободного жителя на здание, если есть слот.
    /// </summary>
    public void AssignWorker()
    {
        if (!NeedsWorkers())
        {
            Debug.Log($"«{buildingName}» не принимает рабочих.");
            return;
        }

        if (!isBuilt || currentWorkers >= maxWorkers)
        {
            Debug.Log($"На «{buildingName}» нет свободных рабочих мест ({currentWorkers}/{maxWorkers}).");
            return;
        }

        if (PopulationManager.Instance == null)
        {
            Debug.LogWarning("Building: PopulationManager не найден на сцене.");
            return;
        }

        if (PopulationManager.Instance.AssignWorker())
        {
            currentWorkers++;
            Debug.Log($"На «{buildingName}» назначен работник ({currentWorkers}/{maxWorkers}).");
            RefreshPanelUI();
        }
        else
        {
            Debug.Log("Нет свободных жителей");
        }
    }

    /// <summary>
    /// Снимает одного работника и возвращает его в пул свободных.
    /// </summary>
    public void RemoveWorker()
    {
        if (currentWorkers <= 0)
        {
            return;
        }

        currentWorkers--;
        productionTimer = 0f;

        if (PopulationManager.Instance != null)
        {
            PopulationManager.Instance.UnassignWorker();
        }

        Debug.Log($"Работник уволен ({currentWorkers}/{maxWorkers}).");
        RefreshPanelUI();
    }

    /// <summary>
    /// Каждый кадр: строительство или пассивное производство (зависит от числа рабочих).
    /// </summary>
    protected virtual void Update()
    {
        if (!isBuilt)
        {
            currentBuildTime -= Time.deltaTime;
            if (currentBuildTime <= 0f)
            {
                currentBuildTime = 0f;
                FinishConstruction();
                return;
            }

            // Прогресс: сколько уже построено (buildTime − оставшееся время)
            if (progressBarInstance != null)
            {
                progressBarInstance.value = buildTime - currentBuildTime;
                UpdateProgressBarTransform();
            }

            return;
        }

        // Пассив: построено, есть рабочие, не склад
        if (!(isBuilt && currentWorkers > 0 && !isStorage))
        {
            return;
        }

        productionTimer += Time.deltaTime;

        if (productionTimer >= productionInterval)
        {
            productionTimer -= productionInterval;
            ProduceResource();
        }
    }

    /// <summary>
    /// Пассивный тик: passiveProductionAmount × currentWorkers.
    /// Без рабочих пассив не работает — только клик и улучшение.
    /// </summary>
    protected virtual void ProduceResource()
    {
        if (isStorage || currentWorkers <= 0)
        {
            return;
        }

        int total = passiveProductionAmount * currentWorkers;
        ResourceManager.AddResource(resourceType.ToString(), total);
    }

    /// <summary>
    /// Клик: ускорение строительства или фиксированная выдача clickProductionAmount.
    /// Число рабочих на клик не влияет — только пассив умножается.
    /// </summary>
    public void OnClick()
    {
        Debug.Log($"OnClick: «{buildingName}», isBuilt={isBuilt}, remainingBuildTime={currentBuildTime}");

        if (!isBuilt)
        {
            Debug.Log($"OnClick: ускорение строительства «{buildingName}» на 1 с");
            SpeedUpConstruction(1f);
            return;
        }

        if (isStorage)
        {
            return;
        }

        Debug.Log($"OnClick: «{buildingName}» → {clickProductionAmount} {resourceType}");
        ResourceManager.AddResource(resourceType.ToString(), clickProductionAmount);
        RefreshPanelUI();
    }

    /// <summary>
    /// Строка стоимости следующего улучшения для UI.
    /// Пример: "10 дерева, 5 камня" или "Бесплатно".
    /// </summary>
    public string GetUpgradeCostString()
    {
        StringBuilder sb = new StringBuilder();

        if (currentWoodCost > 0)
        {
            sb.Append($"{currentWoodCost} дерева");
        }

        if (currentStoneCost > 0)
        {
            if (sb.Length > 0) sb.Append(", ");
            sb.Append($"{currentStoneCost} камня");
        }

        if (currentGoldCost > 0)
        {
            if (sb.Length > 0) sb.Append(", ");
            sb.Append($"{currentGoldCost} золота");
        }

        if (sb.Length == 0)
        {
            return "Бесплатно";
        }

        // Для не-складов показываем требование к населению, если оно есть
        if (!isStorage && currentRequiredPopulation > 0)
        {
            sb.Append($", нужно {currentRequiredPopulation} жит.");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Можно ли улучшить здание сейчас (ресурсы + население, для склада — только ресурсы).
    /// </summary>
    public bool CanUpgrade()
    {
        if (!isBuilt)
        {
            return false;
        }

        if (ResourceManager.Instance == null)
        {
            Debug.LogWarning("Building: ResourceManager не найден на сцене.");
            return false;
        }

        // Проверка ресурсов
        if (currentWoodCost > 0 && !ResourceManager.CanAfford("Wood", currentWoodCost)) return false;
        if (currentStoneCost > 0 && !ResourceManager.CanAfford("Stone", currentStoneCost)) return false;
        if (currentGoldCost > 0 && !ResourceManager.CanAfford("Gold", currentGoldCost)) return false;

        // Складу условие по населению не нужно
        if (!isStorage && currentRequiredPopulation > 0)
        {
            if (PopulationManager.Instance == null)
            {
                return false;
            }

            if (PopulationManager.Instance.currentPopulation < currentRequiredPopulation)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Улучшает здание: списывает ресурсы, повышает уровень, производство и стоимость следующего апгрейда.
    /// </summary>
    public virtual void Upgrade()
    {
        if (!CanUpgrade())
        {
            Debug.Log("Нельзя улучшить");
            return;
        }

        // Списание стоимости
        if (currentWoodCost > 0) ResourceManager.ConsumeResource("Wood", currentWoodCost);
        if (currentStoneCost > 0) ResourceManager.ConsumeResource("Stone", currentStoneCost);
        if (currentGoldCost > 0) ResourceManager.ConsumeResource("Gold", currentGoldCost);

        level++;

        // Производство и слоты — только для производственных зданий
        if (!isStorage && NeedsWorkers())
        {
            // Пассив — основной рост каждый уровень
            passiveProductionAmount += 1;

            // Клик — реже и ценнее
            if (level % 4 == 0)
            {
                clickProductionAmount += 1;
            }

            // Каждые 3 уровня — +1 слот рабочих
            if (level % 3 == 0)
            {
                maxWorkers++;
                Debug.Log($"«{buildingName}»: новое рабочее место (макс. {maxWorkers}).");
            }
        }

        // Стоимость следующего уровня × 1.5
        currentWoodCost = Mathf.RoundToInt(currentWoodCost * 1.5f);
        currentStoneCost = Mathf.RoundToInt(currentStoneCost * 1.5f);
        currentGoldCost = Mathf.RoundToInt(currentGoldCost * 1.5f);
        currentRequiredPopulation = Mathf.RoundToInt(currentRequiredPopulation * 1.5f);

        // Склад: снова расширяем лимиты хранилища на величину storage*
        if (isStorage)
        {
            ResourceManager.IncreaseLimits(storageWood, storageStone, storageFood, storageGold);
            Debug.Log(
                $"Склад «{buildingName}» ур.{level}: лимиты +" +
                $"W{storageWood}/S{storageStone}/F{storageFood}/G{storageGold}");
        }

        // Дом: добавляем столько же жилья, сколько при постройке
        if (populationIncrease > 0 && PopulationManager.Instance != null)
        {
            PopulationManager.Instance.UpdateMaxPopulation(
                PopulationManager.Instance.maxPopulation + populationIncrease);
            PopulationManager.Instance.UpdateAverageHouseLevel(level);
        }

        Debug.Log($"«{buildingName}» улучшен до уровня {level}. Следующее: {GetUpgradeCostString()}");

        // Обновляем открытую панель этого здания
        if (BuildingPanelUI.Instance != null && BuildingPanelUI.Instance.currentBuilding == this)
        {
            BuildingPanelUI.Instance.UpdateUI();
        }
    }

    /// <summary>
    /// Обновляет открытую панель этого здания, если она активна.
    /// </summary>
    private void RefreshPanelUI()
    {
        if (BuildingPanelUI.Instance != null &&
            BuildingPanelUI.Instance.currentBuilding == this)
        {
            BuildingPanelUI.Instance.UpdateUI();
        }
    }
}
