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
        Test("Обычный враг: одно попадание, очки и победа", () =>
        {
            using var f = new Fixture();
            Tank e = f.Enemy();
            Shot(f.Game, e.X, e.Y + 14, Direction.Up, 0);
            Check(!f.Game.Tanks.Contains(e), "Враг уничтожен");
            Check(f.Game.Progress[0].Score == f.Config.BasicScore, "Очки за обычный танк");
            Check(f.Game.Progress[0].LevelBasicKills == 1, "Счётчик обычных танков");
            Check(f.Game.LevelFinished && f.Game.Won && f.Game.RemainingEnemies == 0, "Уровень выигран");
        });
        Test("Броня: два попадания и повышенные очки", () =>
        {
            using var f = new Fixture();
            Tank e = f.Enemy(); e.Health = 2; e.Armored = true;
            Shot(f.Game, e.X, e.Y + 14, Direction.Up, 0);
            Check(f.Game.Tanks.Contains(e) && e.Health == 1, "Первое попадание снимает броню");
            Check(f.Game.Progress[0].Score == 0, "Нет очков до уничтожения");
            Shot(f.Game, e.X, e.Y + 14, Direction.Up, 0);
            Check(!f.Game.Tanks.Contains(e), "Второе попадание уничтожает танк");
            Check(f.Game.Progress[0].Score == f.Config.ArmoredScore, "Очки за бронетанк");
            Check(f.Game.Progress[0].LevelArmoredKills == 1, "Счётчик бронетанков");
        });
        Test("Быстрая пуля не проскакивает сквозь танк", () =>
        {
            using var f = new Fixture();
            Tank e = f.Enemy();
            f.Config.BulletSpeed = 6000;
            Shot(f.Game, e.X - 60, e.Y, Direction.Right, 0);
            Check(!f.Game.Tanks.Contains(e), "Проверяется весь путь пули");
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
        Test("Встречные пули уничтожаются", () =>
        {
            using var f = new Fixture();
            f.Game.Bullets.Add(new() { X = 171, Y = 176, Facing = Direction.Right, Owner = 0 });
            f.Game.Bullets.Add(new() { X = 181, Y = 176, Facing = Direction.Left, Owner = -1 });
            Tick(f.Game, 0.05f);
            Check(f.Game.Bullets.Count == 0, "Столкновение пуль");
        });
        Test("Своя пуля и пуля врага могут уничтожить штаб", () =>
        {
            foreach (int owner in new[] { -1, 0 })
            {
                using var f = new Fixture();
                Shot(f.Game, f.Game.BaseX, f.Game.BaseY - 18, Direction.Down, owner);
                Check(!f.Game.BaseAlive && f.Game.LevelFinished && !f.Game.Won, "Поражение при попадании в штаб");
            }
        });
        Test("Попадание уменьшает жизни, последний танк завершает игру", () =>
        {
            using var f = new Fixture();
            for (int lives = 2; lives >= 0; lives--)
            {
                Tank p = Player(f.Game); p.Invulnerable = 0;
                Shot(f.Game, p.X, p.Y - 14, Direction.Down, -1);
                Check(f.Game.Progress[0].Lives == lives, "Остаток жизней " + lives);
                if (lives > 0)
                {
                    Tick(f.Game, 0.75f);
                    Check(Player(f.Game).Invulnerable > 0, "Защита возрождения");
                }
            }
            Check(f.Game.LevelFinished && !f.Game.Won, "Поражение при нуле жизней");
        });
        Test("Второй игрок продолжает после потери первого", () =>
        {
            using var f = new Fixture(2);
            Tank p = Player(f.Game); p.Invulnerable = 0;
            f.Game.Progress[0].Lives = 1;
            Shot(f.Game, p.X, p.Y - 14, Direction.Down, -1);
            Check(f.Game.Progress[0].Lives == 0 && !f.Game.LevelFinished, "Игра продолжается");
            Check(f.Game.Tanks.Any(t => t.PlayerIndex == 1), "Второй игрок жив");
        });
        Test("Товарищ не получает урон от своей команды", () =>
        {
            using var f = new Fixture(2);
            Tank p = Player(f.Game, 1); p.Invulnerable = 0;
            Shot(f.Game, p.X, p.Y - 14, Direction.Down, 0);
            Check(f.Game.Progress[1].Lives == 3, "Дружественный огонь по танкам отключён");
        });
        Test("Бонус жизни действует на подобравшего игрока", () =>
        {
            using var f = new Fixture(2);
            AddBonus(f.Game, BonusKind.Life, 1);
            Check(f.Game.Progress[1].Lives == 4 && f.Game.Progress[0].Lives == 3, "Личная дополнительная жизнь");
            Check(f.Game.Bonuses.Count == 0, "Подобранный бонус удалён");
        });
        Test("Заморозка останавливает врагов и заканчивается", () =>
        {
            using var f = new Fixture();
            Tank e = f.Enemy();
            AddBonus(f.Game, BonusKind.Freeze);
            float x = e.X, y = e.Y;
            f.Game.Bullets.Add(new() { X = 176, Y = 176, Facing = Direction.Down, Owner = -1 });
            Tick(f.Game, 0.25f);
            Check(f.Game.FreezeRemaining > 0 && e.X == x && e.Y == y, "Замороженный танк неподвижен");
            Check(f.Game.Bullets[0].Y == 176, "Пуля врага заморожена");
            Tick(f.Game, f.Config.FreezeSeconds + 0.1f);
            Check(f.Game.FreezeRemaining <= 0, "Заморозка закончилась");
        });
        Test("Во время заморозки новые враги не появляются", () =>
        {
            using var f = new Fixture();
            AddBonus(f.Game, BonusKind.Freeze);
            Tick(f.Game, 0.2f);
            Check(f.Game.EnemiesAlive == 0 && f.Game.EnemiesToSpawn == 1, "Появление врагов приостановлено");
        });
        Test("Защита штаба временно поглощает попадания", () =>
        {
            using var f = new Fixture();
            AddBonus(f.Game, BonusKind.Shield);
            Shot(f.Game, f.Game.BaseX, f.Game.BaseY - 18, Direction.Down, -1);
            Check(f.Game.BaseAlive && f.Game.ShieldRemaining > 0, "Штаб защищён");
            Tick(f.Game, f.Config.ShieldSeconds + 0.1f);
            Check(f.Game.ShieldRemaining <= 0, "Защита закончилась");
            Shot(f.Game, f.Game.BaseX, f.Game.BaseY - 18, Direction.Down, -1);
            Check(!f.Game.BaseAlive, "После окончания штаб уязвим");
        });
        Test("Просроченный бонус исчезает", () =>
        {
            using var f = new Fixture();
            f.Game.Bonuses.Add(new() { X = 176, Y = 176, Kind = BonusKind.Life, Remaining = 0.02f });
            Tick(f.Game, 0.1f);
            Check(f.Game.Bonuses.Count == 0, "Время жизни бонуса");
        });
        Test("Бонус появляется после уничтожения врага", () =>
        {
            using var f = new Fixture();
            f.Config.BonusChance = 1;
            Tank e = f.Enemy();
            Shot(f.Game, e.X, e.Y + 14, Direction.Up, 0);
            Check(f.Game.Bonuses.Count == 1, "Гарантированный шанс бонуса");
        });
        Test("Периодические бонусы появляются на свободной клетке", () =>
        {
            using var f = new Fixture();
            f.Config.BonusInterval = 0.05f;
            f.Game.RestartLevel();
            Tick(f.Game, 0.2f);
            Check(f.Game.Bonuses.Count > 0, "Периодический бонус");
            Check(f.Game.Bonuses.All(b => f.Game.Map[(int)(b.Y / 32), (int)(b.X / 32)] == '.'), "Бонус доступен");
        });
        Test("Очки за уничтожение записываются стрелявшему игроку", () =>
        {
            using var f = new Fixture(2);
            Tank e = f.Enemy();
            Shot(f.Game, e.X, e.Y + 14, Direction.Up, 1);
            Check(f.Game.Progress[1].Score == f.Config.BasicScore && f.Game.Progress[0].Score == 0, "Раздельный счёт");
        });
        Test("Рестарт восстанавливает состояние начала уровня", () =>
        {
            using var f = new Fixture();
            f.Game.Progress[0].Lives = 1; f.Game.Progress[0].Score = 999;
            f.Game.Map[5, 5] = '#';
            f.Game.RestartLevel();
            Check(f.Game.Progress[0].Lives == 3 && f.Game.Progress[0].Score == 0, "Жизни и очки восстановлены");
            Check(f.Game.Map[5, 5] == '.' && f.Game.Bullets.Count == 0 && f.Game.Bonuses.Count == 0, "Карта и объекты сброшены");
        });
        Test("Все пять уровней проходятся последовательно", () =>
        {
            using var f = new Fixture();
            for (int i = 0; i < 5; i++)
            {
                Check(f.Game.LevelIndex == i, "Номер уровня " + (i + 1));
                Tank e = f.Enemy();
                Shot(f.Game, e.X, e.Y + 14, Direction.Up, 0);
                Check(f.Game.Won && f.Game.LevelFinished, "Победа на уровне " + (i + 1));
                Check(f.Game.Progress[0].Score == (i + 1) * f.Config.BasicScore, "Накопленный счёт");
                if (i < 4)
                {
                    f.Game.NextLevel();
                    Check(f.Game.Progress[0].LevelBasicKills == 0, "Статистика уровня сброшена");
                }
            }
        });
        Test("Усиленный режим отвергает недопустимые настройки", () =>
        {
            Action<GameConfig>[] invalid =
            [
                c => c.CoopExtraEnemies = -1, c => c.CoopExtraArmored = -1,
                c => c.CoopExtraActive = -1, c => c.CoopSpeedMultiplier = 0,
                c => c.CoopSpeedMultiplier = float.NaN, c => c.CoopSpeedMultiplier = float.PositiveInfinity
            ];
            foreach (Action<GameConfig> change in invalid)
            {
                using var f = new Fixture(2, 2);
                change(f.Config);
                bool rejected = false;
                try { _ = new GameEngine(f.Config, f.Root, 2, 12345); }
                catch (InvalidDataException) { rejected = true; }
                Check(rejected, "Неверная настройка не принята");
            }
        });
        Test("Нейтральные параметры совместного режима допустимы", () =>
        {
            using var f = new Fixture(2, 2, c =>
            {
                c.CoopExtraEnemies = 0; c.CoopExtraArmored = 0;
                c.CoopExtraActive = 0; c.CoopSpeedMultiplier = 1;
            });
            Check(f.Game.PlayerCount == 2 && f.Game.RemainingEnemies == 1, "Нейтральная настройка запускается");
        });
        Test("Дополнительная волна включается только для двоих в этапе II", () =>
        {
            using var solo = new Fixture(1, 2);
            using var oldCoop = new Fixture(2, 1);
            using var coop = new Fixture(2, 2);
            Check(solo.Game.RemainingEnemies == 1 && oldCoop.Game.RemainingEnemies == 1, "Базовые режимы не усилены");
            Check(coop.Game.RemainingEnemies == 7, "Совместная волна получила шесть дополнительных врагов");
        });
        Test("Реальная совместная волна содержит нужные типы танков", () =>
        {
            using var f = new Fixture(2, 2, c =>
            {
                c.Levels[0].Enemies = 4; c.Levels[0].Armored = 1;
                c.CoopExtraEnemies = 2; c.CoopExtraArmored = 2;
            });
            var count = CountWave(f.Game);
            Check(count.Basic == 3 && count.Armored == 3, "Появились три обычных и три бронированных танка");
            Check(f.Game.Progress[0].BasicKills == 3 && f.Game.Progress[0].ArmoredKills == 3, "Статистика соответствует реальным уничтожениям");
        });
        Test("Избыток бронированных не увеличивает размер волны", () =>
        {
            using var f = new Fixture(2, 2, c =>
            {
                c.Levels[0].Enemies = 2; c.Levels[0].Armored = 1;
                c.CoopExtraEnemies = 0; c.CoopExtraArmored = 9;
            });
            var count = CountWave(f.Game);
            Check(count.Basic == 0 && count.Armored == 2, "Два бронированных танка без лишних врагов");
        });
        Test("Усиленный лимит активных врагов соблюдается и пополняется", () =>
        {
            using var f = new Fixture(2, 2, c =>
            {
                c.Levels[0].Enemies = 8; c.CoopExtraEnemies = 2; c.CoopExtraArmored = 0;
                c.CoopExtraActive = 2; c.SpawnDelay = 0.02f;
            });
            Tick(f.Game, 0.2f);
            Check(f.Game.EnemiesAlive == 3 && f.Game.EnemiesToSpawn == 7, "Три танка на поле, остальные в резерве");
            Tank enemy = f.Game.Tanks.First(t => !t.IsPlayer);
            Shot(f.Game, enemy.X, enemy.Y + 14, Direction.Up, 0);
            Tick(f.Game, 0.05f);
            Check(f.Game.EnemiesAlive == 3 && f.Game.EnemiesToSpawn == 6, "Освобождённое место занял следующий враг");
            Check(f.Game.RemainingEnemies == 9, "Убийство уменьшило общий остаток на один");
        });
        Test("Совместная заморозка приостанавливает и возобновляет резерв", () =>
        {
            using var f = new Fixture(2, 2, c => c.SpawnDelay = 0.02f);
            AddBonus(f.Game, BonusKind.Freeze);
            Tick(f.Game, 0.2f);
            Check(f.Game.EnemiesAlive == 0 && f.Game.EnemiesToSpawn == 7, "При заморозке резерв не расходуется");
            Tick(f.Game, 0.4f);
            Check(f.Game.EnemiesAlive > 0 && f.Game.EnemiesToSpawn < 7, "После заморозки враги снова появляются");
        });
        Test("Усиленный бот быстрее движется и раньше готов стрелять", () =>
        {
            void Setup(GameConfig c)
            {
                c.CoopExtraEnemies = c.CoopExtraArmored = c.CoopExtraActive = 0;
                c.CoopSpeedMultiplier = 2; c.EnemySpeed = 60; c.EnemyFireDelay = 1;
            }
            using var solo = new Fixture(1, 2, Setup);
            using var coop = new Fixture(2, 2, Setup);
            Tank a = solo.Enemy(), b = coop.Enemy();
            a.Facing = b.Facing = Direction.Right; a.FireCooldown = b.FireCooldown = 0;
            Tick(solo.Game, 1f / 60); Tick(coop.Game, 1f / 60);
            Check(b.X > a.X && b.FireCooldown < a.FireCooldown, "Движение и готовность врага ускорились");
            Check(solo.Game.Bullets.Count == 1 && coop.Game.Bullets.Count == 1, "Оба врага выпустили первый снаряд");
        });
        Test("Следующий враг в усиленном режиме появляется раньше", () =>
        {
            void Setup(GameConfig c)
            {
                c.Levels[0].Enemies = 6; c.MaxEnemies = 4; c.SpawnDelay = 0.2f;
                c.CoopExtraEnemies = c.CoopExtraArmored = c.CoopExtraActive = 0;
                c.CoopSpeedMultiplier = 2;
            }
            using var solo = new Fixture(1, 2, Setup);
            using var coop = new Fixture(2, 2, Setup);
            Tick(solo.Game, 0.31f); Tick(coop.Game, 0.31f);
            Check(solo.Game.EnemiesAlive == 1 && coop.Game.EnemiesAlive == 2, "Резерв усиленного режима приходит быстрее");
        });
        Test("Одиночная игра сохраняет прежний темп после этапа I", () =>
        {
            using var oldSolo = new Fixture(1, 1, c => { c.EnemySpeed = 60; c.EnemyFireDelay = 1; });
            using var newSolo = new Fixture(1, 2, c => { c.EnemySpeed = 60; c.EnemyFireDelay = 1; });
            Tank a = oldSolo.Enemy(), b = newSolo.Enemy();
            a.Facing = b.Facing = Direction.Right; a.FireCooldown = b.FireCooldown = 0;
            Tick(oldSolo.Game, 0.1f); Tick(newSolo.Game, 0.1f);
            Check(Math.Abs(a.X - b.X) < 0.001f && Math.Abs(a.FireCooldown - b.FireCooldown) < 0.001f, "Прежние движение и стрельба одиночного врага");
        });
        Test("Два игрока получают собственные очки за разные типы врагов", () =>
        {
            using var f = new Fixture(2, 2, c =>
            {
                c.Levels[0].Enemies = 2; c.Levels[0].Armored = 1; c.MaxEnemies = 2;
                c.CoopExtraEnemies = c.CoopExtraArmored = c.CoopExtraActive = 0; c.SpawnDelay = 0.01f;
            });
            Tick(f.Game, 0.1f);
            Tank basic = f.Game.Tanks.First(t => !t.IsPlayer && !t.Armored);
            Tank armored = f.Game.Tanks.First(t => !t.IsPlayer && t.Armored);
            basic.X = 400; basic.Y = 176; armored.X = 400; armored.Y = 240;
            Shot(f.Game, basic.X, basic.Y + 14, Direction.Up, 0);
            Shot(f.Game, armored.X, armored.Y + 14, Direction.Up, 1);
            Shot(f.Game, armored.X, armored.Y + 14, Direction.Up, 1);
            Check(f.Game.Progress[0].Score == 100 && f.Game.Progress[1].Score == 250, "Личные очки различаются и не смешиваются");
            Check(f.Game.Progress[0].LevelBasicKills == 1 && f.Game.Progress[1].LevelArmoredKills == 1, "Личные типы уничтожений");
        });
        Test("Переход и рестарт сохраняют отдельные итоги обоих игроков", () =>
        {
            using var f = new Fixture(2, 2, c => c.CoopExtraEnemies = c.CoopExtraArmored = 0);
            CountWave(f.Game);
            f.Game.Progress[1].Score = 250;
            f.Game.Progress[0].Lives = 2; f.Game.Progress[1].Lives = 1;
            f.Game.NextLevel();
            Check(f.Game.LevelIndex == 1 && f.Game.Progress[0].Score == 100 && f.Game.Progress[1].Score == 250, "Личный счёт перешёл на следующий уровень");
            Check(f.Game.Progress[0].Lives == 2 && f.Game.Progress[1].Lives == 1, "Личные жизни перешли на следующий уровень");
            Check(f.Game.Progress.All(p => p.LevelBasicKills == 0 && p.LevelArmoredKills == 0), "Статистика нового уровня очищена");
            f.Game.Progress[0].Score = 999; f.Game.Progress[1].Score = 888;
            f.Game.Progress[0].Lives = 1; f.Game.Progress[1].Lives = 0;
            f.Game.RestartLevel();
            Check(f.Game.Progress[0].Score == 100 && f.Game.Progress[1].Score == 250, "Рестарт восстановил два личных счёта");
            Check(f.Game.Progress[0].Lives == 2 && f.Game.Progress[1].Lives == 1 && f.Game.Tanks.Count(t => t.IsPlayer) == 2, "Рестарт восстановил обоих игроков");
        });
        Test("JSON сохраняет личные результаты и одиночного участника", () =>
        {
            using var f = new Fixture();
            string path = Path.Combine(f.Root, "results.json");
            List<SavedResult> records =
            [
                new() { Stage = 2, Level = 3, Victory = true, PlayerCount = 2, TotalScore = 600,
                    Players = [new() { Name = "Первый", Score = 100, Lives = 3, Basic = 1 },
                               new() { Name = "Второй", Score = 500, Lives = 2, Armored = 2 }] },
                new() { Stage = 2, Level = 1, Victory = false, PlayerCount = 1, TotalScore = 250,
                    Players = [new() { Name = "Один", Score = 250, Lives = 0, Armored = 1 }] }
            ];
            DataFiles.Save(path, records);
            List<SavedResult> saved = DataFiles.Read<List<SavedResult>>(path);
            Check(saved.Count == 2 && saved[0].Players.Count == 2 && saved[1].Players.Count == 1, "Число партий и участников сохранилось");
            Check(saved[0].Players[0].Name == "Первый" && saved[0].Players[0].Score == 100 && saved[0].Players[0].Basic == 1, "Первый результат сохранился отдельно");
            Check(saved[0].Players[1].Name == "Второй" && saved[0].Players[1].Score == 500 && saved[0].Players[1].Armored == 2 && saved[0].Players[1].Lives == 2, "Второй результат сохранился отдельно");
            Check(saved[1].Players[0].Lives == 0 && !saved[1].Victory && saved[1].TotalScore == 250, "Одиночное поражение сохранилось");
        });
        Test("Старые общие результаты читаются без списка игроков", () =>
        {
            using var f = new Fixture();
            string path = Path.Combine(f.Root, "old-results.json");
            File.WriteAllText(path, "[{\"Stage\":1,\"Level\":2,\"Victory\":true,\"PlayerCount\":2,\"TotalScore\":350}]");
            SavedResult saved = DataFiles.Read<List<SavedResult>>(path).Single();
            Check(saved.Stage == 1 && saved.Level == 2 && saved.Victory && saved.TotalScore == 350, "Прежняя статистика прочиталась");
            Check(saved.Players.Count == 0, "Для старой записи список участников пуст");
        });
        Test("Во втором этапе совместная игра сложнее", () =>
        {
            using var solo = new Fixture(1, 2);
            using var coop = new Fixture(2, 2);
            Check(coop.Game.RemainingEnemies > solo.Game.RemainingEnemies, "Дополнительные враги для двоих");
        });
        Test("Совместная усиленная кампания проходит все пять уровней", () =>
        {
            using var f = new Fixture(2, 2);
            for (int level = 0; level < 5; level++)
            {
                var count = CountWave(f.Game, true);
                Check(count.Basic == 4 && count.Armored == 3, "Состав усиленной волны на уровне " + (level + 1));
                Check(f.Game.Progress.Sum(p => p.Score) == (level + 1) * 1150, "Общий накопленный счёт кампании");
                Check(f.Game.Progress.All(p => p.Score > 0 && p.Lives == 3), "Оба игрока сохранили личные итоги");
                if (level < 4)
                {
                    f.Game.NextLevel();
                    Check(f.Game.LevelIndex == level + 1 && f.Game.Progress.All(p => p.LevelBasicKills == 0 && p.LevelArmoredKills == 0), "Совместный переход очистил счётчики уровня");
                }
            }
            Check(f.Game.LevelIndex == 4 && f.Game.Won, "Последний уровень пройден");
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

    private static (int Basic, int Armored) CountWave(GameEngine game, bool alternateOwners = false)
    {
        int basic = 0, armored = 0, index = 0;
        for (int attempt = 0; attempt < 200 && !game.LevelFinished; attempt++)
        {
            Tick(game, 0.06f);
            foreach (Tank enemy in game.Tanks.Where(t => !t.IsPlayer).ToArray())
            {
                int owner = alternateOwners ? index % game.PlayerCount : 0;
                for (int hit = 0; hit < 3 && game.Tanks.Contains(enemy); hit++)
                    Shot(game, enemy.X, enemy.Y + 14, Direction.Up, owner);
                Check(!game.Tanks.Contains(enemy), "Враг уничтожен снарядом");
                if (enemy.Armored) armored++; else basic++;
                index++;
            }
        }
        Check(game.LevelFinished && game.Won, "Тестовая волна завершилась победой");
        return (basic, armored);
    }
    private sealed class Fixture : IDisposable
    {
        private readonly string directory;
        public string Root => directory;
        public GameConfig Config { get; }
        public GameEngine Game { get; }

        public Fixture(int players = 1, int stage = 1, Action<GameConfig>? configure = null)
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
            configure?.Invoke(Config);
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
