using System.Text.Json;

namespace BattleCity;

// Данные отделены от окна: правила игры можно проверять без графики.
public enum Direction { Up, Right, Down, Left }
public enum BonusKind { Life, Freeze, Shield }

public sealed class GameConfig
{
    public int Stage { get; set; } = 2;
    public int TileSize { get; set; } = 32;
    public int StartingLives { get; set; } = 3;
    public float PlayerSpeed { get; set; } = 112;
    public float EnemySpeed { get; set; } = 65;
    public float BulletSpeed { get; set; } = 280;
    public float PlayerFireDelay { get; set; } = 0.32f;
    public float EnemyFireDelay { get; set; } = 1.6f;
    public float SpawnDelay { get; set; } = 2.2f;
    public int MaxEnemies { get; set; } = 4;
    public int BasicScore { get; set; } = 100;
    public int ArmoredScore { get; set; } = 250;
    public float BonusChance { get; set; } = 0.30f;
    public float BonusLifetime { get; set; } = 15;
    public float BonusInterval { get; set; } = 22;
    public float FreezeSeconds { get; set; } = 7;
    public float ShieldSeconds { get; set; } = 10;
    public float RespawnShieldSeconds { get; set; } = 2;
    public int CoopExtraEnemies { get; set; } = 6;
    public int CoopExtraArmored { get; set; } = 3;
    public int CoopExtraActive { get; set; } = 2;
    public float CoopSpeedMultiplier { get; set; } = 1.12f;
    public string[] Creators { get; set; } = ["Учебный проект Battle City", "Укажите свои имена в data/game.json"];
    public List<LevelConfig> Levels { get; set; } = [];
}

public sealed class LevelConfig
{
    public string Name { get; set; } = "Уровень";
    public string Map { get; set; } = "01.txt";
    public int Enemies { get; set; } = 10;
    public int Armored { get; set; } = 2;
    public float SpeedMultiplier { get; set; } = 1;
}

public sealed class PlayerSettings
{
    public string Name { get; set; } = "Игрок";
    public int Color { get; set; }
    public string Up { get; set; } = "W";
    public string Down { get; set; } = "S";
    public string Left { get; set; } = "A";
    public string Right { get; set; } = "D";
    public string Fire { get; set; } = "Space";
    public string[] Keys() => [Up, Down, Left, Right, Fire];
    public void SetKey(int index, string key)
    {
        switch (index)
        {
            case 0: Up = key; break;
            case 1: Down = key; break;
            case 2: Left = key; break;
            case 3: Right = key; break;
            case 4: Fire = key; break;
        }
    }
}

public sealed class UserSettings
{
    public PlayerSettings[] Players { get; set; } =
    [
        new() { Name = "Игрок 1", Color = 0 },
        new() { Name = "Игрок 2", Color = 1, Up = "Up", Down = "Down", Left = "Left", Right = "Right", Fire = "RControl" }
    ];
}

public sealed class Tank
{
    public float X, Y;
    public Direction Facing = Direction.Up;
    public int PlayerIndex = -1; // -1 означает врага.
    public int Health = 1;
    public bool Armored;
    public float FireCooldown, ThinkTime, Invulnerable;
    public bool IsPlayer => PlayerIndex >= 0;
}

public sealed class Bullet
{
    public float X, Y;
    public Direction Facing;
    public int Owner = -1;
}

public sealed class Bonus
{
    public float X, Y, Remaining;
    public BonusKind Kind;
}

public sealed class PlayerProgress
{
    public int Lives;
    public int Score;
    public int BasicKills;
    public int ArmoredKills;
    public int LevelBasicKills;
    public int LevelArmoredKills;
}

public readonly record struct PlayerInput(Direction? Move, bool Fire);

public static class DataFiles
{
    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    public static string Root => Path.Combine(AppContext.BaseDirectory, "data");
    public static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions)
        ?? throw new InvalidDataException("Пустой файл: " + path);
    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, JsonOptions));
        File.Move(temporary, path, true);
    }
}
