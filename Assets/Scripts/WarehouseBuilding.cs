using UnityEngine;

/// <summary>
/// Склад: стартовые бонусы лимитов применяются в Building.FinishConstruction,
/// повторное увеличение лимитов — в Building.Upgrade при isStorage == true.
/// На префабе склада можно использовать этот компонент или обычный Building с isStorage.
/// </summary>
public class WarehouseBuilding : Building
{
    // Логика улучшений склада перенесена в Building.Upgrade (IncreaseLimits по storage*).
}
