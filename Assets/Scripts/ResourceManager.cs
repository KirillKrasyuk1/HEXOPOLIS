using UnityEngine;
using TMPro;

/// <summary>
/// Управляет ресурсами игрока (дерево, камень, еда, золото), лимитами склада и UI.
/// Доступен глобально через синглтон Instance.
/// </summary>
public class ResourceManager : MonoBehaviour
{
    /// <summary>Глобальный доступ к менеджеру ресурсов.</summary>
    public static ResourceManager Instance;

    [Header("Лимиты склада (базовые, растут от складов)")]
    /// <summary>Максимум дерева на складе.</summary>
    public static int storageLimitWood = 100;

    /// <summary>Максимум камня на складе.</summary>
    public static int storageLimitStone = 100;

    /// <summary>Максимум еды на складе.</summary>
    public static int storageLimitFood = 100;

    /// <summary>Максимум золота на складе.</summary>
    public static int storageLimitGold = 100;

    [Header("Ресурсы")]
    /// <summary>Дерево. Начальное значение по дизайну.</summary>
    public int wood = 50;

    /// <summary>Камень. Начальное значение по дизайну.</summary>
    public int stone = 50;

    /// <summary>Еда. Начальное значение по дизайну.</summary>
    public int food = 50;

    /// <summary>Золото. Начальное значение по дизайну.</summary>
    public int gold = 0;

    [Header("UI (TextMeshPro)")]
    /// <summary>Текст дерева, формат «Дерево: 50/100» или «50/100».</summary>
    public TextMeshProUGUI woodText;

    /// <summary>Текст камня.</summary>
    public TextMeshProUGUI stoneText;

    /// <summary>Текст еды.</summary>
    public TextMeshProUGUI foodText;

    /// <summary>Текст золота.</summary>
    public TextMeshProUGUI goldText;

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

    /// <summary>
    /// Увеличивает лимиты склада (вызывается при постройке склада).
    /// </summary>
    public static void IncreaseLimits(int woodBonus, int stoneBonus, int foodBonus, int goldBonus)
    {
        storageLimitWood += woodBonus;
        storageLimitStone += stoneBonus;
        storageLimitFood += foodBonus;
        storageLimitGold += goldBonus;

        if (Instance != null)
        {
            Instance.UpdateUI();
        }

        Debug.Log(
            $"Лимиты склада увеличены. Дерево:{storageLimitWood}, Камень:{storageLimitStone}, " +
            $"Еда:{storageLimitFood}, Золото:{storageLimitGold}");
    }

    /// <summary>
    /// Уменьшает лимиты склада (при сносе склада). Запасы обрезаются под новый лимит.
    /// </summary>
    public static void RemoveLimits(int woodBonus, int stoneBonus, int foodBonus, int goldBonus)
    {
        storageLimitWood = Mathf.Max(0, storageLimitWood - woodBonus);
        storageLimitStone = Mathf.Max(0, storageLimitStone - stoneBonus);
        storageLimitFood = Mathf.Max(0, storageLimitFood - foodBonus);
        storageLimitGold = Mathf.Max(0, storageLimitGold - goldBonus);

        if (Instance != null)
        {
            // Обрезаем запасы, если они выше новых лимитов
            Instance.wood = Mathf.Min(Instance.wood, storageLimitWood);
            Instance.stone = Mathf.Min(Instance.stone, storageLimitStone);
            Instance.food = Mathf.Min(Instance.food, storageLimitFood);
            Instance.gold = Mathf.Min(Instance.gold, storageLimitGold);
            Instance.UpdateUI();
        }
    }

    /// <summary>
    /// Возвращает лимит склада для указанного типа ресурса.
    /// </summary>
    public static int GetStorageLimit(string resourceType)
    {
        switch (resourceType)
        {
            case "Wood":  return storageLimitWood;
            case "Stone": return storageLimitStone;
            case "Food":  return storageLimitFood;
            case "Gold":  return storageLimitGold;
            default:      return int.MaxValue;
        }
    }

    /// <summary>
    /// Добавляет amount к ресурсу. Не уходит ниже 0 и не превышает лимит склада.
    /// </summary>
    public static void AddResource(string resourceType, int amount)
    {
        if (Instance == null)
        {
            Debug.LogError("ResourceManager: Instance не найден. Добавьте ResourceManager на сцену.");
            return;
        }

        if (resourceType != "Wood" && resourceType != "Stone" && resourceType != "Food" && resourceType != "Gold")
        {
            Debug.LogWarning($"ResourceManager: неизвестный тип ресурса «{resourceType}».");
            return;
        }

        int current = GetResource(resourceType);
        int limit = GetStorageLimit(resourceType);
        int newValue = current + amount;

        if (newValue < 0)
        {
            Debug.LogWarning(
                $"ResourceManager: попытка уменьшить «{resourceType}» ниже нуля " +
                $"(было {current}, изменение {amount}). Установлено 0.");
            newValue = 0;
        }
        else if (newValue > limit)
        {
            Debug.LogWarning(
                $"ResourceManager: склад «{resourceType}» переполнен " +
                $"(попытка {newValue}, лимит {limit}). Обрезано до лимита.");
            newValue = limit;
        }

        switch (resourceType)
        {
            case "Wood":  Instance.wood = newValue; break;
            case "Stone": Instance.stone = newValue; break;
            case "Food":  Instance.food = newValue; break;
            case "Gold":  Instance.gold = newValue; break;
        }

        Instance.UpdateUI();
    }

    /// <summary>
    /// Пытается вычесть amount из ресурса. true — успешно списано.
    /// </summary>
    public static bool ConsumeResource(string resourceType, int amount)
    {
        if (Instance == null)
        {
            Debug.LogError("ResourceManager: Instance не найден. Добавьте ResourceManager на сцену.");
            return false;
        }

        if (amount <= 0)
        {
            return true;
        }

        if (!CanAfford(resourceType, amount))
        {
            return false;
        }

        AddResource(resourceType, -amount);
        return true;
    }

    /// <summary>
    /// Проверяет, хватает ли ресурса на amount единиц.
    /// </summary>
    public static bool CanAfford(string resourceType, int amount)
    {
        if (Instance == null)
        {
            Debug.LogError("ResourceManager: Instance не найден. Добавьте ResourceManager на сцену.");
            return false;
        }

        switch (resourceType)
        {
            case "Wood":  return Instance.wood >= amount;
            case "Stone": return Instance.stone >= amount;
            case "Food":  return Instance.food >= amount;
            case "Gold":  return Instance.gold >= amount;
            default:
                Debug.LogWarning($"ResourceManager: неизвестный тип ресурса «{resourceType}».");
                return false;
        }
    }

    /// <summary>
    /// Списывает amount единиц ресурса (не ниже нуля) и обновляет UI.
    /// </summary>
    public static void RemoveResource(string resourceType, int amount)
    {
        if (Instance == null)
        {
            Debug.LogError("ResourceManager: Instance не найден. Добавьте ResourceManager на сцену.");
            return;
        }

        if (amount <= 0)
        {
            return;
        }

        switch (resourceType)
        {
            case "Wood":
                Instance.wood = Mathf.Max(0, Instance.wood - amount);
                break;
            case "Stone":
                Instance.stone = Mathf.Max(0, Instance.stone - amount);
                break;
            case "Food":
                Instance.food = Mathf.Max(0, Instance.food - amount);
                break;
            case "Gold":
                Instance.gold = Mathf.Max(0, Instance.gold - amount);
                break;
            default:
                Debug.LogWarning($"ResourceManager: неизвестный тип ресурса «{resourceType}».");
                return;
        }

        Instance.UpdateUI();
    }

    /// <summary>
    /// Возвращает текущее количество указанного ресурса.
    /// </summary>
    public static int GetResource(string resourceType)
    {
        if (Instance == null)
        {
            return 0;
        }

        switch (resourceType)
        {
            case "Wood":  return Instance.wood;
            case "Stone": return Instance.stone;
            case "Food":  return Instance.food;
            case "Gold":  return Instance.gold;
            default:      return 0;
        }
    }

    /// <summary>
    /// Обновляет UI: текущее количество и лимит склада (например, «50/100»).
    /// </summary>
    public void UpdateUI()
    {
        if (woodText != null)
        {
            woodText.text = $"{wood}/{storageLimitWood}";
        }

        if (stoneText != null)
        {
            stoneText.text = $"{stone}/{storageLimitStone}";
        }

        if (foodText != null)
        {
            foodText.text = $"{food}/{storageLimitFood}";
        }

        if (goldText != null)
        {
            goldText.text = $"{gold}/{storageLimitGold}";
        }
    }
}
