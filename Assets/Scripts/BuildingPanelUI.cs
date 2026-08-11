using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// UI-панель информации о выбранном здании: работник, производство, улучшение.
/// Ссылки на элементы панели задаются перетаскиванием в инспекторе.
/// </summary>
public class BuildingPanelUI : MonoBehaviour
{
    /// <summary>Глобальный доступ к панели здания.</summary>
    public static BuildingPanelUI Instance;

    [Header("Панель")]
    /// <summary>Корневой объект панели (включается/выключается).</summary>
    public GameObject panel;

    /// <summary>Смещение панели относительно здания в экранных/локальных координатах Canvas (по умолчанию выше здания).</summary>
    public Vector2 offset = new Vector2(0f, 150f);

    [Header("Тексты")]
    /// <summary>Название здания.</summary>
    public TextMeshProUGUI titleText;

    /// <summary>Уровень здания.</summary>
    public TextMeshProUGUI levelText;

    /// <summary>Информация о производстве.</summary>
    public TextMeshProUGUI productionText;

    /// <summary>Статус работника.</summary>
    public TextMeshProUGUI workerText;

    [Header("Кнопки")]
    /// <summary>Нанять работника.</summary>
    public Button hireButton;

    /// <summary>Уволить работника.</summary>
    public Button fireButton;

    /// <summary>Улучшить здание.</summary>
    public Button upgradeButton;

    /// <summary>Закрыть панель.</summary>
    public Button closeButton;

    [Header("Текущее здание")]
    /// <summary>Здание, для которого открыта панель (null — панель скрыта).</summary>
    public Building currentBuilding;

    /// <summary>CanvasGroup панели — управляет блокировкой UI-лучей.</summary>
    private CanvasGroup canvasGroup;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Берём CanvasGroup для включения/выключения blocksRaycasts
        if (panel != null)
        {
            canvasGroup = panel.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = panel.AddComponent<CanvasGroup>();
            }

            // Панель изначально выключена и не перехватывает клики
            canvasGroup.blocksRaycasts = false;
            panel.SetActive(false);
        }
    }

    private void Start()
    {
        // Подписываем кнопки на обработчики
        if (hireButton != null)
        {
            hireButton.onClick.AddListener(OnHire);
        }

        if (fireButton != null)
        {
            fireButton.onClick.AddListener(OnFire);
        }

        if (upgradeButton != null)
        {
            upgradeButton.onClick.AddListener(OnUpgrade);
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Hide);
        }

        // На всякий случай ещё раз скрываем панель после подписки кнопок
        Hide();
    }

    /// <summary>
    /// Показывает панель для указанного здания рядом с ним на экране.
    /// </summary>
    public void Show(Building building)
    {
        currentBuilding = building;

        // Ставим панель над зданием в экранных координатах
        if (building != null)
        {
            PositionPanel(building.transform.position);
        }

        UpdateUI();

        if (panel != null)
        {
            // Разрешаем клики по кнопкам панели
            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = true;
            }

            panel.SetActive(true);
        }
    }

    /// <summary>
    /// Скрывает панель и сбрасывает выбранное здание.
    /// </summary>
    public void Hide()
    {
        if (panel != null)
        {
            // Отключаем перехват лучей, чтобы клики проходили «сквозь» скрытую панель
            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
            }

            panel.SetActive(false);
        }

        currentBuilding = null;
    }

    /// <summary>
    /// Позиционирует панель над мировой точкой здания (с учётом offset).
    /// Предполагается, что якоря панели по центру.
    /// </summary>
    /// <param name="worldPos">Мировая позиция здания.</param>
    private void PositionPanel(Vector3 worldPos)
    {
        if (panel == null || Camera.main == null)
        {
            return;
        }

        // Мир → экран
        Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos);

        // Родительский Canvas в локальных координатах
        Canvas canvas = panel.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            return;
        }

        RectTransform canvasRect = canvas.transform as RectTransform;
        if (canvasRect == null)
        {
            return;
        }

        // Камера Canvas: для Overlay — null, для Camera/World — worldCamera
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;

        // Экран → локальные координаты Canvas
        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            screenPos,
            uiCamera,
            out localPoint);

        RectTransform panelRect = panel.GetComponent<RectTransform>();
        if (panelRect == null)
        {
            return;
        }

        // Смещение вверх (или настраиваемый offset), чтобы панель была над зданием
        panelRect.anchoredPosition = localPoint + offset;
    }

    /// <summary>
    /// Обновляет тексты и доступность кнопок по данным currentBuilding.
    /// </summary>
    public void UpdateUI()
    {
        if (currentBuilding == null)
        {
            return;
        }

        if (titleText != null)
        {
            titleText.text = currentBuilding.buildingName;
        }

        if (levelText != null)
        {
            levelText.text = $"Уровень: {currentBuilding.level}";
        }

        if (productionText != null)
        {
            if (currentBuilding.isStorage)
            {
                productionText.text = "Склад: не производит ресурсы";
            }
            else
            {
                productionText.text =
                    $"Пассив: {currentBuilding.passiveProductionAmount}×раб./{currentBuilding.productionInterval}с, " +
                    $"клик: {currentBuilding.clickProductionAmount}";
            }
        }

        if (workerText != null)
        {
            // Текущие / максимум рабочих слотов
            workerText.text =
                $"Рабочие: {currentBuilding.CurrentWorkers}/{currentBuilding.maxWorkers}";
        }

        // Нанять: есть свободный слот и свободный житель
        if (hireButton != null)
        {
            bool hasFreeSlot = currentBuilding.CurrentWorkers < currentBuilding.maxWorkers;
            bool hasFreeCitizen = PopulationManager.Instance != null &&
                                  PopulationManager.Instance.freeWorkers > 0;
            hireButton.interactable = hasFreeSlot && hasFreeCitizen &&
                                      currentBuilding.NeedsWorkers() &&
                                      currentBuilding.isBuilt;
        }

        // Уволить: на здании есть хотя бы один рабочий
        if (fireButton != null)
        {
            fireButton.interactable = currentBuilding.CurrentWorkers > 0;
        }

        // Подпись кнопки улучшения со стоимостью (строка)
        if (upgradeButton != null)
        {
            TextMeshProUGUI upgradeLabel = upgradeButton.GetComponentInChildren<TextMeshProUGUI>();
            if (upgradeLabel != null)
            {
                upgradeLabel.text = $"Улучшить ({currentBuilding.GetUpgradeCostString()})";
            }

            upgradeButton.interactable = currentBuilding.CanUpgrade();
        }
    }

    /// <summary>
    /// Нанимает работника на текущее здание и обновляет панель.
    /// </summary>
    private void OnHire()
    {
        if (currentBuilding == null)
        {
            return;
        }

        currentBuilding.AssignWorker();
        UpdateUI();
    }

    /// <summary>
    /// Увольняет работника с текущего здания и обновляет панель.
    /// </summary>
    private void OnFire()
    {
        if (currentBuilding == null)
        {
            return;
        }

        currentBuilding.RemoveWorker();
        UpdateUI();
    }

    /// <summary>
    /// Пытается улучшить текущее здание.
    /// </summary>
    private void OnUpgrade()
    {
        if (currentBuilding == null)
        {
            return;
        }

        currentBuilding.Upgrade();
        UpdateUI();
    }
}
