using UnityEngine;
using TMPro;

/// <summary>
/// Управляет населением, свободными рабочими, счастьем и потреблением еды.
/// Доступен глобально через синглтон Instance.
/// </summary>
public class PopulationManager : MonoBehaviour
{
    /// <summary>Глобальный доступ к менеджеру населения.</summary>
    public static PopulationManager Instance;

    [Header("Население")]
    /// <summary>Максимальное число жителей (лимит жилья). Увеличивается домами.</summary>
    public int maxPopulation = 4;

    /// <summary>Текущее количество жителей.</summary>
    public int currentPopulation = 2;

    /// <summary>Свободные жители, не назначенные в здания.</summary>
    public int freeWorkers = 2;

    [Header("Счастье")]
    /// <summary>Уровень счастья населения (0–100).</summary>
    public float happiness = 50f;

    /// <summary>Средний уровень домов (влияет на счастье). Обновляется при улучшении жилья.</summary>
    public float averageHouseLevel = 0f;

    /// <summary>Как часто (в секундах) пересчитывать счастье.</summary>
    public float happinessUpdateInterval = 10f;

    /// <summary>Интервал проверки миграции жителей (секунды).</summary>
    public float migrationInterval = 60f;

    /// <summary>Как часто (в секундах) искать свободные вакансии для автоназначения.</summary>
    public float autoAssignInterval = 5f;

    [Header("Потребление еды")]
    /// <summary>
    /// Потребление еды одним жителем в секунду
    /// (~1 еда в минуту ≈ 0.0167 в секунду).
    /// </summary>
    public float foodConsumptionPerWorker = 0.167f;

    [Header("UI (TextMeshPro)")]
    /// <summary>Текст населения, например «Жители: 2/4».</summary>
    public TextMeshProUGUI populationText;

    /// <summary>Текст счастья, например «Счастье: 50».</summary>
    public TextMeshProUGUI happinessText;

    /// <summary>Опционально: разбор факторов счастья (можно заполнить позже).</summary>
    public TextMeshProUGUI happinessFactorsText;

    /// <summary>Накопитель времени до очередного списания еды (раз в секунду).</summary>
    private float consumptionTimer = 0f;

    /// <summary>Накопитель времени до пересчёта счастья.</summary>
    private float happinessTimer = 0f;

    /// <summary>Дробный остаток еды к списанию (ресурсы хранятся целыми).</summary>
    private float foodDebt = 0f;

    /// <summary>Таймер проверки голода (раз в 5 секунд).</summary>
    private float starvationTimer = 0f;

    /// <summary>Накопитель времени до очередной проверки миграции.</summary>
    private float migrationTimer = 0f;

    /// <summary>Накопитель времени до автоназначения работников на здания.</summary>
    private float autoAssignTimer = 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        UpdateUI();
    }

    private void Update()
    {
        // --- Потребление еды раз в секунду ---
        consumptionTimer += Time.deltaTime;
        if (consumptionTimer >= 1f)
        {
            consumptionTimer -= 1f;
            ConsumeFoodForOneSecond();
        }

        // --- Голод: если еды нет, жители могут уйти ---
        if (ResourceManager.GetResource("Food") <= 0 && currentPopulation > 0)
        {
            HandleStarvation();
        }
        else
        {
            starvationTimer = 0f;
        }

        // --- Пересчёт счастья с заданным интервалом ---
        happinessTimer += Time.deltaTime;
        if (happinessTimer >= happinessUpdateInterval)
        {
            happinessTimer = 0f;
            UpdateHappiness();
        }

        // --- Миграция: приход/уход жителей по счастью ---
        migrationTimer += Time.deltaTime;
        if (migrationTimer >= migrationInterval)
        {
            migrationTimer = 0f;
            ProcessMigration();
        }

        // --- Автоназначение свободных жителей на готовые здания без работника ---
        autoAssignTimer += Time.deltaTime;
        if (autoAssignTimer >= autoAssignInterval)
        {
            autoAssignTimer = 0f;
            AutoAssignWorkers();
        }
    }

    /// <summary>
    /// Списывает еду за одну прошедшую секунду пропорционально населению.
    /// Дробные доли копятся в foodDebt и списываются целыми единицами.
    /// </summary>
    private void ConsumeFoodForOneSecond()
    {
        if (currentPopulation <= 0)
        {
            return;
        }

        foodDebt += foodConsumptionPerWorker * currentPopulation;
        int unitsToRemove = Mathf.FloorToInt(foodDebt);

        if (unitsToRemove > 0)
        {
            foodDebt -= unitsToRemove;
            ResourceManager.RemoveResource("Food", unitsToRemove);
        }
    }

    /// <summary>
    /// Пересчитывает счастье: база 50 + модификаторы еды, жилья, золота, безработицы и домов.
    /// </summary>
    public void UpdateHappiness()
    {
        const float baseHappiness = 50f;
        float modifiers = 0f;

        int food = ResourceManager.GetResource("Food");
        int gold = ResourceManager.GetResource("Gold");

        // Потребление еды за минуту всеми жителями
        float consumption = foodConsumptionPerWorker * 60f * Mathf.Max(currentPopulation, 0);

        // --- Еда ---
        float foodMod = 0f;
        if (consumption > 0f)
        {
            if (food > consumption * 2f)
            {
                foodMod = 10f;
            }
            else if (food < consumption)
            {
                foodMod = -20f;
            }
        }
        else if (food <= 0 && currentPopulation > 0)
        {
            foodMod = -20f;
        }
        modifiers += foodMod;

        // --- Жильё: +2 за каждый свободный слот ---
        int freeHousing = maxPopulation - currentPopulation;
        float housingMod = 0f;
        if (freeHousing > 0)
        {
            housingMod = freeHousing * 2f;
        }
        else if (currentPopulation > maxPopulation)
        {
            // --- Перенаселение: -5 за каждого лишнего ---
            housingMod = -(currentPopulation - maxPopulation) * 5f;
        }
        modifiers += housingMod;

        // --- Золото ---
        float goldMod = 0f;
        if (gold > 100)
        {
            goldMod = 10f;
        }
        else if (gold > 50)
        {
            goldMod = 5f;
        }
        modifiers += goldMod;

        // --- Безработица: -3 за каждого свободного жителя ---
        float unemploymentMod = 0f;
        if (freeWorkers > 0)
        {
            unemploymentMod = -3f * freeWorkers;
        }
        modifiers += unemploymentMod;

        // --- Средний уровень домов: +2 * averageHouseLevel ---
        float houseLevelMod = averageHouseLevel * 2f;
        modifiers += houseLevelMod;

        happiness = Mathf.Clamp(baseHappiness + modifiers, 0f, 100f);

        // Сохраняем разбор факторов для UI (если текст назначен)
        lastHappinessFactors =
            $"Еда {foodMod:+0;-0}, Жильё {housingMod:+0;-0}, " +
            $"Золото {goldMod:+0;-0}, Безработица {unemploymentMod:+0;-0}, " +
            $"Дома {houseLevelMod:+0;-0}";

        UpdateUI();
    }

    /// <summary>Последний разбор модификаторов счастья (для UI).</summary>
    private string lastHappinessFactors = string.Empty;

    /// <summary>
    /// Пересчитывает средний уровень домов по всем жилым зданиям на сцене
    /// (здания с populationIncrease > 0). Параметр newLevel — уровень улучшенного дома (для лога).
    /// </summary>
    public void UpdateAverageHouseLevel(int newLevel)
    {
        Building[] buildings = Object.FindObjectsByType<Building>(FindObjectsSortMode.None);
        int sum = 0;
        int count = 0;

        foreach (Building building in buildings)
        {
            if (building == null || !building.isBuilt)
            {
                continue;
            }

            // Жильё: здания, дающие слоты населения
            if (building.populationIncrease > 0)
            {
                sum += building.level;
                count++;
            }
        }

        averageHouseLevel = count > 0 ? (float)sum / count : 0f;
        Debug.Log(
            $"Средний уровень домов обновлён: {averageHouseLevel:F1} " +
            $"(домов: {count}, последний апгрейд до ур. {newLevel}).");

        UpdateHappiness();
    }

    /// <summary>
    /// Обработка голода: при отсутствии еды раз в 5 секунд с шансом 50%
    /// один житель уходит из поселения.
    /// </summary>
    private void HandleStarvation()
    {
        if (currentPopulation <= 0)
        {
            return;
        }

        starvationTimer += Time.deltaTime;
        if (starvationTimer < 5f)
        {
            return;
        }

        starvationTimer = 0f;

        // 50% шанс, что житель уйдёт
        if (Random.value < 0.5f)
        {
            Debug.Log("Голод: житель покинул поселение.");
            RemovePopulation(1);
        }
    }

    /// <summary>
    /// Раз в migrationInterval секунд решает, приедет ли новый житель
    /// или уйдёт существующий — в зависимости от счастья и свободного жилья.
    /// </summary>
    private void ProcessMigration()
    {
        // Есть жильё и достаточное счастье — шанс прибытия
        if (currentPopulation < maxPopulation && happiness >= 50f)
        {
            float chance = (happiness - 40f) / 100f;
            if (Random.value < chance)
            {
                AddPopulation(1);
                Debug.Log("Новый житель прибыл!");
            }
        }
        // Низкое счастье — шанс ухода
        else if (happiness < 50f && currentPopulation > 0)
        {
            float chance = (50f - happiness) / 100f;
            if (Random.value < chance)
            {
                RemovePopulation(1);
                Debug.Log("Житель ушёл из-за недовольства");
            }
        }
    }

    /// <summary>
    /// Публичный вызов автоназначения (после постройки дома, прибытия жителей и т.д.).
    /// </summary>
    public void TryAutoAssignWorkers()
    {
        AutoAssignWorkers();
    }

    /// <summary>
    /// Распределяет свободных жителей по производственным зданиям по очереди.
    /// Дома и склады игнорируются; приоритет — пустым зданиям.
    /// </summary>
    private void AutoAssignWorkers()
    {
        if (freeWorkers <= 0)
        {
            return;
        }

        Building[] buildings = Object.FindObjectsByType<Building>(FindObjectsSortMode.None);
        var candidates = new System.Collections.Generic.List<Building>();

        foreach (Building building in buildings)
        {
            if (building != null && building.CanAssignWorker())
            {
                candidates.Add(building);
            }
        }

        if (candidates.Count == 0)
        {
            return;
        }

        // Сначала здания без рабочих, потом с неполным штатом
        candidates.Sort((a, b) =>
        {
            int byWorkers = a.CurrentWorkers.CompareTo(b.CurrentWorkers);
            if (byWorkers != 0)
            {
                return byWorkers;
            }

            return string.Compare(a.buildingName, b.buildingName, System.StringComparison.Ordinal);
        });

        // По одному работнику за проход — справедливое распределение
        bool assigned;
        do
        {
            assigned = false;
            for (int i = 0; i < candidates.Count && freeWorkers > 0; i++)
            {
                Building building = candidates[i];
                if (!building.CanAssignWorker())
                {
                    continue;
                }

                int before = building.CurrentWorkers;
                building.AssignWorker();
                if (building.CurrentWorkers > before)
                {
                    assigned = true;
                    Debug.Log($"Автоназначение: работник → «{building.buildingName}».");
                }
            }

            candidates.RemoveAll(b => b == null || !b.CanAssignWorker());
        }
        while (assigned && freeWorkers > 0 && candidates.Count > 0);
    }

    /// <summary>
    /// Обновляет лимит населения (например, после постройки дома).
    /// </summary>
    public void UpdateMaxPopulation(int newMax)
    {
        maxPopulation = newMax;
        UpdateUI();
    }

    /// <summary>
    /// Пытается назначить свободного рабочего на здание.
    /// </summary>
    /// <returns>true, если рабочий был назначен.</returns>
    public bool AssignWorker()
    {
        if (freeWorkers <= 0)
        {
            return false;
        }

        freeWorkers--;
        UpdateUI();
        return true;
    }

    /// <summary>
    /// Возвращает рабочего в пул свободных жителей.
    /// </summary>
    public void UnassignWorker()
    {
        freeWorkers++;
        // Не больше текущего населения
        freeWorkers = Mathf.Min(freeWorkers, currentPopulation);
        UpdateUI();
    }

    /// <summary>
    /// Добавляет жителей (они сразу становятся свободными рабочими).
    /// </summary>
    public void AddPopulation(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        currentPopulation += amount;
        freeWorkers += amount;
        UpdateUI();
        TryAutoAssignWorkers();
    }

    /// <summary>
    /// Убирает жителей. Свободные рабочие не могут превышать оставшееся население.
    /// </summary>
    public void RemovePopulation(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        currentPopulation = Mathf.Max(0, currentPopulation - amount);
        freeWorkers = Mathf.Min(freeWorkers, currentPopulation);
        UpdateUI();
    }

    /// <summary>
    /// Обновляет тексты населения и счастья на UI.
    /// </summary>
    public void UpdateUI()
    {
        if (populationText != null)
        {
            populationText.text = $"Жители: {currentPopulation}/{maxPopulation}";
        }

        if (happinessText != null)
        {
            happinessText.text = $"Счастье: {Mathf.RoundToInt(happiness)}";
        }

        if (happinessFactorsText != null && !string.IsNullOrEmpty(lastHappinessFactors))
        {
            happinessFactorsText.text = lastHappinessFactors;
        }
    }
}
