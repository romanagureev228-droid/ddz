using SFML.Graphics;
using SFML.System;
using SFML.Window;

namespace BattleCity;

public enum Screen { Menu, About, Settings, ExitConfirm, Game, EndNotice, Pause }

// Интерфейс этого снимка содержит только возможности уже выполненных шагов.
public sealed class GameApp : IDisposable
{
    private readonly RenderWindow window;
    private readonly Renderer draw;
    private readonly GameConfig config;
    private readonly UserSettings settings;
    private readonly string? screenshots;
    private Screen screen = Screen.Menu, returnScreen = Screen.Menu;
    private int selected, smokeFrame;
    private bool focused = true;
    private readonly string[] menu = ["1 PLAYER", "2 PLAYERS", "О СОЗДАТЕЛЯХ", "НАСТРОЙКИ", "ВЫХОД"];

    private GameEngine? game;

    private int settingRow;
    private bool editingName, waitingKey;
    private string nameBeforeEdit = "", message = "";
    private static readonly string[] colors = ["ЗОЛОТОЙ", "ГОЛУБОЙ", "ЗЕЛЁНЫЙ", "РОЗОВЫЙ", "БЕЛЫЙ"];
    private static readonly string[] fields = ["Имя", "Цвет", "Вверх", "Вниз", "Влево", "Вправо", "Выстрел"];

    private readonly string[] pauseMenu = ["ПРОДОЛЖИТЬ", "ГЛАВНОЕ МЕНЮ", "ВЫХОД"];

    public GameApp(string? screenshots = null)
    {
        this.screenshots = screenshots;
        config = DataFiles.Read<GameConfig>(Path.Combine(DataFiles.Root, "game.json"));
        ValidateConfig();
        settings = DataFiles.Read<UserSettings>(Path.Combine(DataFiles.Root, "settings.json"));
        ValidateSettings();
        float scale = Math.Min(1f, Math.Min(VideoMode.DesktopMode.Width / 1040f, VideoMode.DesktopMode.Height / 910f));
        window = new RenderWindow(new VideoMode((uint)(1000 * scale), (uint)(830 * scale)), "Battle City — этап " + config.Stage, Styles.Titlebar | Styles.Close);
        using var view = new View(new FloatRect(0, 0, 1000, 830));
        window.SetView(view);
        window.SetVerticalSyncEnabled(true);
        window.SetKeyRepeatEnabled(false);
        draw = new Renderer(window, Path.Combine(DataFiles.Root, "fonts", "Game.ttf"));
        draw.GamePlayerColor = index => settings.Players[index].Color;
        window.Closed += (_, _) => AskExit();
        window.KeyPressed += (_, e) => OnKey(e.Code);
        window.TextEntered += (_, e) => OnText(e.Unicode);
        window.MouseMoved += (_, e) =>
        {
            Vector2f point = window.MapPixelToCoords(new Vector2i(e.X, e.Y));
            OnMouseMove((int)point.X, (int)point.Y);
        };
        window.MouseButtonPressed += (_, e) =>
        {
            Vector2f point = window.MapPixelToCoords(new Vector2i(e.X, e.Y));
            if (e.Button == Mouse.Button.Left) OnClick((int)point.X, (int)point.Y);
        };
        window.LostFocus += (_, _) => { focused = false; if (screen == Screen.Game) { screen = Screen.Pause; selected = 0; } };
        window.GainedFocus += (_, _) => focused = true;
    }

    public void Run()
    {
        using var clock = new Clock();
        while (window.IsOpen)
        {
            float elapsed = Math.Min(clock.Restart().AsSeconds(), 0.1f);
            window.DispatchEvents();
            if (!window.IsOpen) break;
            if (screenshots != null) { elapsed = 0.1f; SmokeBeforeFrame(); }
            if (screen == Screen.Game && focused) game!.Update(elapsed, screenshots == null ? ReadInput() : new PlayerInput[game!.PlayerCount]);
            if (screen == Screen.Game && game!.LevelFinished) screen = Screen.EndNotice;
            Render();
            window.Display();
            if (screenshots != null) SmokeAfterFrame();
        }
    }

    private void StartGame(int count)
    {
        game = new GameEngine(config, DataFiles.Root, count);
        screen = Screen.Game;
        selected = 0;
        message = "";
    }

    private PlayerInput[] ReadInput()
    {
        var inputs = new PlayerInput[game!.PlayerCount];
        for (int i = 0; i < inputs.Length; i++)
        {
            PlayerSettings keys = settings.Players[i];
            Direction? direction = null;
            if (Held(keys.Up)) direction = Direction.Up;
            else if (Held(keys.Down)) direction = Direction.Down;
            else if (Held(keys.Left)) direction = Direction.Left;
            else if (Held(keys.Right)) direction = Direction.Right;
            inputs[i] = new PlayerInput(direction, Held(keys.Fire));
        }
        return inputs;
    }

    private static bool Held(string key) => Enum.TryParse(key, out Keyboard.Key code) && Keyboard.IsKeyPressed(code);

    private void OnKey(Keyboard.Key key)
    {
        if (screen == Screen.Settings) { SettingsKey(key); return; }
        if (screen == Screen.Game) { if (key == Keyboard.Key.Escape) { screen = Screen.Pause; selected = 0; } return; }
        if (screen == Screen.About)
        {
            if (key is Keyboard.Key.Enter or Keyboard.Key.Escape) { screen = Screen.Menu; selected = 0; }
            return;
        }
        if (screen == Screen.EndNotice) { if (key == Keyboard.Key.Enter) { game = null; screen = Screen.Menu; selected = 0; } return; }
        if (screen == Screen.ExitConfirm)
        {
            if (key is Keyboard.Key.Left or Keyboard.Key.Right or Keyboard.Key.Up or Keyboard.Key.Down) selected = 1 - selected;
            if (key == Keyboard.Key.Escape) { screen = returnScreen; selected = 0; }
            if (key == Keyboard.Key.Enter) Confirm();
            return;
        }
        if (screen == Screen.Pause && key == Keyboard.Key.Escape) { screen = Screen.Game; return; }
        if (screen == Screen.Menu && key == Keyboard.Key.Escape) { AskExit(); return; }
        int count = screen == Screen.Menu ? menu.Length : pauseMenu.Length;
        if (key == Keyboard.Key.Up) selected = (selected + count - 1) % count;
        if (key == Keyboard.Key.Down) selected = (selected + 1) % count;
        if (key == Keyboard.Key.Enter) Activate();
    }

    private void Activate()
    {
        if (screen == Screen.Menu)
        {
            switch (selected)
            {
                case 0: StartGame(1); break;
                case 1: StartGame(2); break;
                case 2: screen = Screen.About; break;
                case 3: screen = Screen.Settings; settingRow = 0; message = ""; break;
                case 4: AskExit(); break;
            }
        }
        else if (screen == Screen.Pause)
        {
            if (selected == 0) screen = Screen.Game;
            else if (selected == 1) { game = null; screen = Screen.Menu; selected = 0; }
            else AskExit();
        }
    }

    private void AskExit()
    {
        if (screen == Screen.ExitConfirm) return;
        returnScreen = screen;
        screen = Screen.ExitConfirm;
        selected = 0;
    }

    private void Confirm()
    {
        if (selected == 1) window.Close();
        else { screen = returnScreen; selected = 0; }
    }

    private void SettingsKey(Keyboard.Key key)
    {
        if (editingName)
        {
            int index = settingRow / 7;
            if (key == Keyboard.Key.Escape) { settings.Players[index].Name = nameBeforeEdit; editingName = false; }
            else if (key == Keyboard.Key.Enter)
            {
                if (string.IsNullOrWhiteSpace(settings.Players[index].Name)) message = "Имя не может быть пустым.";
                else { settings.Players[index].Name = settings.Players[index].Name.Trim(); editingName = false; message = ""; }
            }
            else if (key == Keyboard.Key.Backspace)
            {
                string name = settings.Players[index].Name;
                if (name.Length > 0) settings.Players[index].Name = name[..^1];
            }
            return;
        }
        if (waitingKey)
        {
            if (key == Keyboard.Key.Escape) { waitingKey = false; message = ""; return; }
            if (ReservedKey(key)) { message = "Эта клавиша нужна меню. Выберите другую."; return; }
            string name = key.ToString();
            int player = settingRow / 7, action = settingRow % 7 - 2;
            for (int i = 0; i < 2; i++)
            for (int j = 0; j < 5; j++)
                if ((i != player || j != action) && settings.Players[i].Keys()[j] == name)
                { message = "Клавиша уже занята. Выберите свободную."; return; }
            settings.Players[player].SetKey(action, name);
            waitingKey = false;
            message = "";
            return;
        }
        if (key == Keyboard.Key.Escape) { SaveSettings(); return; }
        if (key == Keyboard.Key.Up) settingRow = (settingRow + 14) % 15;
        if (key == Keyboard.Key.Down) settingRow = (settingRow + 1) % 15;
        if (key == Keyboard.Key.Tab && settingRow < 14) settingRow = (settingRow + 7) % 14;
        if (settingRow < 14 && settingRow % 7 == 1 && key is Keyboard.Key.Left or Keyboard.Key.Right)
        {
            PlayerSettings player = settings.Players[settingRow / 7];
            player.Color = (player.Color + (key == Keyboard.Key.Right ? 1 : colors.Length - 1)) % colors.Length;
        }
        if (key != Keyboard.Key.Enter) return;
        if (settingRow == 14) { SaveSettings(); return; }
        if (settingRow % 7 == 0)
        {
            editingName = true;
            nameBeforeEdit = settings.Players[settingRow / 7].Name;
            message = "Введите имя. Enter — принять, Esc — отменить.";
        }
        else if (settingRow % 7 == 1)
        {
            PlayerSettings player = settings.Players[settingRow / 7];
            player.Color = (player.Color + 1) % colors.Length;
        }
        else { waitingKey = true; message = "Нажмите новую клавишу. Esc — отменить."; }
    }

    private void OnText(string text)
    {
        if (!editingName || screen != Screen.Settings) return;
        PlayerSettings player = settings.Players[settingRow / 7];
        foreach (char c in text)
            if (!char.IsControl(c) && !char.IsSurrogate(c) && player.Name.Length < 14) player.Name += c;
    }

    private void SaveSettings()
    {
        try { DataFiles.Save(Path.Combine(DataFiles.Root, "settings.json"), settings); screen = Screen.Menu; selected = 3; message = ""; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { message = "Не удалось сохранить: " + error.Message; }
    }

    private void ValidateConfig()
    {
        if (config.Stage is < 1 or > 2 || config.Levels.Count < 5 || config.TileSize != 32 || config.StartingLives < 1 ||
            config.PlayerSpeed <= 0 || config.EnemySpeed <= 0 || config.BulletSpeed <= 0 || config.SpawnDelay <= 0 ||
            config.MaxEnemies < 1 || config.PlayerFireDelay <= 0 || config.EnemyFireDelay <= 0 || config.BonusInterval <= 0 ||
            config.BonusChance is < 0 or > 1 || config.BonusLifetime <= 0 || config.FreezeSeconds <= 0 || config.ShieldSeconds <= 0 ||
            config.RespawnShieldSeconds < 0 ||
            config.BasicScore < 1 || config.ArmoredScore <= config.BasicScore)
            throw new InvalidDataException("Некорректный data/game.json: нужны 5 уровней, TileSize=32 и положительные параметры.");
        foreach (LevelConfig level in config.Levels)
        {
            if (level.Enemies < 1 || level.Armored < 0 || level.Armored > level.Enemies || level.SpeedMultiplier <= 0)
                throw new InvalidDataException("Некорректные параметры уровня " + level.Name);
            string[] lines = File.ReadAllLines(Path.Combine(DataFiles.Root, "levels", level.Map));
            if (lines.Length != 19 || lines.Any(line => line.Length != 19 || line.Any(c => !".#S~GB12".Contains(c))) ||
                lines.Sum(line => line.Count(c => c == 'B')) != 1 || lines.Sum(line => line.Count(c => c == '1')) != 1 ||
                lines.Sum(line => line.Count(c => c == '2')) != 1)
                throw new InvalidDataException("Карта " + level.Map + ": нужны 19x19 клеток, один штаб B и точки 1,2.");
        }
    }

    private void ValidateSettings()
    {
        if (settings.Players.Length != 2) throw new InvalidDataException("В settings.json нужны настройки двух игроков.");
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (PlayerSettings player in settings.Players)
        {
            if (string.IsNullOrWhiteSpace(player.Name) || player.Name.Length > 14 || player.Color < 0 || player.Color >= colors.Length)
                throw new InvalidDataException("Имя игрока: 1–14 символов, цвет: 0–4.");
            foreach (string key in player.Keys())
                if (!Enum.TryParse(key, out Keyboard.Key code) || !Enum.IsDefined(code) || ReservedKey(code) || !used.Add(key))
                    throw new InvalidDataException("Повторная или недопустимая клавиша в settings.json: " + key);
        }
    }

    private void DrawSettings()
    {
        draw.Center("НАСТРОЙКИ", 58, 38, Renderer.Gold);
        draw.Center("Имена, цвета и отдельные клавиши для каждого игрока", 122, 16, Renderer.Muted);
        for (int i = 0; i < 2; i++)
        {
            float x = 80 + i * 430;
            draw.Label("ИГРОК " + (i + 1), x, 173, 18, Renderer.PlayerColors[settings.Players[i].Color]);
            PlayerSettings player = settings.Players[i];
            string[] values = [player.Name, colors[player.Color], .. player.Keys().Select(ShortKey)];
            for (int row = 0; row < 7; row++)
            {
                float y = 210 + row * 46;
                bool active = settingRow == i * 7 + row;
                draw.Rect(x - 10, y, 400, 40, active ? Renderer.Selection : Renderer.PanelColor);
                draw.Label(fields[row], x, y + 8, 15, Renderer.Muted);
                draw.Label(values[row] + (active && editingName ? "_" : ""), x + 133, y + 6, 18, active ? Renderer.Gold : Renderer.White);
                if (active) draw.Rect(x - 10, y, 3, 40, Renderer.Gold);
            }
        }
        draw.Center("↑ ↓ — выбор   TAB — игрок   ENTER — изменить", 576, 16, Renderer.Muted);
        draw.Center("← → — цвет   ESC — сохранить и вернуться", 605, 16, Renderer.Muted);
        draw.Center(message, 650, 14, Renderer.Gold);
        draw.Button("СОХРАНИТЬ И ВЕРНУТЬСЯ", 280, 690, 440, settingRow == 14);
        draw.Center("Клавиши не повторяются. ESC, F5, ENTER и TAB заняты меню.", 772, 14, Renderer.Muted);
    }

    private static bool ReservedKey(Keyboard.Key key) => key is Keyboard.Key.Unknown or Keyboard.Key.KeyCount
        or Keyboard.Key.Escape or Keyboard.Key.Enter or Keyboard.Key.Tab or Keyboard.Key.Backspace or Keyboard.Key.F5;

    private static string ShortKey(string key) => key switch
    {
        "Up" => "↑", "Down" => "↓", "Left" => "←", "Right" => "→", "Space" => "SPACE",
        "RControl" => "R CTRL", "LControl" => "L CTRL", _ => key.ToUpperInvariant()
    };

    private void OnMouseMove(int x, int y)
    {
        if (screen == Screen.Menu && x >= 290 && x <= 760 && y >= 270 && y < 620) selected = Math.Clamp((y - 270) / 70, 0, 4);
        if (screen == Screen.ExitConfirm && y >= 450 && y <= 505) selected = x < 500 ? 0 : 1;
        if (screen == Screen.Pause && x >= 295 && x <= 750 && y >= 310 && y < 490) selected = Math.Clamp((y - 310) / 60, 0, 2);
    }
    private void OnClick(int x, int y)
    {
        OnMouseMove(x, y);
        if (screen == Screen.Menu && x >= 290 && x <= 760 && y >= 270 && y < 620) Activate();
        else if (screen == Screen.ExitConfirm && x >= 310 && x <= 690 && y >= 450 && y <= 505) Confirm();
        else if (screen == Screen.Pause && x >= 295 && x <= 750 && y >= 310 && y < 490) Activate();
        else if (screen == Screen.About && y >= 690 && y <= 760) OnKey(Keyboard.Key.Enter);
        else if (screen == Screen.Settings && !editingName && !waitingKey)
        {
            if (x >= 80 && x <= 920 && y >= 210 && y < 532)
            { settingRow = (x < 500 ? 0 : 7) + (y - 210) / 46; SettingsKey(Keyboard.Key.Enter); }
            else if (x >= 280 && x <= 720 && y >= 690 && y <= 750) SaveSettings();
        }
    }

    private void Render()
    {
        draw.Begin();
        if (game != null && screen is not Screen.Menu and not Screen.Settings and not Screen.About) DrawGame();
        switch (screen)
        {
            case Screen.Menu: DrawMenu(); break;
            case Screen.About: DrawAbout(); break;
            case Screen.ExitConfirm: DrawConfirm(); break;
            case Screen.Settings: DrawSettings(); break;
            case Screen.EndNotice:
                draw.Overlay(); draw.Panel(210, 260, 580, 320);
                draw.Center(game!.Won ? "УРОВЕНЬ ПРОЙДЕН" : "ИГРА ОКОНЧЕНА", 310, 30, game.Won ? Renderer.Green : Renderer.Red);
                draw.Center("Общий счёт: " + game.Progress.Sum(p => p.Score), 395, 24, Renderer.White);
                draw.Center("ENTER — ГЛАВНОЕ МЕНЮ", 490, 18, Renderer.Muted);
                break;
            case Screen.Pause: DrawPause(); break;
        }
    }

    private void DrawMenu()
    {
        draw.BackgroundTanks();
        draw.Label("C# / SFML.NET", 60, 42, 15, Renderer.Muted);
        draw.Label("ЭТАП " + config.Stage.ToString("00"), 828, 42, 15, Renderer.Gold);
        draw.Center("BATTLE CITY", 112, 64, Renderer.Gold);
        draw.Center("ЗАЩИТИ ШТАБ. ОСТАНОВИ ПРОТИВНИКА.", 205, 17, Renderer.White);
        for (int i = 0; i < menu.Length; i++) draw.MenuButton(menu[i], i, selected, 270 + i * 70, 470);
        draw.Center("ШАГ 06 • БОНУСЫ И ПАУЗА", 669, 17, Renderer.Muted);
        draw.Center("↑ ↓  ВЫБОР     ENTER  ПОДТВЕРДИТЬ     МЫШЬ", 740, 16, Renderer.Muted);
        draw.Label("УЧЕБНЫЙ ПРОЕКТ", 60, 790, 12, Renderer.Muted);
        draw.Label("ЛОКАЛЬНАЯ ИГРА НА ОДНОЙ КЛАВИАТУРЕ", 603, 790, 12, Renderer.Muted);
    }

    private void DrawAbout()
    {
        draw.Center("О СОЗДАТЕЛЯХ", 90, 38, Renderer.Gold);
        draw.Panel(130, 204, 740, 390);
        for (int i = 0; i < config.Creators.Length; i++) draw.Center(config.Creators[i], 250 + i * 45, 20, Renderer.White);
        draw.Center("C# • SFML.NET • учебный проект", 462, 19, Renderer.Gold);
        draw.Center("Промежуточный снимок поэтапной разработки.", 516, 18, Renderer.Muted);
        draw.Button("ENTER / ESC — ГЛАВНОЕ МЕНЮ", 250, 690, 500, true);
    }

    private void DrawConfirm()
    {
        draw.Overlay(); draw.Panel(200, 280, 600, 280);
        draw.Center("ВЫЙТИ ИЗ ИГРЫ?", 318, 27, Renderer.Gold);
        draw.Button("НЕТ", 310, 450, 170, selected == 0);
        draw.Button("ДА", 520, 450, 170, selected == 1);
    }

    private void DrawGame()
    {
        GameEngine g = game!;
        draw.Label("BATTLE CITY", 32, 24, 25, Renderer.Gold);
        draw.Label("ЭТАП " + config.Stage + "  /  " + (g.PlayerCount == 1 ? "1 PLAYER" : "2 PLAYERS"), 676, 31, 16, Renderer.Muted);
        draw.Label(g.Config.Levels[g.LevelIndex].Name.ToUpperInvariant(), 32, 60, 13, Renderer.Muted);
        draw.Map(g);
        draw.Panel(664, 86, 304, 608);
        draw.Label("ПРОТИВНИК", 684, 106, 18, Renderer.White);
        draw.Label(g.RemainingEnemies.ToString("00"), 843, 140, 46, Renderer.Gold);
        draw.Label("осталось всего", 684, 148, 14, Renderer.Muted);
        draw.Label("В резерве: " + g.EnemiesToSpawn + "   На поле: " + g.EnemiesAlive, 684, 206, 13, Renderer.Muted);
        for (int i = 0; i < g.EnemiesToSpawn; i++)
        {
            float x = 696 + i % 10 * 26, y = 246 + i / 10 * 27;
            draw.TankIcon(x, y, Direction.Down, new Color(162, 172, 183), 15, false);
        }
        draw.Line(684, 325, 948, 325, Renderer.Border);
        for (int i = 0; i < g.PlayerCount; i++)
        {
            float y = 350 + i * 106;
            PlayerProgress p = g.Progress[i];
            Color color = Renderer.PlayerColors[settings.Players[i].Color];
            draw.TankIcon(702, y + 16, Direction.Up, color, 24, false);
            draw.Label(settings.Players[i].Name, 731, y, 18, color);
            draw.Label("ЖИЗНИ " + p.Lives, 731, y + 31, 15, p.Lives > 0 ? Renderer.White : Renderer.Red);
            if (g.PlayerCount == 1) draw.Label("СЧЁТ  " + p.Score, 731, y + 56, 15, Renderer.Muted);
        }
        if (g.PlayerCount == 2) draw.Label("ОБЩИЙ СЧЁТ  " + g.Progress.Sum(p => p.Score), 684, 568, 16, Renderer.Gold);
        draw.Line(684, 596, 948, 596, Renderer.Border);
        draw.Flag(695, 622);
        draw.Label("УРОВЕНЬ " + (g.LevelIndex + 1) + " / " + config.Levels.Count, 731, 615, 20, Renderer.White);
        draw.Label("ЗАЩИТА ШТАБА", 684, 660, 13, Renderer.Muted);
        for (int i = 0; i < g.PlayerCount; i++)
        {
            PlayerSettings p = settings.Players[i];
            draw.TankIcon(44, 726 + i * 32, Direction.Up, Renderer.PlayerColors[p.Color], 18, false);
            draw.FitLabel(p.Name + ":  " + string.Join(" / ", p.Keys().Take(4).Select(ShortKey)) + "   •   ОГОНЬ " + ShortKey(p.Fire), 66, 714 + i * 32, 586, 15, Renderer.White);
        }
        draw.Label("ESC  ПАУЗА", 676, 716, 14, Renderer.Muted);
        draw.Label("БОНУСЫ:  + жизнь    T время    S щит штаба", 32, 793, 14, Renderer.Muted);
        if (g.FreezeRemaining > 0) draw.Label("ВРЕМЯ: " + Math.Ceiling(g.FreezeRemaining), 676, 749, 14, Renderer.Blue);
        if (g.ShieldRemaining > 0) draw.Label("ЩИТ: " + Math.Ceiling(g.ShieldRemaining), 838, 749, 14, Renderer.Green);
    }

    private void DrawPause()
    {
        draw.Overlay(); draw.Panel(245, 192, 510, 390);
        draw.Center("ПАУЗА", 226, 37, Renderer.Gold);
        for (int i = 0; i < pauseMenu.Length; i++) draw.MenuButton(pauseMenu[i], i, selected, 310 + i * 60, 455);
        draw.Center("ESC — продолжить", 547, 15, Renderer.Muted);
    }

    // Режим проверки создаёт настоящее окно, сохраняет кадры и закрывается сам.
    private void SmokeBeforeFrame()
    {
        switch (smokeFrame)
        {
            case 20: StartGame(1); break;
            case 50: screen = Screen.Pause; selected = 0; break;
            case 70: screen = Screen.Settings; break;
            case 90: StartGame(2); break;
            case 130: screen = Screen.EndNotice; break;
            case 150: screen = Screen.About; break;
            case 170: AskExit(); break;
        }
    }

    private void SmokeAfterFrame()
    {
        string? name = smokeFrame switch
        {
            10 => "01-menu", 45 => "02-game", 60 => "03-pause", 80 => "04-settings",
            120 => "05-coop", 140 => "06-round-result", 160 => "07-about", 180 => "08-exit", _ => null
        };
        if (name != null)
        {
            using var texture = new Texture(window.Size.X, window.Size.Y);
            texture.Update(window);
            using var frame = texture.CopyToImage();
            frame.SaveToFile(Path.Combine(screenshots!, name + ".png"));
        }
        if (++smokeFrame > 185) window.Close();
    }

    public void Dispose() { draw.Dispose(); window.Dispose(); }
}