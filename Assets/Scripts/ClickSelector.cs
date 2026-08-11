using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Обрабатывает клики мыши и выбирает гекс под курсором через луч из камеры.
/// Использует новый Input System.
/// </summary>
public class ClickSelector : MonoBehaviour
{
    private void Update()
    {
        // Если мышь недоступна — выходим
        if (Mouse.current == null)
        {
            return;
        }

        // Проверяем нажатие левой кнопки мыши в этом кадре (Input System)
        if (!Mouse.current.leftButton.wasPressedThisFrame)
        {
            return;
        }

        // Позиция курсора в экранных координатах из Input System
        Vector2 mousePosition = Mouse.current.position.ReadValue();

        // Строим луч из основной камеры через позицию курсора на экране
        Ray ray = Camera.main.ScreenPointToRay(mousePosition);

        // Пускаем луч на дистанцию 100 единиц и проверяем попадание
        if (!Physics.Raycast(ray, out RaycastHit hitInfo, 100f))
        {
            return;
        }

        // Пытаемся получить HexTile у объекта, в который попал луч
        HexTile tile = hitInfo.collider.GetComponent<HexTile>();
        if (tile == null)
        {
            return;
        }

        Debug.Log($"Кликнут гекс: ({tile.row}, {tile.col}) тип {tile.tileType}");
    }
}
