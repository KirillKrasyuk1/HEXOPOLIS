using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// Управляет выбором префаба здания и его размещением на гексах по клику.
/// </summary>
public class BuildManager : MonoBehaviour
{
    /// <summary>Префабы зданий, доступные для строительства.</summary>
    public GameObject[] buildingPrefabs;

    /// <summary>Смещение здания по Y над поверхностью гекса (0 — здания без встроенной земли).</summary>
    public float buildingYOffset = 0f;

    /// <summary>Индекс выбранного здания в массиве. -1 — ничего не выбрано.</summary>
    private int selectedBuildingIndex = -1;

    /// <summary>Слой гексов для рейкаста (чтобы не попадать в UI и другие объекты).</summary>
    public LayerMask hexLayer;

    /// <summary>
    /// Запоминает выбранное здание по индексу в массиве префабов.
    /// </summary>
    /// <param name="index">Индекс префаба в buildingPrefabs.</param>
    public void SelectBuilding(int index)
    {
        if (buildingPrefabs == null || index < 0 || index >= buildingPrefabs.Length)
        {
            Debug.LogWarning($"BuildManager: индекс {index} вне диапазона массива префабов.");
            return;
        }

        if (buildingPrefabs[index] == null)
        {
            Debug.LogWarning($"BuildManager: префаб с индексом {index} не назначен.");
            return;
        }

        selectedBuildingIndex = index;
        Debug.Log($"Выбрано здание: {buildingPrefabs[index].name}");
    }

    /// <summary>
    /// Сбрасывает текущий выбор здания.
    /// </summary>
    public void DeselectBuilding()
    {
        selectedBuildingIndex = -1;
        Debug.Log("Выбор здания отменён");
    }

    private void Update()
    {
        // Закрытие панели здания по Escape
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame &&
            BuildingPanelUI.Instance != null)
        {
            BuildingPanelUI.Instance.Hide();
        }

        // Отмена выбора здания: Escape или ПКМ
        if (selectedBuildingIndex >= 0)
        {
            bool escapePressed = Keyboard.current != null &&
                                Keyboard.current.escapeKey.wasPressedThisFrame;
            bool rightClickPressed = Mouse.current != null &&
                                    Mouse.current.rightButton.wasPressedThisFrame;

            if (escapePressed || rightClickPressed)
            {
                DeselectBuilding();
                return;
            }
        }

        // Мышь может быть недоступна (например, только геймпад)
        if (Mouse.current == null)
        {
            return;
        }

        // Клик ЛКМ через Input System
        if (!Mouse.current.leftButton.wasPressedThisFrame)
        {
            return;
        }

        Debug.Log("Клик мыши зафиксирован в BuildManager");

        // Блокируем только клики по UI (Canvas/Graphic), не по гексам через PhysicsRaycaster
        if (IsPointerOverUI())
        {
            Debug.Log("Клик по UI — взаимодействие с гексами пропущено");
            return;
        }

        // Не закрываем панель заранее: иначе ломается логика клика по гексу.
        // Панель скрывается ниже при клике по пустому гексу.

        if (Camera.main == null)
        {
            return;
        }

        // Луч из камеры через позицию курсора
        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePosition);

        // Если hexLayer в инспекторе = Nothing (0), маска блокирует ВСЕ попадания.
        // Тогда берём слой Hexagon по имени или все слои.
        int layerMask = hexLayer.value;
        if (layerMask == 0)
        {
            int hexagonLayer = LayerMask.NameToLayer("Hexagon");
            layerMask = hexagonLayer >= 0 ? (1 << hexagonLayer) : ~0;
            Debug.LogWarning("BuildManager: hexLayer не задан в инспекторе, используем запасную маску.");
        }

        Physics.Raycast(ray, out RaycastHit hitInfo, 500f, layerMask);

        if (hitInfo.collider != null)
        {
            Debug.Log("Рейкаст попал в: " + hitInfo.collider.gameObject.name);
        }
        else
        {
            Debug.Log("Рейкаст ни во что не попал");
            return;
        }

        // HexTile часто на корне, а коллайдер — на дочернем меше
        HexTile hexTile = hitInfo.collider.GetComponent<HexTile>();
        if (hexTile == null)
        {
            hexTile = hitInfo.collider.GetComponentInParent<HexTile>();
        }

        if (hexTile == null)
        {
            Debug.Log("Попадание есть, но HexTile не найден на объекте/родителях: " + hitInfo.collider.gameObject.name);
            return;
        }

        // Режим строительства: есть выбранный префаб и гекс свободен
        if (selectedBuildingIndex >= 0 && hexTile.buildingOnTile == null)
        {
            GameObject prefab = buildingPrefabs[selectedBuildingIndex];
            if (prefab == null)
            {
                Debug.LogWarning("BuildManager: выбранный префаб отсутствует.");
                DeselectBuilding();
                return;
            }

            // Берём Building с префаба, чтобы проверить местность и стоимость до инстанцирования
            Building buildingComp = buildingPrefabs[selectedBuildingIndex].GetComponent<Building>();
            if (buildingComp != null && !buildingComp.CanPlaceOnTile(hexTile))
            {
                Debug.LogWarning(
                    $"Нельзя построить «{buildingComp.buildingName}» на {hexTile.tileType} " +
                    $"(нужен {buildingComp.requiredTileType}).");
                return;
            }

            if (buildingComp == null)
            {
                Debug.LogError("Префаб без компонента Building");
                return;
            }

            // Проверяем ресурсы; если не хватает — не строим и не списываем
            if (!buildingComp.CanAfford())
            {
                Debug.Log("Недостаточно ресурсов!");
                return;
            }

            // Списываем стоимость строительства
            buildingComp.SpendResources();

            // Скрываем визуал гекса, оставляя коллайдер для кликов
            foreach (Renderer renderer in hexTile.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            // Коллайдеры гекса оставляем включёнными, чтобы рейкаст продолжал находить HexTile
            foreach (Collider col in hexTile.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = true;
            }

            // Создаём здание в позиции гекса
            GameObject buildingObj = Instantiate(
                prefab,
                hexTile.transform.position,
                hexTile.transform.rotation);

            // Опциональный сдвиг по Y (по умолчанию 0)
            if (buildingYOffset != 0f)
            {
                buildingObj.transform.position += new Vector3(0f, buildingYOffset, 0f);
            }

            Building building = buildingObj.GetComponent<Building>();
            if (building == null)
            {
                building = buildingObj.GetComponentInChildren<Building>();
            }

            if (building == null)
            {
                Debug.LogError($"BuildManager: у префаба «{prefab.name}» нет компонента Building.");
                Destroy(buildingObj);

                // Возвращаем визуал гекса, если здание создать не удалось
                foreach (Renderer renderer in hexTile.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.enabled = true;
                }
                return;
            }

            // Запускаем строительство и связываем здание с гексом
            building.StartConstruction(hexTile);
            building.occupiedTile = hexTile;
            building.gameObject.SetActive(true);
            hexTile.buildingOnTile = building;

            // Сбрасываем выбор после размещения
            DeselectBuilding();
        }
        // Режим взаимодействия: ничего не выбрано для строительства
        else if (selectedBuildingIndex == -1)
        {
            // Клик по пустому гексу — закрываем панель, если открыта
            if (hexTile.buildingOnTile == null)
            {
                if (BuildingPanelUI.Instance != null)
                {
                    BuildingPanelUI.Instance.Hide();
                }
            }
            else
            {
                // Клик по зданию — ускорение/производство и показ панели
                Building building = hexTile.buildingOnTile;
                building.OnClick();

                if (building.isBuilt && BuildingPanelUI.Instance != null)
                {
                    BuildingPanelUI.Instance.Show(building);
                }
            }
        }
    }

    /// <summary>
    /// True, если курсор над UI (кнопки, панели).
    /// Игнорирует попадания PhysicsRaycaster по гексам — иначе IsPointerOverGameObject
    /// всегда true при клике по миру.
    /// </summary>
    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null || Mouse.current == null)
        {
            return false;
        }

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = Mouse.current.position.ReadValue()
        };

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);

        for (int i = 0; i < results.Count; i++)
        {
            // Только GraphicRaycaster (Canvas UI), не PhysicsRaycaster по гексам
            if (results[i].module is GraphicRaycaster)
            {
                return true;
            }
        }

        return false;
    }
}
