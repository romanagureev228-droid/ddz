namespace BattleCity;

// Здесь только правила игры. Рисование и клавиатура находятся в GameApp.cs.
public sealed class GameEngine
{
    public GameConfig Config { get; }
    public int PlayerCount { get; }
    public int LevelIndex { get; private set; }
    public char[,] Map { get; private set; } = new char[0, 0];
    public int Rows => Map.GetLength(0);
    public int Columns => Map.GetLength(1);
    public int TileSize => Config.TileSize;
    public float TankSize => TileSize * 0.75f;
    public List<Tank> Tanks { get; } = [];
    public List<Bullet> Bullets { get; } = [];
    public List<Bonus> Bonuses { get; } = [];
    public PlayerProgress[] Progress { get; }
    public int EnemiesToSpawn => enemyQueue.Count;
    public int EnemiesAlive => Tanks.Count(tank => !tank.IsPlayer);
    public int RemainingEnemies => EnemiesToSpawn + EnemiesAlive;
    public bool BaseAlive { get; private set; }
    public bool LevelFinished { get; private set; }
    public bool Won { get; private set; }
    public float FreezeRemaining { get; private set; }
    public float ShieldRemaining { get; private set; }
    public float BaseX { get; private set; }
    public float BaseY { get; private set; }

    private readonly string dataRoot;
    private readonly Random random;
    private readonly Queue<bool> enemyQueue = new();
    private readonly (float X, float Y)[] playerSpawns;
    private readonly float[] respawnWait;

    public GameEngine(GameConfig config, string dataRoot, int playerCount, int? seed = null)
    {
        Config = config;
        this.dataRoot = dataRoot;
        PlayerCount = Math.Clamp(playerCount, 1, 2);
        random = seed.HasValue ? new Random(seed.Value) : new Random();
        Progress = Enumerable.Range(0, PlayerCount).Select(_ => new PlayerProgress()).ToArray();
        playerSpawns = new (float, float)[PlayerCount];
        respawnWait = new float[PlayerCount];
        ValidateConfig();
        StartCampaign();
    }

    public void StartCampaign()
    {
        for (int i = 0; i < PlayerCount; i++)
            Progress[i] = new PlayerProgress { Lives = Config.StartingLives };
        StartLevel(0);
    }

    public void StartLevel(int index)
    {
        if (index < 0 || index >= Config.Levels.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        LevelIndex = index;
        foreach (PlayerProgress player in Progress)
        {
            player.LevelBasicKills = 0;
            player.LevelArmoredKills = 0;
        }
        ResetLevel();
    }

    public void RestartLevel()
    {
        // Снимок начала уровня и восстановление будут добавлены в части 7.
    }

    public void NextLevel()
    {
        // Переход между уровнями будет добавлен вместе с кампанией в части 7.
    }

    public void Update(float dt, PlayerInput[] inputs)
    {
        if (LevelFinished || !float.IsFinite(dt) || dt <= 0)
            return;

        // Мелкие шаги не дают быстрому танку или пуле перескочить стену.
        float remaining = Math.Min(dt, 0.25f);
        while (remaining > 0 && !LevelFinished)
        {
            float step = Math.Min(remaining, 1f / 120);
            UpdateStep(step, inputs);
            remaining -= step;
        }
    }

    private void UpdateStep(float dt, PlayerInput[] inputs)
    {
        // Часть 3: игроки уже двигаются, но противников и стрельбы пока нет.
        foreach (Tank tank in Tanks)
        {
            if (!tank.IsPlayer) continue;
            PlayerInput input = tank.PlayerIndex < inputs.Length ? inputs[tank.PlayerIndex] : default;
            if (input.Move.HasValue)
                MoveTank(tank, input.Move.Value, Config.PlayerSpeed * dt);
        }
    }

    private void ResetLevel()
    {
        Tanks.Clear();
        Bullets.Clear();
        Bonuses.Clear();
        enemyQueue.Clear();
        Array.Clear(respawnWait);
        LevelFinished = false;
        Won = false;
        BaseAlive = true;
        FreezeRemaining = 0;
        ShieldRemaining = 0;
        ReadMap();

        LevelConfig level = Config.Levels[LevelIndex];
        int total = level.Enemies;
        int armored = Math.Clamp(level.Armored, 0, total);
        List<bool> types = Enumerable.Range(0, total).Select(i => i < armored).ToList();
        for (int i = types.Count - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            (types[i], types[other]) = (types[other], types[i]);
        }
        foreach (bool type in types)
            enemyQueue.Enqueue(type);
        for (int i = 0; i < PlayerCount; i++)
            if (Progress[i].Lives > 0)
                RespawnPlayer(i);
    }

    private void ReadMap()
    {
        string file = Path.Combine(dataRoot, "levels", Config.Levels[LevelIndex].Map);
        string[] lines = File.ReadAllLines(file).Where(line => line.Length > 0).ToArray();
        if (lines.Length < 3 || lines[0].Length < 3 || lines.Any(line => line.Length != lines[0].Length))
            throw new InvalidDataException("Карта должна быть прямоугольной: " + file);
        Map = new char[lines.Length, lines[0].Length];
        int bases = 0;
        bool[] found = new bool[PlayerCount];
        for (int row = 0; row < Rows; row++)
        {
            for (int col = 0; col < Columns; col++)
            {
                char cell = lines[row][col];
                if (!".#S~GB12".Contains(cell))
                    throw new InvalidDataException($"Неизвестный символ карты '{cell}': {file}");
                if (cell is '1' or '2')
                {
                    int player = cell - '1';
                    if (player < PlayerCount)
                    {
                        if (found[player])
                            throw new InvalidDataException("На карте повторяется точка игрока: " + file);
                        playerSpawns[player] = ((col + 0.5f) * TileSize, (row + 0.5f) * TileSize);
                        found[player] = true;
                    }
                    cell = '.';
                }
                if (cell == 'B')
                {
                    bases++;
                    BaseX = (col + 0.5f) * TileSize;
                    BaseY = (row + 0.5f) * TileSize;
                }
                Map[row, col] = cell;
            }
        }
        if (bases != 1 || found.Any(value => !value))
            throw new InvalidDataException("Нужны один штаб B и точки появления всех игроков: " + file);
    }

    private void RespawnPlayer(int player)
    {
        (float x, float y) = playerSpawns[player];
        if (!CanOccupy(x, y, null))
        {
            // Если свою точку заняли, ищем ближайшую свободную клетку внизу.
            var places = new List<(float X, float Y)>();
            for (int row = Rows / 2; row < Rows; row++)
                for (int col = 0; col < Columns; col++)
                    if (CanOccupy((col + 0.5f) * TileSize, (row + 0.5f) * TileSize, null))
                        places.Add(((col + 0.5f) * TileSize, (row + 0.5f) * TileSize));
            if (places.Count == 0)
                return;
            (x, y) = places.OrderBy(place => Math.Abs(place.X - x) + Math.Abs(place.Y - y)).First();
        }
        Tanks.Add(new Tank
        {
            X = x, Y = y, PlayerIndex = player,
            Facing = Direction.Up, Invulnerable = Config.RespawnShieldSeconds
        });
    }

    private bool MoveTank(Tank tank, Direction direction, float distance)
    {
        tank.Facing = direction;
        (float dx, float dy) = Vector(direction);
        float x = tank.X + dx * distance;
        float y = tank.Y + dy * distance;
        if (CanOccupy(x, y, tank))
        {
            tank.X = x;
            tank.Y = y;
            return true;
        }

        // Небольшое выравнивание помогает поворачивать в узких проходах.
        float centerX = ((int)(tank.X / TileSize) + 0.5f) * TileSize;
        float centerY = ((int)(tank.Y / TileSize) + 0.5f) * TileSize;
        x = tank.X;
        y = tank.Y;
        if (dx == 0 && Math.Abs(centerX - x) <= TileSize * 0.3f)
            x += Math.Clamp(centerX - x, -distance, distance);
        if (dy == 0 && Math.Abs(centerY - y) <= TileSize * 0.3f)
            y += Math.Clamp(centerY - y, -distance, distance);
        if ((x != tank.X || y != tank.Y) && CanOccupy(x, y, tank))
        {
            tank.X = x;
            tank.Y = y;
        }
        return false;
    }

    private bool CanOccupy(float x, float y, Tank? self)
    {
        float half = TankSize / 2;
        if (x - half < 0 || y - half < 0 || x + half > Columns * TileSize || y + half > Rows * TileSize)
            return false;
        int left = (int)((x - half + 0.01f) / TileSize);
        int right = (int)((x + half - 0.01f) / TileSize);
        int top = (int)((y - half + 0.01f) / TileSize);
        int bottom = (int)((y + half - 0.01f) / TileSize);
        for (int row = top; row <= bottom; row++)
            for (int col = left; col <= right; col++)
                if (Map[row, col] is '#' or 'S' or '~' or 'B')
                    return false;
        return !Tanks.Any(other => other != self && Overlap(x, y, half, other.X, other.Y, half));
    }

    private void ValidateConfig()
    {
        // На этом шаге проверяем данные, необходимые для запуска карты.
        // Полная проверка игровых параметров появится в части 8.
        if (Config.Levels.Count == 0 || Config.TileSize < 16 || Config.StartingLives < 1)
            throw new InvalidDataException("Нужны карта, размер клетки и начальные жизни.");
    }

    private static bool Overlap(float x1, float y1, float half1, float x2, float y2, float half2) =>
        Math.Abs(x1 - x2) < half1 + half2 && Math.Abs(y1 - y2) < half1 + half2;

    private static (float X, float Y) Vector(Direction direction) => direction switch
    {
        Direction.Up => (0, -1), Direction.Right => (1, 0),
        Direction.Down => (0, 1), _ => (-1, 0)
    };
}
