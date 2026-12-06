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
    private PlayerProgress[] levelStart = [];
    private float spawnWait;
    private float bonusWait;
    private bool HardCoop => PlayerCount == 2 && Config.Stage >= 2;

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
        levelStart = Progress.Select(CopyProgress).ToArray();
        ResetLevel();
    }

    public void RestartLevel()
    {
        for (int i = 0; i < PlayerCount; i++)
            Progress[i] = CopyProgress(levelStart[i]);
        ResetLevel();
    }

    public void NextLevel()
    {
        if (Won && LevelIndex + 1 < Config.Levels.Count)
            StartLevel(LevelIndex + 1);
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
        FreezeRemaining = Math.Max(0, FreezeRemaining - dt);
        ShieldRemaining = Math.Max(0, ShieldRemaining - dt);
        bool frozen = FreezeRemaining > 0;

        for (int i = 0; i < PlayerCount; i++)
        {
            respawnWait[i] = Math.Max(0, respawnWait[i] - dt);
            if (Progress[i].Lives > 0 && respawnWait[i] <= 0 &&
                !Tanks.Any(tank => tank.PlayerIndex == i))
                RespawnPlayer(i);
        }

        if (!frozen)
        {
            spawnWait -= dt;
            int maximum = Config.MaxEnemies + (HardCoop ? Config.CoopExtraActive : 0);
            if (spawnWait <= 0 && EnemiesAlive < maximum && enemyQueue.Count > 0 && SpawnEnemy())
                spawnWait = Config.SpawnDelay / (HardCoop ? Config.CoopSpeedMultiplier : 1);
        }

        foreach (Tank tank in Tanks.ToArray())
        {
            tank.Invulnerable = Math.Max(0, tank.Invulnerable - dt);
            if (!tank.IsPlayer && frozen)
                continue;
            tank.FireCooldown = Math.Max(0, tank.FireCooldown - dt);

            if (tank.IsPlayer)
            {
                PlayerInput input = tank.PlayerIndex < inputs.Length ? inputs[tank.PlayerIndex] : default;
                if (input.Move.HasValue)
                    MoveTank(tank, input.Move.Value, Config.PlayerSpeed * dt);
                if (input.Fire)
                    Shoot(tank);
            }
            else
            {
                tank.ThinkTime -= dt;
                if (tank.ThinkTime <= 0)
                {
                    tank.Facing = ChooseEnemyDirection(tank);
                    tank.ThinkTime = 0.4f + (float)random.NextDouble() * 1.1f;
                }
                float speed = Config.EnemySpeed * Config.Levels[LevelIndex].SpeedMultiplier;
                if (HardCoop)
                    speed *= Config.CoopSpeedMultiplier;
                if (!MoveTank(tank, tank.Facing, speed * dt))
                    tank.ThinkTime = 0;
                Shoot(tank);
            }
        }

        foreach (Bullet bullet in Bullets.ToArray())
        {
            if (!Bullets.Contains(bullet) || (frozen && bullet.Owner < 0))
                continue;
            MoveBullet(bullet, dt);
        }

        bonusWait -= dt;
        if (bonusWait <= 0)
        {
            SpawnBonus();
            bonusWait = Config.BonusInterval;
        }
        foreach (Bonus bonus in Bonuses.ToArray())
        {
            bonus.Remaining -= dt;
            if (bonus.Remaining <= 0)
            {
                Bonuses.Remove(bonus);
                continue;
            }
            Tank? player = Tanks.FirstOrDefault(tank => tank.IsPlayer &&
                Overlap(tank.X, tank.Y, TankSize / 2, bonus.X, bonus.Y, TileSize * 0.34f));
            if (player == null)
                continue;

            switch (bonus.Kind)
            {
                case BonusKind.Life: Progress[player.PlayerIndex].Lives++; break;
                case BonusKind.Freeze: FreezeRemaining = Config.FreezeSeconds; break;
                case BonusKind.Shield: ShieldRemaining = Config.ShieldSeconds; break;
            }
            Bonuses.Remove(bonus);
        }

        // Поражение важнее победы: последний враг мог успеть выстрелить в штаб.
        if (!BaseAlive || Progress.All(player => player.Lives <= 0))
        {
            LevelFinished = true;
            Won = false;
        }
        else if (RemainingEnemies == 0)
        {
            LevelFinished = true;
            Won = true;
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
        spawnWait = Config.SpawnDelay;
        bonusWait = Config.BonusInterval;
        ReadMap();

        LevelConfig level = Config.Levels[LevelIndex];
        int total = level.Enemies + (HardCoop ? Config.CoopExtraEnemies : 0);
        int armored = Math.Clamp(level.Armored + (HardCoop ? Config.CoopExtraArmored : 0), 0, total);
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

    private bool SpawnEnemy()
    {
        var places = new List<(float X, float Y)>();
        for (int row = 0; row < Math.Min(3, Rows); row++)
            for (int col = 0; col < Columns; col++)
            {
                float x = (col + 0.5f) * TileSize;
                float y = (row + 0.5f) * TileSize;
                if (CanOccupy(x, y, null))
                    places.Add((x, y));
            }
        if (places.Count == 0)
            return false;
        (float spawnX, float spawnY) = places[random.Next(places.Count)];
        bool armored = enemyQueue.Dequeue();
        Tanks.Add(new Tank
        {
            X = spawnX, Y = spawnY, Facing = Direction.Down, Armored = armored,
            Health = armored ? 2 : 1, FireCooldown = Config.EnemyFireDelay * (0.5f + (float)random.NextDouble())
        });
        return true;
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

    private Direction ChooseEnemyDirection(Tank tank)
    {
        // Случайный выбор сохраняется, но чаще враг направляется к штабу.
        int choice = random.Next(10);
        if (choice < 4)
            return Direction.Down;
        if (choice < 6 && Math.Abs(tank.X - BaseX) > TileSize)
            return tank.X < BaseX ? Direction.Right : Direction.Left;
        return (Direction)random.Next(4);
    }

    private void Shoot(Tank tank)
    {
        if (tank.FireCooldown > 0)
            return;
        tank.FireCooldown = tank.IsPlayer ? Config.PlayerFireDelay :
            Config.EnemyFireDelay * (0.75f + (float)random.NextDouble() * 0.5f) / (HardCoop ? Config.CoopSpeedMultiplier : 1);
        (float dx, float dy) = Vector(tank.Facing);
        Bullets.Add(new Bullet
        {
            X = tank.X + dx * (TankSize / 2 + 2),
            Y = tank.Y + dy * (TankSize / 2 + 2),
            Facing = tank.Facing, Owner = tank.PlayerIndex
        });
    }

    private void MoveBullet(Bullet bullet, float dt)
    {
        (float dx, float dy) = Vector(bullet.Facing);
        float distance = Config.BulletSpeed * dt;
        int steps = Math.Max(1, (int)Math.Ceiling(distance / 3));
        for (int step = 0; step < steps; step++)
        {
            // Проверяем и точку вылета: дуло может смотреть вплотную в стену.
            if (HitSomething(bullet))
                return;
            bullet.X += dx * distance / steps;
            bullet.Y += dy * distance / steps;
        }
        HitSomething(bullet);
    }

    private bool HitSomething(Bullet bullet)
    {
        float radius = TileSize * 0.08f;
        if (bullet.X < 0 || bullet.Y < 0 || bullet.X >= Columns * TileSize || bullet.Y >= Rows * TileSize)
        {
            Bullets.Remove(bullet);
            return true;
        }
        int left = Math.Max(0, (int)((bullet.X - radius) / TileSize));
        int right = Math.Min(Columns - 1, (int)((bullet.X + radius) / TileSize));
        int top = Math.Max(0, (int)((bullet.Y - radius) / TileSize));
        int bottom = Math.Min(Rows - 1, (int)((bullet.Y + radius) / TileSize));
        for (int row = top; row <= bottom; row++)
        {
            for (int col = left; col <= right; col++)
            {
                char cell = Map[row, col];
                if (cell is not ('#' or 'S' or 'B'))
                    continue;
                if (cell == '#')
                    Map[row, col] = '.';
                if (cell == 'B' && ShieldRemaining <= 0)
                    BaseAlive = false;
                Bullets.Remove(bullet);
                return true;
            }
        }
        Bullet? opposing = Bullets.FirstOrDefault(other => other != bullet && other.Owner != bullet.Owner &&
            Overlap(bullet.X, bullet.Y, radius, other.X, other.Y, radius));
        if (opposing != null)
        {
            Bullets.Remove(bullet);
            Bullets.Remove(opposing);
            return true;
        }
        Tank? target = Tanks.FirstOrDefault(tank => (bullet.Owner >= 0 ? !tank.IsPlayer : tank.IsPlayer) &&
            Overlap(bullet.X, bullet.Y, radius, tank.X, tank.Y, TankSize / 2));
        if (target == null)
            return false;
        Bullets.Remove(bullet);
        if (target.Invulnerable > 0)
            return true;
        target.Health--;
        if (target.Health > 0)
            return true;
        Tanks.Remove(target);
        if (target.IsPlayer)
        {
            Progress[target.PlayerIndex].Lives--;
            respawnWait[target.PlayerIndex] = 0.7f;
        }
        else
        {
            if (bullet.Owner >= 0 && bullet.Owner < Progress.Length)
            {
                PlayerProgress owner = Progress[bullet.Owner];
                owner.Score += target.Armored ? Config.ArmoredScore : Config.BasicScore;
                if (target.Armored) { owner.ArmoredKills++; owner.LevelArmoredKills++; }
                else { owner.BasicKills++; owner.LevelBasicKills++; }
            }
            if (random.NextDouble() < Config.BonusChance)
                SpawnBonus();
        }
        return true;
    }

    private void SpawnBonus()
    {
        var places = new List<(float X, float Y)>();
        for (int row = 2; row < Rows; row++)
            for (int col = 0; col < Columns; col++)
            {
                float x = (col + 0.5f) * TileSize;
                float y = (row + 0.5f) * TileSize;
                if (CanOccupy(x, y, null) && !Bonuses.Any(bonus => Overlap(x, y, TileSize / 2, bonus.X, bonus.Y, TileSize / 2)))
                    places.Add((x, y));
            }
        if (places.Count == 0)
            return;
        (float bonusX, float bonusY) = places[random.Next(places.Count)];
        Bonuses.Add(new Bonus
        {
            X = bonusX, Y = bonusY, Kind = (BonusKind)random.Next(3), Remaining = Config.BonusLifetime
        });
    }

    private void ValidateConfig()
    {
        if (Config.Levels.Count == 0 || Config.TileSize < 16 || Config.StartingLives < 1 ||
            !Positive(Config.PlayerSpeed) || !Positive(Config.EnemySpeed) || !Positive(Config.BulletSpeed) ||
            !Positive(Config.PlayerFireDelay) || !Positive(Config.EnemyFireDelay) || !Positive(Config.SpawnDelay) ||
            !Positive(Config.BonusLifetime) || !Positive(Config.BonusInterval) || !Positive(Config.FreezeSeconds) ||
            !Positive(Config.ShieldSeconds) || !Positive(Config.CoopSpeedMultiplier) || Config.MaxEnemies < 1 ||
            Config.CoopExtraActive < 0 || Config.CoopExtraEnemies < 0 || Config.CoopExtraArmored < 0 ||
            Config.BasicScore < 1 || Config.ArmoredScore <= Config.BasicScore ||
            !float.IsFinite(Config.BonusChance) || Config.BonusChance < 0 || Config.BonusChance > 1 ||
            !float.IsFinite(Config.RespawnShieldSeconds) || Config.RespawnShieldSeconds < 0)
            throw new InvalidDataException("Некорректные настройки data/game.json.");
        foreach (LevelConfig level in Config.Levels)
            if (level.Enemies < 1 || level.Armored < 0 || level.Armored > level.Enemies ||
                !Positive(level.SpeedMultiplier) || string.IsNullOrWhiteSpace(level.Map) ||
                Path.GetFileName(level.Map) != level.Map)
                throw new InvalidDataException("Некорректные параметры уровня data/game.json.");
    }

    private static bool Positive(float number) => float.IsFinite(number) && number > 0;

    private static PlayerProgress CopyProgress(PlayerProgress source) => new()
    {
        Lives = source.Lives, Score = source.Score,
        BasicKills = source.BasicKills, ArmoredKills = source.ArmoredKills,
        LevelBasicKills = source.LevelBasicKills, LevelArmoredKills = source.LevelArmoredKills
    };

    private static bool Overlap(float x1, float y1, float half1, float x2, float y2, float half2) =>
        Math.Abs(x1 - x2) < half1 + half2 && Math.Abs(y1 - y2) < half1 + half2;

    private static (float X, float Y) Vector(Direction direction) => direction switch
    {
        Direction.Up => (0, -1), Direction.Right => (1, 0),
        Direction.Down => (0, 1), _ => (-1, 0)
    };
}
