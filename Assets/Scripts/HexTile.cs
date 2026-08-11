using UnityEngine;

/// <summary>
/// Типы гексагональных клеток. Значения 0–5 совпадают с mapData в GridManager;
/// остальные соответствуют префабам из папки Prefabs.
/// </summary>
public enum TileType
{
    Grass = 0,          // Трава (HexGrass)
    Forest = 1,         // Лес (HexForest)
    Stone = 2,          // Камень / гора (HexMountain)
    Farmland = 3,       // Ферма (HexFarm)
    Plains = 4,         // Пустошь (HexDirt)
    Water = 5,          // Вода (HexWater)
    Hill,               // Холм (HexHill)
    Mountain,           // Гора (HexMountain) — отдельный тип префаба
    SnowMountain,       // Снежная гора (HexSnowMountain)
    Logs,               // Брёвна / вырубка (HexLogs)
    Bridge,             // Мост (HexBridge)
    House,              // Дом (HexHouse)
    Village,            // Деревня (HexVillage)
    Castle,             // Замок (HexCastle)
    Tower,              // Башня (HexTower)
    WizardTower,        // Башня мага (HexWizardTower)
    Forge,              // Кузница (HexForge)
    Mill,               // Мельница (HexMill)
    Market,             // Рынок (HexMarket)
    Mine,               // Шахта (HexMine)
    Dock,               // Причал (HexDock)
    Sheep,              // Овчарня (HexSheep)
    Archery,            // Стрельбище (HexArchery)
    MountainHouse       // Дом в горах (HexMountainHouse)
}

/// <summary>
/// Компонент гексагональной клетки. Хранит координаты на сетке и тип местности.
/// </summary>
public class HexTile : MonoBehaviour
{
    /// <summary>
    /// Тип клетки (местность или постройка). По умолчанию — трава.
    /// Задаётся в инспекторе или скриптом при генерации сетки.
    /// </summary>
    [SerializeField]
    public TileType tileType = TileType.Grass;

    /// <summary>
    /// Номер строки на сетке (ряд вдоль оси Z). Заполняется GridManager при создании.
    /// </summary>
    public int row;

    /// <summary>
    /// Номер столбца на сетке (вдоль оси X). Заполняется GridManager при создании.
    /// </summary>
    public int col;

    /// <summary>
    /// Здание, стоящее на этом гексе. null — клетка свободна.
    /// </summary>
    public Building buildingOnTile = null;
}
