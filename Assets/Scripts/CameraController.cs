using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Управление ортографической камерой: панорама по плоскости XZ
/// мышью (ПКМ), клавиатурой (WASD/стрелки) и одним пальцем на тачскрине,
/// плюс приближение/отдаление колёсиком и щипком двумя пальцами.
/// Камера не вращается — только сдвигается в пределах границ карты.
/// </summary>
public class CameraController : MonoBehaviour
{
    [Header("Скорость и чувствительность")]
    /// <summary>Скорость движения с клавиатуры (единиц в секунду).</summary>
    public float keyboardSpeed = 10f;

    /// <summary>Чувствительность перетаскивания мышью (ПКМ).</summary>
    public float mouseSensitivity = 0.05f;

    /// <summary>Чувствительность свайпа одним пальцем.</summary>
    public float touchSensitivity = 0.05f;

    [Header("Зум")]
    /// <summary>Скорость зума (колёсико и щипок).</summary>
    public float zoomSpeed = 5f;

    /// <summary>Минимальный размер ортографической камеры (максимальное приближение).</summary>
    public float minZoom = 3f;

    /// <summary>Максимальный размер ортографической камеры (максимальное отдаление).</summary>
    public float maxZoom = 12f;

    [Header("Границы карты (XZ)")]
    /// <summary>Если true — границы берутся из GridManager на сцене.</summary>
    public bool useGridManagerBounds = true;

    /// <summary>Запас вокруг сетки при авторасчёте границ.</summary>
    public float boundsPadding = 2f;

    public float minX = -5f;
    public float maxX = 15f;
    public float minZ = -5f;
    public float maxZ = 15f;

    [Header("Ссылки")]
    /// <summary>Опционально: менеджер сетки для расчёта границ.</summary>
    public GridManager gridManager;

    /// <summary>Последняя позиция курсора/пальца для дельты перетаскивания.</summary>
    private Vector2 lastPointerPosition;

    /// <summary>Идёт ли сейчас перетаскивание мышью или пальцем.</summary>
    private bool isDragging;

    /// <summary>Ортографическая камера на этом объекте (или дочернем).</summary>
    private Camera cam;

    /// <summary>Расстояние между двумя пальцами в предыдущем кадре (для pinch-зума).</summary>
    private float previousTouchDistance = 0f;

    /// <summary>Были ли активны два касания в прошлом кадре.</summary>
    private bool hadTwoTouchesLastFrame;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam == null)
        {
            cam = GetComponentInChildren<Camera>();
        }

        if (cam == null)
        {
            Debug.LogError("CameraController: на объекте нет Camera — зум недоступен.");
        }
    }

    private void Start()
    {
        if (useGridManagerBounds)
        {
            RecalculateBoundsFromGrid();
        }

        // Сразу ограничиваем текущий размер камеры заданным диапазоном
        if (cam != null && cam.orthographic)
        {
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
        }
    }

    private void Update()
    {
        HandleKeyboardMovement();
        HandleMouseDrag();
        HandleTouchDrag();
        HandleZoom();
        ClampPosition();
    }

    /// <summary>
    /// Считает границы камеры по размеру гекс-сетки (плоскость XZ).
    /// </summary>
    public void RecalculateBoundsFromGrid()
    {
        if (gridManager == null)
        {
            gridManager = FindFirstObjectByType<GridManager>();
        }

        if (gridManager == null)
        {
            Debug.LogWarning("CameraController: GridManager не найден, используются ручные границы.");
            return;
        }

        // Крайние центры гексов с учётом офсета нечётных рядов
        float gridMaxX = (gridManager.gridWidth - 1) * gridManager.stepX + gridManager.rowOffsetX;
        float gridMaxZ = (gridManager.gridHeight - 1) * gridManager.stepZ;

        minX = -boundsPadding;
        maxX = gridMaxX + boundsPadding;
        minZ = -boundsPadding;
        maxZ = gridMaxZ + boundsPadding;
    }

    /// <summary>
    /// Зум: колёсико мыши и щипок двумя пальцами на тачскрине.
    /// </summary>
    private void HandleZoom()
    {
        if (cam == null || !cam.orthographic)
        {
            return;
        }

        // --- Колёсико мыши ---
        float scroll = Mouse.current?.scroll?.ReadValue().y ?? 0f;
        if (scroll != 0f)
        {
            // Положительный scroll — приближение (уменьшаем orthographicSize)
            cam.orthographicSize -= scroll * zoomSpeed * Time.deltaTime;
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
        }

        // --- Pinch-зум двумя пальцами ---
        if (Touchscreen.current == null)
        {
            hadTwoTouchesLastFrame = false;
            previousTouchDistance = 0f;
            return;
        }

        int touchCount = Touchscreen.current.touches.Count;
        // Считаем только реально нажатые касания
        int pressedCount = 0;
        for (int i = 0; i < touchCount; i++)
        {
            if (Touchscreen.current.touches[i].press.isPressed)
            {
                pressedCount++;
            }
        }

        if (pressedCount >= 2)
        {
            Vector2 touch0 = Touchscreen.current.touches[0].position.ReadValue();
            Vector2 touch1 = Touchscreen.current.touches[1].position.ReadValue();
            float currentDistance = Vector2.Distance(touch0, touch1);

            if (hadTwoTouchesLastFrame && previousTouchDistance > 0.01f)
            {
                // Разница расстояний: пальцы раздвинули → отдаление, свели → приближение
                float deltaDistance = currentDistance - previousTouchDistance;
                if (Mathf.Abs(deltaDistance) > 0.01f)
                {
                    // Нормируем на пиксели экрана, чтобы чувствительность была стабильнее
                    cam.orthographicSize -= deltaDistance * zoomSpeed * Time.deltaTime;
                    cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
                }
            }

            previousTouchDistance = currentDistance;
            hadTwoTouchesLastFrame = true;

            // Два пальца — не считаем это панорамой одним пальцем
            isDragging = false;
        }
        else
        {
            hadTwoTouchesLastFrame = false;
            previousTouchDistance = 0f;
        }
    }

    /// <summary>
    /// Движение WASD / стрелками по плоскости XZ.
    /// </summary>
    private void HandleKeyboardMovement()
    {
        if (Keyboard.current == null)
        {
            return;
        }

        Vector3 move = Vector3.zero;

        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
        {
            move.z += 1f;
        }

        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
        {
            move.z -= 1f;
        }

        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
        {
            move.x -= 1f;
        }

        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
        {
            move.x += 1f;
        }

        if (move.sqrMagnitude > 0f)
        {
            move.Normalize();
            transform.position += move * keyboardSpeed * Time.deltaTime;
        }
    }

    /// <summary>
    /// ПКМ + перетаскивание: сдвиг камеры по XZ.
    /// Инверсия по экрану: тянем карту «как рукой».
    /// </summary>
    private void HandleMouseDrag()
    {
        if (Mouse.current == null)
        {
            return;
        }

        // Начало перетаскивания
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            isDragging = true;
            lastPointerPosition = Mouse.current.position.ReadValue();
            return;
        }

        if (Mouse.current.rightButton.wasReleasedThisFrame)
        {
            isDragging = false;
            return;
        }

        if (!isDragging || !Mouse.current.rightButton.isPressed)
        {
            return;
        }

        Vector2 current = Mouse.current.position.ReadValue();
        Vector2 delta = current - lastPointerPosition;
        lastPointerPosition = current;

        // Экранный Y → мировой Z; инверсия, чтобы карта следовала за курсором
        Vector3 offset = new Vector3(-delta.x, 0f, -delta.y) * mouseSensitivity;
        transform.position += offset;
    }

    /// <summary>
    /// Один палец: свайп двигает камеру по XZ (как ПКМ).
    /// При двух касаниях панорама отключается (там работает pinch-зум).
    /// </summary>
    private void HandleTouchDrag()
    {
        if (Touchscreen.current == null)
        {
            return;
        }

        // Щипок двумя пальцами обрабатывается в HandleZoom
        int pressedCount = 0;
        for (int i = 0; i < Touchscreen.current.touches.Count; i++)
        {
            if (Touchscreen.current.touches[i].press.isPressed)
            {
                pressedCount++;
            }
        }

        if (pressedCount >= 2)
        {
            isDragging = false;
            return;
        }

        // Берём первое касание
        UnityEngine.InputSystem.Controls.TouchControl touch = Touchscreen.current.primaryTouch;
        if (!touch.press.isPressed)
        {
            return;
        }

        // Не мешаем, если одновременно тянем мышью
        if (Mouse.current != null && Mouse.current.rightButton.isPressed)
        {
            return;
        }

        Vector2 current = touch.position.ReadValue();

        if (touch.press.wasPressedThisFrame)
        {
            lastPointerPosition = current;
            isDragging = true;
            return;
        }

        if (!isDragging)
        {
            return;
        }

        Vector2 delta = current - lastPointerPosition;
        lastPointerPosition = current;

        Vector3 offset = new Vector3(-delta.x, 0f, -delta.y) * touchSensitivity;
        transform.position += offset;
    }

    /// <summary>
    /// Ограничивает позицию камеры прямоугольником min/max по X и Z.
    /// Высота Y и поворот не меняются.
    /// </summary>
    private void ClampPosition()
    {
        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x, minX, maxX);
        pos.z = Mathf.Clamp(pos.z, minZ, maxZ);
        transform.position = pos;
    }
}
