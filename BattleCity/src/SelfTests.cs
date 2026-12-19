namespace BattleCity;

// Проверки правил без открытия окна SFML. Запуск: BattleCity.exe --self-test.
public static class SelfTests
{
    private static int passed;
    private static int failed;
    private static readonly List<string> report = [];
    private static readonly PlayerInput[] Idle = [new(null, false), new(null, false)];

    public static int Run(string dataRoot)
    {
        passed = failed = 0;
        report.Clear();
        Test("Пять разных карт и возрастающая сложность", () => CheckMaps(dataRoot));
        Test("Три жизни и отдельные позиции игроков", () =>
        {
            using var f = new Fixture(2);
            Check(f.Game.Progress.All(p => p.Lives == 3), "Начальные жизни");
            Check(f.Game.Tanks.Count(t => t.IsPlayer) == 2, "Два танка");
            Check(f.Game.Tanks.Where(t => t.IsPlayer).Select(t => (t.X, t.Y)).Distinct().Count() == 2, "Разные позиции");
        });
        Test("Враг появляется только на свободном месте сверху", () =>
        {
            using var f = new Fixture();
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 19; col++) f.Game.Map[row, col] = 'S';
            Tick(f.Game, 0.2f);
            Check(f.Game.EnemiesAlive == 0 && f.Game.EnemiesToSpawn == 1, "Заблокированное появление отложено");
            f.Game.Map[0, 5] = '.';
            Tick(f.Game, 0.05f);
            Tank e = f.Game.Tanks.First(t => !t.IsPlayer);
            Check((int)(e.X / 32) == 5 && (int)(e.Y / 32) == 0, "Выбрано свободное место");
        });
        Test("Бот периодически стреляет", () =>
        {
            using var f = new Fixture();
            Tank e = f.Enemy();
            f.Config.EnemyFireDelay = 0.05f;
            e.FireCooldown = 0;
            Tick(f.Game, 0.2f);
            Check(f.Game.Bullets.Count(b => b.Owner == -1) >= 2, "Повторная стрельба бота");
        });
        Test("Граница карты и движение", () =>
        {
            using var f = new Fixture();
            Tank p = Player(f.Game);
            p.X = 176; p.Y = 176;
            Tick(f.Game, 2, new(Direction.Left, false));
            Check(p.X >= f.Game.TankSize / 2 && p.X < 176, "Граница не пересекается");
        });
        Test("Кирпич, сталь и вода останавливают танк", () =>
        {
            foreach (char wall in new[] { '#', 'S', '~' })
            {
                using var f = new Fixture();
                Tank p = Player(f.Game);
                p.X = 176; p.Y = 176;
                f.Game.Map[5, 6] = wall;
                Tick(f.Game, 0.8f, new(Direction.Right, false));
                Check(p.X + f.Game.TankSize / 2 <= 192.1f, "Препятствие " + wall);
            }
        });
        Test("Танки не проходят друг сквозь друга", () =>
        {
            using var f = new Fixture(2);
            Tank a = Player(f.Game), b = Player(f.Game, 1);
            a.X = 176; a.Y = 176; b.X = 208; b.Y = 176;
            Tick(f.Game, 0.6f, new(Direction.Right, false));
            Check(b.X - a.X >= f.Game.TankSize - 0.1f, "Столкновение двух игроков");
        });
        Test("Пули разрушают кирпич, сталь остаётся", () =>
        {
            foreach (char wall in new[] { '#', 'S' })
            {
                using var f = new Fixture();
                f.Game.Map[5, 6] = wall;
                Shot(f.Game, 188, 176, Direction.Right, 0);
                Check(f.Game.Map[5, 6] == (wall == '#' ? '.' : 'S'), "Поведение стены " + wall);
                Check(f.Game.Bullets.Count == 0, "Стена поглощает пулю");
            }
        });
        Test("Пули пролетают над водой", () =>
        {
            using var f = new Fixture();
            f.Game.Map[5, 6] = '~';
            Shot(f.Game, 188, 176, Direction.Right, 0);
            Check(f.Game.Map[5, 6] == '~' && f.Game.Bullets.Count == 1, "Вода пропускает пулю");
        });
        Log($"ИТОГО: успешно {passed}, ошибок {failed}.");
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "self-test-results.txt"), report);
        return failed == 0 ? 0 : 1;
    }

    private static void CheckMaps(string dataRoot)
    {
        GameConfig c = DataFiles.Read<GameConfig>(Path.Combine(dataRoot, "game.json"));
        Check(c.Levels.Count >= 5, "Не менее пяти уровней");
        HashSet<string> maps = [];
        int previousArmored = -1;
        foreach (LevelConfig l in c.Levels)
        {
            string text = File.ReadAllText(Path.Combine(dataRoot, "levels", l.Map));
            string[] rows = text.TrimEnd('\r', '\n').Split('\n').Select(s => s.TrimEnd('\r')).ToArray();
            Check(rows.Length == 19 && rows.All(s => s.Length == 19), "Размер карты " + l.Map);
            Check(text.Count(ch => ch == 'B') == 1 && text.Contains('1') && text.Contains('2'), "Штаб и позиции " + l.Map);
            Check(rows[0].All(ch => ch == '.'), "Свободная верхняя граница " + l.Map);
            Check(rows.All(r => r.All(ch => ".#S~GB12".Contains(ch))), "Известные клетки " + l.Map);
            Check(l.Armored > previousArmored && l.Armored <= l.Enemies, "Рост бронированных врагов");
            previousArmored = l.Armored;
            maps.Add(text);
        }
        Check(maps.Count >= 5, "Различные карты");
        Check(c.ArmoredScore > c.BasicScore, "Бронированный танк дороже обычного");
    }

    private static Tank Player(GameEngine game, int index = 0) => game.Tanks.First(t => t.PlayerIndex == index);

    private static void Tick(GameEngine game, float seconds, PlayerInput? first = null)
    {
        PlayerInput[] input = first.HasValue ? [first.Value, Idle[1]] : Idle;
        int steps = Math.Max(1, (int)MathF.Ceiling(seconds * 60));
        for (int i = 0; i < steps; i++) game.Update(seconds / steps, input);
    }

    private static void Shot(GameEngine game, float x, float y, Direction direction, int owner)
    {
        game.Bullets.Add(new() { X = x, Y = y, Facing = direction, Owner = owner });
        Tick(game, 1f / 60);
    }

    private static void AddBonus(GameEngine game, BonusKind kind, int player = 0)
    {
        Tank p = Player(game, player);
        game.Bonuses.Add(new() { X = p.X, Y = p.Y, Kind = kind, Remaining = 10 });
        Tick(game, 1f / 60);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Test(string name, Action test)
    {
        try { test(); passed++; Log("OK: " + name); }
        catch (Exception e) { failed++; Log("ОШИБКА: " + name + ": " + e.Message); }
    }

    private static void Log(string message)
    {
        report.Add(message);
        Console.WriteLine(message);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string directory;
        public GameConfig Config { get; }
        public GameEngine Game { get; }

        public Fixture(int players = 1, int stage = 1)
        {
            directory = Path.Combine(Path.GetTempPath(), "BattleCity-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(directory, "levels"));
            string[] rows = Enumerable.Repeat(new string('.', 19), 19).ToArray();
            rows[17] = "......1.....2......";
            rows[18] = ".........B.........";
            File.WriteAllLines(Path.Combine(directory, "levels", "test.txt"), rows);
            Config = new()
            {
                Stage = stage, MaxEnemies = 1, SpawnDelay = 0.05f,
                EnemySpeed = 0.01f, EnemyFireDelay = 1000,
                BonusChance = 0, BonusInterval = 1000,
                FreezeSeconds = 0.5f, ShieldSeconds = 0.5f,
                Levels = Enumerable.Range(0, 5).Select(i => new LevelConfig
                { Name = "Проверка " + (i + 1), Map = "test.txt", Enemies = 1, Armored = 0 }).ToList()
            };
            Game = new(Config, directory, players, 12345);
        }

        public Tank Enemy()
        {
            Tick(Game, 0.2f);
            Tank enemy = Game.Tanks.First(t => !t.IsPlayer);
            enemy.X = 400; enemy.Y = 176;
            enemy.FireCooldown = 1000; enemy.ThinkTime = 1000;
            return enemy;
        }

        public void Dispose() => Directory.Delete(directory, true);
    }
}
